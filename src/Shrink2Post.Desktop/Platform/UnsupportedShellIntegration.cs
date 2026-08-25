using Shrink2Post.Application;

namespace Shrink2Post.Desktop.Platform;

internal sealed class UnsupportedShellIntegration : IShellIntegration
{
    public bool IsInstalled() => false;

    public void Install() => ThrowUnsupported();

    public void Uninstall() => ThrowUnsupported();

    public void PrepareForUpdate()
    {
    }

    public void RestoreAfterUpdate()
    {
    }

    public void PrepareForUninstall()
    {
    }

    public void RefreshCommands()
    {
    }

    private static void ThrowUnsupported() =>
        throw new PlatformNotSupportedException(
            "File-manager integration is currently available on Linux "
            + "and Windows.");
}
