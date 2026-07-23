namespace Shrink2Post.Core;

internal sealed record FfmpegTools(string FfmpegPath, string FfprobePath);

internal static class FfmpegLocator
{
    public static FfmpegTools Find()
    {
        foreach (string directory in CandidateDirectories())
        {
            string ffmpeg = Path.Combine(directory, "ffmpeg.exe");
            string ffprobe = Path.Combine(directory, "ffprobe.exe");

            if (File.Exists(ffmpeg) && File.Exists(ffprobe))
            {
                return new FfmpegTools(ffmpeg, ffprobe);
            }
        }

        throw new FileNotFoundException(
            "FFmpeg was not found. Put ffmpeg.exe and ffprobe.exe next to Shrink2Post.exe, " +
            "in its tools folder, or add them to PATH.");
    }

    private static IEnumerable<string> CandidateDirectories()
    {
        string? configuredPath = Environment.GetEnvironmentVariable("SHRINK2POST_FFMPEG");
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string? configuredDirectory = File.Exists(configuredPath)
                ? Path.GetDirectoryName(configuredPath)
                : configuredPath;

            if (!string.IsNullOrWhiteSpace(configuredDirectory))
            {
                yield return configuredDirectory;
            }
        }

        yield return AppContext.BaseDirectory;
        yield return Path.Combine(AppContext.BaseDirectory, "tools");

        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            yield break;
        }

        foreach (string entry in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            yield return entry.Trim();
        }
    }
}
