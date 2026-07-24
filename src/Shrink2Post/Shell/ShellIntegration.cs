using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Shrink2Post.Core;

namespace Shrink2Post.Shell;

internal static class ShellIntegration
{
    private const uint AssociationChanged = 0x08000000;
    private const uint NotifyByIdList = 0x0000;
    private const int SeparatorBefore = 0x20;
    private const string SharedMenuName = "Shrink2Post.ContextMenu";
    private const string ModernPackageName = "komm64.Shrink2Post";
    private const string ModernPackageDirectoryName = "package";
    private const string ModernManifestFileName = "AppxManifest.xml";
    private const string ModernShellFileName = "Shrink2PostShell.dll";
    private const string SharedMenuKey =
        @"Software\Classes\" + SharedMenuName;
    private static readonly string[] Associations =
    [
        "video",
        ".mp4",
        ".mov",
        ".mkv",
        ".webm",
        ".avi",
        ".m4v",
    ];

    public static bool IsInstalled()
    {
        using RegistryKey? aboutCommand = Registry.CurrentUser.OpenSubKey(
            SharedMenuKey + @"\shell\99-about\command");
        bool classicInstalled = aboutCommand is not null
            && Associations.All(association =>
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey(association));
            return key?.GetValue("MUIVerb") as string == "Shrink2Post"
                && key.GetValue("ExtendedSubCommandsKey") as string == SharedMenuName;
        });
        return classicInstalled
            && (!SupportsModernContextMenu() || IsModernPackageInstalled());
    }

    public static void Install(string executablePath)
    {
        if (SupportsModernContextMenu())
        {
            InstallModernPackage(executablePath);
        }

        InstallClassicMenu(executablePath);
        NotifyShell();
    }

    public static void Uninstall()
    {
        if (SupportsModernContextMenu())
        {
            RemoveModernPackage();
        }

        foreach (string association in Associations)
        {
            Registry.CurrentUser.DeleteSubKeyTree(
                MenuKey(association),
                throwOnMissingSubKey: false);
        }

        Registry.CurrentUser.DeleteSubKeyTree(
            SharedMenuKey,
            throwOnMissingSubKey: false);
        NotifyShell();
    }

    private static void InstallClassicMenu(string executablePath)
    {
        Registry.CurrentUser.DeleteSubKeyTree(
            SharedMenuKey,
            throwOnMissingSubKey: false);
        using (RegistryKey shell =
            Registry.CurrentUser.CreateSubKey(SharedMenuKey + @"\shell"))
        {
            AddPresetCommands(shell, executablePath);
            AddAboutCommand(shell, executablePath);
        }

        foreach (string association in Associations)
        {
            Registry.CurrentUser.DeleteSubKeyTree(
                MenuKey(association),
                throwOnMissingSubKey: false);

            using RegistryKey menu =
                Registry.CurrentUser.CreateSubKey(MenuKey(association));
            menu.SetValue("MUIVerb", "Shrink2Post");
            menu.SetValue("Icon", executablePath);
            menu.SetValue("ExtendedSubCommandsKey", SharedMenuName);
        }
    }

    private static void AddPresetCommands(RegistryKey shell, string executablePath)
    {
        for (int index = 0; index < VideoPreset.All.Count; index++)
        {
            VideoPreset preset = VideoPreset.All[index];
            using RegistryKey action =
                shell.CreateSubKey($"{index + 1:D2}-{preset.Id}");
            action.SetValue("MUIVerb", preset.Name);

            using RegistryKey command = action.CreateSubKey("command");
            command.SetValue(
                null,
                $"\"{executablePath}\" --quick {preset.Id} \"%1\"");
        }
    }

    private static void AddAboutCommand(RegistryKey shell, string executablePath)
    {
        using RegistryKey about = shell.CreateSubKey("99-about");
        about.SetValue("MUIVerb", "About");
        about.SetValue(
            "CommandFlags",
            SeparatorBefore,
            RegistryValueKind.DWord);

        using RegistryKey aboutCommand = about.CreateSubKey("command");
        aboutCommand.SetValue(null, $"\"{executablePath}\" --about");
    }

    private static string MenuKey(string association) =>
        $@"Software\Classes\SystemFileAssociations\{association}\shell\Shrink2Post";

    private static bool SupportsModernContextMenu() =>
        Environment.OSVersion.Version.Build >= 22000;

    private static bool IsModernPackageInstalled()
    {
        PowerShellResult result = RunPowerShell(
            $"if (Get-AppxPackage -Name '{ModernPackageName}') {{ exit 0 }} else {{ exit 1 }}");
        return result.ExitCode == 0;
    }

    private static void InstallModernPackage(string executablePath)
    {
        string directory = Path.GetDirectoryName(executablePath)
            ?? throw new InvalidOperationException(
                "Could not determine the Shrink2Post installation directory.");
        string manifestPath = Path.Combine(
            directory,
            ModernPackageDirectoryName,
            ModernManifestFileName);
        string shellPath = Path.Combine(directory, ModernShellFileName);
        if (!File.Exists(manifestPath) || !File.Exists(shellPath))
        {
            throw new InvalidOperationException(
                "The Windows 11 Explorer extension is missing. "
                + "Install Shrink2Post from a complete release package.");
        }

        RemoveModernPackage();

        string escapedManifest = EscapePowerShellLiteral(manifestPath);
        string escapedDirectory = EscapePowerShellLiteral(directory);
        PowerShellResult result = RunPowerShell(
            "$ErrorActionPreference = 'Stop'; "
            + $"Add-AppxPackage -Register '{escapedManifest}' "
            + $"-ExternalLocation '{escapedDirectory}'");
        EnsurePowerShellSucceeded(
            result,
            "Windows could not register the Shrink2Post Explorer extension.");
    }

    private static void RemoveModernPackage()
    {
        PowerShellResult result = RunPowerShell(
            "$ErrorActionPreference = 'Stop'; "
            + $"Get-AppxPackage -Name '{ModernPackageName}' "
            + "| Remove-AppxPackage");
        EnsurePowerShellSucceeded(
            result,
            "Windows could not remove the Shrink2Post Explorer extension.");
    }

    private static string EscapePowerShellLiteral(string value) =>
        value.Replace("'", "''", StringComparison.Ordinal);

    private static PowerShellResult RunPowerShell(string command)
    {
        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        process.StartInfo.ArgumentList.Add("-NoLogo");
        process.StartInfo.ArgumentList.Add("-NoProfile");
        process.StartInfo.ArgumentList.Add("-NonInteractive");
        process.StartInfo.ArgumentList.Add("-ExecutionPolicy");
        process.StartInfo.ArgumentList.Add("Bypass");
        process.StartInfo.ArgumentList.Add("-Command");
        process.StartInfo.ArgumentList.Add(command);

        process.Start();
        string standardOutput = process.StandardOutput.ReadToEnd();
        string standardError = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(
                "Windows took too long to update the Explorer extension.");
        }

        return new PowerShellResult(
            process.ExitCode,
            standardOutput,
            standardError);
    }

    private static void EnsurePowerShellSucceeded(
        PowerShellResult result,
        string message)
    {
        if (result.ExitCode == 0)
        {
            return;
        }

        string details = string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardOutput.Trim()
            : result.StandardError.Trim();
        throw new InvalidOperationException(
            string.IsNullOrEmpty(details)
                ? message
                : $"{message}{Environment.NewLine}{Environment.NewLine}{details}");
    }

    private static void NotifyShell() =>
        SHChangeNotify(AssociationChanged, NotifyByIdList, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(
        uint eventId,
        uint flags,
        IntPtr item1,
        IntPtr item2);

    private sealed record PowerShellResult(
        int ExitCode,
        string StandardOutput,
        string StandardError);
}
