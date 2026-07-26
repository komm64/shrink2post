using Shrink2Post.Application;
using Shrink2Post.Core;
using Shrink2Post.Infrastructure;
using Shrink2Post.Platform.Windows;

namespace Shrink2Post;

internal sealed class AppServices
{
    private readonly IFfmpegLocator _ffmpegLocator;

    private AppServices(
        IAppSettings settings,
        IShellIntegration shellIntegration,
        IFileClipboard fileClipboard,
        IAppUpdateService updates,
        IFfmpegLocator ffmpegLocator,
        OutputCache outputCache)
    {
        Settings = settings;
        ShellIntegration = shellIntegration;
        FileClipboard = fileClipboard;
        Updates = updates;
        _ffmpegLocator = ffmpegLocator;
        OutputCache = outputCache;
    }

    public IAppSettings Settings { get; }

    public IShellIntegration ShellIntegration { get; }

    public IFileClipboard FileClipboard { get; }

    public IAppUpdateService Updates { get; }

    public OutputCache OutputCache { get; }

    public VideoProcessor CreateVideoProcessor() =>
        new(_ffmpegLocator, OutputCache);

    public static AppServices CreateWindows(string executablePath)
    {
        var settings = new RegistryAppSettings();
        var shellIntegration = new WindowsShellIntegration(
            settings,
            executablePath);
        var fileClipboard = new WindowsFileClipboard();
        var updates = new VelopackUpdateService(settings, shellIntegration);

        return new AppServices(
            settings,
            shellIntegration,
            fileClipboard,
            updates,
            new FfmpegLocator(),
            OutputCache.CreateDefault());
    }
}
