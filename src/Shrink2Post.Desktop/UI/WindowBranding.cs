using Avalonia.Controls;
using Avalonia.Platform;

namespace Shrink2Post.Desktop.UI;

internal static class WindowBranding
{
    private static readonly Uri IconUri = new(
        "avares://Shrink2Post/Assets/shrink2post-icon.png");

    public static void ApplyIcon(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        using Stream iconStream = AssetLoader.Open(IconUri);
        window.Icon = new WindowIcon(iconStream);
    }
}
