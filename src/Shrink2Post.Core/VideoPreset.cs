namespace Shrink2Post.Core;

public enum CanvasMode
{
    Original,
    SquareBlur,
    VerticalBlur,
}

public enum CompatibilityProfile
{
    PostSafeMp4,
    X,
    Bluesky,
}

public sealed record VideoPreset(
    string Id,
    string Name,
    string Description,
    string OutputSuffix,
    CanvasMode Canvas,
    CompatibilityProfile Compatibility,
    long? TargetBytes = null,
    double? MaximumDurationSeconds = null)
{
    // Keep the original ID so installed shell commands continue to resolve.
    // It no longer describes the active limit, which now defaults to 20 MB.
    public const string DiscordId = "discord-10mb";
    public const string XId = "x";

    public static IReadOnlyList<VideoPreset> ForSettings(
        bool hasXPremium,
        bool useDiscord10MbFallback = false)
    {
        long discordTargetBytes = useDiscord10MbFallback
            ? 10_000_000
            : 20_000_000;
        string discordLimit = useDiscord10MbFallback ? "10 MB" : "20 MB";
        long xTargetBytes = hasXPremium ? 16_000_000_000 : 512_000_000;
        double xMaximumDurationSeconds = hasXPremium ? 4 * 60 * 60 : 140;
        string xName = hasXPremium
            ? "X — Premium, post-ready"
            : "X — under 512 MB";
        string xDescription = hasXPremium
            ? "Uses X Premium limits and converts unsupported formats such as WebM."
            : "For non-Premium accounts: up to 512 MB and 2:20.";

        return
        [
            new(
                DiscordId,
                $"Discord — under {discordLimit}",
                $"Does not re-encode compatible files under {discordLimit}; converts or compresses the rest.",
                "discord",
                CanvasMode.Original,
                CompatibilityProfile.PostSafeMp4,
                discordTargetBytes),
            new(
                XId,
                xName,
                xDescription,
                "x",
                CanvasMode.Original,
                CompatibilityProfile.X,
                xTargetBytes,
                xMaximumDurationSeconds),
            new(
                "bluesky-300mb",
                "Bluesky — under 300 MB",
                "Up to 300 MB and 10:00, in a broadly compatible MP4 format.",
                "bluesky",
                CanvasMode.Original,
                CompatibilityProfile.Bluesky,
                300_000_000,
                600),
            new(
                "square-blur",
                "Square — 1:1 blurred background",
                "Creates a post-ready 1080 × 1080 MP4 without cropping the main video.",
                "square",
                CanvasMode.SquareBlur,
                CompatibilityProfile.PostSafeMp4),
            new(
                "vertical-blur",
                "Shorts — 9:16 blurred background",
                "Creates a post-ready 1080 × 1920 MP4 without cropping the main video.",
                "shorts",
                CanvasMode.VerticalBlur,
                CompatibilityProfile.PostSafeMp4,
                MaximumDurationSeconds: 180),
        ];
    }

    public static IEnumerable<VideoPreset> ExplorerPresets(
        bool hasXPremium,
        bool useDiscord10MbFallback = false) =>
        ForSettings(hasXPremium, useDiscord10MbFallback);

    public override string ToString() => Name;
}
