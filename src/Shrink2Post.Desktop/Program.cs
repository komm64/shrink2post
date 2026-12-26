using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Dialogs;
using Shrink2Post.Core;
using Shrink2Post.Desktop.Platform;

namespace Shrink2Post.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (TryRunShellIntegrationCommand(args, out int shellExitCode))
        {
            return shellExitCode;
        }

        if (args.Contains("--diagnostics", StringComparer.OrdinalIgnoreCase))
        {
            return RunDiagnostics();
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        AppBuilder builder = AppBuilder
            .Configure<DesktopApp>()
            .UsePlatformDetect();

        // The app only needs the storage provider to put a file on the
        // clipboard. The default one on Linux first waits for the desktop
        // portal, up to two minutes if the portal cannot start.
        return OperatingSystem.IsLinux()
            ? builder.UseManagedSystemDialogs()
            : builder;
    }

    private static int RunDiagnostics()
    {
        try
        {
            FfmpegTools tools = new FfmpegLocator().Find();
            OutputCache cache = OutputCache.CreateDefault();
            Console.WriteLine($"OS: {RuntimeInformation.OSDescription}");
            Console.WriteLine($"Architecture: {RuntimeInformation.OSArchitecture}");
            Console.WriteLine($"FFmpeg: {tools.FfmpegPath}");
            Console.WriteLine($"ffprobe: {tools.FfprobePath}");
            Console.WriteLine($"Cache: {cache.RootPath}");
            Console.WriteLine(
                $"Settings: {Path.Combine(AppDirectories.GetConfigRoot(), "komm64", "Shrink2Post", "settings.json")}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static bool TryRunShellIntegrationCommand(
        string[] args,
        out int exitCode)
    {
        string? command = args.FirstOrDefault(
            argument => argument.Equals(
                            "--install-shell-integration",
                            StringComparison.OrdinalIgnoreCase)
                        || argument.Equals(
                            "--uninstall-shell-integration",
                            StringComparison.OrdinalIgnoreCase)
                        || argument.Equals(
                            "--shell-integration-status",
                            StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            exitCode = 0;
            return false;
        }

        try
        {
            if (!OperatingSystem.IsLinux())
            {
                throw new PlatformNotSupportedException(
                    "This command installs Linux file-manager integration.");
            }

            string executablePath = ReadOption(
                                        args,
                                        "--shell-executable")
                                    ?? Environment.ProcessPath
                                    ?? throw new InvalidOperationException(
                                        "Could not determine the Shrink2Post executable path.");
            var settings = JsonAppSettings.CreateDefault();
            var integration = new LinuxShellIntegration(
                settings,
                executablePath);

            if (command.Equals(
                    "--install-shell-integration",
                    StringComparison.OrdinalIgnoreCase))
            {
                integration.Install();
                Console.WriteLine(
                    "Installed Shrink2Post file-manager integration.");
                exitCode = 0;
            }
            else if (command.Equals(
                         "--uninstall-shell-integration",
                         StringComparison.OrdinalIgnoreCase))
            {
                integration.Uninstall();
                Console.WriteLine(
                    "Removed Shrink2Post file-manager integration.");
                exitCode = 0;
            }
            else
            {
                bool installed = integration.IsInstalled();
                Console.WriteLine(
                    installed
                        ? "Shrink2Post file-manager integration is installed."
                        : "Shrink2Post file-manager integration is not installed.");
                exitCode = installed ? 0 : 3;
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            exitCode = 1;
        }

        return true;
    }

    private static string? ReadOption(
        IReadOnlyList<string> args,
        string optionName)
    {
        for (int index = 0; index < args.Count - 1; index++)
        {
            if (args[index].Equals(
                    optionName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return args[index + 1];
            }
        }

        return null;
    }
}
