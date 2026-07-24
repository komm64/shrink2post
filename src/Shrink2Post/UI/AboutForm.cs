using System.Diagnostics;
using Shrink2Post.Core;

namespace Shrink2Post.UI;

internal sealed class AboutForm : Form
{
    private const string RepositoryUrl = "https://github.com/komm64/shrink2post";
    private const string KofiUrl = "https://ko-fi.com/komm64";
    private const string GitHubSponsorsUrl = "https://github.com/sponsors/komm64";
    private readonly SupporterData _supporters;

    public AboutForm() : this(SupporterCatalog.Load())
    {
    }

    internal AboutForm(SupporterData supporters)
    {
        _supporters = supporters;
        Text = "About Shrink2Post";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(650, 590);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 10);

        BuildLayout();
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
        tabs.TabPages.Add(BuildAboutPage());
        tabs.TabPages.Add(BuildLibrariesPage());
        root.Controls.Add(tabs);
        root.Controls.Add(BuildButtonRow());

        Controls.Add(root);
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

        content.Controls.Add(SectionTitle("Supporters"));
        content.Controls.Add(new Label
        {
            Text = "Huge thanks to everyone supporting komm64's work:",
            AutoSize = true,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 4, 0, 12),
        });
        content.Controls.Add(BuildSupporterGrid(_supporters.Names));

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

        content.Controls.Add(new Panel
        {
            Height = 1,
            Dock = DockStyle.Top,
            BackColor = SystemColors.ControlDark,
            Margin = new Padding(0, 0, 0, 16),
        });
        content.Controls.Add(SectionTitle("Shrink2Post"));
        content.Controls.Add(new Label
        {
            Text = $"Version {Application.ProductVersion}\n" +
                   "Right-click. Shrink. Paste.\n\n" +
                   "Videos are processed locally. Nothing is uploaded.\n" +
                   "Shrink2Post does not run in the background.",
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 12),
        });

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
                Windows development builds: Gyan.dev essentials build, GPLv3.

                libx264
                H.264 video encoder used through FFmpeg.
                https://www.videolan.org/developers/x264.html
                Licensed under GPL version 2 or later.

                .NET 9 and Windows Forms
                Application runtime and user interface.
                https://github.com/dotnet/runtime
                https://github.com/dotnet/winforms
                Licensed under the MIT License.

                Microsoft.Windows.SDK.NET and CsWinRT
                Windows API projections and runtime support.
                https://github.com/microsoft/CsWinRT
                Licensed under the MIT License.

                k64-supporters
                Patreon and Ko-fi supporter data pipeline by komm64.
                The bundled supporter list follows the same data and ordering used by pixtube.

                Shrink2Post has no third-party NuGet runtime dependencies.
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
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            ColumnCount = 2,
            Margin = Padding.Empty,
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var donateButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        donateButtons.Controls.Add(CreateLinkButton("Donate on Ko-fi", KofiUrl));
        donateButtons.Controls.Add(CreateLinkButton("GitHub Sponsors", GitHubSponsorsUrl));
        row.Controls.Add(donateButtons, 0, 0);

        var closeButton = new Button
        {
            Text = "Close",
            AutoSize = true,
            DialogResult = DialogResult.OK,
            Padding = new Padding(10, 2, 10, 2),
            Margin = Padding.Empty,
        };
        row.Controls.Add(closeButton, 1, 0);

        AcceptButton = closeButton;
        CancelButton = closeButton;
        return row;
    }

    private Control BuildSupporterGrid(IReadOnlyList<string> names)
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

        const int columnCount = 3;
        int rowCount = (int)Math.Ceiling(names.Count / (double)columnCount);
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = columnCount,
            RowCount = rowCount,
            Margin = Padding.Empty,
        };

        for (int column = 0; column < columnCount; column++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columnCount));
        }

        for (int index = 0; index < names.Count; index++)
        {
            grid.Controls.Add(new Label
            {
                Text = names[index],
                AutoSize = true,
                Anchor = AnchorStyles.None,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(6, 4, 6, 4),
            }, index % columnCount, index / columnCount);
        }

        return grid;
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
