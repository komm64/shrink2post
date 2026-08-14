namespace Shrink2Post.Application;

public interface IAppSettings
{
    bool UseDiscord10MbFallback { get; set; }

    bool HasXPremium { get; set; }

    bool AutomaticUpdatesEnabled { get; set; }

    bool ShellIntegrationEnabled { get; set; }

    DateTimeOffset? LastUpdateCheckUtc { get; set; }

    void RemoveAll();
}
