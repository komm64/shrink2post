namespace Shrink2Post.Core;

public static class AppDirectories
{
    public static string GetLocalDataRoot()
    {
        string specialFolder = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(specialFolder))
        {
            return specialFolder;
        }

        if (OperatingSystem.IsLinux())
        {
            return EnvironmentDirectoryOrFallback(
                "XDG_DATA_HOME",
                ".local",
                "share");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(
                GetUserProfile(),
                "Library",
                "Application Support");
        }

        throw new InvalidOperationException(
            "The operating system did not provide a local application-data directory.");
    }

    public static string GetConfigRoot()
    {
        string specialFolder = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrWhiteSpace(specialFolder))
        {
            return specialFolder;
        }

        if (OperatingSystem.IsLinux())
        {
            return EnvironmentDirectoryOrFallback(
                "XDG_CONFIG_HOME",
                ".config");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(
                GetUserProfile(),
                "Library",
                "Application Support");
        }

        throw new InvalidOperationException(
            "The operating system did not provide an application-settings directory.");
    }

    private static string EnvironmentDirectoryOrFallback(
        string variableName,
        params string[] fallbackSegments)
    {
        string? configured = Environment.GetEnvironmentVariable(variableName);
        if (!string.IsNullOrWhiteSpace(configured)
            && Path.IsPathFullyQualified(configured))
        {
            return Path.GetFullPath(configured);
        }

        return fallbackSegments.Aggregate(
            GetUserProfile(),
            Path.Combine);
    }

    private static string GetUserProfile()
    {
        string userProfile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            return userProfile;
        }

        string? homeDirectory = Environment.GetEnvironmentVariable("HOME");
        if (!string.IsNullOrWhiteSpace(homeDirectory)
            && Path.IsPathFullyQualified(homeDirectory))
        {
            return Path.GetFullPath(homeDirectory);
        }

        throw new InvalidOperationException(
            "The operating system did not provide a user-profile directory.");
    }
}
