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
    long? TargetBytes = null,
    double? MaximumDurationSeconds = null)
{
    public const string XId = "x-512mb";

    public static IReadOnlyList<VideoPreset> All { get; } =
    [
        new(
            "discord-10mb",
            "Discord — under 10 MB",
            "Keeps files already under 10 MB; compresses larger files.",
            "discord",
            CanvasMode.Original,
            10_000_000),
        new(
            XId,
            "X — under 512 MB",
            "For non-Premium accounts: up to 512 MB and 2:20.",
            "x",
            CanvasMode.Original,
            512_000_000,
            140),
        new(
            "bluesky-300mb",
            "Bluesky — under 300 MB",
            "Up to 300 MB and 3:00.",
            "bluesky",
            CanvasMode.Original,
            300_000_000,
            180),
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

    public static IEnumerable<VideoPreset> ExplorerPresets(bool hasXPremium) =>
        All.Where(preset => !hasXPremium || preset.Id != XId);

    public override string ToString() => Name;
}
