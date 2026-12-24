# Shrink2Post

Right-click. Shrink. Paste.

<img src="assets/shrink2post-logo.png" alt="Shrink2Post logo" width="420">

Shrink2Post is a small Windows and Linux utility for making videos ready to
post. Choose a target from the video right-click menu and Shrink2Post
compresses or converts the file locally, then copies the result to the
clipboard. Nothing is uploaded.

## Features

- Discord preset targeting 20 MB by default, with a 10 MB emergency fallback
- X preset using standard or Premium limits and converting unsupported formats
- Bluesky preset targeting 300 MB, 10 minutes, and at most 30 fps
- Square 1:1 output with a blurred background
- Vertical 9:16 Shorts output with a blurred background and 3-minute limit
- One-click right-click actions: choose a target, process, and copy
- Explorer submenu on Windows 10 and 11. On Windows 11 it is under **Show more
  options**; see [Windows 11 menu](#windows-11-menu) for the primary menu
- Linux video right-click submenus for Dolphin, Thunar, PCManFM, Nautilus,
  Nemo, Caja, and Pantheon Files, with script and conditional Open With
  fallbacks for other file managers
- Local processing through FFmpeg
- Automatic NVENC, Quick Sync, or AMF acceleration with an x264 fallback
- A 10-minute input limit checked before encoding
- Original-file clipboard copy only when both size and format are compatible
- Shared MP4/H.264/AAC compatibility checks across every preset
- Tabbed Options/About window for Discord and X upload limits, supporter
  credits, donation links, and library notices
- Dedicated per-user output cache with Open and Clear controls in Options
- Automatic updates checked only after a post action, at most once per day,
  plus a manual check button in Windows About

## Install

[![Download for Windows](https://img.shields.io/badge/Download-Windows_10%2F11-0078D4?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/komm64/shrink2post/releases/latest/download/Shrink2Post-win-Setup.exe)
[![Linux downloads](https://img.shields.io/badge/Linux-x64%20%2F%20ARM64-FCC624?style=for-the-badge&logo=linux&logoColor=black)](https://github.com/komm64/shrink2post/releases/latest)

### Windows

Run `Shrink2Post-win-Setup.exe`. It installs Shrink2Post for the current user
and adds the Shrink2Post submenu to File Explorer.

Shrink2Post itself does not need administrator access. It does need the .NET 9
Desktop Runtime and the Visual C++ 2015-2022 Redistributable (x64). If either is
missing, Setup offers to download it from Microsoft and install it for the whole
PC, and Windows asks for administrator approval for that step.

#### Windows 11 menu

Right-click a video and choose **Show more options** (or press Shift+F10) to find
**Shrink2Post**. The primary Windows 11 menu accepts only signed extensions unless
Developer Mode is on, and current builds are not signed yet. With Developer Mode
on during installation, Shrink2Post appears in the primary menu too.

### Linux

Under **Assets** on the latest release page, choose the archive matching your machine:

- **x64** for ordinary Intel/AMD 64-bit Linux PCs.
- **ARM64** for AArch64 machines such as ARM cloud instances and ARM Linux
  desktops.

Extract the archive, then install Shrink2Post and its per-user file-manager
integration:

```sh
tar -xzf Shrink2Post-*-linux-*.tar.gz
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

### Building Linux archives

Linux uses the cross-platform Avalonia desktop host. Create self-contained x64
and ARM64 archives with:

```powershell
.\packaging\Build-LinuxRelease.ps1 -Version 0.2.5
```

Artifacts are written below `artifacts/linux-<version>`. The archive's
`README-LINUX.md` lists the required FFmpeg and desktop-library packages. Run
`./Shrink2Post --diagnostics` on the target machine before opening the GUI.
`./install-local.sh` installs the app and per-user right-click integrations. No
file manager is stopped or restarted by the installer.

## System changes and uninstall

Shrink2Post is installed per user under `%LOCALAPPDATA%\Shrink2Post`. It adds a
Start menu shortcut, per-user settings, and Explorer context-menu registrations.
On Windows 11 it also tries to register a sparse application package for the
primary Explorer menu, which succeeds only as described in
[Windows 11 menu](#windows-11-menu). Setup starts without a confirmation page.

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

## Development requirements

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

## Development

```powershell
dotnet build .\src\Shrink2Post\Shrink2Post.csproj
dotnet run --project .\src\Shrink2Post\Shrink2Post.csproj
```

## Architecture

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
11 context menu (needs Developer Mode), and choose a preset from its submenu.
Processing starts immediately and the resulting file is copied to the clipboard.
A compatible classic submenu remains available under **Show more options** and on
Windows 10.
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

## License

Shrink2Post is available under the [MIT License](LICENSE). The bundled FFmpeg
build is GPLv3 software; see [third-party notices](THIRD_PARTY_NOTICES.md) and
the FFmpeg source archive attached to each GitHub Release.
