namespace Shrink2Post.Core;

internal static class OutputPathBuilder
{
    public static string Create(string inputPath, string suffix)
    {
        string directory = Path.GetDirectoryName(inputPath)
            ?? throw new ArgumentException("The input path has no directory.", nameof(inputPath));
        string baseName = Path.GetFileNameWithoutExtension(inputPath);
        string candidate = Path.Combine(directory, $"{baseName}.{suffix}.mp4");

        for (int copy = 2; File.Exists(candidate); copy++)
        {
            candidate = Path.Combine(directory, $"{baseName}.{suffix} ({copy}).mp4");
        }

        return candidate;
    }
}
