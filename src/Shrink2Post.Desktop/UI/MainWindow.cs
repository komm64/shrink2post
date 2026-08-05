using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Shrink2Post.Application;
using Shrink2Post.Core;
using Shrink2Post.Desktop.Platform;

namespace Shrink2Post.Desktop.UI;

internal sealed class MainWindow : Window
{
    private static readonly FilePickerFileType VideoFileType = new("Video files")
    {
        Patterns = ["*.mp4", "*.mov", "*.mkv", "*.webm", "*.avi", "*.m4v"],
        MimeTypes = ["video/*"],
    };

    private readonly IAppSettings _settings;
    private readonly OutputCache _outputCache;
    private readonly DesktopStartupRequest _startup;
    private readonly IShellIntegration _shellIntegration;
    private readonly AvaloniaFileClipboard _fileClipboard;
    private readonly VideoPostService _postService;
    private readonly TextBox _inputPath = new()
    {
        IsReadOnly = true,
        PlaceholderText = "Choose or drop a video",
    };
    private readonly ComboBox _preset = new();
    private readonly TextBlock _presetDescription = new()
    {
        Foreground = Brushes.Gray,
        TextWrapping = TextWrapping.Wrap,
    };
    private readonly TextBlock _status = new()
    {
        Text = "Files stay on this computer. Nothing is uploaded.",
        TextWrapping = TextWrapping.Wrap,
    };
    private readonly ProgressBar _progress = new()
    {
        IsVisible = false,
        IsIndeterminate = true,
        Height = 6,
    };
    private readonly Button _browseButton = new() { Content = "Browse…" };
    private readonly Button _optionsButton = new() { Content = "Options" };
    private readonly Button _aboutButton = new() { Content = "About" };
    private readonly Button _cancelButton = new()
    {
        Content = "Cancel",
        IsVisible = false,
    };
    private readonly Button _processButton = new()
    {
        Content = "Shrink and copy",
        Padding = new Thickness(18, 8),
    };
    private CancellationTokenSource? _processingCancellation;

    public MainWindow(
        IAppSettings settings,
        OutputCache outputCache,
        DesktopStartupRequest startup,
        IShellIntegration shellIntegration)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(outputCache);
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(shellIntegration);

        _settings = settings;
        _outputCache = outputCache;
        _startup = startup;
        _shellIntegration = shellIntegration;
        _fileClipboard = new AvaloniaFileClipboard(this);
        _postService = new VideoPostService(
            outputCache,
            _fileClipboard);

        WindowBranding.ApplyIcon(this);
        Title = "Shrink2Post";
        Width = startup.UseDevelopmentWindow ? 600 : 680;
        Height = startup.UseDevelopmentWindow ? 390 : 430;
        MinWidth = 560;
        MinHeight = 360;
        WindowStartupLocation = startup.UseDevelopmentWindow
            ? WindowStartupLocation.Manual
            : WindowStartupLocation.CenterScreen;
        if (startup.UseDevelopmentWindow)
        {
            Position = new PixelPoint(0, 0);
        }

        Content = BuildLayout();
        PopulatePresets(startup.PresetId);
        SetInput(startup.InputPath);
        WireEvents();

        _postService.StatusChanged += message =>
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => _status.Text = message);

        Opened += async (_, _) =>
        {
            if (_startup.ShowOptions)
            {
                await ShowOptionsAsync();
                Close();
                return;
            }

        };
        Closing += (_, _) => _processingCancellation?.Cancel();
    }

    private Control BuildLayout()
    {
        var root = new Grid
        {
            Margin = new Thickness(24),
            RowDefinitions = new RowDefinitions(
                "Auto,Auto,Auto,Auto,*,Auto,Auto,Auto"),
            RowSpacing = 10,
        };

        var heading = new TextBlock
        {
            Text = "Shrink2Post",
            FontSize = 26,
            FontWeight = FontWeight.SemiBold,
        };
        root.Children.Add(heading);

        var tagline = new TextBlock
        {
            Text = "Post-ready video compression",
            Foreground = Brushes.Gray,
        };
        Grid.SetRow(tagline, 1);
        root.Children.Add(tagline);

        var fileRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        fileRow.Children.Add(_inputPath);
        Grid.SetColumn(_browseButton, 1);
        fileRow.Children.Add(_browseButton);
        Grid.SetRow(fileRow, 2);
        root.Children.Add(fileRow);

        Grid.SetRow(_preset, 3);
        root.Children.Add(_preset);

        Grid.SetRow(_presetDescription, 4);
        root.Children.Add(_presetDescription);

        Grid.SetRow(_status, 5);
        root.Children.Add(_status);

        Grid.SetRow(_progress, 6);
        root.Children.Add(_progress);

        var actions = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
        };
        actions.Children.Add(_optionsButton);
        Grid.SetColumn(_aboutButton, 1);
        actions.Children.Add(_aboutButton);
        Grid.SetColumn(_cancelButton, 3);
        actions.Children.Add(_cancelButton);
        Grid.SetColumn(_processButton, 4);
        actions.Children.Add(_processButton);
        Grid.SetRow(actions, 7);
        root.Children.Add(actions);

        return root;
    }

    private void WireEvents()
    {
        _browseButton.Click += async (_, _) => await BrowseAsync();
        _preset.SelectionChanged += (_, _) => RefreshPresetDescription();
        _processButton.Click += async (_, _) => await ProcessVideoAsync();
        _cancelButton.Click += (_, _) => _processingCancellation?.Cancel();
        _optionsButton.Click += async (_, _) => await ShowOptionsAsync();
        _aboutButton.Click += async (_, _) =>
        {
            var about = new AboutWindow();
            await about.ShowDialog(this);
        };

        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, OnDragOver);
        DragDrop.AddDropHandler(this, OnDrop);
    }

    private void PopulatePresets(string? selectedId = null)
    {
        string? requestedId = selectedId
            ?? (_preset.SelectedItem as VideoPreset)?.Id;
        IReadOnlyList<VideoPreset> presets = VideoPreset.ForSettings(
            _settings.HasXPremium,
            _settings.UseDiscord20MbLimit);
        _preset.ItemsSource = presets;
        _preset.SelectedItem = presets.FirstOrDefault(
                                   preset => preset.Id.Equals(
                                       requestedId,
                                       StringComparison.OrdinalIgnoreCase))
                               ?? presets[0];
        RefreshPresetDescription();
    }

    private void RefreshPresetDescription()
    {
        _presetDescription.Text = _preset.SelectedItem is VideoPreset preset
            ? preset.Description
            : string.Empty;
    }

    private void SetInput(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            _inputPath.Text = Path.GetFullPath(path);
        }
    }

    private async Task BrowseAsync()
    {
        IReadOnlyList<IStorageFile> files =
            await StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = "Choose a video",
                    AllowMultiple = false,
                    FileTypeFilter = [VideoFileType, FilePickerFileTypes.All],
                });
        if (files.Count > 0
            && files[0].TryGetLocalPath() is string path)
        {
            SetInput(path);
        }
    }

    private async Task ShowOptionsAsync()
    {
        string? selectedPresetId = (_preset.SelectedItem as VideoPreset)?.Id;
        var options = new OptionsWindow(
            _settings,
            _outputCache,
            _shellIntegration);
        await options.ShowDialog(this);
        PopulatePresets(selectedPresetId);
    }

    private async Task ProcessVideoAsync()
    {
        string? inputPath = _inputPath.Text;
        if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
        {
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post",
                "Choose an existing video first.");
            return;
        }

        if (_preset.SelectedItem is not VideoPreset selectedPreset)
        {
            return;
        }

        SetBusy(true);
        _processingCancellation = new CancellationTokenSource();
        try
        {
            VideoPostResult result =
                await _postService.ProcessAndCopyAsync(
                    inputPath,
                    selectedPreset,
                    _processingCancellation.Token);

            double sizeMb = result.OutputBytes / 1_000_000d;
            _status.Text = $"Copied to clipboard ({sizeMb:0.0} MB)";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Cancelled.";
        }
        catch (Exception exception)
        {
            _status.Text = "Could not process this video.";
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post",
                exception.Message);
        }
        finally
        {
            _processingCancellation.Dispose();
            _processingCancellation = null;
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _inputPath.IsEnabled = !busy;
        _preset.IsEnabled = !busy;
        _browseButton.IsEnabled = !busy;
        _optionsButton.IsEnabled = !busy;
        _aboutButton.IsEnabled = !busy;
        _processButton.IsVisible = !busy;
        _cancelButton.IsVisible = busy;
        _progress.IsVisible = busy;
    }

    private static void OnDragOver(object? sender, DragEventArgs eventArgs)
    {
        eventArgs.DragEffects = eventArgs.DataTransfer.Formats.Contains(
            DataFormat.File)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
    }

    private void OnDrop(object? sender, DragEventArgs eventArgs)
    {
        string? path = eventArgs.DataTransfer
            .TryGetFiles()?
            .Select(item => item.TryGetLocalPath())
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
        if (path is not null)
        {
            SetInput(path);
        }
    }
}
