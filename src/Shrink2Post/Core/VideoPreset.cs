namespace Shrink2Post.Core;

internal enum CanvasMode
{
    Original,
    SquareBlur,
    VerticalBlur,
}

internal sealed record VideoPreset(
    string Id,
    string Name,
    string Description,
    string OutputSuffix,
    CanvasMode Canvas,
    long? TargetBytes = null)
{
    public static IReadOnlyList<VideoPreset> All { get; } =
    [
        new(
            "discord-10mb",
            "Discord — under 10 MB",
            "Preserves the aspect ratio and targets 9.5 MB.",
            "discord",
            CanvasMode.Original,
            9_500_000),
        new(
            "square-blur",
            "Square — 1:1 blurred background",
            "Creates a 1080 × 1080 MP4 without cropping the main video.",
            "square",
            CanvasMode.SquareBlur),
        new(
            "vertical-blur",
            "Shorts — 9:16 blurred background",
            "Creates a 1080 × 1920 MP4 without cropping the main video.",
            "shorts",
            CanvasMode.VerticalBlur),
    ];

    public override string ToString() => Name;
}
