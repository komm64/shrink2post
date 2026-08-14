using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Shrink2Post.Application;
using Shrink2Post.Core;
using Shrink2Post.Desktop.Platform;

namespace Shrink2Post.Desktop.UI;

internal sealed class QuickProcessWindow : Window
{
    private readonly IAppSettings _settings;
    private readonly DesktopStartupRequest _startup;
    private readonly AvaloniaFileClipboard _fileClipboard;
    private readonly VideoPostService _postService;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TextBlock _status = new()
    {
        Text = "Preparing…",
        TextWrapping = TextWrapping.Wrap,
    };
    private readonly ProgressBar _progress = new()
    {
        IsIndeterminate = true,
        Height = 7,
    };
    private bool _completed;

    public QuickProcessWindow(
        IAppSettings settings,
        OutputCache outputCache,
        DesktopStartupRequest startup)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(outputCache);
        ArgumentNullException.ThrowIfNull(startup);

        _settings = settings;
        _startup = startup;
        _fileClipboard = new AvaloniaFileClipboard(this);
        _postService = new VideoPostService(
            outputCache,
            _fileClipboard);

        WindowBranding.ApplyIcon(this);
        Title = "Shrink2Post";
        Width = 520;
        Height = 165;
        CanResize = false;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = BuildLayout();

        _postService.StatusChanged += message =>
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => _status.Text = message);
        Opened += async (_, _) => await ProcessAsync();
        Closing += (_, _) =>
        {
            if (!_completed)
            {
                _cancellation.Cancel();
            }
        };
    }

    private Control BuildLayout()
    {
        string fileName = string.IsNullOrWhiteSpace(_startup.InputPath)
            ? "Video"
            : Path.GetFileName(_startup.InputPath);
        return new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = fileName,
                    FontSize = 16,
                    FontWeight = FontWeight.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                _status,
                _progress,
            },
        };
    }

    private async Task ProcessAsync()
    {
        try
        {
            string inputPath = _startup.InputPath
                ?? throw new InvalidOperationException(
                    "The selected video path is missing.");
            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException(
                    "The selected video no longer exists.",
                    inputPath);
            }

            VideoPreset preset = VideoPreset
                .ForSettings(
                    _settings.HasXPremium,
                    _settings.UseDiscord10MbFallback)
                .FirstOrDefault(
                    candidate => candidate.Id.Equals(
                        _startup.PresetId,
                        StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"Unknown Shrink2Post preset: {_startup.PresetId}");

            VideoPostResult result =
                await _postService.ProcessAndCopyAsync(
                    inputPath,
                    preset,
                    _cancellation.Token);
            _progress.IsIndeterminate = false;
            _progress.Value = 100;
            _status.Text =
                $"Copied to clipboard ({result.OutputBytes / 1_000_000d:0.0} MB)";

            if (_fileClipboard.CanPersistAfterExit)
            {
                await Task.Delay(1_200, _cancellation.Token);
                _completed = true;
                Close();
                return;
            }

            await Task.Delay(600, _cancellation.Token);
            Hide();
            await _fileClipboard.WaitForOwnershipLostAsync(
                _cancellation.Token);
            _completed = true;
            Close();
        }
        catch (OperationCanceledException)
        {
            _completed = true;
            Close();
        }
        catch (Exception exception)
        {
            _progress.IsVisible = false;
            _status.Text = "Could not process this video.";
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post",
                exception.Message);
            _completed = true;
            Close();
        }
        finally
        {
            _cancellation.Dispose();
        }
    }
}
