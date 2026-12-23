using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using System.Runtime.InteropServices;
using Shrink2Post.Application;

namespace Shrink2Post.Desktop.Platform;

internal sealed class AvaloniaFileClipboard : IFileClipboard
{
    // When X11 cannot report who owns the clipboard (native Wayland backend,
    // or no libX11 at all), keep the hidden process alive for a bounded time
    // so the copied file can still be pasted.
    private static readonly TimeSpan UnobservableOwnerRetention =
        TimeSpan.FromMinutes(10);
    private readonly TopLevel _topLevel;
    private IntPtr _clipboardOwner;
    private bool _ownershipUnobservable;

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
        if (!OperatingSystem.IsLinux())
        {
            CanPersistAfterExit = true;
            _clipboardOwner = IntPtr.Zero;
            _ownershipUnobservable = false;
            return;
        }

        CanPersistAfterExit = LinuxClipboardManagerIsAvailable();
        _clipboardOwner = GetSelectionOwner("CLIPBOARD");
        _ownershipUnobservable = !CanPersistAfterExit
            && _clipboardOwner == IntPtr.Zero;
    }

    public async Task WaitForOwnershipLostAsync(
        CancellationToken cancellationToken)
    {
        if (_ownershipUnobservable)
        {
            await Task.Delay(UnobservableOwnerRetention, cancellationToken);
            return;
        }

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
        try
        {
            return GetX11SelectionOwner(selectionName);
        }
        catch (DllNotFoundException)
        {
            // Pure Wayland systems may not ship libX11; the file is already
            // on the Wayland clipboard, so treat ownership as unobservable.
            return IntPtr.Zero;
        }
        catch (EntryPointNotFoundException)
        {
            return IntPtr.Zero;
        }
    }

    private static IntPtr GetX11SelectionOwner(string selectionName)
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
