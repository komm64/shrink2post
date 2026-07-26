namespace Shrink2Post.Application;

public interface IFileClipboard
{
    Task CopyFileAsync(
        string path,
        CancellationToken cancellationToken = default);
}
