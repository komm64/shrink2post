using System.Diagnostics;

namespace Shrink2Post.UI;

internal sealed class AboutForm : Form
{
    private const string RepositoryUrl = "https://github.com/komm64/shrink2post";

    public AboutForm()
    {
        Text = "About Shrink2Post";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(430, 245);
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
            Padding = new Padding(24),
            ColumnCount = 1,
            RowCount = 6,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label
        {
            Text = "Shrink2Post",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 4),
        });

        root.Controls.Add(new Label
        {
            Text = $"Version {Application.ProductVersion}",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 16),
        });

        root.Controls.Add(new Label
        {
            Text = "Right-click. Shrink. Paste.",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
        });

        root.Controls.Add(new Label
        {
            Text = "Videos are processed locally. Nothing is uploaded.\n" +
                   "Shrink2Post does not run in the background.",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12),
        });

        var repositoryLink = new LinkLabel
        {
            Text = "github.com/komm64/shrink2post",
            AutoSize = true,
        };
        repositoryLink.LinkClicked += (_, _) => Process.Start(
            new ProcessStartInfo(RepositoryUrl) { UseShellExecute = true });
        root.Controls.Add(repositoryLink);

        var closeButton = new Button
        {
            Text = "Close",
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            DialogResult = DialogResult.OK,
            Padding = new Padding(10, 2, 10, 2),
        };
        root.Controls.Add(closeButton);

        Controls.Add(root);
        AcceptButton = closeButton;
        CancelButton = closeButton;
    }
}
