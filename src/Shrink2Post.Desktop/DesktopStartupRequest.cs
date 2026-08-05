namespace Shrink2Post.Desktop;

internal sealed record DesktopStartupRequest(
    string? InputPath,
    string? PresetId,
    bool AutoProcess,
    bool ShowOptions,
    bool UseDevelopmentWindow)
{
    public static DesktopStartupRequest Parse(string[] args)
    {
        bool useDevelopmentWindow = args.Contains(
            "--dev-small",
            StringComparer.OrdinalIgnoreCase);
        int quickIndex = Array.FindIndex(
            args,
            argument => argument.Equals(
                "--quick",
                StringComparison.OrdinalIgnoreCase));
        if (quickIndex >= 0 && quickIndex + 2 < args.Length)
        {
            string inputPath = args[quickIndex + 2];
            return new DesktopStartupRequest(
                File.Exists(inputPath) ? Path.GetFullPath(inputPath) : inputPath,
                args[quickIndex + 1],
                AutoProcess: true,
                ShowOptions: false,
                useDevelopmentWindow);
        }

        bool showOptions = args.Contains(
            "--options",
            StringComparer.OrdinalIgnoreCase);
        return new DesktopStartupRequest(
            InputPath: null,
            PresetId: null,
            AutoProcess: false,
            showOptions,
            useDevelopmentWindow);
    }
}
