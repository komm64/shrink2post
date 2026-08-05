using Shrink2Post.Application;
using Shrink2Post.Core;
using Shrink2Post.UI;
using Velopack;
using WinFormsApplication = System.Windows.Forms.Application;

namespace Shrink2Post;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        AppServices services = AppServices.CreateWindows(
            WinFormsApplication.ExecutablePath);

        VelopackApp.Build()
            .OnAfterInstallFastCallback(
                _ => TryRunVelopackHook(
                    services.ShellIntegration.Install))
            .OnBeforeUpdateFastCallback(
                _ => TryRunVelopackHook(
                    services.ShellIntegration.PrepareForUpdate))
            .OnAfterUpdateFastCallback(
                _ => TryRunVelopackHook(
                    services.ShellIntegration.RestoreAfterUpdate))
            .OnBeforeUninstallFastCallback(_ =>
            {
                TryRunVelopackHook(services.ShellIntegration.Uninstall);
                TryRunVelopackHook(services.Settings.RemoveAll);
            })
            .Run();

        ApplicationConfiguration.Initialize();

        if (args.Length > 0
            && args[0].Equals("--quick", StringComparison.OrdinalIgnoreCase))
        {
            if (TryGetQuickProcessRequest(
                    args,
                    services.Settings,
                    out VideoPreset quickPreset,
                    out string quickInputPath))
            {
                WinFormsApplication.Run(
                    new QuickProcessForm(
                        quickInputPath,
                        quickPreset,
                        services));
            }

            return;
        }

        if (args.Contains("--about", StringComparer.OrdinalIgnoreCase))
        {
            WinFormsApplication.Run(
                new AboutForm(services, AboutFormTab.About));
            return;
        }

        if (args.Contains("--options", StringComparer.OrdinalIgnoreCase))
        {
            WinFormsApplication.Run(
                new AboutForm(services, AboutFormTab.Options));
            return;
        }

        if (args.Contains("--install-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            RunContextMenuAction(
                services.ShellIntegration.Install,
                "Shrink2Post was added to the Explorer video context menu. "
                + "On Windows 11 it appears in the primary menu.",
                args.Contains("--silent", StringComparer.OrdinalIgnoreCase));
            return;
        }

        if (args.Contains("--uninstall-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            RunContextMenuAction(
                services.ShellIntegration.Uninstall,
                "Shrink2Post was removed from the Explorer context menu.",
                args.Contains("--silent", StringComparer.OrdinalIgnoreCase));
            return;
        }

        string? initialInputPath = args.FirstOrDefault(File.Exists);
        WinFormsApplication.Run(new MainForm(initialInputPath, services));
    }

    private static void TryRunVelopackHook(Action action)
    {
        try
        {
            action();
        }
        catch
        {
            // Installation and updates must remain recoverable from the main UI.
        }
    }

    private static bool TryGetQuickProcessRequest(
        string[] args,
        IAppSettings settings,
        out VideoPreset preset,
        out string inputPath)
    {
        preset = null!;
        inputPath = string.Empty;

        if (args.Length < 3)
        {
            return false;
        }

        string requestedId = args[1].Equals(
            "x-512mb",
            StringComparison.OrdinalIgnoreCase)
                ? VideoPreset.XId
                : args[1];
        VideoPreset? requestedPreset = VideoPreset
            .ForSettings(
                settings.HasXPremium,
                settings.UseDiscord20MbLimit)
            .FirstOrDefault(
                candidate => candidate.Id.Equals(
                    requestedId,
                    StringComparison.OrdinalIgnoreCase));
        inputPath = args[2];

        if (requestedPreset is not null && File.Exists(inputPath))
        {
            preset = requestedPreset;
            return true;
        }

        MessageBox.Show(
            "Shrink2Post could not find the requested preset or video.",
            "Shrink2Post",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
        inputPath = string.Empty;
        return false;
    }

    private static void RunContextMenuAction(
        Action action,
        string successMessage,
        bool silent)
    {
        try
        {
            action();
            if (!silent)
            {
                MessageBox.Show(
                    successMessage,
                    "Shrink2Post",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        catch (Exception exception)
        {
            if (silent)
            {
                Console.Error.WriteLine(exception);
                Environment.ExitCode = 1;
                return;
            }

            MessageBox.Show(
                exception.Message,
                "Shrink2Post",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
