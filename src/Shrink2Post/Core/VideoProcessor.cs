using System.Globalization;

namespace Shrink2Post.Core;

internal sealed class VideoProcessor
{
    private const int AudioBitrateKbps = 96;
    private const int MinimumVideoBitrateKbps = 120;
    private const double TargetHeadroom = 0.94;
    private const double MaximumDurationSeconds = 10 * 60;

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

        FfmpegTools tools = FfmpegLocator.Find();
        StatusChanged?.Invoke("Reading video information…");
        double durationSeconds = await ProbeDurationAsync(
            tools.FfprobePath,
            inputPath,
            cancellationToken);
        EnsureDurationIsAllowed(durationSeconds);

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
                    cancellationToken);
            }
            else
            {
                await EncodeQualityAsync(
                    tools.FfmpegPath,
                    inputPath,
                    outputPath,
                    preset,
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
        CancellationToken cancellationToken)
    {
        int videoBitrateKbps = CalculateVideoBitrate(targetBytes, durationSeconds);

        StatusChanged?.Invoke("Compressing to under 10 MB — pass 1 of 2…");
        await EncodeTwoPassAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            videoBitrateKbps,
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
                "This video is too long to fit below 10 MB at the minimum supported bitrate.");
        }

        TryDelete(outputPath);
        StatusChanged?.Invoke("Fine-tuning the file size…");
        await EncodeTwoPassAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            retryBitrate,
            cancellationToken);

        if (new FileInfo(outputPath).Length > targetBytes)
        {
            throw new InvalidOperationException(
                "FFmpeg could not bring this video below 10 MB. Try a shorter source.");
        }
    }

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

    private static void EnsureDurationIsAllowed(double durationSeconds)
    {
        if (durationSeconds <= MaximumDurationSeconds)
        {
            return;
        }

        TimeSpan roundedDuration = TimeSpan.FromSeconds(Math.Ceiling(durationSeconds));
        string formattedDuration = roundedDuration.TotalHours >= 1
            ? roundedDuration.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : roundedDuration.ToString(@"m\:ss", CultureInfo.InvariantCulture);

        throw new InvalidOperationException(
            $"This video is {formattedDuration} long. Shrink2Post's safety limit is 10:00. " +
            "Trim it into shorter clips and try again.");
    }

    private static int CalculateVideoBitrate(long targetBytes, double durationSeconds)
    {
        double totalBitrateKbps =
            targetBytes * 8d * TargetHeadroom / durationSeconds / 1000d;
        int videoBitrateKbps = (int)Math.Floor(totalBitrateKbps - AudioBitrateKbps);

        if (videoBitrateKbps < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                "This video is too long to fit below 10 MB at the minimum supported bitrate.");
        }

        return Math.Min(videoBitrateKbps, 20_000);
    }

    private async Task EncodeTwoPassAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        int videoBitrateKbps,
        CancellationToken cancellationToken)
    {
        string passDirectory = Path.Combine(
            Path.GetTempPath(),
            "Shrink2Post",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(passDirectory);
        string passLog = Path.Combine(passDirectory, "pass");

        try
        {
            var firstPass = CommonInputArguments(inputPath);
            AddVideoMappingAndFilter(firstPass, preset);
            firstPass.AddRange(
            [
                "-c:v", "libx264",
                "-preset", "medium",
                "-b:v", $"{videoBitrateKbps}k",
                "-pass", "1",
                "-passlogfile", passLog,
                "-an",
                "-f", "null",
                "NUL",
            ]);

            await ProcessRunner.RunAsync(ffmpegPath, firstPass, cancellationToken);

            StatusChanged?.Invoke("Compressing to under 10 MB — pass 2 of 2…");
            var secondPass = CommonInputArguments(inputPath);
            AddVideoMappingAndFilter(secondPass, preset);
            secondPass.AddRange(
            [
                "-map", "0:a?",
                "-c:v", "libx264",
                "-preset", "medium",
                "-b:v", $"{videoBitrateKbps}k",
                "-pass", "2",
                "-passlogfile", passLog,
                "-c:a", "aac",
                "-b:a", $"{AudioBitrateKbps}k",
                "-pix_fmt", "yuv420p",
                "-movflags", "+faststart",
                outputPath,
            ]);

            await ProcessRunner.RunAsync(ffmpegPath, secondPass, cancellationToken);
        }
        finally
        {
            if (Directory.Exists(passDirectory))
            {
                TryDeleteDirectory(passDirectory);
            }
        }
    }

    private async Task EncodeQualityAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        StatusChanged?.Invoke("Formatting video…");

        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(arguments, preset);
        arguments.AddRange(
        [
            "-map", "0:a?",
            "-c:v", "libx264",
            "-preset", "medium",
            "-crf", "23",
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

    private static void AddVideoMappingAndFilter(List<string> arguments, VideoPreset preset)
    {
        if (preset.Canvas is CanvasMode.Original)
        {
            arguments.AddRange(
            [
                "-map", "0:v:0",
                "-vf",
                "scale=w='min(iw,1920)':h='min(ih,1080)':" +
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

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
            // Temporary encoder logs can be cleaned up by the OS.
        }
        catch (UnauthorizedAccessException)
        {
            // Temporary encoder logs can be cleaned up by the OS.
        }
    }
}
