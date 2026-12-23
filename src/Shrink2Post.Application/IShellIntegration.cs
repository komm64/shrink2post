namespace Shrink2Post.Application;

public interface IShellIntegration
{
    bool IsInstalled();

    void Install();

    // Called from the installer's post-install hook, which the installer
    // terminates after a fixed time. Implementations must finish well within it.
    void InstallDuringSetup() => Install();

    void Uninstall();

    void PrepareForUpdate();

    void RestoreAfterUpdate();

    void PrepareForUninstall();

    void RefreshCommands();
}
