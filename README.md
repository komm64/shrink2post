# Shrink2Post

Right-click. Shrink. Paste.

<img src="assets/shrink2post-logo.png" alt="Shrink2Post logo" width="420">

**Turn any video into one that Discord, X, Bluesky or YouTube Shorts accepts,
straight from the right-click menu.** Shrink2Post compresses or converts the
file on your own PC and copies the result to the clipboard, ready to paste
into a post. Nothing is uploaded. Free and open source.

[![Download for Windows](https://img.shields.io/badge/Download-Windows_10%2F11-0078D4?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/komm64/shrink2post/releases/download/v0.2.4/Shrink2Post-win-Setup.exe)
[![Download for Linux x64](https://img.shields.io/badge/Download-Linux_x64-FCC624?style=for-the-badge&logo=linux&logoColor=black)](https://github.com/komm64/shrink2post/releases/download/v0.2.4/Shrink2Post-0.2.4-linux-x64.tar.gz)
[![Download for Linux ARM64](https://img.shields.io/badge/Download-Linux_ARM64-FCC624?style=for-the-badge&logo=linux&logoColor=black)](https://github.com/komm64/shrink2post/releases/download/v0.2.4/Shrink2Post-0.2.4-linux-arm64.tar.gz)

Windows 10/11 and Linux (x64, ARM64). Per-user install, no administrator
access needed.

<!-- A short GIF here (right-click a video, pick Discord, paste into a chat)
     would show the whole idea in a few seconds. -->

## How it works

1. Right-click a video in File Explorer or your Linux file manager.
2. Pick where it is going: **Discord**, **X**, **Bluesky**, **Square** or
   **Shorts**.
3. Paste. The finished file is already on the clipboard.

If the video already fits the size and format limits, Shrink2Post copies the
original without re-encoding it.

## Presets

| Preset | What you get |
|---|---|
| Discord | Under 20 MB by default (10 MB fallback for servers still capped at 10 MB) |
| X | Up to 512 MB and 2:20 for standard accounts, or Premium limits; converts formats X rejects, such as WebM |
| Bluesky | Up to 300 MB and 10:00, at most 30 fps |
| Square | 1080 × 1080 with a blurred background, nothing cropped |
| Shorts | 1080 × 1920 vertical with a blurred background, up to 3:00 |

Inputs can be up to 10 minutes long; longer videos are rejected before encoding.

Portrait phone video keeps its full resolution, and HDR clips are converted to
normal SDR colour so they don't look washed out.

## Why Shrink2Post

- **Local and private:** videos never leave your machine. See the
  [privacy policy](PRIVACY.md).
- **Fast:** uses NVENC, Quick Sync or AMF hardware encoding when available,
  with an x264 fallback.
- **Out of the way:** no tray icon, service or startup entry. Updates are
  checked only after you use it, at most once a day.
- **Fits the menu you already use:** a native Windows 11 Explorer submenu with
  Windows 10 and classic-menu support, and submenus for Dolphin, Thunar,
  PCManFM, Nautilus, Nemo, Caja and Pantheon Files on Linux.

## Install

### Windows

Run `Shrink2Post-win-Setup.exe`. Installation is per user, does not require
administrator access, and adds the Shrink2Post submenu to File Explorer.
Current builds are not code-signed yet, so Windows may warn about an unknown
publisher the first time.

### Linux

Choose the archive matching the machine:

- **x64** for ordinary Intel/AMD 64-bit Linux PCs.
- **ARM64** for AArch64 machines such as ARM cloud instances and ARM Linux
  desktops.

Extract the archive, then install Shrink2Post and its per-user file-manager
integration:

```sh
tar -xzf Shrink2Post-0.2.4-linux-*.tar.gz
cd Shrink2Post
./install-local.sh
```

FFmpeg and standard desktop libraries must be installed separately. Detailed
Debian/Ubuntu and Fedora commands are included in `README-LINUX.md` inside the
archive. The Linux build is self-contained and does not require a separate .NET
installation.

Linux integrations cover Dolphin/Krusader, Thunar, PCManFM/PCManFM-Qt,
Nautilus, Nemo, Caja, and Pantheon Files. Other desktop sessions receive a
generic **Open With > Shrink2Post** fallback. Reapply shell integration from
Options after changing desktop environments.

macOS is not released yet; the portable core and desktop architecture are
prepared for a future port.

Shrink2Post has no tray process, service, scheduled task, or startup entry. On a
minimal Linux session without a clipboard manager, a completed quick action
stays hidden only while it owns the copied file selection and exits when the
clipboard is replaced or the session ends. If automatic updates are enabled,
selecting a Windows post action may start one asynchronous GitHub Release check.
A downloaded update is applied after Shrink2Post exits.

## System changes and uninstall

Shrink2Post is installed per user under `%LOCALAPPDATA%\Shrink2Post`. It adds a
Start menu shortcut, per-user settings, and Explorer context-menu registrations.
On Windows 11 it also registers a sparse application package for the primary
Explorer menu. These changes are shown by the installer before installation.

Uninstall from **Windows Settings > Apps > Installed apps > Shrink2Post >
Uninstall**. The uninstaller removes the application, shortcut, Explorer
registrations, sparse package registration, and Shrink2Post's per-user settings.
Converted videos in `%LOCALAPPDATA%\komm64\Shrink2Post\Cache` are retained so an
uninstall cannot unexpectedly delete output files. Clear them from Options
before uninstalling if they are no longer needed.

## Privacy

Videos are processed locally and are never uploaded by Shrink2Post. The complete
network behavior and relevant third-party policies are documented in the
[privacy policy](PRIVACY.md).

## Code signing policy

Signed Windows releases follow the
[Code signing policy](CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.

An asset is covered by this policy only when Windows reports a valid
Authenticode signature. A release explicitly marked as unsigned is not covered
by the policy.

## Development

### Requirements

- Windows 10 or later
- [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)
- `ffmpeg.exe` and `ffprobe.exe`

FFmpeg is not committed to this repository. During development, binaries placed in
the repository's `tools` directory are copied beside the build output automatically.

Shrink2Post looks for FFmpeg in this order:

1. The path in `SHRINK2POST_FFMPEG`
2. Next to `Shrink2Post.exe`
3. In a `tools` directory next to the executable
4. On `PATH`

### Build and run

```powershell
dotnet build .\src\Shrink2Post\Shrink2Post.csproj
dotnet run --project .\src\Shrink2Post\Shrink2Post.csproj
```

### Architecture

- `src/Shrink2Post.Core` targets plain `net9.0` and contains video probing,
  compatibility checks, encoding plans, FFmpeg processing, and output-cache
  safety. It has no desktop-framework or OS-specific package dependency.
- `src/Shrink2Post.Application` targets plain `net9.0` and defines the settings,
  file-clipboard, shell-integration, and update-service contracts used by a UI
  host.
- `src/Shrink2Post` is the Windows host. It contains WinForms plus the Windows
  registry, clipboard, Explorer, and Velopack implementations.
- `src/Shrink2Post.Desktop` is the Avalonia host used by Linux and designed to
  remain reusable for a future macOS build.

Core smoke tests also target plain `net9.0` and run on both Windows and Linux:

```powershell
dotnet run --project .\tests\Shrink2Post.SmokeTests\Shrink2Post.SmokeTests.csproj
```

Use **Add Explorer menu** in a development build to register the command for the
current user. Right-click a video, select **Shrink2Post** in the primary Windows
11 context menu, and choose a preset from its submenu. Processing starts
immediately and the resulting file is copied to the clipboard. A compatible
classic submenu remains available under **Show more options** and on Windows 10.
The submenu also provides **Options…** after a separator. Launching Shrink2Post
normally opens About with these right-click instructions; video selection and
processing start from the file-manager menu rather than a standalone picker.
On Windows, Options and About share the same tabbed window.

Development builds register the Windows 11 integration as a loose sparse
package. Release builds package the same extension with Velopack. See
[the release procedure](docs/releasing.md) for packaging, signing, and public
release gates.

Before release, review the live platform sources and run
[the video platform checklist](docs/video-platform-release-checklist.md).

The About window displays the same supporter snapshot and ordering used by
pixtube's `k64_supporters` integration. Refresh `data/supporters.json` from the
authoritative `k64-supporters` repository before releases.

### Building Linux archives

Linux uses the cross-platform Avalonia desktop host. Create self-contained x64
and ARM64 archives with:

```powershell
.\packaging\Build-LinuxRelease.ps1 -Version 0.2.4
```

Artifacts are written below `artifacts/linux-<version>`. The archive's
`README-LINUX.md` lists the required FFmpeg and desktop-library packages. Run
`./Shrink2Post --diagnostics` on the target machine before opening the GUI.
`./install-local.sh` installs the app and per-user right-click integrations. No
file manager is stopped or restarted by the installer.

## License

Shrink2Post is available under the [MIT License](LICENSE). The bundled FFmpeg
build is GPLv3 software; see [third-party notices](THIRD_PARTY_NOTICES.md) and
the FFmpeg source archive attached to each GitHub Release.
