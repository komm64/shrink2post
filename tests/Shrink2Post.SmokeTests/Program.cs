using Shrink2Post.Core;

VideoPreset discord = GetPreset("discord-10mb");
VideoPreset x = GetPreset(VideoPreset.XId);
VideoPreset bluesky = GetPreset("bluesky-300mb");

Require(discord.TargetBytes == 10_000_000, "Discord limit must be 10 MB.");
Require(x.TargetBytes == 512_000_000, "X limit must be 512 MB.");
Require(x.MaximumDurationSeconds == 140, "X duration must be 140 seconds.");
Require(bluesky.TargetBytes == 300_000_000, "Bluesky limit must be 300 MB.");
Require(
    bluesky.MaximumDurationSeconds == 180,
    "Bluesky duration must be 180 seconds.");
Require(
    VideoPreset.ExplorerPresets(hasXPremium: false).Any(preset => preset.Id == VideoPreset.XId),
    "X must appear for non-Premium users.");
Require(
    VideoPreset.ExplorerPresets(hasXPremium: true).All(preset => preset.Id != VideoPreset.XId),
    "X must be hidden for Premium users.");
VideoProcessor.EnsureDurationIsAllowed(140, x);
VideoProcessor.EnsureDurationIsAllowed(180, bluesky);
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(141, x),
    "X must reject videos over 140 seconds.");
RequireThrows(
    () => VideoProcessor.EnsureDurationIsAllowed(181, bluesky),
    "Bluesky must reject videos over 180 seconds.");

string smallFile = Path.Combine(
    Path.GetTempPath(),
    $"shrink2post-small-{Guid.NewGuid():N}.mp4");
try
{
    await File.WriteAllBytesAsync(smallFile, []);
    string result = await new VideoProcessor().ProcessAsync(
        smallFile,
        discord,
        CancellationToken.None);
    Require(
        result == smallFile,
        "An original already below the limit must be returned without FFmpeg.");
}
finally
{
    File.Delete(smallFile);
}

Console.WriteLine("Shrink2Post smoke tests passed.");

static VideoPreset GetPreset(string id) =>
    VideoPreset.All.Single(preset => preset.Id == id);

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
