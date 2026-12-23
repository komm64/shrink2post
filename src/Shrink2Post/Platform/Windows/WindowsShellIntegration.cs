using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Platform.Windows;

internal sealed class WindowsShellIntegration : IShellIntegration
{
    private const uint AssociationChanged = 0x08000000;
    private const uint NotifyByIdList = 0x0000;
    private const int SeparatorBefore = 0x20;
    private const string SharedMenuName = "Shrink2Post.ContextMenu";
    private const string ModernPackageName = "komm64.Shrink2Post";
    private const string ModernPackageDirectoryName = "package";
    private const string ModernManifestFileName = "AppxManifest.xml";
    private const string ModernShellFileName = "Shrink2PostShell.dll";
    private static readonly TimeSpan PackageQueryTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PackageDeploymentTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan VelopackHookTimeout = TimeSpan.FromSeconds(10);

    // Velopack terminates the after-install fast callback after 30 seconds
    // (15 seconds for update callbacks), so leave time for process startup.
    private static readonly TimeSpan VelopackInstallHookTimeout = TimeSpan.FromSeconds(20);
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
        ".wmv",
    ];
    private readonly IAppSettings _settings;
    private readonly string _executablePath;

    public WindowsShellIntegration(
        IAppSettings settings,
        string executablePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        _settings = settings;
        _executablePath = executablePath;
    }

    public bool IsInstalled()
    {
        return IsClassicMenuInstalled()
            && (!SupportsModernContextMenu() || IsModernPackageInstalled());
    }

    public void Install() => InstallCore(PackageDeploymentTimeout);

    public void InstallDuringSetup() => InstallCore(VelopackInstallHookTimeout);

    public void Uninstall()
    {
        UninstallCore(PackageDeploymentTimeout);
        _settings.ShellIntegrationEnabled = false;
    }

    public void PrepareForUpdate()
    {
        if (_settings.ShellIntegrationEnabled && SupportsModernContextMenu())
        {
            RemoveModernPackage(VelopackHookTimeout);
        }
    }

    public void RestoreAfterUpdate()
    {
        if (_settings.ShellIntegrationEnabled)
        {
            InstallCore(VelopackHookTimeout);
        }
    }

    public void PrepareForUninstall()
    {
        UninstallCore(VelopackHookTimeout);
        _settings.ShellIntegrationEnabled = false;
    }

    private void InstallCore(TimeSpan packageTimeout)
    {
        InstallClassicMenu();

        // Persist before the slow package registration: if the installer
        // kills this process mid-registration, later updates must still know
        // to restore the Explorer integration.
        _settings.ShellIntegrationEnabled = true;
        try
        {
            if (SupportsModernContextMenu())
            {
                InstallModernPackage(_executablePath, packageTimeout);
            }
        }
        finally
        {
            // Keep the classic fallback usable even if Windows package
            // deployment is delayed or fails.
            NotifyShell();
        }
    }

    private static void UninstallCore(TimeSpan packageTimeout)
    {
        if (SupportsModernContextMenu())
        {
            RemoveModernPackage(packageTimeout);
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

    public void RefreshCommands()
    {
        if (!IsClassicMenuInstalled())
        {
            return;
        }

        InstallClassicMenu();
        NotifyShell();
    }

    private void InstallClassicMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(
            SharedMenuKey,
            throwOnMissingSubKey: false);
        using (RegistryKey shell =
            Registry.CurrentUser.CreateSubKey(SharedMenuKey + @"\shell"))
        {
            AddPresetCommands(shell);
            AddOptionsCommand(shell);
        }

        foreach (string association in Associations)
        {
            Registry.CurrentUser.DeleteSubKeyTree(
                MenuKey(association),
                throwOnMissingSubKey: false);

            using RegistryKey menu =
                Registry.CurrentUser.CreateSubKey(MenuKey(association));
            menu.SetValue("MUIVerb", "Shrink2Post");
            menu.SetValue("Icon", _executablePath);
            menu.SetValue("ExtendedSubCommandsKey", SharedMenuName);
        }
    }

    private void AddPresetCommands(RegistryKey shell)
    {
        VideoPreset[] presets = VideoPreset
            .ExplorerPresets(
                _settings.HasXPremium,
                _settings.UseDiscord10MbFallback)
            .ToArray();
        for (int index = 0; index < presets.Length; index++)
        {
            VideoPreset preset = presets[index];
            using RegistryKey action =
                shell.CreateSubKey($"{index + 1:D2}-{preset.Id}");
            action.SetValue("MUIVerb", preset.Name);

            using RegistryKey command = action.CreateSubKey("command");
            command.SetValue(
                null,
                $"\"{_executablePath}\" --quick {preset.Id} \"%1\"");
        }
    }

    private void AddOptionsCommand(RegistryKey shell)
    {
        using RegistryKey options = shell.CreateSubKey("99-options");
        options.SetValue("MUIVerb", "Options…");
        options.SetValue(
            "CommandFlags",
            SeparatorBefore,
            RegistryValueKind.DWord);

        using RegistryKey optionsCommand = options.CreateSubKey("command");
        optionsCommand.SetValue(null, $"\"{_executablePath}\" --options");
    }

    private static string MenuKey(string association) =>
        $@"Software\Classes\SystemFileAssociations\{association}\shell\Shrink2Post";

    private static bool IsClassicMenuInstalled()
    {
        using RegistryKey? optionsCommand = Registry.CurrentUser.OpenSubKey(
            SharedMenuKey + @"\shell\99-options\command");
        return optionsCommand is not null
            && Associations.All(association =>
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey(association));
            return key?.GetValue("MUIVerb") as string == "Shrink2Post"
                && key.GetValue("ExtendedSubCommandsKey") as string == SharedMenuName;
        });
    }

    private static bool SupportsModernContextMenu() =>
        Environment.OSVersion.Version.Build >= 22000;

    private static bool IsModernPackageInstalled()
    {
        PowerShellResult result = RunPowerShell(
            $"if (Get-AppxPackage -Name '{ModernPackageName}') {{ exit 0 }} else {{ exit 1 }}",
            PackageQueryTimeout);
        return result.ExitCode == 0;
    }

    private static void InstallModernPackage(
        string executablePath,
        TimeSpan packageTimeout)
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

        string escapedManifest = EscapePowerShellLiteral(manifestPath);
        string escapedDirectory = EscapePowerShellLiteral(directory);
        PowerShellResult result = RunPowerShell(
            "$ErrorActionPreference = 'Stop'; "
            + $"Add-AppxPackage -Register '{escapedManifest}' "
            + $"-ExternalLocation '{escapedDirectory}'",
            packageTimeout);
        EnsurePowerShellSucceeded(
            result,
            "Windows could not register the Shrink2Post Explorer extension.");
    }

    private static void RemoveModernPackage(TimeSpan packageTimeout)
    {
        PowerShellResult result = RunPowerShell(
            "$ErrorActionPreference = 'Stop'; "
            + $"Get-AppxPackage -Name '{ModernPackageName}' "
            + "| Remove-AppxPackage",
            packageTimeout);
        EnsurePowerShellSucceeded(
            result,
            "Windows could not remove the Shrink2Post Explorer extension.");
    }

    private static string EscapePowerShellLiteral(string value) =>
        value.Replace("'", "''", StringComparison.Ordinal);

    private static PowerShellResult RunPowerShell(
        string command,
        TimeSpan timeout)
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
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException(
                "Windows took too long to update the Explorer extension.");
        }

        return new PowerShellResult(
            process.ExitCode,
            standardOutput.GetAwaiter().GetResult(),
            standardError.GetAwaiter().GetResult());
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
