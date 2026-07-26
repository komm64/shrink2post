using System.Globalization;

namespace Shrink2Post.Core;

public sealed class VideoProcessor
{
    private const int CompactAudioBitrateKbps = 96;
    private const int StandardAudioBitrateKbps = 128;
    private const int MinimumVideoBitrateKbps = 120;
    private const double TargetUtilization = 0.94;
    private const double RetrySafetyFactor = 0.95;
    private const double MaximumDurationSeconds = 10 * 60;
    private readonly IFfmpegLocator _ffmpegLocator;
    private readonly OutputCache _outputCache;
    private VideoEncoderPlan? _encoder;

    public VideoProcessor(
        IFfmpegLocator ffmpegLocator,
        OutputCache outputCache)
    {
        ArgumentNullException.ThrowIfNull(ffmpegLocator);
        ArgumentNullException.ThrowIfNull(outputCache);

        _ffmpegLocator = ffmpegLocator;
        _outputCache = outputCache;
    }

    public event Action<string>? StatusChanged;

    public async Task<VideoProcessResult> ProcessAsync(
        string inputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("The selected video no longer exists.", inputPath);
        }

        long inputBytes = new FileInfo(inputPath).Length;
        bool alreadyWithinSizeLimit = preset.TargetBytes is not long maximumBytes
            || inputBytes <= maximumBytes;
        FfmpegTools tools = _ffmpegLocator.Find();
        StatusChanged?.Invoke("Reading video information…");
        MediaInfo media = await MediaProbe.ReadAsync(
            tools.FfprobePath,
            inputPath,
            cancellationToken);
        EnsureDurationIsAllowed(media.DurationSeconds, preset);

        bool isCompatible = VideoCompatibility.IsCompatible(
            inputPath,
            media,
            preset.Compatibility);
        if (preset.Canvas is CanvasMode.Original
            && alreadyWithinSizeLimit
            && isCompatible)
        {
            StatusChanged?.Invoke(
                "Already within the size and format limits; using the original…");
            return new VideoProcessResult(inputPath);
        }

        StatusChanged?.Invoke("Choosing the fastest available encoder…");
        VideoEncoderPlan encoder = _encoder ??= await VideoEncoderSelector.SelectAsync(
                tools.FfmpegPath,
                cancellationToken);
        IDisposable cacheLease = _outputCache.AcquireUsageLease();
        string? outputPath = null;

        try
        {
            outputPath = _outputCache.CreateOutputPath(
                inputPath,
                preset.OutputSuffix);
            if (preset.TargetBytes is long targetBytes)
            {
                long encodingTargetBytes = alreadyWithinSizeLimit
                    ? Math.Min(
                        targetBytes,
                        (long)Math.Ceiling(inputBytes / TargetUtilization))
                    : targetBytes;
                await EncodeToTargetAsync(
                    tools.FfmpegPath,
                    inputPath,
                    outputPath,
                    preset,
                    encodingTargetBytes,
                    media.DurationSeconds,
                    encoder,
                    alreadyWithinSizeLimit
                        ? "Converting to a post-ready MP4…"
                        : "Compressing to the selected size…",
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

            StatusChanged?.Invoke("Verifying the output…");
            MediaInfo outputMedia = await MediaProbe.ReadAsync(
                tools.FfprobePath,
                outputPath,
                cancellationToken);
            if (!VideoCompatibility.IsCompatible(
                    outputPath,
                    outputMedia,
                    preset.Compatibility))
            {
                throw new InvalidOperationException(
                    "The converted video did not meet the selected service's "
                    + "format requirements.");
            }

            return new VideoProcessResult(outputPath, cacheLease);
        }
        catch
        {
            if (outputPath is not null)
            {
                _outputCache.TryDeleteGeneratedFile(outputPath);
            }

            cacheLease.Dispose();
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
        string status,
        CancellationToken cancellationToken)
    {
        int audioBitrateKbps = AudioBitrateKbpsFor(preset);
        int videoBitrateKbps = CalculateVideoBitrate(
            targetBytes,
            durationSeconds,
            audioBitrateKbps);

        StatusChanged?.Invoke($"{status.TrimEnd('…')} with {encoder.DisplayName}…");
        await EncodeToBitrateAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            videoBitrateKbps,
            audioBitrateKbps,
            encoder,
            cancellationToken);

        long resultBytes = new FileInfo(outputPath).Length;
        if (resultBytes <= targetBytes)
        {
            return;
        }

        int retryBitrate = CalculateRetryVideoBitrate(
            videoBitrateKbps,
            targetBytes,
            resultBytes);
        if (retryBitrate < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                $"This video cannot fit below {FormatMegabytes(targetBytes)} "
                + "at the minimum supported bitrate.");
        }

        _outputCache.TryDeleteGeneratedFile(outputPath);
        StatusChanged?.Invoke("Fine-tuning the file size…");
        await EncodeToBitrateAsync(
            ffmpegPath,
            inputPath,
            outputPath,
            preset,
            retryBitrate,
            audioBitrateKbps,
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

    public static void EnsureDurationIsAllowed(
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

        if (preset.MaximumDurationSeconds is double platformMaximum
            && platformMaximum <= MaximumDurationSeconds)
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

    internal static int CalculateVideoBitrate(
        long targetBytes,
        double durationSeconds,
        int audioBitrateKbps)
    {
        double totalBitrateKbps =
            targetBytes * 8d * TargetUtilization / durationSeconds / 1000d;
        int videoBitrateKbps = (int)Math.Floor(
            totalBitrateKbps - audioBitrateKbps);

        if (videoBitrateKbps < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                "This video cannot fit below the selected size limit "
                + "at the minimum supported bitrate.");
        }

        return Math.Min(videoBitrateKbps, 20_000);
    }

    internal static int CalculateRetryVideoBitrate(
        int videoBitrateKbps,
        long targetBytes,
        long resultBytes) =>
        (int)Math.Floor(
            videoBitrateKbps
            * ((double)targetBytes / resultBytes)
            * RetrySafetyFactor);

    private static async Task EncodeToBitrateAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        int videoBitrateKbps,
        int audioBitrateKbps,
        VideoEncoderPlan encoder,
        CancellationToken cancellationToken)
    {
        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(
            arguments,
            preset,
            TargetDimensions(videoBitrateKbps));
        arguments.AddRange(["-map", "0:a:0?"]);
        AddCompatibilityArguments(arguments, preset);
        encoder.AddBitrateArguments(arguments, videoBitrateKbps);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-profile:a", "aac_low",
            "-ac", "2",
            "-b:a", $"{audioBitrateKbps}k",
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
        arguments.AddRange(["-map", "0:a:0?"]);
        AddCompatibilityArguments(arguments, preset);
        encoder.AddQualityArguments(arguments);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-profile:a", "aac_low",
            "-ac", "2",
            "-b:a", $"{StandardAudioBitrateKbps}k",
            "-pix_fmt", "yuv420p",
            "-movflags", "+faststart",
            outputPath,
        ]);

        await ProcessRunner.RunAsync(ffmpegPath, arguments, cancellationToken);
    }

    private static int AudioBitrateKbpsFor(VideoPreset preset) =>
        preset.Compatibility is CompatibilityProfile.X
            ? StandardAudioBitrateKbps
            : CompactAudioBitrateKbps;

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
                (preset.Compatibility is CompatibilityProfile.X
                    ? "bwdif=mode=send_frame:parity=auto:deint=interlaced,"
                    : string.Empty)
                + $"scale=w='min(iw,{maxWidth})':h='min(ih,{maxHeight})':" +
                "force_original_aspect_ratio=decrease:force_divisible_by=2,"
                + "setsar=1"
                + (preset.Compatibility is CompatibilityProfile.X
                    ? ",pad=w='max(iw,ceil(ih/2.39/2)*2)':"
                        + "h='max(ih,ceil(iw/2.39/2)*2)':"
                        + "x='(ow-iw)/2':y='(oh-ih)/2'"
                    : string.Empty),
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

    private static void AddCompatibilityArguments(
        List<string> arguments,
        VideoPreset preset)
    {
        if (VideoCompatibility.MaximumFramesPerSecond(
                preset.Compatibility) is int maximumFramesPerSecond)
        {
            arguments.AddRange(
            [
                "-fpsmax",
                maximumFramesPerSecond.ToString(CultureInfo.InvariantCulture),
            ]);
        }
    }

}
