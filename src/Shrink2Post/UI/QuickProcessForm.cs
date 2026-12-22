using Shrink2Post.Core;

namespace Shrink2Post.UI;

internal sealed class QuickProcessForm : Form
{
    private readonly string _inputPath;
    private readonly VideoPreset _preset;
    private readonly AppServices _services;
    private readonly VideoProcessor _processor;
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly CancellationTokenSource _cancellation = new();
    private bool _completed;

    public QuickProcessForm(
        string inputPath,
        VideoPreset preset,
        AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _inputPath = inputPath;
        _preset = preset;
        _services = services;
        _processor = services.CreateVideoProcessor();

        Text = "Shrink2Post";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(500, 150);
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
        _status.MaximumSize = new Size(464, 0);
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
        Task updateTask = _services.Updates.TriggerFromPostActionAsync();

        try
        {
            double sizeMb;
            // Release the output-cache lease as soon as the file is on the
            // clipboard, so a slow background update download cannot block
            // Options -> Clear cache.
            using (VideoProcessResult result = await _processor.ProcessAsync(
                       _inputPath,
                       _preset,
                       _cancellation.Token))
            {
                string outputPath = result.Path;
                await _services.FileClipboard.CopyFileAsync(
                    outputPath,
                    _cancellation.Token);
                sizeMb = new FileInfo(outputPath).Length / 1_000_000d;
            }

            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 100;
            _status.Text = $"Copied to clipboard ({sizeMb:0.0} MB)";

            await Task.Delay(1_200, _cancellation.Token);
            _completed = true;

            if (!updateTask.IsCompleted)
            {
                Hide();
            }

            await updateTask;
            _services.Updates.QueueUpdateForExit();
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
