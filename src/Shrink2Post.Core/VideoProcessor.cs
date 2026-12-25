using System.Globalization;
using System.Text;

namespace Shrink2Post.Core;

public sealed class VideoProcessor
{
    private const int CompactAudioBitrateKbps = 96;
    private const int StandardAudioBitrateKbps = 128;
    private const int MinimumVideoBitrateKbps = 120;
    private const double TargetUtilization = 0.94;
    private const double RetrySafetyFactor = 0.95;
    private const double MaximumDurationSeconds = 10 * 60;

    // The one place that decides what is removed from every output: location,
    // title, other tags and chapters. FFmpeg copies them by default.
    private static readonly string[] MetadataRemovalArguments =
    [
        "-map_metadata", "-1",
        "-map_chapters", "-1",
    ];

    // Must run before scaling, which would mix the two fields of an interlaced
    // frame for good. Progressive frames pass through unchanged.
    private const string DeinterlaceFilter =
        "bwdif=mode=send_frame:parity=auto:deint=interlaced";

    private readonly IFfmpegLocator _ffmpegLocator;
    private readonly OutputCache _outputCache;
    private VideoEncoderPlan? _encoder;
    private bool? _canToneMap;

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

        FfmpegTools tools = _ffmpegLocator.Find();
        StatusChanged?.Invoke("Reading video information…");
        MediaInfo media = await MediaProbe.ReadAsync(
            tools.FfprobePath,
            inputPath,
            cancellationToken);
        EnsureDurationIsAllowed(media.DurationSeconds, preset);

        bool canCopyStreams = preset.Canvas is CanvasMode.Original
            && IsWithinSizeLimit(inputPath, preset)
            && VideoCompatibility.IsCompatible(
                inputPath,
                media,
                preset.Compatibility);
        IDisposable cacheLease = _outputCache.AcquireUsageLease();
        string? outputPath = null;

        try
        {
            outputPath = _outputCache.CreateOutputPath(
                inputPath,
                preset.OutputSuffix);
            if (!canCopyStreams
                || !await TryCopyStreamsAsync(
                    tools,
                    inputPath,
                    outputPath,
                    preset,
                    cancellationToken))
            {
                await EncodeAsync(
                    tools,
                    inputPath,
                    outputPath,
                    preset,
                    media,
                    cancellationToken);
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

    // Returns false when the video must be encoded instead: it holds private
    // user data, or the copy fails or misses the preset's limits.
    private async Task<bool> TryCopyStreamsAsync(
        FfmpegTools tools,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        StatusChanged?.Invoke(
            "Already within the size and format limits; removing metadata…");
        try
        {
            // Some cameras write the location into the H.264 stream. Encoding
            // drops it; a copy would keep it.
            string userData = await ProcessRunner.RunAsync(
                tools.FfmpegPath,
                UserDataArguments(inputPath),
                cancellationToken,
                Encoding.Latin1);
            if (H264UserData.IsPresent(userData))
            {
                return false;
            }

            await ProcessRunner.RunAsync(
                tools.FfmpegPath,
                CopyArguments(inputPath, outputPath),
                cancellationToken);
            return IsWithinSizeLimit(outputPath, preset)
                && await IsOutputCompatibleAsync(
                    tools,
                    outputPath,
                    preset,
                    cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private async Task<bool> IsOutputCompatibleAsync(
        FfmpegTools tools,
        string outputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        StatusChanged?.Invoke("Verifying the output…");
        MediaInfo outputMedia = await MediaProbe.ReadAsync(
            tools.FfprobePath,
            outputPath,
            cancellationToken);
        return VideoCompatibility.IsCompatible(
            outputPath,
            outputMedia,
            preset.Compatibility);
    }

    private static bool IsWithinSizeLimit(string path, VideoPreset preset) =>
        preset.TargetBytes is not long maximumBytes
        || new FileInfo(path).Length <= maximumBytes;

    private async Task EncodeAsync(
        FfmpegTools tools,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        MediaInfo media,
        CancellationToken cancellationToken)
    {
        string? toneMapFilter = null;
        bool tagAsBt709 = false;
        if (VideoCompatibility.RequiresHdrToSdr(media))
        {
            tagAsBt709 = true;
            _canToneMap ??= await FfmpegFilters.HasZscaleAsync(
                tools.FfmpegPath,
                cancellationToken);
            if (_canToneMap == true)
            {
                toneMapFilter = HdrToSdrFilter(media);
            }
            else
            {
                StatusChanged?.Invoke(
                    "This FFmpeg build cannot convert HDR (zscale is missing); "
                    + "colors may look faded…");
            }
        }

        var colorPlan = new ColorPlan(toneMapFilter, tagAsBt709);
        StatusChanged?.Invoke("Choosing the fastest available encoder…");
        VideoEncoderPlan encoder = _encoder ??= await VideoEncoderSelector.SelectAsync(
                tools.FfmpegPath,
                cancellationToken);

        if (preset.TargetBytes is long targetBytes)
        {
            bool alreadyWithinSizeLimit = IsWithinSizeLimit(inputPath, preset);
            long encodingTargetBytes = alreadyWithinSizeLimit
                ? Math.Min(
                    targetBytes,
                    (long)Math.Ceiling(
                        new FileInfo(inputPath).Length / TargetUtilization))
                : targetBytes;
            await EncodeToTargetAsync(
                tools.FfmpegPath,
                inputPath,
                outputPath,
                preset,
                encodingTargetBytes,
                targetBytes,
                media.DurationSeconds,
                encoder,
                colorPlan,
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
                colorPlan,
                cancellationToken);
        }

        if (!await IsOutputCompatibleAsync(
                tools,
                outputPath,
                preset,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "The converted video did not meet the selected service's "
                + "format requirements.");
        }
    }

    private async Task EncodeToTargetAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        long goalBytes,
        long limitBytes,
        double durationSeconds,
        VideoEncoderPlan encoder,
        ColorPlan colorPlan,
        string status,
        CancellationToken cancellationToken)
    {
        int audioBitrateKbps = AudioBitrateKbpsFor(preset);
        int videoBitrateKbps = CalculateInitialVideoBitrate(
            goalBytes,
            limitBytes,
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
            colorPlan,
            cancellationToken);

        long resultBytes = new FileInfo(outputPath).Length;
        if (resultBytes <= limitBytes)
        {
            return;
        }

        int retryBitrate = CalculateRetryVideoBitrate(
            videoBitrateKbps,
            limitBytes,
            resultBytes);
        if (retryBitrate < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                $"This video cannot fit below {FormatMegabytes(limitBytes)} "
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
            colorPlan,
            cancellationToken);

        if (new FileInfo(outputPath).Length > limitBytes)
        {
            throw new InvalidOperationException(
                $"FFmpeg could not bring this video below {FormatMegabytes(limitBytes)}. "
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
        int videoBitrateKbps = AvailableVideoBitrate(
            targetBytes,
            durationSeconds,
            audioBitrateKbps);

        if (videoBitrateKbps < MinimumVideoBitrateKbps)
        {
            throw new InvalidOperationException(
                "This video cannot fit below the selected size limit "
                + "at the minimum supported bitrate.");
        }

        return Math.Min(videoBitrateKbps, 20_000);
    }

    // The goal can be lower than the limit when the source is already small.
    // Only the limit decides whether the video can fit at all.
    internal static int CalculateInitialVideoBitrate(
        long goalBytes,
        long limitBytes,
        double durationSeconds,
        int audioBitrateKbps) =>
        Math.Clamp(
            AvailableVideoBitrate(goalBytes, durationSeconds, audioBitrateKbps),
            MinimumVideoBitrateKbps,
            CalculateVideoBitrate(limitBytes, durationSeconds, audioBitrateKbps));

    private static int AvailableVideoBitrate(
        long targetBytes,
        double durationSeconds,
        int audioBitrateKbps)
    {
        double totalBitrateKbps =
            targetBytes * 8d * TargetUtilization / durationSeconds / 1000d;
        return (int)Math.Floor(totalBitrateKbps - audioBitrateKbps);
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
        ColorPlan colorPlan,
        CancellationToken cancellationToken)
    {
        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(
            arguments,
            preset,
            TargetDimensions(videoBitrateKbps),
            colorPlan.ToneMapFilter);
        arguments.AddRange(["-map", "0:a:0?"]);
        AddCompatibilityArguments(arguments, preset);
        AddColorTagArguments(arguments, colorPlan);
        encoder.AddBitrateArguments(arguments, videoBitrateKbps);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-profile:a", "aac_low",
            "-ac", "2",
            "-b:a", $"{audioBitrateKbps}k",
            "-pix_fmt", "yuv420p",
            .. OutputArguments(outputPath),
        ]);

        await ProcessRunner.RunAsync(ffmpegPath, arguments, cancellationToken);
    }

    private static async Task EncodeQualityAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        VideoPreset preset,
        VideoEncoderPlan encoder,
        ColorPlan colorPlan,
        CancellationToken cancellationToken)
    {
        var arguments = CommonInputArguments(inputPath);
        AddVideoMappingAndFilter(
            arguments,
            preset,
            null,
            colorPlan.ToneMapFilter);
        arguments.AddRange(["-map", "0:a:0?"]);
        AddCompatibilityArguments(arguments, preset);
        AddColorTagArguments(arguments, colorPlan);
        encoder.AddQualityArguments(arguments);
        arguments.AddRange(
        [
            "-c:a", "aac",
            "-profile:a", "aac_low",
            "-ac", "2",
            "-b:a", $"{StandardAudioBitrateKbps}k",
            "-pix_fmt", "yuv420p",
            .. OutputArguments(outputPath),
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

    internal static List<string> CopyArguments(string inputPath, string outputPath) =>
    [
        .. CommonInputArguments(inputPath),
        "-map", "0:v:0",
        "-map", "0:a:0?",
        "-c", "copy",
        .. OutputArguments(outputPath),
    ];

    // Writes only the units that can hold user data: SEI (type 6) and the types
    // that H.264 leaves free (0 and 24-31) or reserves (16-18, 22 and 23).
    // -xerror: a damaged packet must fail instead of being skipped.
    internal static List<string> UserDataArguments(string inputPath) =>
    [
        "-hide_banner",
        "-loglevel", "error",
        "-xerror",
        "-i", inputPath,
        "-map", "0:v:0",
        "-c", "copy",
        "-bsf:v", "h264_mp4toannexb,filter_units=pass_types=0|6|16-18|22-31",
        "-f", "h264",
        "pipe:1",
    ];

    internal static List<string> OutputArguments(string outputPath) =>
    [
        .. MetadataRemovalArguments,
        "-movflags", "+faststart",
        outputPath,
    ];

    // Bounds are (long side, short side) so portrait video gets the same
    // pixel budget as landscape video at the same bitrate.
    private static (int LongSide, int ShortSide)? TargetDimensions(int videoBitrateKbps) =>
        videoBitrateKbps switch
        {
            < 350 => (640, 360),
            < 700 => (854, 480),
            < 1_400 => (1280, 720),
            _ => (1920, 1080),
        };

    internal static string OriginalCanvasScaleFilter(
        CompatibilityProfile compatibility,
        (int LongSide, int ShortSide)? targetDimensions)
    {
        (int longSide, int shortSide) = targetDimensions ?? (1920, 1080);
        int portraitLongSide = compatibility is CompatibilityProfile.X
            ? Math.Min(longSide, VideoCompatibility.XMaximumPortraitHeight)
            : longSide;

        // iw/ih are already display-oriented here because FFmpeg applies
        // rotation metadata before the filter graph. Full-range sources would
        // otherwise stay full range (yuvj420p), which is not post-safe.
        return
            $"scale=w='if(gte(iw,ih),min(iw,{longSide}),min(iw,{shortSide}))':"
            + $"h='if(gte(iw,ih),min(ih,{shortSide}),min(ih,{portraitLongSide}))':"
            + "force_original_aspect_ratio=decrease:force_divisible_by=2"
            + ":out_range=tv";
    }

    internal static string HdrToSdrFilter(MediaInfo media)
    {
        string inputPrimaries = string.IsNullOrEmpty(media.ColorPrimaries)
            || media.ColorPrimaries.Equals("unknown", StringComparison.OrdinalIgnoreCase)
                ? ":pin=bt2020"
                : string.Empty;
        string inputMatrix = string.IsNullOrEmpty(media.ColorSpace)
            || media.ColorSpace.Equals("unknown", StringComparison.OrdinalIgnoreCase)
                ? ":min=bt2020nc"
                : string.Empty;

        // Linearize with 100-nit SDR white (output primaries are set
        // explicitly because zscale cannot convert from untagged ones),
        // convert BT.2020 to BT.709 in float, compress highlights with Möbius (keeps mid-tones and
        // saturation closer to SDR than Hable), then encode as BT.709 SDR.
        return
            $"zscale=tin={media.ColorTransfer.ToLowerInvariant()}"
            + inputPrimaries
            + inputMatrix
            + ":t=linear:npl=100:p=bt2020,"
            + "format=gbrpf32le,"
            + "zscale=p=bt709,"
            + "tonemap=tonemap=mobius:desat=0,"
            + "zscale=t=bt709:m=bt709:r=tv,"
            + "format=yuv420p";
    }

    internal static void AddVideoMappingAndFilter(
        List<string> arguments,
        VideoPreset preset,
        (int LongSide, int ShortSide)? targetDimensions,
        string? toneMapFilter)
    {
        if (preset.Canvas is CanvasMode.Original)
        {
            arguments.AddRange(
            [
                "-map", "0:v:0",
                "-vf",
                DeinterlaceFilter
                + ","
                + OriginalCanvasScaleFilter(
                    preset.Compatibility,
                    targetDimensions)
                + ","
                + (toneMapFilter is null ? string.Empty : toneMapFilter + ",")
                + "setsar=1"
                + (preset.Compatibility is CompatibilityProfile.X
                    ? ",pad=w='max(iw,ceil(ih/2.39/2)*2)':"
                        + "h='max(ih,ceil(iw/2.39/2)*2)':"
                        + "x='(ow-iw)/2':y='(oh-ih)/2'"
                    : string.Empty)
                + ",format=yuv420p",
            ]);
            return;
        }

        (int width, int height, int backgroundWidth, int backgroundHeight) =
            preset.Canvas is CanvasMode.SquareBlur
                ? (1080, 1080, 270, 270)
                : (1080, 1920, 270, 480);

        string filter =
            $"[0:v]{DeinterlaceFilter},"
            + (toneMapFilter is null ? string.Empty : toneMapFilter + ",")
            + "split=2[bg][fg];" +
            $"[bg]scale={backgroundWidth}:{backgroundHeight}:" +
            "force_original_aspect_ratio=increase:out_range=tv," +
            $"crop={backgroundWidth}:{backgroundHeight}," +
            "gblur=sigma=18," +
            $"scale={width}:{height}[blur];" +
            $"[fg]scale={width}:{height}:" +
            "force_original_aspect_ratio=decrease:force_divisible_by=2:out_range=tv," +
            "setsar=1[front];" +
            "[blur][front]overlay=(W-w)/2:(H-h)/2,format=yuv420p[v]";

        arguments.AddRange(["-filter_complex", filter, "-map", "[v]"]);
    }

    private static void AddColorTagArguments(
        List<string> arguments,
        ColorPlan colorPlan)
    {
        if (colorPlan.TagAsBt709)
        {
            arguments.AddRange(
            [
                "-color_primaries", "bt709",
                "-color_trc", "bt709",
                "-colorspace", "bt709",
            ]);
        }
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

    private sealed record ColorPlan(string? ToneMapFilter, bool TagAsBt709);
}
