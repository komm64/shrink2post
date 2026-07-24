using Microsoft.Win32;
using System.Runtime.InteropServices;
using Shrink2Post.Core;

namespace Shrink2Post.Shell;

internal static class ShellIntegration
{
    private const uint AssociationChanged = 0x08000000;
    private const uint NotifyByIdList = 0x0000;
    private const int SeparatorBefore = 0x20;
    private const string SharedMenuName = "Shrink2Post.ContextMenu";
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
        return aboutCommand is not null
            && Associations.All(association =>
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey(association));
            return key?.GetValue("MUIVerb") as string == "Shrink2Post"
                && key.GetValue("ExtendedSubCommandsKey") as string == SharedMenuName;
        });
    }

    public static void Install(string executablePath)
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

        NotifyShell();
    }

    public static void Uninstall()
    {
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

    private static void NotifyShell() =>
        SHChangeNotify(AssociationChanged, NotifyByIdList, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(
        uint eventId,
        uint flags,
        IntPtr item1,
        IntPtr item2);
}
