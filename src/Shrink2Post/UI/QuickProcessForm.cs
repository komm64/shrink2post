using Shrink2Post.Core;

namespace Shrink2Post.UI;

internal sealed class QuickProcessForm : Form
{
    private readonly string _inputPath;
    private readonly VideoPreset _preset;
    private readonly VideoProcessor _processor = new();
    private readonly AppUpdateService _updates = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly CancellationTokenSource _cancellation = new();
    private bool _completed;

    public QuickProcessForm(string inputPath, VideoPreset preset)
    {
        _inputPath = inputPath;
        _preset = preset;

        Text = "Shrink2Post";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(500, 130);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        Font = new Font("Segoe UI", 10);

        BuildLayout();

        _processor.StatusChanged += message =>
        {
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(() => _status.Text = message);
            }
        };

        Shown += async (_, _) => await ProcessAsync();
        FormClosing += (_, _) =>
        {
            if (!_completed)
            {
                _cancellation.Cancel();
            }
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 3,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label
        {
            Text = Path.GetFileName(_inputPath),
            AutoEllipsis = true,
            Dock = DockStyle.Top,
            Height = 24,
            Margin = new Padding(0, 0, 0, 8),
        });

        _status.Text = "Preparing…";
        _status.AutoSize = true;
        _status.Margin = new Padding(0, 0, 0, 10);
        root.Controls.Add(_status);

        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 25;
        _progress.Dock = DockStyle.Top;
        root.Controls.Add(_progress);

        Controls.Add(root);
    }

    private async Task ProcessAsync()
    {
        Task updateTask = _updates.TriggerFromPostActionAsync();

        try
        {
            using VideoProcessResult result = await _processor.ProcessAsync(
                _inputPath,
                _preset,
                _cancellation.Token);
            string outputPath = result.Path;
            ClipboardFiles.Copy(outputPath);

            double sizeMb = new FileInfo(outputPath).Length / 1_000_000d;
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 100;
            _status.Text = $"Copied to clipboard ({sizeMb:0.0} MB)";

            await Task.Delay(1_200);
            _completed = true;

            if (!updateTask.IsCompleted)
            {
                Hide();
            }

            await updateTask;
            _updates.QueueUpdateForExit();
            Close();
        }
        catch (OperationCanceledException)
        {
            _completed = true;
            Close();
        }
        catch (Exception exception)
        {
            _completed = true;
            MessageBox.Show(
                this,
                exception.Message,
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
        finally
        {
            _cancellation.Dispose();
        }
    }
}
