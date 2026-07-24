namespace Shrink2Post.Core;

internal static class VideoCompatibility
{
    private const double XMaximumFramesPerSecond = 40;
    private const long XMaximumBitRate = 25_000_000;
    private const double XMaximumAspectRatio = 2.39;

    public static bool IsCompatible(
        string path,
        MediaInfo media,
        CompatibilityProfile profile) =>
        IsPostSafeMp4(path, media)
        && (profile != CompatibilityProfile.X || IsWithinXLimits(media));

    private static bool IsPostSafeMp4(string path, MediaInfo media)
    {
        bool isMp4Container =
            Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase)
            && media.FormatName
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Contains("mp4", StringComparer.OrdinalIgnoreCase);
        bool hasCompatibleAudio = media.AudioCodecs.Count <= 1
            && media.AudioCodecs.All(
                codec => codec.Equals("aac", StringComparison.OrdinalIgnoreCase));

        return isMp4Container
            && media.VideoStreamCount == 1
            && media.VideoCodec.Equals("h264", StringComparison.OrdinalIgnoreCase)
            && media.PixelFormat.Equals("yuv420p", StringComparison.OrdinalIgnoreCase)
            && media.Width > 0
            && media.Height > 0
            && hasCompatibleAudio;
    }

    private static bool IsWithinXLimits(MediaInfo media)
    {
        double aspectRatio = (double)media.Width / media.Height;
        bool dimensionsAllowed = media.Width >= media.Height
            ? media.Width <= 1920 && media.Height <= 1200
            : media.Width <= 1200 && media.Height <= 1900;

        return dimensionsAllowed
            && aspectRatio >= 1 / XMaximumAspectRatio
            && aspectRatio <= XMaximumAspectRatio
            && media.FramesPerSecond > 0
            && media.FramesPerSecond <= XMaximumFramesPerSecond
            && media.BitRate is > 0 and <= XMaximumBitRate;
    }
}
