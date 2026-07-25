using Microsoft.Win32;
using System.Globalization;

namespace Shrink2Post.Core;

internal static class AppSettings
{
    private const string RegistryKeyPath = @"Software\komm64\Shrink2Post";
    private const string XPremiumValueName = "XPremium";
    private const string AutomaticUpdatesValueName = "AutomaticUpdates";
    private const string ExplorerMenuValueName = "ExplorerMenu";
    private const string LastUpdateCheckValueName = "LastUpdateCheckUtc";

    public static bool HasXPremium
    {
        get => ReadBoolean(XPremiumValueName, defaultValue: false);
        set => WriteBoolean(XPremiumValueName, value);
    }

    public static bool AutomaticUpdatesEnabled
    {
        get => ReadBoolean(AutomaticUpdatesValueName, defaultValue: true);
        set => WriteBoolean(AutomaticUpdatesValueName, value);
    }

    public static bool ExplorerMenuEnabled
    {
        get => ReadBoolean(ExplorerMenuValueName, defaultValue: true);
        set => WriteBoolean(ExplorerMenuValueName, value);
    }

    public static DateTimeOffset? LastUpdateCheckUtc
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            return key?.GetValue(LastUpdateCheckValueName) is string value
                && DateTimeOffset.TryParseExact(
                    value,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out DateTimeOffset parsed)
                        ? parsed
                        : null;
        }
        set
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            if (value is DateTimeOffset timestamp)
            {
                key.SetValue(
                    LastUpdateCheckValueName,
                    timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                    RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(LastUpdateCheckValueName, throwOnMissingValue: false);
            }
        }
    }

    public static void RemoveAll() =>
        Registry.CurrentUser.DeleteSubKeyTree(
            RegistryKeyPath,
            throwOnMissingSubKey: false);

    private static bool ReadBoolean(string name, bool defaultValue)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
        return key?.GetValue(name) is int value
            ? value != 0
            : defaultValue;
    }

    private static void WriteBoolean(string name, bool value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
        key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
    }
}
