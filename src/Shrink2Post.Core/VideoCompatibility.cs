namespace Shrink2Post.Core;

public static class VideoCompatibility
{
    // Re-check these before releases:
    // https://docs.x.com/x-api/media/quickstart/best-practices
    internal const int XMaximumFramesPerSecond = 60;

    // Bluesky publishes size, duration, and MIME limits but no frame-rate limit.
    // 30 fps is the conservative ceiling verified in normal bsky.app posting.
    internal const int BlueskyMaximumFramesPerSecond = 30;
    // X documents no current portrait maximum (the old 1200 × 1900 help-page
    // figure is gone; Premium is documented as 1080p). 1080 × 1920 portrait
    // uploads are accepted in practice, and X downsizes non-Premium playback
    // to 720p itself, so portrait video may be up to 1200 × 1920.
    internal const int XMaximumPortraitHeight = 1920;
    private const long XMaximumBitRate = 25_000_000;
    private const double XMaximumAspectRatio = 2.39;

    public static bool IsCompatible(
        string path,
        MediaInfo media,
        CompatibilityProfile profile) =>
        IsPostSafeMp4(path, media)
        && profile switch
        {
            CompatibilityProfile.X => IsWithinXLimits(media),
            CompatibilityProfile.Bluesky =>
                IsWithinFrameRate(media, BlueskyMaximumFramesPerSecond),
            _ => true,
        };

    public static int? MaximumFramesPerSecond(
        CompatibilityProfile profile) =>
        profile switch
        {
            CompatibilityProfile.X => XMaximumFramesPerSecond,
            CompatibilityProfile.Bluesky => BlueskyMaximumFramesPerSecond,
            _ => null,
        };

    private static bool IsPostSafeMp4(string path, MediaInfo media)
    {
        bool isMp4Container =
            Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase)
            && media.FormatName
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Contains("mp4", StringComparer.OrdinalIgnoreCase);
        bool hasCompatibleAudio = media.AudioStreams.Count <= 1
            && media.AudioStreams.All(
                audio =>
                    audio.Codec.Equals("aac", StringComparison.OrdinalIgnoreCase)
                    && audio.Profile.Equals("LC", StringComparison.OrdinalIgnoreCase)
                    && audio.Channels is 1 or 2);

        return isMp4Container
            && media.VideoStreamCount == 1
            && media.VideoCodec.Equals("h264", StringComparison.OrdinalIgnoreCase)
            && media.PixelFormat.Equals("yuv420p", StringComparison.OrdinalIgnoreCase)
            && media.Width > 0
            && media.Height > 0
            && !RequiresHdrToSdr(media)
            && hasCompatibleAudio;
    }

    // PQ (HDR10/Dolby Vision base layer) and HLG must be tone-mapped; posting
    // them as plain yuv420p makes every SDR player show washed-out colors.
    internal static bool RequiresHdrToSdr(MediaInfo media) =>
        media.ColorTransfer.Equals("smpte2084", StringComparison.OrdinalIgnoreCase)
        || media.ColorTransfer.Equals("arib-std-b67", StringComparison.OrdinalIgnoreCase);

    private static bool IsWithinXLimits(MediaInfo media)
    {
        double aspectRatio = (double)media.Width / media.Height;
        bool dimensionsAllowed = media.Width >= media.Height
            ? media.Width <= 1920 && media.Height <= 1200
            : media.Width <= 1200 && media.Height <= XMaximumPortraitHeight;

        return dimensionsAllowed
            && media.VideoProfile.Equals("High", StringComparison.OrdinalIgnoreCase)
            && media.FieldOrder.Equals(
                "progressive",
                StringComparison.OrdinalIgnoreCase)
            && aspectRatio >= 1 / XMaximumAspectRatio
            && aspectRatio <= XMaximumAspectRatio
            && IsWithinFrameRate(media, XMaximumFramesPerSecond)
            && media.BitRate is > 0 and <= XMaximumBitRate;
    }

    private static bool IsWithinFrameRate(MediaInfo media, int maximum) =>
        media.FramesPerSecond > 0
        && Math.Max(media.FramesPerSecond, media.PeakFramesPerSecond) <= maximum;
}
