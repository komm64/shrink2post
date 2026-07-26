using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using System.Runtime.InteropServices;
using Shrink2Post.Application;

namespace Shrink2Post.Desktop.Platform;

internal sealed class AvaloniaFileClipboard : IFileClipboard
{
    private readonly TopLevel _topLevel;
    private IntPtr _clipboardOwner;

    public bool CanPersistAfterExit { get; private set; } = true;

    public AvaloniaFileClipboard(TopLevel topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        _topLevel = topLevel;
    }

    public async Task CopyFileAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();

        IStorageFile? file = await _topLevel
            .StorageProvider
            .TryGetFileFromPathAsync(Path.GetFullPath(path));
        if (file is null)
        {
            throw new FileNotFoundException(
                "The converted video could not be opened for clipboard copying.",
                path);
        }

        cancellationToken.ThrowIfCancellationRequested();
        IClipboard clipboard = _topLevel.Clipboard
            ?? throw new InvalidOperationException(
                "The desktop clipboard is unavailable.");
        await clipboard.SetFileAsync(file);
        await clipboard.FlushAsync();
        CanPersistAfterExit = !OperatingSystem.IsLinux()
            || LinuxClipboardManagerIsAvailable();
        _clipboardOwner = OperatingSystem.IsLinux()
            ? GetSelectionOwner("CLIPBOARD")
            : IntPtr.Zero;
    }

    public async Task WaitForOwnershipLostAsync(
        CancellationToken cancellationToken)
    {
        while (_clipboardOwner != IntPtr.Zero
               && GetSelectionOwner("CLIPBOARD") == _clipboardOwner)
        {
            await Task.Delay(500, cancellationToken);
        }
    }

    private static bool LinuxClipboardManagerIsAvailable()
    {
        return GetSelectionOwner("CLIPBOARD_MANAGER") != IntPtr.Zero;
    }

    private static IntPtr GetSelectionOwner(string selectionName)
    {
        IntPtr display = XOpenDisplay(IntPtr.Zero);
        if (display == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        try
        {
            IntPtr selection = XInternAtom(
                display,
                selectionName,
                onlyIfExists: true);
            return selection == IntPtr.Zero
                ? IntPtr.Zero
                : XGetSelectionOwner(display, selection);
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    [DllImport("libX11.so.6")]
    private static extern IntPtr XOpenDisplay(IntPtr displayName);

    [DllImport("libX11.so.6")]
    private static extern IntPtr XInternAtom(
        IntPtr display,
        string atomName,
        [MarshalAs(UnmanagedType.Bool)] bool onlyIfExists);

    [DllImport("libX11.so.6")]
    private static extern IntPtr XGetSelectionOwner(
        IntPtr display,
        IntPtr selection);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(IntPtr display);
}
