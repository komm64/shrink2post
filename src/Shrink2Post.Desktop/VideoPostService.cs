using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Desktop;

internal sealed class VideoPostService
{
    private readonly IFileClipboard _fileClipboard;
    private readonly VideoProcessor _processor;

    public VideoPostService(
        OutputCache outputCache,
        IFileClipboard fileClipboard)
    {
        ArgumentNullException.ThrowIfNull(outputCache);
        ArgumentNullException.ThrowIfNull(fileClipboard);

        _fileClipboard = fileClipboard;
        _processor = new VideoProcessor(
            new FfmpegLocator(),
            outputCache);
    }

    public event Action<string>
        StatusChanged
    {
        add => _processor.StatusChanged += value;
        remove => _processor.StatusChanged -= value;
    }

    public async Task<VideoPostResult> ProcessAndCopyAsync(
        string inputPath,
        VideoPreset preset,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(preset);

        using VideoProcessResult result = await _processor.ProcessAsync(
            inputPath,
            preset,
            cancellationToken);
        await _fileClipboard.CopyFileAsync(
            result.Path,
            cancellationToken);

        return new VideoPostResult(
            new FileInfo(result.Path).Length);
    }
}

internal sealed record VideoPostResult(long OutputBytes);
