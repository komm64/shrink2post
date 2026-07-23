using Microsoft.Win32;

namespace Shrink2Post.Shell;

internal static class ShellIntegration
{
    private const string MenuKey =
        @"Software\Classes\SystemFileAssociations\video\shell\Shrink2Post";

    public static bool IsInstalled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(MenuKey);
        return key is not null;
    }

    public static void Install(string executablePath)
    {
        using RegistryKey menu = Registry.CurrentUser.CreateSubKey(MenuKey);
        menu.SetValue(null, "Shrink2Post…");
        menu.SetValue("Icon", $"\"{executablePath}\"");

        using RegistryKey command = menu.CreateSubKey("command");
        command.SetValue(null, $"\"{executablePath}\" \"%1\"");
    }

    public static void Uninstall()
    {
        Registry.CurrentUser.DeleteSubKeyTree(MenuKey, throwOnMissingSubKey: false);
    }
}
