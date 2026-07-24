using System.Globalization;

namespace Shrink2Post.Core;

internal sealed class VideoProcessor
{
    private const int AudioBitrateKbps = 96;
    private const int MinimumVideoBitrateKbps = 120;
    private const double TargetHeadroom = 0.88;
    private const double MaximumDurationSeconds = 10 * 60;
    private VideoEncoderPlan? _encoder;

    public event Action<string>? StatusChanged;

    public async Task<string> ProcessAsync(
        string inputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("The selected video no longer exists.", inputPath);
        }

        bool alreadyWithinSizeLimit = preset.TargetBytes is long maximumBytes
            && new FileInfo(inputPath).Length <= maximumBytes;
        if (alreadyWithinSizeLimit && preset.MaximumDurationSeconds is null)
        {
            StatusChanged?.Invoke("Already under the size limit; using the original…");
            return inputPath;
        }

        FfmpegTools tools = FfmpegLocator.Find();
        StatusChanged?.Invoke("Reading video information…");
        double durationSeconds = await ProbeDurationAsync(
            tools.FfprobePath,
            inputPath,
            cancellationToken);
        EnsureDurationIsAllowed(durationSeconds, preset);

        if (alreadyWithinSizeLimit)
        {
            StatusChanged?.Invoke("Already under the size limit; using the original…");
            return inputPath;
        }

        StatusChanged?.Invoke("Choosing the fastest available encoder…");
        VideoEncoderPlan encoder = _encoder ??= await VideoEncoderSelector.SelectAsync(
                tools.FfmpegPath,
                cancellationToken);
        string outputPath = OutputPathBuilder.Create(inputPath, preset.OutputSuffix);

        try
        {
            if (preset.TargetBytes is long targetBytes)
            {
                await EncodeToTargetAsync(
                    tools.FfmpegPath,
                    inputPath,
                    outputPath,
                    preset,
                    targetBytes,
                    durationSeconds,
                    encoder,
                    cancellationToken);
            }
            else
            {
                StatusChanged?.Invoke($"Formatting with {encoder.DisplayName}…");
                await EncodeQualityAsync(
                    tools.FfmpegPath,
                    inputPath,
                    outputPath,
                    preset,
                    encoder,
                    cancellationToken);
            }

            return outputPath;
        }
        catch
        {
            TryDelete(outputPath);
            throw;
        }
    }

    private async Task EncodeToTargetAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        long targetBytes,
        double durationSeconds,
        VideoEncoderPlan encoder,
        CancellationToken cancellationToken)
    {
        int videoBitrateKbps = CalculateVideoBitrate(targetBytes, durationSeconds);

        StatusChanged?.Invoke($"Compressing with {encoder.DisplayName}…");
        await EncodeToBitrateAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            videoBitrateKbps,
            encoder,
            cancellationToken);

        long resultBytes = new FileInfo(outputPath).Length;
        if (resultBytes <= targetBytes)
        {
            return;
        }

        int retryBitrate = (int)Math.Floor(
            videoBitrateKbps * ((double)targetBytes / resultBytes) * 0.92);
        if (retryBitrate < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                $"This video cannot fit below {FormatMegabytes(targetBytes)} "
                + "at the minimum supported bitrate.");
        }

        TryDelete(outputPath);
        StatusChanged?.Invoke("Fine-tuning the file size…");
        await EncodeToBitrateAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            retryBitrate,
            encoder,
            cancellationToken);

        if (new FileInfo(outputPath).Length > targetBytes)
        {
            throw new InvalidOperationException(
                $"FFmpeg could not bring this video below {FormatMegabytes(targetBytes)}. "
                + "Try a shorter source.");
        }
    }

    private static string FormatMegabytes(long bytes) =>
        $"{bytes / 1_000_000d:0.#} MB";

    private static async Task<double> ProbeDurationAsync(
        string ffprobePath,
        string inputPath,
        CancellationToken cancellationToken)
    {
        string output = await ProcessRunner.RunAsync(
            ffprobePath,
            [
                "-v", "error",
                "-show_entries", "format=duration",
                "-of", "default=noprint_wrappers=1:nokey=1",
                inputPath,
            ],
            cancellationToken);

        if (!double.TryParse(
                output.Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double durationSeconds)
            || durationSeconds <= 0)
        {
            throw new InvalidOperationException("FFprobe could not determine the video duration.");
        }

        return durationSeconds;
    }

    internal static void EnsureDurationIsAllowed(
        double durationSeconds,
        VideoPreset preset)
    {
        double maximumSeconds = Math.Min(
            MaximumDurationSeconds,
            preset.MaximumDurationSeconds ?? MaximumDurationSeconds);
        if (durationSeconds <= maximumSeconds)
        {
            return;
        }

        TimeSpan roundedDuration = TimeSpan.FromSeconds(Math.Ceiling(durationSeconds));
        string formattedDuration = FormatDuration(roundedDuration);

        if (preset.MaximumDurationSeconds is double platformMaximum)
        {
            string formattedMaximum = FormatDuration(
                TimeSpan.FromSeconds(platformMaximum));
            throw new InvalidOperationException(
                $"{preset.Name} accepts videos up to {formattedMaximum}. "
                + $"This video is {formattedDuration}. Trim it and try again.");
        }

        throw new InvalidOperationException(
            $"This video is {formattedDuration} long. Shrink2Post's safety limit is 10:00. " +
            "Trim it into shorter clips and try again.");
    }

    private static string FormatDuration(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? duration.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : duration.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private static int CalculateVideoBitrate(long targetBytes, double durationSeconds)
    {
        double totalBitrateKbps =
            targetBytes * 8d * TargetHeadroom / durationSeconds / 1000d;
        int videoBitrateKbps = (int)Math.Floor(totalBitrateKbps - AudioBitrateKbps);

        if (videoBitrateKbps < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                "This video cannot fit below the selected size limit "
                + "at the minimum supported bitrate.");
        }

        return Math.Min(videoBitrateKbps, 20_000);
    }

    private static async Task EncodeToBitrateAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        int videoBitrateKbps,
        VideoEncoderPlan encoder,
        CancellationToken cancellationToken)
    {
        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(
            arguments,
            preset,
            TargetDimensions(videoBitrateKbps));
        arguments.AddRange(["-map", "0:a?"]);
        encoder.AddBitrateArguments(arguments, videoBitrateKbps);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-b:a", $"{AudioBitrateKbps}k",
            "-pix_fmt", "yuv420p",
            "-movflags", "+faststart",
            outputPath,
        ]);

        await ProcessRunner.RunAsync(ffmpegPath, arguments, cancellationToken);
    }

    private static async Task EncodeQualityAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        VideoEncoderPlan encoder,
        CancellationToken cancellationToken)
    {
        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(arguments, preset, null);
        arguments.AddRange(["-map", "0:a?"]);
        encoder.AddQualityArguments(arguments);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-b:a", "128k",
            "-pix_fmt", "yuv420p",
            "-movflags", "+faststart",
            outputPath,
        ]);

        await ProcessRunner.RunAsync(ffmpegPath, arguments, cancellationToken);
    }

    private static List<string> CommonInputArguments(string inputPath) =>
    [
        "-y",
        "-hide_banner",
        "-loglevel", "error",
        "-i", inputPath,
    ];

    private static (int Width, int Height)? TargetDimensions(int videoBitrateKbps) =>
        videoBitrateKbps switch
        {
            < 350 => (640, 360),
            < 700 => (854, 480),
            < 1_400 => (1280, 720),
            _ => (1920, 1080),
        };

    private static void AddVideoMappingAndFilter(
        List<string> arguments,
        VideoPreset preset,
        (int Width, int Height)? targetDimensions)
    {
        if (preset.Canvas is CanvasMode.Original)
        {
            (int maxWidth, int maxHeight) = targetDimensions ?? (1920, 1080);
            arguments.AddRange(
            [
                "-map", "0:v:0",
                "-vf",
                $"scale=w='min(iw,{maxWidth})':h='min(ih,{maxHeight})':" +
                "force_original_aspect_ratio=decrease:force_divisible_by=2,setsar=1",
            ]);
            return;
        }

        (int width, int height, int backgroundWidth, int backgroundHeight) =
            preset.Canvas is CanvasMode.SquareBlur
                ? (1080, 1080, 270, 270)
                : (1080, 1920, 270, 480);

        string filter =
            $"[0:v]split=2[bg][fg];" +
            $"[bg]scale={backgroundWidth}:{backgroundHeight}:" +
            "force_original_aspect_ratio=increase," +
            $"crop={backgroundWidth}:{backgroundHeight}," +
            "gblur=sigma=18," +
            $"scale={width}:{height}[blur];" +
            $"[fg]scale={width}:{height}:" +
            "force_original_aspect_ratio=decrease:force_divisible_by=2," +
            "setsar=1[front];" +
            "[blur][front]overlay=(W-w)/2:(H-h)/2,format=yuv420p[v]";

        arguments.AddRange(["-filter_complex", filter, "-map", "[v]"]);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Preserve the original failure; a partial output can be deleted manually.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original failure; a partial output can be deleted manually.
        }
    }

}
