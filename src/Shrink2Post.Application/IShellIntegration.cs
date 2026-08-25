namespace Shrink2Post.Application;

public interface IShellIntegration
{
    bool IsInstalled();

    void Install();

    void Uninstall();

    void PrepareForUpdate();

    void RestoreAfterUpdate();

    void PrepareForUninstall();

    void RefreshCommands();
}
