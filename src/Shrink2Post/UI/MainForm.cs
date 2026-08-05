using Shrink2Post.Core;

namespace Shrink2Post.UI;

internal sealed class MainForm : Form
{
    private readonly TextBox _inputPath = new();
    private readonly ComboBox _preset = new();
    private readonly Label _presetDescription = new();
    private readonly Button _processButton = new();
    private readonly Button _contextMenuButton = new();
    private readonly Label _status = new();
    private readonly AppServices _services;
    private readonly VideoProcessor _processor;
    private CancellationTokenSource? _processingCancellation;

    public MainForm(string? inputPath, AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;
        _processor = services.CreateVideoProcessor();

        Text = "Shrink2Post";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(560, 330);
        Size = new Size(620, 360);
        MaximizeBox = false;
        AllowDrop = true;
        Font = new Font("Segoe UI", 10);

        BuildLayout();
        PopulatePresets();
        SetInput(inputPath);
        RefreshContextMenuButton();

        _processor.StatusChanged += message =>
        {
            if (!IsDisposed)
            {
                BeginInvoke(() => _status.Text = message);
            }
        };

        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        FormClosing += (_, _) =>
        {
            _processingCancellation?.Cancel();
            _services.Updates.QueueUpdateForExit();
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 7,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label
        {
            Text = "Video",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
        });

        var fileRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 16),
        };
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _inputPath.Dock = DockStyle.Fill;
        _inputPath.ReadOnly = true;
        _inputPath.PlaceholderText = "Choose or drop a video";
        _inputPath.Margin = new Padding(0, 0, 8, 0);
        fileRow.Controls.Add(_inputPath, 0, 0);

        var browseButton = new Button
        {
            Text = "Browse…",
            AutoSize = true,
            Margin = Padding.Empty,
        };
        browseButton.Click += (_, _) => Browse();
        fileRow.Controls.Add(browseButton, 1, 0);
        root.Controls.Add(fileRow);

        root.Controls.Add(new Label
        {
            Text = "Preset",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
        });

        _preset.Dock = DockStyle.Top;
        _preset.DropDownStyle = ComboBoxStyle.DropDownList;
        _preset.Margin = new Padding(0, 0, 0, 6);
        _preset.SelectedIndexChanged += (_, _) => RefreshPresetDescription();
        root.Controls.Add(_preset);

        _presetDescription.AutoSize = true;
        _presetDescription.ForeColor = SystemColors.GrayText;
        _presetDescription.Margin = new Padding(0, 0, 0, 12);
        root.Controls.Add(_presetDescription);

        _status.AutoSize = true;
        _status.Text = "Files stay on this PC. Nothing is uploaded.";
        _status.Margin = new Padding(0, 0, 0, 12);
        root.Controls.Add(_status);

        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            ColumnCount = 3,
            Margin = Padding.Empty,
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _contextMenuButton.AutoSize = true;
        _contextMenuButton.Margin = Padding.Empty;
        _contextMenuButton.Click += (_, _) => ToggleContextMenu();
        actionRow.Controls.Add(_contextMenuButton, 0, 0);

        var aboutButton = new Button
        {
            Text = "About",
            AutoSize = true,
            Margin = new Padding(8, 0, 0, 0),
        };
        aboutButton.Click += (_, _) =>
        {
            using var about = new AboutForm(_services);
            about.ShowDialog(this);
            PopulatePresets();
        };
        actionRow.Controls.Add(aboutButton, 1, 0);

        _processButton.Text = "Shrink and copy";
        _processButton.AutoSize = true;
        _processButton.Anchor = AnchorStyles.Right;
        _processButton.Margin = Padding.Empty;
        _processButton.Padding = new Padding(12, 4, 12, 4);
        _processButton.Click += async (_, _) => await ProcessVideoAsync();
        actionRow.Controls.Add(_processButton, 2, 0);

        root.Controls.Add(actionRow);
        Controls.Add(root);
        AcceptButton = _processButton;
    }

    private void PopulatePresets()
    {
        string? selectedId = (_preset.SelectedItem as VideoPreset)?.Id;
        _preset.Items.Clear();
        foreach (VideoPreset preset in VideoPreset.ForSettings(
                     _services.Settings.HasXPremium,
                     _services.Settings.UseDiscord20MbLimit))
        {
            _preset.Items.Add(preset);
        }

        _preset.SelectedItem = _preset.Items
                                   .Cast<VideoPreset>()
                                   .FirstOrDefault(
                                       preset => preset.Id == selectedId)
                               ?? _preset.Items[0];
    }

    private void SetInput(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            _inputPath.Text = Path.GetFullPath(path);
        }
    }

    private void Browse()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose a video",
            Filter = "Video files|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v|All files|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SetInput(dialog.FileName);
        }
    }

    private async Task ProcessVideoAsync()
    {
        if (string.IsNullOrWhiteSpace(_inputPath.Text) || !File.Exists(_inputPath.Text))
        {
            MessageBox.Show(
                this,
                "Choose a video first.",
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        if (_preset.SelectedItem is not VideoPreset selectedPreset)
        {
            return;
        }

        SetBusy(true);
        _processingCancellation = new CancellationTokenSource();
        _ = _services.Updates.TriggerFromPostActionAsync();

        try
        {
            using VideoProcessResult result = await _processor.ProcessAsync(
                _inputPath.Text,
                selectedPreset,
                _processingCancellation.Token);
            string outputPath = result.Path;
            await _services.FileClipboard.CopyFileAsync(
                outputPath,
                _processingCancellation.Token);

            double sizeMb = new FileInfo(outputPath).Length / 1_000_000d;
            _status.Text = $"Copied to clipboard ({sizeMb:0.0} MB)";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Cancelled.";
        }
        catch (Exception exception)
        {
            _status.Text = "Could not process this video.";
            MessageBox.Show(
                this,
                exception.Message,
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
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
        _inputPath.Enabled = !busy;
        _preset.Enabled = !busy;
        _processButton.Enabled = !busy;
        _contextMenuButton.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void RefreshPresetDescription()
    {
        _presetDescription.Text = _preset.SelectedItem is VideoPreset selectedPreset
            ? selectedPreset.Description
            : string.Empty;
    }

    private void ToggleContextMenu()
    {
        try
        {
            if (_services.ShellIntegration.IsInstalled())
            {
                _services.ShellIntegration.Uninstall();
            }
            else
            {
                _services.ShellIntegration.Install();
            }

            RefreshContextMenuButton();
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

    private void RefreshContextMenuButton()
    {
        _contextMenuButton.Text = _services.ShellIntegration.IsInstalled()
            ? "Remove Explorer menu"
            : "Add Explorer menu";
    }

    private void OnDragEnter(object? sender, DragEventArgs eventArgs)
    {
        eventArgs.Effect = eventArgs.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnDragDrop(object? sender, DragEventArgs eventArgs)
    {
        if (eventArgs.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
        {
            SetInput(files[0]);
        }
    }
}
