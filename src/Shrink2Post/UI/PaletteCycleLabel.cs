using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Shrink2Post.UI;

internal sealed class PaletteCycleLabel : Control
{
    private const int CycleIntervalMilliseconds = 80;
    // Keep this in sync with pixtube's PaletteCycleEffect.
    private static readonly Color[] CycleColors =
    [
        ColorTranslator.FromHtml("#fbf236"),
        ColorTranslator.FromHtml("#99e550"),
        ColorTranslator.FromHtml("#5fcde4"),
        ColorTranslator.FromHtml("#639bff"),
        ColorTranslator.FromHtml("#d77bba"),
        ColorTranslator.FromHtml("#d95763"),
        ColorTranslator.FromHtml("#eec39a"),
        Color.White,
    ];

    private readonly System.Windows.Forms.Timer _timer = new()
    {
        Interval = CycleIntervalMilliseconds,
    };

    public PaletteCycleLabel()
    {
        AutoSize = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor
            | ControlStyles.UserPaint,
            true);
        BackColor = Color.Transparent;

        _timer.Tick += (_, _) => Invalidate();
        _timer.Start();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        string[] lines = Lines();
        int width = lines
            .Select(line => TextRenderer.MeasureText(
                line,
                Font,
                Size.Empty,
                TextFormatFlags.NoPadding).Width)
            .DefaultIfEmpty(0)
            .Max();
        int lineHeight = Font.Height + 3;
        return new Size(width + Padding.Horizontal + 4, lines.Length * lineHeight + Padding.Vertical + 4);
    }

    protected override void OnPaint(PaintEventArgs eventArgs)
    {
        base.OnPaint(eventArgs);

        eventArgs.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        eventArgs.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        string[] lines = Lines();
        float lineHeight = Font.Height + 3;
        float y = Padding.Top + 2;
        Color color = CycleColors[
            (Environment.TickCount64 / CycleIntervalMilliseconds) % CycleColors.Length];

        using var shadowBrush = new SolidBrush(Color.FromArgb(150, Color.Black));
        using var colorBrush = new SolidBrush(color);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Near,
        };

        foreach (string line in lines)
        {
            var bounds = new RectangleF(
                Padding.Left,
                y,
                Math.Max(0, ClientSize.Width - Padding.Horizontal),
                lineHeight);
            var shadowBounds = bounds;
            shadowBounds.Offset(1, 1);
            eventArgs.Graphics.DrawString(line, Font, shadowBrush, shadowBounds, format);
            eventArgs.Graphics.DrawString(line, Font, colorBrush, bounds, format);
            y += lineHeight;
        }
    }

    protected override void OnTextChanged(EventArgs eventArgs)
    {
        base.OnTextChanged(eventArgs);
        PerformLayout();
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs eventArgs)
    {
        base.OnFontChanged(eventArgs);
        PerformLayout();
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs eventArgs)
    {
        base.OnVisibleChanged(eventArgs);
        _timer.Enabled = Visible;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
        }

        base.Dispose(disposing);
    }

    private string[] Lines() =>
        Text.ReplaceLineEndings("\n").Split('\n');
}
