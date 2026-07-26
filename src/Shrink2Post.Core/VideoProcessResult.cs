namespace Shrink2Post.Core;

public sealed class VideoProcessResult : IDisposable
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
