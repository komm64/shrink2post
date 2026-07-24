namespace Shrink2Post.Core;

internal enum VideoEncoderKind
{
    NvidiaNvenc,
    IntelQuickSync,
    AmdAmf,
    Software,
}

internal sealed record VideoEncoderPlan(
    VideoEncoderKind Kind,
    string DisplayName)
{
    public void AddBitrateArguments(List<string> arguments, int bitrateKbps)
    {
        int maximumBitrateKbps = (int)Math.Ceiling(bitrateKbps * 1.05);
        int bufferSizeKbps = bitrateKbps * 2;

        switch (Kind)
        {
            case VideoEncoderKind.NvidiaNvenc:
                arguments.AddRange(
                [
                    "-c:v", "h264_nvenc",
                    "-preset", "p4",
                    "-tune", "hq",
                    "-rc", "vbr",
                ]);
                break;

            case VideoEncoderKind.IntelQuickSync:
                arguments.AddRange(
                [
                    "-c:v", "h264_qsv",
                    "-preset", "veryfast",
                ]);
                break;

            case VideoEncoderKind.AmdAmf:
                arguments.AddRange(
                [
                    "-c:v", "h264_amf",
                    "-quality", "speed",
                    "-rc", "vbr_peak",
                ]);
                break;

            case VideoEncoderKind.Software:
                arguments.AddRange(
                [
                    "-c:v", "libx264",
                    "-preset", "veryfast",
                ]);
                break;
        }

        arguments.AddRange(
        [
            "-profile:v", "high",
            "-flags", "+cgop",
            "-b:v", $"{bitrateKbps}k",
            "-maxrate", $"{maximumBitrateKbps}k",
            "-bufsize", $"{bufferSizeKbps}k",
        ]);
    }

    public void AddQualityArguments(List<string> arguments)
    {
        switch (Kind)
        {
            case VideoEncoderKind.NvidiaNvenc:
                arguments.AddRange(
                [
                    "-c:v", "h264_nvenc",
                    "-preset", "p4",
                    "-tune", "hq",
                    "-rc", "vbr",
                    "-cq", "23",
                    "-b:v", "0",
                ]);
                break;

            case VideoEncoderKind.IntelQuickSync:
                arguments.AddRange(
                [
                    "-c:v", "h264_qsv",
                    "-preset", "veryfast",
                    "-global_quality", "23",
                ]);
                break;

            case VideoEncoderKind.AmdAmf:
                arguments.AddRange(
                [
                    "-c:v", "h264_amf",
                    "-quality", "speed",
                    "-rc", "cqp",
                    "-qp_i", "23",
                    "-qp_p", "23",
                    "-qp_b", "25",
                ]);
                break;

            case VideoEncoderKind.Software:
                arguments.AddRange(
                [
                    "-c:v", "libx264",
                    "-preset", "veryfast",
                    "-crf", "23",
                ]);
                break;
        }

        arguments.AddRange(
        [
            "-profile:v", "high",
            "-flags", "+cgop",
        ]);
    }
}

internal static class VideoEncoderSelector
{
    private static readonly VideoEncoderPlan[] HardwareCandidates =
    [
        new(VideoEncoderKind.NvidiaNvenc, "NVIDIA NVENC"),
        new(VideoEncoderKind.IntelQuickSync, "Intel Quick Sync"),
        new(VideoEncoderKind.AmdAmf, "AMD AMF"),
    ];

    private static readonly VideoEncoderPlan SoftwareFallback =
        new(VideoEncoderKind.Software, "x264 veryfast");

    public static async Task<VideoEncoderPlan> SelectAsync(
        string ffmpegPath,
        CancellationToken cancellationToken)
    {
        foreach (VideoEncoderPlan candidate in HardwareCandidates)
        {
            if (await IsAvailableAsync(ffmpegPath, candidate, cancellationToken))
            {
                return candidate;
            }
        }

        return SoftwareFallback;
    }

    private static async Task<bool> IsAvailableAsync(
        string ffmpegPath,
        VideoEncoderPlan candidate,
        CancellationToken cancellationToken)
    {
        var arguments = new List<string>
        {
            "-y",
            "-hide_banner",
            "-loglevel", "error",
            "-f", "lavfi",
            "-i", "color=c=black:s=256x256:r=10:d=0.2",
            "-frames:v", "1",
        };
        candidate.AddBitrateArguments(arguments, 1_000);
        arguments.AddRange(["-pix_fmt", "yuv420p", "-f", "null", "NUL"]);

        try
        {
            await ProcessRunner.RunAsync(ffmpegPath, arguments, cancellationToken);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
