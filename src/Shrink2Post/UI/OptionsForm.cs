using Shrink2Post.Core;
using Shrink2Post.Shell;

namespace Shrink2Post.UI;

internal sealed class OptionsForm : Form
{
    private readonly CheckBox _xPremium = new()
    {
        Text = "I have X Premium",
        AutoSize = true,
    };

    public OptionsForm()
    {
        Text = "Shrink2Post Options";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(520, 230);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        Font = new Font("Segoe UI", 10);

        _xPremium.Checked = AppSettings.HasXPremium;
        BuildLayout();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 5,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label
        {
            Text = "Posting services",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 14),
        });

        _xPremium.Margin = new Padding(0, 0, 0, 8);
        root.Controls.Add(_xPremium);

        root.Controls.Add(new Label
        {
            Text = "Uses X Premium's upload limits. The X command stays available "
                + "to convert unsupported files such as WebM into a post-ready MP4.",
            AutoSize = true,
            MaximumSize = new Size(470, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(24, 0, 0, 0),
        });

        root.Controls.Add(new Panel { Dock = DockStyle.Fill });

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0),
        };

        var saveButton = new Button
        {
            Text = "Save",
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
        };
        saveButton.Click += (_, _) => Save();

        var cancelButton = new Button
        {
            Text = "Cancel",
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
        };
        cancelButton.Click += (_, _) => Close();

        var aboutButton = new Button
        {
            Text = "About…",
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
        };
        aboutButton.Click += (_, _) =>
        {
            using var about = new AboutForm();
            about.ShowDialog(this);
        };

        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(aboutButton);
        root.Controls.Add(buttons);

        AcceptButton = saveButton;
        CancelButton = cancelButton;
        Controls.Add(root);
    }

    private void Save()
    {
        try
        {
            AppSettings.HasXPremium = _xPremium.Checked;
            ShellIntegration.RefreshClassicMenu(Application.ExecutablePath);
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
}
