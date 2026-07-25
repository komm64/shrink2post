namespace Shrink2Post.Core;

internal sealed class VideoProcessResult : IDisposable
{
    private readonly IDisposable? _cacheLease;

    public VideoProcessResult(string path, IDisposable? cacheLease = null)
    {
        Path = path;
        _cacheLease = cacheLease;
    }

    public string Path { get; }

    public void Dispose() => _cacheLease?.Dispose();
}
