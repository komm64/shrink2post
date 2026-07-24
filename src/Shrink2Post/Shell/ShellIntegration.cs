using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace Shrink2Post.Shell;

internal static class ShellIntegration
{
    private const uint AssociationChanged = 0x08000000;
    private const uint NotifyByIdList = 0x0000;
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
        return Associations.All(association =>
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey(association));
            return key is not null;
        });
    }

    public static void Install(string executablePath)
    {
        foreach (string association in Associations)
        {
            using RegistryKey menu =
                Registry.CurrentUser.CreateSubKey(MenuKey(association));
            menu.SetValue(null, "Shrink2Post — under 10 MB and copy");
            menu.SetValue("Icon", $"\"{executablePath}\"");

            using RegistryKey command = menu.CreateSubKey("command");
            command.SetValue(
                null,
                $"\"{executablePath}\" --quick discord-10mb \"%1\"");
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

        NotifyShell();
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
