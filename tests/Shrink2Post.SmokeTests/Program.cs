using System.Text;
using System.Text.RegularExpressions;
using Shrink2Post.Core;

VideoPreset discord = GetPreset(VideoPreset.DiscordId, hasXPremium: false);
VideoPreset discord10Mb = GetPreset(
    VideoPreset.DiscordId,
    hasXPremium: false,
    useDiscord10MbFallback: true);
VideoPreset x = GetPreset(VideoPreset.XId, hasXPremium: false);
VideoPreset premiumX = GetPreset(VideoPreset.XId, hasXPremium: true);
VideoPreset bluesky = GetPreset("bluesky-300mb", hasXPremium: false);
VideoPreset shorts = GetPreset("vertical-blur", hasXPremium: false);

Require(discord.TargetBytes == 20_000_000, "Discord limit must be 20 MB.");
Require(
    discord.Name == "Discord — under 20 MB",
    "The default Discord preset name must show the 20 MB limit.");
Require(
    discord10Mb.TargetBytes == 10_000_000,
    "The Discord fallback limit must be 10 MB.");
Require(
    discord10Mb.Name == "Discord — under 10 MB",
    "The Discord preset name must show the selected 10 MB fallback.");
Require(x.TargetBytes == 512_000_000, "X limit must be 512 MB.");
Require(x.MaximumDurationSeconds == 140, "X duration must be 140 seconds.");
Require(
    premiumX.TargetBytes == 16_000_000_000,
    "X Premium limit must be 16 GB.");
Require(
    premiumX.MaximumDurationSeconds == 14_400,
    "X Premium platform duration must be four hours.");
Require(bluesky.TargetBytes == 300_000_000, "Bluesky limit must be 300 MB.");
Require(
    bluesky.MaximumDurationSeconds == 600,
    "Bluesky duration must be 10 minutes.");
Require(
    shorts.MaximumDurationSeconds == 180,
    "YouTube Shorts duration must be 180 seconds.");
Require(
    VideoPreset.ExplorerPresets(
        hasXPremium: false,
        useDiscord10MbFallback: false).Any(preset => preset.Id == VideoPreset.XId),
    "X must appear for non-Premium users.");
Require(
    VideoPreset.ExplorerPresets(
        hasXPremium: true,
        useDiscord10MbFallback: false).Any(preset => preset.Id == VideoPreset.XId),
    "X must remain available for Premium format conversion.");
VideoProcessor.EnsureDurationIsAllowed(140, x);
VideoProcessor.EnsureDurationIsAllowed(600, bluesky);
VideoProcessor.EnsureDurationIsAllowed(180, shorts);
VideoProcessor.EnsureDurationIsAllowed(600, premiumX);
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(141, x),
    "X must reject videos over 140 seconds.");
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(601, bluesky),
    "Bluesky must reject videos over 10 minutes.");
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(181, shorts),
    "YouTube Shorts must reject videos over 180 seconds.");
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(601, premiumX),
    "The ten-minute safety limit must still apply to X Premium.");

var compatibleMp4 = new MediaInfo(
    30,
    "mov,mp4,m4a,3gp,3g2,mj2",
    1,
    "h264",
    "High",
    "yuv420p",
    "progressive",
    1920,
    1080,
    30,
    8_000_000,
    [new AudioStreamInfo("aac", "LC", 2)]);
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4,
        CompatibilityProfile.PostSafeMp4),
    "A standard H.264/AAC MP4 must be reusable.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4,
        CompatibilityProfile.X),
    "A standard H.264/AAC MP4 must meet X format limits.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.webm",
        compatibleMp4 with { FormatName = "matroska,webm", VideoCodec = "vp9" },
        CompatibilityProfile.PostSafeMp4),
    "WebM must be converted for every post preset.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 60 },
        CompatibilityProfile.X),
    "X must preserve 60 fps video.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 61 },
        CompatibilityProfile.X),
    "X must convert video above 60 fps.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 30 },
        CompatibilityProfile.Bluesky),
    "Bluesky must preserve 30 fps video.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 31 },
        CompatibilityProfile.Bluesky),
    "Bluesky must convert video above 30 fps.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { VideoCodec = "hevc" },
        CompatibilityProfile.PostSafeMp4),
    "Non-H.264 video must be converted.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with
        {
            AudioStreams =
            [
                new AudioStreamInfo("aac", "LC", 2),
                new AudioStreamInfo("aac", "LC", 2),
            ],
        },
        CompatibilityProfile.PostSafeMp4),
    "Multiple audio tracks must be converted to one.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { VideoProfile = "Main" },
        CompatibilityProfile.X),
    "X must convert video that is not H.264 High Profile.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with
        {
            AudioStreams = [new AudioStreamInfo("aac", "HE-AAC", 2)],
        },
        CompatibilityProfile.PostSafeMp4),
    "HE-AAC audio must be converted to AAC-LC.");

// #9: variable-frame-rate peaks must not bypass frame-rate caps.
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 24.6, PeakFramesPerSecond = 120 },
        CompatibilityProfile.Bluesky),
    "Bluesky must convert VFR video that peaks above 30 fps.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 40, PeakFramesPerSecond = 120 },
        CompatibilityProfile.X),
    "X must convert VFR video that peaks above 60 fps.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { FramesPerSecond = 30, PeakFramesPerSecond = 30 },
        CompatibilityProfile.Bluesky),
    "Constant 30 fps video must still be reused for Bluesky.");

// #9: HDR transfer functions must be tone-mapped, not reused or truncated.
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { ColorTransfer = "smpte2084", ColorPrimaries = "bt2020" },
        CompatibilityProfile.PostSafeMp4),
    "PQ HDR video must be converted.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { ColorTransfer = "arib-std-b67" },
        CompatibilityProfile.PostSafeMp4),
    "HLG HDR video must be converted.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { ColorTransfer = "bt709", ColorPrimaries = "bt709" },
        CompatibilityProfile.PostSafeMp4),
    "Tagged BT.709 SDR video must still be reused.");
string hdrFilter = VideoProcessor.HdrToSdrFilter(
    compatibleMp4 with { ColorTransfer = "smpte2084" });
Require(
    hdrFilter.StartsWith("zscale=tin=smpte2084:pin=bt2020:min=bt2020nc:t=linear", StringComparison.Ordinal)
    && hdrFilter.Contains("tonemap=tonemap=mobius", StringComparison.Ordinal)
    && hdrFilter.EndsWith("format=yuv420p", StringComparison.Ordinal),
    "HDR conversion must linearize, tone-map, and end in 8-bit BT.709.");
Require(
    FfmpegFilters.ListsFilter(
        " ... tonemap           V->V       Conversion to/from different dynamic ranges.\n"
        + " .SC zscale            V->V       Apply resizing, colorspace and bit depth conversion.\n",
        "zscale"),
    "zscale must be detected in `ffmpeg -filters` output.");
Require(
    !FfmpegFilters.ListsFilter(
        " ... tonemap           V->V       Conversion to/from different dynamic ranges.\n",
        "zscale"),
    "A build without zscale must fall back.");

// #6: portrait video keeps the landscape pixel budget, and X accepts
// standard 1080 x 1920 portrait MP4s.
string discordScale = VideoProcessor.OriginalCanvasScaleFilter(
    CompatibilityProfile.PostSafeMp4,
    null);
Require(
    discordScale.Contains("min(iw,1920),min(iw,1080))", StringComparison.Ordinal)
    && discordScale.Contains("min(ih,1080),min(ih,1920))", StringComparison.Ordinal),
    "Portrait video must be bounded by 1080 x 1920, not 1920 x 1080.");
Require(
    VideoProcessor.OriginalCanvasScaleFilter(
        CompatibilityProfile.X,
        (1920, 1080)).Contains("min(ih,1920))", StringComparison.Ordinal),
    "X portrait output must keep 1080 x 1920 at the top bitrate tier.");
Require(
    VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { Width = 1080, Height = 1920 },
        CompatibilityProfile.X),
    "A standard 1080 x 1920 portrait MP4 must meet X limits.");
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { Width = 1080, Height = 2160 },
        CompatibilityProfile.X),
    "X must still convert portrait video taller than 1920 px.");
Require(
    MediaProbe.IsQuarterTurn(90)
    && MediaProbe.IsQuarterTurn(-90)
    && MediaProbe.IsQuarterTurn(270)
    && !MediaProbe.IsQuarterTurn(180)
    && !MediaProbe.IsQuarterTurn(0),
    "Only 90/270 degree display rotation swaps width and height.");

// #19: full-range sources (yuvj420p) must become limited range in every canvas.
Require(
    !VideoCompatibility.IsCompatible(
        "video.mp4",
        compatibleMp4 with { PixelFormat = "yuvj420p" },
        CompatibilityProfile.PostSafeMp4),
    "Full-range video must be converted.");
Require(
    discordScale.EndsWith(":out_range=tv", StringComparison.Ordinal),
    "Scaling must convert full-range video to limited range.");
foreach (VideoPreset preset in new[] { discord, x })
{
    string filter = VideoFilter(preset);
    Require(
        filter.Contains(":out_range=tv,", StringComparison.Ordinal)
        && filter.EndsWith(",format=yuv420p", StringComparison.Ordinal),
        $"{preset.Name} must output limited-range yuv420p.");
}

foreach (VideoPreset preset in new[] { GetPreset("square-blur", hasXPremium: false), shorts })
{
    string filter = VideoFilter(preset);
    Require(
        filter.Split(":out_range=tv,").Length == 3
        && filter.EndsWith(",format=yuv420p[v]", StringComparison.Ordinal),
        $"{preset.Name} must convert background and foreground to limited range.");
}

// #18: scaling an interlaced picture would make its combing permanent.
foreach (VideoPreset preset in VideoPreset.ForSettings(hasXPremium: false))
{
    string[] parts = VideoFilter(preset, hdrFilter).Split(
        "bwdif=mode=send_frame:parity=auto:deint=interlaced,");
    Require(
        parts.Length == 2
        && !parts[0].Contains("scale", StringComparison.Ordinal),
        $"{preset.Name} must deinterlace once, before any scaling.");
}

// #18: no output may carry the source's location, title or chapters.
List<string> outputArguments = VideoProcessor.OutputArguments("output.mp4");
Require(
    outputArguments[^1] == "output.mp4"
    && HasOption(outputArguments, "-map_metadata", "-1")
    && HasOption(outputArguments, "-map_chapters", "-1"),
    "Every output must drop metadata and chapters.");
List<string> copyArguments = VideoProcessor.CopyArguments("input.mp4", "output.mp4");
Require(
    HasOption(copyArguments, "-c", "copy")
    && copyArguments.TakeLast(outputArguments.Count).SequenceEqual(outputArguments),
    "A compatible video must be copied without re-encoding or metadata.");
Require(
    !copyArguments.Contains("-bsf:v"),
    "A copy must keep the stream as it is, with captions and recovery points.");

// #18: a copy keeps H.264 user data, so private data must be found before.
List<string> userDataArguments = VideoProcessor.UserDataArguments("input.mp4");
Require(
    HasOption(
        userDataArguments,
        "-bsf:v",
        "h264_mp4toannexb,filter_units=pass_types=0|6|16-18|22-31")
    && userDataArguments.Contains("-xerror"),
    "Every unit that can hold user data must be read, and damage must fail.");
string timing = SeiMessage(1, "\u0012\u0034");
string escapedTiming = SeiMessage(1, "\0\0\u0001")
    .Replace("\0\0\u0001", "\0\0\u0003\u0001", StringComparison.Ordinal);
string x264Settings = SeiMessage(
    5,
    Encoding.Latin1.GetString(Convert.FromHexString("dc45e9bde6d948b7962cd820d923eeef"))
        + new string('x', 600));
// Reads as harmless messages if the parser is a few bytes off.
string privateData = SeiMessage(5, new string('\u0001', 19));
foreach ((string name, string stream, bool expected) in new[]
         {
             ("no SEI", string.Empty, false),
             ("timing", SeiUnit(timing) + "\0" + SeiUnit(timing), false),
             ("x264 settings", SeiUnit(x264Settings), false),
             ("private data", SeiUnit(privateData), true),
             ("private data in a second message", SeiUnit(x264Settings, privateData), true),
             ("private data in a later unit", SeiUnit(timing) + SeiUnit(privateData), true),
             ("private data after an escaped byte", SeiUnit(escapedTiming, privateData), true),
             ("x264 settings after an escaped byte", SeiUnit(escapedTiming, x264Settings), false),
             ("a size beyond the end", SeiUnit("\u0001\u0009\u0012"), true),
             ("captions", SeiUnit(SeiMessage(4, "\u00B5\0\u0031GA94\u0003")), false),
             ("other data with the caption prefix", SeiUnit(SeiMessage(4, "\u00B5\0\u0031GA94\u007F")), true),
             ("other registered data", SeiUnit(SeiMessage(4, "\u00B5\0\u0031DTG1")), true),
             ("an unknown message type", SeiUnit(SeiMessage(200, "\u0001")), true),
             ("a recovery point", SeiUnit(SeiMessage(6, "\u0001")), false),
             ("a unit of type 30", "\0\0\u0001\u001Eprivate", true),
             ("timing behind a 4-byte start code", "\0" + SeiUnit(timing), false),
             ("private data behind a 4-byte start code", "\0" + SeiUnit(privateData), true),
         })
{
    Require(
        H264UserData.IsPresent(stream) == expected,
        $"H.264 user data must be {(expected ? "found" : "ignored")}: {name}.");
}

var updateCheckTime = new DateTimeOffset(2026, 7, 25, 0, 0, 0, TimeSpan.Zero);
Require(
    UpdatePolicy.ShouldCheck(
        enabled: true,
        lastSuccessfulCheckUtc: null,
        updateCheckTime),
    "Updates must be checked after the first post action.");
Require(
    !UpdatePolicy.ShouldCheck(
        enabled: false,
        lastSuccessfulCheckUtc: null,
        updateCheckTime),
    "Disabled updates must never be checked.");
Require(
    !UpdatePolicy.ShouldCheck(
        enabled: true,
        lastSuccessfulCheckUtc: updateCheckTime.AddHours(-23),
        updateCheckTime),
    "Repeated post actions must not check more than once a day.");
Require(
    UpdatePolicy.ShouldCheck(
        enabled: true,
        lastSuccessfulCheckUtc: updateCheckTime.AddDays(-1),
        updateCheckTime),
    "A post action must check again after one day.");
Require(
    VideoProcessor.CalculateVideoBitrate(
        targetBytes: 10_000_000,
        durationSeconds: 60,
        audioBitrateKbps: 96) == 1_157,
    "The first pass must target 94% of the size limit.");

// #20: a goal lowered for a small source must not fail below the real limit.
Require(
    VideoProcessor.CalculateInitialVideoBitrate(
        goalBytes: 10_000_000,
        limitBytes: 10_000_000,
        durationSeconds: 60,
        audioBitrateKbps: 96) == 1_157,
    "A source over the limit must still target 94% of the size limit.");
Require(
    VideoProcessor.CalculateInitialVideoBitrate(
        goalBytes: 5_000_000,
        limitBytes: 10_000_000,
        durationSeconds: 60,
        audioBitrateKbps: 96) == 530,
    "A small source must use the lowered goal.");
Require(
    VideoProcessor.CalculateInitialVideoBitrate(
        goalBytes: 100_000,
        limitBytes: 10_000_000,
        durationSeconds: 60,
        audioBitrateKbps: 96) == 120,
    "A goal below the minimum bitrate must use the minimum when the limit has room.");
RequireThrows(
    () => VideoProcessor.CalculateInitialVideoBitrate(
        goalBytes: 100_000,
        limitBytes: 1_000_000,
        durationSeconds: 60,
        audioBitrateKbps: 96),
    "A limit without room for the minimum bitrate must still fail.");
Require(
    VideoProcessor.CalculateRetryVideoBitrate(
        videoBitrateKbps: 1_157,
        targetBytes: 10_000_000,
        resultBytes: 10_200_000) == 1_077,
    "The measured retry must keep 5% safety headroom.");

TestOutputCacheSafety();
Require(
    Path.IsPathFullyQualified(AppDirectories.GetLocalDataRoot()),
    "The local application-data root must be an absolute path.");
Require(
    Path.IsPathFullyQualified(AppDirectories.GetConfigRoot()),
    "The settings root must be an absolute path.");

Console.WriteLine("Shrink2Post smoke tests passed.");

static VideoPreset GetPreset(
    string id,
    bool hasXPremium,
    bool useDiscord10MbFallback = false) =>
    VideoPreset
        .ForSettings(hasXPremium, useDiscord10MbFallback)
        .Single(preset => preset.Id == id);

static string VideoFilter(VideoPreset preset, string? toneMapFilter = null)
{
    var arguments = new List<string>();
    VideoProcessor.AddVideoMappingAndFilter(arguments, preset, null, toneMapFilter);
    return arguments[arguments.FindIndex(
        argument => argument is "-vf" or "-filter_complex") + 1];
}

static bool HasOption(List<string> arguments, string option, string value)
{
    int index = arguments.IndexOf(option);
    return index >= 0 && arguments[index + 1] == value;
}

// SEI as Latin-1 text: one character per byte.
static string SeiMessage(int type, string payload) =>
    (char)type
    + new string('\u00FF', payload.Length / 255)
    + (char)(payload.Length % 255)
    + payload;

static string SeiUnit(params string[] messages) =>
    "\0\0\u0001\u0006" + string.Concat(messages) + "\u0080";

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void RequireThrows(Action action, string message)
{
    try
    {
        action();
    }
    catch (InvalidOperationException)
    {
        return;
    }

    throw new InvalidOperationException(message);
}

static IEnumerable<string> HexParts(string text, int length = 16) =>
    Regex.Matches(text, $"(?=([0-9a-f]{{{length}}}))").Select(match => match.Groups[1].Value);

static void TestOutputCacheSafety()
{
    string testAnchor = Path.Combine(
        Path.GetTempPath(),
        "Shrink2Post.SmokeTests",
        Guid.NewGuid().ToString("N"));
    string cacheRoot = Path.Combine(testAnchor, "komm64", "Shrink2Post", "Cache");
    Directory.CreateDirectory(testAnchor);

    try
    {
        var cache = new OutputCache(cacheRoot, testAnchor);
        using (cache.AcquireUsageLease())
        {
            string generated = cache.CreateOutputPath(
                @"C:\input\example video.webm",
                "discord");
            File.WriteAllText(generated, "generated");
            Require(
                Path.GetDirectoryName(generated) == cache.RootPath,
                "Generated output must stay in the dedicated cache.");
            RequireThrows(
                () => cache.Clear(),
                "Cache clearing must fail while a video operation holds a lease.");
        }

        CacheClearResult cleared = cache.Clear();
        Require(cleared.FileCount == 1, "Cache clearing must delete generated videos.");

        string protectedGenerated = cache.CreateOutputPath(
            @"C:\input\protected.mp4",
            "discord");
        File.WriteAllText(protectedGenerated, "generated");
        string foreignFile = Path.Combine(cache.RootPath, "do-not-delete.txt");
        File.WriteAllText(foreignFile, "foreign");
        RequireThrows(
            () => cache.Clear(),
            "An unrecognized cache entry must stop the entire clear operation.");
        Require(
            File.Exists(protectedGenerated) && File.Exists(foreignFile),
            "Validation must finish before any cache file is deleted.");

        File.Delete(foreignFile);
        string foreignDirectory = Path.Combine(cache.RootPath, "foreign-folder");
        Directory.CreateDirectory(foreignDirectory);
        RequireThrows(
            () => cache.Clear(),
            "Cache clearing must never recurse into a directory.");
        Require(
            Directory.Exists(foreignDirectory) && File.Exists(protectedGenerated),
            "Foreign directories and generated files must remain after refusal.");

        Directory.Delete(foreignDirectory);
        cache.Clear();

        // #18: names must not link the videos pasted from one installation.
        string markerPath = Path.Combine(cache.RootPath, OutputCache.MarkerFileName);
        string cacheId = File.ReadAllText(markerPath).Split("id=")[1].Trim();
        string first = cache.CreateOutputPath("clip.mp4", "discord");
        string second = cache.CreateOutputPath("clip.mp4", "discord");
        string firstName = Path.GetFileName(first);
        Require(
            cacheId.Length == 32
            && !firstName.Contains(cacheId, StringComparison.Ordinal),
            "A generated name must not contain the cache ID.");
        Require(
            HexParts(firstName).Any()
            && !HexParts(firstName).Intersect(HexParts(Path.GetFileName(second))).Any(),
            "Two outputs of one input must not share an ID.");

        // Version 0.2.5 and earlier: at most 64 characters, then the cache ID.
        string OldName(string baseName) =>
            $"{baseName[..Math.Min(baseName.Length, 64)]}.discord.s2p-{cacheId}-0123abcd";
        string longBase = new('x', 40);
        foreach ((string input, string baseName) in new[]
                 {
                     (OldName("my.clip"), "my.clip"),
                     (OldName("my.clip") + " (1)", "my.clip"),
                     (OldName(OldName(longBase)), longBase),
                     (Path.GetFileNameWithoutExtension(firstName), "clip"),
                     (OldName(string.Empty), "video"),
                 })
        {
            string name = Path.GetFileName(
                cache.CreateOutputPath(input + ".mp4", "discord-10mb"));
            Require(
                name.StartsWith(baseName + ".discord-10mb.s2p-", StringComparison.Ordinal)
                && !HexParts(name, 8).Intersect(HexParts(cacheId, 8)).Any(),
                "The name of an earlier output must not pass on its ID.");
        }

        // The first name ends in half an emoji if it is cut at 64 characters.
        string longName = new('a', 63);
        string emoji = cache.CreateOutputPath(longName + "\U0001F600.mp4", "discord");
        string unpaired = cache.CreateOutputPath("a\uD83Db\uDE00.mp4", "discord");
        Require(
            Path.GetFileName(emoji).StartsWith(
                longName + ".discord.s2p-",
                StringComparison.Ordinal)
            && Path.GetFileName(unpaired).StartsWith(
                "a_b_.discord.s2p-",
                StringComparison.Ordinal),
            "A generated name must not contain half of a surrogate pair.");
        string wholeEmoji = cache.CreateOutputPath(
            longName[1..] + "\U0001F600b.mp4",
            "discord");
        Require(
            Path.GetFileName(wholeEmoji).StartsWith(
                longName[1..] + "\U0001F600.discord.s2p-",
                StringComparison.Ordinal),
            "An emoji that fits must stay in the generated name.");

        string[] ownFiles =
        [
            first,
            second,
            emoji,
            unpaired,
            wholeEmoji,
            cache.CreateOutputPath("a.discord.s2p-1.mp4", "discord"),
            cache.CreateOutputPath(firstName, "discord-10mb"),
            Path.Combine(cache.RootPath, $"old.discord.s2p-{cacheId}-0123abcd.mp4"),
        ];
        foreach (string file in ownFiles)
        {
            Require(
                !Path.GetFileName(file).EnumerateRunes().Contains(Rune.ReplacementChar),
                "A generated name must be valid Unicode.");
            File.WriteAllText(file, "generated");
        }

        char wrongDigit = firstName[^5] == '0' ? '1' : '0';
        foreach (string foreignName in new[]
                 {
                     $"{firstName[..^5]}{wrongDigit}.mp4",
                     $"other{firstName}",
                     $"old.discord.s2p-{Guid.NewGuid():N}-0123abcd.mp4",
                 })
        {
            string foreignVideo = Path.Combine(cache.RootPath, foreignName);
            File.WriteAllText(foreignVideo, "foreign");
            RequireThrows(
                () => cache.Clear(),
                "A video that this cache did not make must stop cache clearing.");
            Require(
                File.Exists(foreignVideo) && ownFiles.All(File.Exists),
                "No file may be deleted when the cache contains a foreign video.");
            File.Delete(foreignVideo);
        }

        Require(
            cache.Clear().FileCount == ownFiles.Length && !ownFiles.Any(File.Exists),
            "Cache clearing must delete its videos with new and old names.");

        string markerProtected = cache.CreateOutputPath(
            @"C:\input\marker-protected.mp4",
            "discord");
        File.WriteAllText(markerProtected, "generated");
        File.SetAttributes(markerPath, FileAttributes.Normal);
        File.WriteAllText(markerPath, "not owned");
        RequireThrows(
            () => cache.Clear(),
            "An invalid ownership marker must stop cache clearing.");
        Require(
            File.Exists(markerProtected),
            "No output may be deleted when the ownership marker is invalid.");

        string outsideRoot = Path.Combine(
            Path.GetDirectoryName(testAnchor)!,
            "outside",
            "komm64",
            "Shrink2Post",
            "Cache");
        RequireThrows(
            () => _ = new OutputCache(outsideRoot, testAnchor),
            "The cache root must remain under its fixed safety anchor.");
    }
    finally
    {
        string normalized = Path.GetFullPath(testAnchor);
        string expectedPrefix = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar
            + "Shrink2Post.SmokeTests"
            + Path.DirectorySeparatorChar;
        if (normalized.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)
            && Directory.Exists(normalized))
        {
            Directory.Delete(normalized, recursive: true);
        }
    }
}
