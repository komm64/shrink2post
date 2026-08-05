using System.Text.Json;
using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Desktop.Platform;

internal sealed class JsonAppSettings : IAppSettings
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };
    private readonly object _sync = new();
    private readonly string _settingsPath;
    private SettingsData _data;

    private JsonAppSettings(string settingsPath)
    {
        _settingsPath = settingsPath;
        _data = Read(settingsPath);
    }

    public bool UseDiscord20MbLimit
    {
        get => Read(data => data.UseDiscord20MbLimit);
        set => Update(data => data with { UseDiscord20MbLimit = value });
    }

    public bool HasXPremium
    {
        get => Read(data => data.HasXPremium);
        set => Update(data => data with { HasXPremium = value });
    }

    public bool AutomaticUpdatesEnabled
    {
        get => Read(data => data.AutomaticUpdatesEnabled);
        set => Update(data => data with { AutomaticUpdatesEnabled = value });
    }

    public bool ShellIntegrationEnabled
    {
        get => Read(data => data.ShellIntegrationEnabled);
        set => Update(data => data with { ShellIntegrationEnabled = value });
    }

    public DateTimeOffset? LastUpdateCheckUtc
    {
        get => Read(data => data.LastUpdateCheckUtc);
        set => Update(data => data with { LastUpdateCheckUtc = value });
    }

    public void RemoveAll()
    {
        lock (_sync)
        {
            _data = SettingsData.Default;
            if (File.Exists(_settingsPath))
            {
                File.Delete(_settingsPath);
            }
        }
    }

    public static JsonAppSettings CreateDefault()
    {
        string configRoot = AppDirectories.GetConfigRoot();

        return new JsonAppSettings(
            Path.Combine(
                configRoot,
                "komm64",
                "Shrink2Post",
                "settings.json"));
    }

    private T Read<T>(Func<SettingsData, T> selector)
    {
        lock (_sync)
        {
            return selector(_data);
        }
    }

    private void Update(Func<SettingsData, SettingsData> update)
    {
        lock (_sync)
        {
            SettingsData updated = update(_data);
            if (updated == _data)
            {
                return;
            }

            Write(updated);
            _data = updated;
        }
    }

    private void Write(SettingsData data)
    {
        string? directory = Path.GetDirectoryName(_settingsPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException(
                "Could not determine the application-settings directory.");
        }

        Directory.CreateDirectory(directory);
        string temporaryPath =
            $"{_settingsPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(data, SerializerOptions));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static SettingsData Read(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return SettingsData.Default;
        }

        try
        {
            return JsonSerializer.Deserialize<SettingsData>(
                       File.ReadAllText(settingsPath),
                       SerializerOptions)
                   ?? SettingsData.Default;
        }
        catch (JsonException)
        {
            return SettingsData.Default;
        }
    }

    private sealed record SettingsData(
        bool UseDiscord20MbLimit,
        bool HasXPremium,
        bool AutomaticUpdatesEnabled,
        bool ShellIntegrationEnabled,
        DateTimeOffset? LastUpdateCheckUtc)
    {
        public static SettingsData Default { get; } = new(
            UseDiscord20MbLimit: false,
            HasXPremium: false,
            AutomaticUpdatesEnabled: false,
            ShellIntegrationEnabled: false,
            LastUpdateCheckUtc: null);
    }
}
