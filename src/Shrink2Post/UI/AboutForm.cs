using System.Diagnostics;
using Shrink2Post.Application;
using Shrink2Post.Core;
using WinFormsApplication = System.Windows.Forms.Application;

namespace Shrink2Post.UI;

internal enum AboutFormTab
{
    Options,
    About,
}

internal sealed class AboutForm : Form
{
    private const string RepositoryUrl = "https://github.com/komm64/shrink2post";
    private const string KofiUrl = "https://ko-fi.com/komm64";
    private const string GitHubSponsorsUrl = "https://github.com/sponsors/komm64";
    private readonly AppServices _services;
    private readonly SupporterData _supporters;
    private readonly AboutFormTab _initialTab;
    private readonly CheckBox _discord10MbFallback = new()
    {
        Text = "Fall back to Discord's 10 MB upload limit",
        AutoSize = true,
    };
    private readonly CheckBox _xPremium = new()
    {
        Text = "Use X Premium upload limits",
        AutoSize = true,
    };
    private readonly CheckBox _automaticUpdates = new()
    {
        Text = "Check for updates when I shrink a video",
        AutoSize = true,
    };
    private readonly Button _checkUpdatesButton = new()
    {
        Text = "Check for updates",
        AutoSize = true,
    };
    private readonly Label _updateStatus = new()
    {
        AutoSize = true,
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(8, 7, 0, 0),
    };
    private readonly Button _saveButton = new()
    {
        Text = "Save",
        AutoSize = true,
        Padding = new Padding(10, 2, 10, 2),
        Margin = new Padding(8, 0, 0, 0),
    };
    private Button _closeButton = null!;
    private readonly Button _contextMenuButton = new()
    {
        AutoSize = true,
    };
    private readonly TableLayoutPanel _contextMenuProgressPanel = new()
    {
        AutoSize = true,
        ColumnCount = 1,
        RowCount = 2,
        Visible = false,
        Margin = new Padding(0, 0, 0, 10),
    };
    private readonly ProgressBar _contextMenuProgress = new()
    {
        Style = ProgressBarStyle.Marquee,
        MarqueeAnimationSpeed = 25,
        Size = new Size(320, 8),
        Margin = new Padding(0),
    };
    private readonly Label _contextMenuProgressStatus = new()
    {
        AutoSize = true,
        MaximumSize = new Size(540, 0),
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(0, 6, 0, 0),
    };
    private readonly Label _cachePath = new()
    {
        AutoSize = true,
        MaximumSize = new Size(540, 0),
        ForeColor = SystemColors.GrayText,
    };
    private bool _shellIntegrationBusy;
    private bool _shellIntegrationInstalled;

    public AboutForm(
        AppServices services,
        AboutFormTab initialTab = AboutFormTab.About)
        : this(services, SupporterCatalog.Load(), initialTab)
    {
    }

    internal AboutForm(
        AppServices services,
        SupporterData supporters,
        AboutFormTab initialTab = AboutFormTab.About)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;
        _supporters = supporters;
        _initialTab = initialTab;
        _discord10MbFallback.Checked = services.Settings.UseDiscord10MbFallback;
        _xPremium.Checked = services.Settings.HasXPremium;
        _automaticUpdates.Checked = services.Settings.AutomaticUpdatesEnabled;
        RefreshContextMenuButton();

        Text = "Shrink2Post";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(650, 590);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        Font = new Font("Segoe UI", 10);

        BuildLayout();
        FormClosing += (_, eventArgs) =>
        {
            if (_shellIntegrationBusy)
            {
                eventArgs.Cancel = true;
                return;
            }

            _services.Updates.QueueUpdateForExit();
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 2,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
        };
        TabPage optionsPage = BuildOptionsPage();
        TabPage aboutPage = BuildAboutPage();
        tabs.TabPages.Add(optionsPage);
        tabs.TabPages.Add(aboutPage);
        tabs.TabPages.Add(BuildLibrariesPage());
        tabs.SelectedTab = _initialTab == AboutFormTab.Options
            ? optionsPage
            : aboutPage;
        tabs.SelectedIndexChanged += (_, _) =>
            UpdateButtons(tabs.SelectedTab == optionsPage);

        root.Controls.Add(tabs);
        root.Controls.Add(BuildButtonRow());

        Controls.Add(root);
        UpdateButtons(tabs.SelectedTab == optionsPage);
    }

    private TabPage BuildOptionsPage()
    {
        var page = new TabPage("Options")
        {
            Padding = new Padding(18),
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 1,
            RowCount = 19,
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < 19; row++)
        {
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        content.Controls.Add(new Label
        {
            Text = "Posting services",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 14),
        });

        _discord10MbFallback.Margin = new Padding(0, 0, 0, 8);
        content.Controls.Add(_discord10MbFallback);
        content.Controls.Add(new Label
        {
            Text = "Discord targets 20 MB. Turn this on only as an emergency "
                + "fallback when an upload is rejected and the destination is "
                + "still limited to 10 MB.",
            AutoSize = true,
            MaximumSize = new Size(516, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(24, 0, 0, 14),
        });

        _xPremium.Margin = new Padding(0, 0, 0, 8);
        content.Controls.Add(_xPremium);
        content.Controls.Add(new Label
        {
            Text = "Uses X Premium's upload limits. The X command stays available "
                + "to convert unsupported files such as WebM into a post-ready MP4.",
            AutoSize = true,
            MaximumSize = new Size(516, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(24, 0, 0, 0),
        });

        content.Controls.Add(new Panel
        {
            Height = 1,
            Dock = DockStyle.Top,
            BackColor = SystemColors.ControlDark,
            Margin = new Padding(0, 24, 0, 18),
        });
        content.Controls.Add(new Label
        {
            Text = "Explorer menu",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 14),
        });
        _contextMenuButton.Margin = new Padding(0, 0, 0, 8);
        _contextMenuButton.Click += async (_, _) =>
            await ToggleContextMenuAsync();
        content.Controls.Add(_contextMenuButton);

        _contextMenuProgressPanel.Controls.Add(_contextMenuProgress);
        _contextMenuProgressPanel.Controls.Add(_contextMenuProgressStatus);
        content.Controls.Add(_contextMenuProgressPanel);

        content.Controls.Add(new Label
        {
            Text = "Adds Shrink2Post targets to the right-click menu for videos.",
            AutoSize = true,
            MaximumSize = new Size(540, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 0),
        });

        content.Controls.Add(new Panel
        {
            Height = 1,
            Dock = DockStyle.Top,
            BackColor = SystemColors.ControlDark,
            Margin = new Padding(0, 24, 0, 18),
        });
        content.Controls.Add(new Label
        {
            Text = "Updates",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 14),
        });

        _automaticUpdates.Margin = new Padding(0, 0, 0, 8);
        content.Controls.Add(_automaticUpdates);
        content.Controls.Add(new Label
        {
            Text = "Checks at most once a day, only after you start a post action. "
                + "Shrink2Post never runs in the background while idle.",
            AutoSize = true,
            MaximumSize = new Size(516, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(24, 0, 0, 0),
        });

        content.Controls.Add(new Panel
        {
            Height = 1,
            Dock = DockStyle.Top,
            BackColor = SystemColors.ControlDark,
            Margin = new Padding(0, 24, 0, 18),
        });
        content.Controls.Add(new Label
        {
            Text = "Output cache",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 10),
        });

        _cachePath.Text = _services.OutputCache.RootPath;
        _cachePath.Margin = new Padding(0, 0, 0, 10);
        content.Controls.Add(_cachePath);

        var cacheButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 8),
        };
        var openCacheButton = new Button
        {
            Text = "Open cache folder",
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 0),
        };
        openCacheButton.Click += (_, _) => OpenCacheFolder();
        var clearCacheButton = new Button
        {
            Text = "Clear cache",
            AutoSize = true,
            Margin = Padding.Empty,
        };
        clearCacheButton.Click += (_, _) => ClearCache();
        cacheButtons.Controls.Add(openCacheButton);
        cacheButtons.Controls.Add(clearCacheButton);
        content.Controls.Add(cacheButtons);
        content.Controls.Add(new Label
        {
            Text = "Converted videos stay here so clipboard paste keeps working. "
                + "Clear them manually when they are no longer needed.",
            AutoSize = true,
            MaximumSize = new Size(540, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 0),
        });

        page.Controls.Add(content);
        return page;
    }

    private TabPage BuildAboutPage()
    {
        var page = new TabPage("About")
        {
            Padding = new Padding(18),
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 1,
            RowCount = 10,
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        content.Controls.Add(SectionTitle("Shrink2Post"));
        content.Controls.Add(new Label
        {
            Text = $"Version {WinFormsApplication.ProductVersion}\n" +
                   "Right-click. Shrink. Paste.\n\n" +
                   "To shrink a video, right-click it in Windows Explorer,\n" +
                   "choose Shrink2Post, then choose a social target.\n" +
                   "The result is copied to the clipboard.\n\n" +
                   "Videos are processed locally. Nothing is uploaded.\n" +
                   "Shrink2Post does not run in the background.",
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 8),
        });
        var updateButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 12),
        };
        _checkUpdatesButton.Margin = Padding.Empty;
        _checkUpdatesButton.Click += async (_, _) =>
            await CheckForUpdatesAsync();
        updateButtons.Controls.Add(_checkUpdatesButton);
        updateButtons.Controls.Add(_updateStatus);
        content.Controls.Add(updateButtons);

        var repositoryLink = new LinkLabel
        {
            Text = "github.com/komm64/shrink2post",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8),
        };
        repositoryLink.LinkClicked += (_, _) => OpenUrl(RepositoryUrl);
        content.Controls.Add(repositoryLink);
        content.Controls.Add(new Label
        {
            Text = "Copyright © 2026 komm64",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
        });

        content.Controls.Add(new Panel
        {
            Height = 1,
            Dock = DockStyle.Top,
            BackColor = SystemColors.ControlDark,
            Margin = new Padding(0, 8, 0, 16),
        });
        content.Controls.Add(SectionTitle("Supporters"));
        content.Controls.Add(new PaletteCycleLabel
        {
            Text = "Huge thanks to everyone supporting komm64's work:",
            Dock = DockStyle.Top,
            Margin = new Padding(0, 4, 0, 12),
        });
        content.Controls.Add(BuildSupporterList(_supporters.Names));

        string updatedText = _supporters.GeneratedAt is DateTimeOffset generatedAt
            ? $"Supporter list updated {generatedAt:yyyy-MM-dd}"
            : "Supporter list bundled with this build";
        content.Controls.Add(new Label
        {
            Text = updatedText,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            ForeColor = SystemColors.GrayText,
            Font = new Font(Font.FontFamily, 8.5f),
            Margin = new Padding(0, 8, 0, 16),
        });
        content.Controls.Add(BuildDonateButtons());

        page.Controls.Add(content);
        return page;
    }

    private TabPage BuildLibrariesPage()
    {
        var page = new TabPage("Libraries")
        {
            Padding = new Padding(14),
        };
        var credits = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Window,
            DetectUrls = true,
            Text =
                """
                FFmpeg and ffprobe
                Video and audio probing, transcoding, filtering, and muxing.
                https://ffmpeg.org/
                Release and Windows development builds:
                Gyan.dev essentials build, GPLv3.

                libx264
                H.264 video encoder used through FFmpeg.
                https://www.videolan.org/developers/x264.html
                Licensed under GPL version 2 or later.

                .NET 10 and Windows Forms
                Application runtime and user interface.
                https://github.com/dotnet/runtime
                https://github.com/dotnet/winforms
                Licensed under the MIT License.

                Velopack
                Installer and automatic update framework.
                https://velopack.io/
                Licensed under the MIT License.
                """,
        };
        credits.LinkClicked += (_, eventArgs) =>
        {
            if (!string.IsNullOrWhiteSpace(eventArgs.LinkText))
            {
                OpenUrl(eventArgs.LinkText);
            }
        };
        page.Controls.Add(credits);
        return page;
    }

    private Control BuildButtonRow()
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty,
        };

        _closeButton = new Button
        {
            Text = "Close",
            AutoSize = true,
            DialogResult = DialogResult.OK,
            Padding = new Padding(10, 2, 10, 2),
            Margin = Padding.Empty,
        };
        _closeButton.Click += (_, _) => Close();
        _saveButton.Click += (_, _) => SaveOptions();
        row.Controls.Add(_saveButton);
        row.Controls.Add(_closeButton);

        CancelButton = _closeButton;
        return row;
    }

    private void UpdateButtons(bool optionsSelected)
    {
        _saveButton.Visible = optionsSelected;
        AcceptButton = optionsSelected ? _saveButton : _closeButton;
    }

    private void SaveOptions()
    {
        try
        {
            _services.Settings.UseDiscord10MbFallback = _discord10MbFallback.Checked;
            _services.Settings.HasXPremium = _xPremium.Checked;
            _services.Settings.AutomaticUpdatesEnabled = _automaticUpdates.Checked;
            _services.ShellIntegration.RefreshCommands();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async Task ToggleContextMenuAsync()
    {
        string previousButtonText = _contextMenuButton.Text;
        bool removing = _shellIntegrationInstalled;
        _shellIntegrationBusy = true;
        _contextMenuButton.Enabled = false;
        _contextMenuButton.Text = removing
            ? "Removing Explorer menu…"
            : "Adding Explorer menu…";
        _saveButton.Enabled = false;
        _closeButton.Enabled = false;
        StartContextMenuProgress();

        try
        {
            bool isInstalled = await Task.Run(() =>
            {
                if (removing)
                {
                    _services.ShellIntegration.Uninstall();
                }
                else
                {
                    _services.ShellIntegration.Install();
                }

                return _services.ShellIntegration.IsInstalled();
            });

            _shellIntegrationInstalled = isInstalled;
            _contextMenuButton.Text = isInstalled
                ? "Remove Explorer menu"
                : "Add Explorer menu";
        }
        catch (Exception exception)
        {
            _contextMenuButton.Text = previousButtonText;
            MessageBox.Show(
                this,
                exception.Message,
                "Shrink2Post Explorer menu",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            StopContextMenuProgress();
            _shellIntegrationBusy = false;
            _contextMenuButton.Enabled = true;
            _saveButton.Enabled = true;
            _closeButton.Enabled = true;
        }
    }

    private void RefreshContextMenuButton()
    {
        _shellIntegrationInstalled = _services.ShellIntegration.IsInstalled();
        _contextMenuButton.Text = _shellIntegrationInstalled
            ? "Remove Explorer menu"
            : "Add Explorer menu";
    }

    private void StartContextMenuProgress()
    {
        _contextMenuProgressStatus.Text =
            "Waiting for Windows to update the Explorer extension. "
            + "This can take up to two minutes.";
        _contextMenuProgressPanel.Visible = true;
    }

    private void StopContextMenuProgress()
    {
        _contextMenuProgressPanel.Visible = false;
    }

    private async Task CheckForUpdatesAsync()
    {
        _checkUpdatesButton.Enabled = false;
        _updateStatus.Text = "Checking…";

        AppUpdateCheckResult result =
            await _services.Updates.CheckNowAsync();
        if (IsDisposed)
        {
            return;
        }

        _updateStatus.Text = result.Status switch
        {
            AppUpdateCheckStatus.UpToDate => "You're up to date.",
            AppUpdateCheckStatus.UpdateReady =>
                $"Version {result.Version} is ready; close Shrink2Post to install.",
            AppUpdateCheckStatus.NotInstalled =>
                "Available after installing Shrink2Post.",
            AppUpdateCheckStatus.Busy =>
                "Another Shrink2Post window is checking.",
            AppUpdateCheckStatus.Failed => "Could not check for updates.",
            _ => "Could not check for updates.",
        };
        _checkUpdatesButton.Enabled = true;

        if (result.Status == AppUpdateCheckStatus.Failed
            && !string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            MessageBox.Show(
                this,
                result.ErrorMessage,
                "Shrink2Post update",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OpenCacheFolder()
    {
        try
        {
            _services.OutputCache.EnsureCreated();
            Process.Start(new ProcessStartInfo(_services.OutputCache.RootPath)
            {
                UseShellExecute = true,
            });
        }
        catch (Exception exception)
        {
            ShowCacheError(exception);
        }
    }

    private void ClearCache()
    {
        DialogResult confirmation = MessageBox.Show(
            this,
            "Delete every Shrink2Post-generated video in this cache?\n\n"
                + $"{_services.OutputCache.RootPath}\n\n"
                + "Files currently copied to the clipboard may stop pasting. "
                + "Unrecognized files or folders will never be deleted.",
            "Clear Shrink2Post cache",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        try
        {
            CacheClearResult result = _services.OutputCache.Clear();
            string size = $"{result.TotalBytes / 1_000_000d:0.0} MB";
            MessageBox.Show(
                this,
                result.FileCount == 0
                    ? "The Shrink2Post cache is already empty."
                    : $"Deleted {result.FileCount} cached video(s), {size}.",
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            ShowCacheError(exception);
        }
    }

    private void ShowCacheError(Exception exception)
    {
        MessageBox.Show(
            this,
            exception.Message,
            "Shrink2Post cache",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private Control BuildDonateButtons()
    {
        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 0, 16),
        };
        buttons.Controls.Add(CreateLinkButton("Donate on Ko-fi", KofiUrl));
        buttons.Controls.Add(CreateLinkButton("GitHub Sponsors", GitHubSponsorsUrl));
        return buttons;
    }

    private Control BuildSupporterList(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return new Label
            {
                Text = "(no supporters data)",
                AutoSize = true,
                Anchor = AnchorStyles.None,
                ForeColor = SystemColors.GrayText,
            };
        }

        return new PaletteCycleLabel
        {
            Text = string.Join(Environment.NewLine, names),
            Dock = DockStyle.Top,
            Margin = Padding.Empty,
        };
    }

    private Label SectionTitle(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            Font = new Font(Font, FontStyle.Bold),
            Margin = Padding.Empty,
        };

    private Button CreateLinkButton(string text, string url)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(0, 0, 8, 0),
        };
        button.Click += (_, _) => OpenUrl(url);
        return button;
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
