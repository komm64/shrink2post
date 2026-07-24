using System.Globalization;
using System.Text.Json;

namespace Shrink2Post.Core;

internal sealed record AudioStreamInfo(
    string Codec,
    string Profile,
    int Channels);

internal sealed record MediaInfo(
    double DurationSeconds,
    string FormatName,
    int VideoStreamCount,
    string VideoCodec,
    string VideoProfile,
    string PixelFormat,
    string FieldOrder,
    int Width,
    int Height,
    double FramesPerSecond,
    long? BitRate,
    IReadOnlyList<AudioStreamInfo> AudioStreams);

internal static class MediaProbe
{
    public static async Task<MediaInfo> ReadAsync(
        string ffprobePath,
        string inputPath,
        CancellationToken cancellationToken)
    {
        string output = await ProcessRunner.RunAsync(
            ffprobePath,
            [
                "-v", "error",
                "-show_entries",
                "format=duration,format_name,bit_rate:"
                    + "stream=codec_type,codec_name,profile,pix_fmt,field_order,"
                    + "width,height,avg_frame_rate,r_frame_rate,bit_rate,channels",
                "-of", "json",
                inputPath,
            ],
            cancellationToken);

        using JsonDocument document = JsonDocument.Parse(output);
        JsonElement root = document.RootElement;
        JsonElement format = root.GetProperty("format");
        double durationSeconds = ReadDouble(format, "duration");
        if (durationSeconds <= 0)
        {
            throw new InvalidOperationException(
                "FFprobe could not determine the video duration.");
        }

        JsonElement? firstVideo = null;
        int videoStreamCount = 0;
        var audioStreams = new List<AudioStreamInfo>();
        if (root.TryGetProperty("streams", out JsonElement streams))
        {
            foreach (JsonElement stream in streams.EnumerateArray())
            {
                string codecType = ReadString(stream, "codec_type");
                if (codecType.Equals("video", StringComparison.OrdinalIgnoreCase))
                {
                    videoStreamCount++;
                    firstVideo ??= stream;
                }
                else if (codecType.Equals("audio", StringComparison.OrdinalIgnoreCase))
                {
                    audioStreams.Add(
                        new AudioStreamInfo(
                            ReadString(stream, "codec_name"),
                            ReadString(stream, "profile"),
                            ReadInt(stream, "channels")));
                }
            }
        }

        if (firstVideo is not JsonElement video)
        {
            throw new InvalidOperationException("The selected file has no video stream.");
        }

        double framesPerSecond = ReadFrameRate(video, "avg_frame_rate");
        if (framesPerSecond <= 0)
        {
            framesPerSecond = ReadFrameRate(video, "r_frame_rate");
        }

        long? bitRate = ReadNullableLong(video, "bit_rate")
            ?? ReadNullableLong(format, "bit_rate");

        return new MediaInfo(
            durationSeconds,
            ReadString(format, "format_name"),
            videoStreamCount,
            ReadString(video, "codec_name"),
            ReadString(video, "profile"),
            ReadString(video, "pix_fmt"),
            ReadString(video, "field_order"),
            ReadInt(video, "width"),
            ReadInt(video, "height"),
            framesPerSecond,
            bitRate,
            audioStreams);
    }

    private static string ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement property)
            ? property.ToString()
            : string.Empty;

    private static int ReadInt(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement property)
            && property.TryGetInt32(out int value)
                ? value
                : 0;

    private static double ReadDouble(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement property)
            && double.TryParse(
                property.ToString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double value)
                    ? value
                    : 0;

    private static long? ReadNullableLong(
        JsonElement element,
        string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement property)
            && long.TryParse(
                property.ToString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long value)
                    ? value
                    : null;

    private static double ReadFrameRate(
        JsonElement element,
        string propertyName)
    {
        string rate = ReadString(element, propertyName);
        string[] parts = rate.Split('/');
        if (parts.Length == 2
            && double.TryParse(
                parts[0],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double numerator)
            && double.TryParse(
                parts[1],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double denominator)
            && denominator != 0)
        {
            return numerator / denominator;
        }

        return double.TryParse(
            rate,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double value)
                ? value
                : 0;
    }
}
