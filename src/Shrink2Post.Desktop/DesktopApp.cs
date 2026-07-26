using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Shrink2Post.Application;
using Shrink2Post.Core;
using Shrink2Post.Desktop.Platform;
using Shrink2Post.Desktop.UI;

namespace Shrink2Post.Desktop;

internal sealed class DesktopApp : Avalonia.Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = JsonAppSettings.CreateDefault();
            var cache = OutputCache.CreateDefault();
            var startup = DesktopStartupRequest.Parse(desktop.Args ?? []);
            IShellIntegration shellIntegration =
                CreateShellIntegration(settings);
            desktop.MainWindow = startup.AutoProcess
                ? new QuickProcessWindow(
                    settings,
                    cache,
                    startup)
                : new MainWindow(
                    settings,
                    cache,
                    startup,
                    shellIntegration);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static IShellIntegration CreateShellIntegration(
        IAppSettings settings)
    {
        if (!OperatingSystem.IsLinux())
        {
            return new UnsupportedShellIntegration();
        }

        string executablePath = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "Shrink2Post");
        return new LinuxShellIntegration(settings, executablePath);
    }
}
