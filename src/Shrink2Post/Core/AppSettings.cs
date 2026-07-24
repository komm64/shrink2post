using Microsoft.Win32;

namespace Shrink2Post.Core;

internal static class AppSettings
{
    private const string RegistryKeyPath = @"Software\komm64\Shrink2Post";
    private const string XPremiumValueName = "XPremium";

    public static bool HasXPremium
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            return key?.GetValue(XPremiumValueName) is int value && value != 0;
        }
        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key.SetValue(
                XPremiumValueName,
                value ? 1 : 0,
                RegistryValueKind.DWord);
        }
    }
}
