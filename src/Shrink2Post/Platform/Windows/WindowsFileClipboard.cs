using System.Collections.Specialized;
using Shrink2Post.Application;

namespace Shrink2Post.Platform.Windows;

internal sealed class WindowsFileClipboard : IFileClipboard
{
    public Task CopyFileAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var files = new StringCollection { path };
        Clipboard.SetFileDropList(files);
        return Task.CompletedTask;
    }
}
