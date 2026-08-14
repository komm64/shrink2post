using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Desktop.UI;

internal sealed class OptionsWindow : Window
{
    private readonly IAppSettings _settings;
    private readonly OutputCache _outputCache;
    private readonly IShellIntegration _shellIntegration;
    private readonly Button _shellIntegrationButton = new();
    private readonly CheckBox _discord10MbFallback = new()
    {
        Content = "Fall back to Discord's 10 MB upload limit",
    };
    private readonly CheckBox _xPremium = new()
    {
        Content = "Use X Premium upload limits",
    };

    public OptionsWindow(
        IAppSettings settings,
        OutputCache outputCache,
        IShellIntegration shellIntegration)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(outputCache);
        ArgumentNullException.ThrowIfNull(shellIntegration);

        _settings = settings;
        _outputCache = outputCache;
        _shellIntegration = shellIntegration;
        _discord10MbFallback.IsChecked = settings.UseDiscord10MbFallback;
        _xPremium.IsChecked = settings.HasXPremium;
        RefreshShellIntegrationButton();

        WindowBranding.ApplyIcon(this);
        Title = "Shrink2Post — Options";
        Width = 620;
        Height = 540;
        MinWidth = 540;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = BuildLayout();
    }

    private Control BuildLayout()
    {
        var content = new StackPanel
        {
            Spacing = 10,
        };
        content.Children.Add(SectionTitle("Posting services"));
        content.Children.Add(_discord10MbFallback);
        content.Children.Add(new TextBlock
        {
            Text = "Discord targets 20 MB. Turn this on only as an emergency "
                + "fallback when an upload is rejected and the destination is "
                + "still limited to 10 MB.",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(24, 0, 0, 8),
        });
        content.Children.Add(_xPremium);
        content.Children.Add(new TextBlock
        {
            Text = "Uses X Premium's upload limits. Unsupported files are still "
                + "converted to a post-ready MP4.",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(24, 0, 0, 8),
        });

        content.Children.Add(new Separator
        {
            Margin = new Thickness(0, 10),
        });
        content.Children.Add(SectionTitle("File-manager menu"));
        content.Children.Add(_shellIntegrationButton);
        _shellIntegrationButton.Click += async (_, _) =>
            await ToggleShellIntegrationAsync();
        content.Children.Add(new TextBlock
        {
            Text = "Adds Shrink2Post presets to video right-click menus in "
                + "Dolphin, Thunar, PCManFM, Nautilus, Nemo, Caja, "
                + "and Pantheon Files. Other desktops get an Open With "
                + "fallback.",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });

        content.Children.Add(new Separator
        {
            Margin = new Thickness(0, 10),
        });
        content.Children.Add(SectionTitle("Output cache"));
        content.Children.Add(new TextBlock
        {
            Text = _outputCache.RootPath,
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });

        var cacheButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        var openCacheButton = new Button { Content = "Open cache folder" };
        openCacheButton.Click += async (_, _) => await OpenCacheAsync();
        var clearCacheButton = new Button { Content = "Clear cache" };
        clearCacheButton.Click += async (_, _) => await ClearCacheAsync();
        cacheButtons.Children.Add(openCacheButton);
        cacheButtons.Children.Add(clearCacheButton);
        content.Children.Add(cacheButtons);
        content.Children.Add(new TextBlock
        {
            Text = "Converted videos stay here so clipboard paste keeps working. "
                + "Unrecognized files and folders are never deleted.",
            Foreground = Brushes.Gray,
            TextWrapping = TextWrapping.Wrap,
        });

        var saveButton = new Button
        {
            Content = "Save",
            Padding = new Thickness(18, 7),
        };
        saveButton.Click += async (_, _) =>
        {
            try
            {
                _settings.UseDiscord10MbFallback =
                    _discord10MbFallback.IsChecked == true;
                _settings.HasXPremium = _xPremium.IsChecked == true;
                _shellIntegration.RefreshCommands();
                Close();
            }
            catch (Exception exception)
            {
                await MessageDialog.ShowAsync(
                    this,
                    "Shrink2Post file-manager menu",
                    exception.Message);
            }
        };
        var closeButton = new Button
        {
            Content = "Cancel",
            Padding = new Thickness(18, 7),
        };
        closeButton.Click += (_, _) => Close();

        return new Grid
        {
            Margin = new Thickness(22),
            RowDefinitions = new RowDefinitions("*,Auto"),
            RowSpacing = 16,
            Children =
            {
                new ScrollViewer { Content = content },
                CreateButtonRow(closeButton, saveButton),
            },
        };
    }

    private async Task ToggleShellIntegrationAsync()
    {
        try
        {
            if (_shellIntegration.IsInstalled())
            {
                _shellIntegration.Uninstall();
            }
            else
            {
                _settings.UseDiscord10MbFallback =
                    _discord10MbFallback.IsChecked == true;
                _settings.HasXPremium = _xPremium.IsChecked == true;
                _shellIntegration.Install();
            }

            RefreshShellIntegrationButton();
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post file-manager menu",
                _shellIntegration.IsInstalled()
                    ? "Installed. Close and reopen the file manager if "
                        + "the Shrink2Post submenu does not appear immediately."
                    : "Removed the Shrink2Post file-manager menu.");
        }
        catch (Exception exception)
        {
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post file-manager menu",
                exception.Message);
        }
    }

    private void RefreshShellIntegrationButton()
    {
        _shellIntegrationButton.Content = _shellIntegration.IsInstalled()
            ? "Remove file-manager menu"
            : "Install file-manager menu";
    }

    private async Task OpenCacheAsync()
    {
        try
        {
            _outputCache.EnsureCreated();
            bool opened = await Launcher.LaunchDirectoryInfoAsync(
                new DirectoryInfo(_outputCache.RootPath));
            if (!opened)
            {
                throw new InvalidOperationException(
                    "The desktop environment did not open the cache folder.");
            }
        }
        catch (Exception exception)
        {
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post cache",
                exception.Message);
        }
    }

    private async Task ClearCacheAsync()
    {
        bool confirmed = await ConfirmDialog.ShowAsync(
            this,
            "Clear Shrink2Post cache",
            "Delete every Shrink2Post-generated video in this cache?\n\n"
                + $"{_outputCache.RootPath}\n\n"
                + "Files currently copied to the clipboard may stop pasting.");
        if (!confirmed)
        {
            return;
        }

        try
        {
            CacheClearResult result = _outputCache.Clear();
            string message = result.FileCount == 0
                ? "The Shrink2Post cache is already empty."
                : $"Deleted {result.FileCount} cached video(s), "
                    + $"{result.TotalBytes / 1_000_000d:0.0} MB.";
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post cache",
                message);
        }
        catch (Exception exception)
        {
            await MessageDialog.ShowAsync(
                this,
                "Shrink2Post cache",
                exception.Message);
        }
    }

    private static TextBlock SectionTitle(string text) =>
        new()
        {
            Text = text,
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
        };

    private static Control CreateButtonRow(
        Button closeButton,
        Button saveButton)
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        buttons.Children.Add(closeButton);
        buttons.Children.Add(saveButton);
        Grid.SetRow(buttons, 1);
        return buttons;
    }
}
