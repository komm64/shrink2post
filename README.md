# Shrink2Post

Right-click. Shrink. Paste.

<img src="assets/shrink2post-logo.png" alt="Shrink2Post logo" width="420">

Shrink2Post is a small Windows utility for making videos ready to post. It processes videos locally and copies the resulting file to the clipboard; it never uploads anything.

## Features

- Discord preset targeting a file size below 10 MB
- X preset using standard or Premium limits and converting unsupported formats
- Bluesky preset targeting 300 MB, 3 minutes, and at most 30 fps
- Square 1:1 output with a blurred background
- Vertical 9:16 Shorts output with a blurred background and 3-minute limit
- One-click Windows Explorer action: compress below 10 MB and copy
- Native Windows 11 submenu in the primary context menu
- Local processing through FFmpeg
- Automatic NVENC, Quick Sync, or AMF acceleration with an x264 fallback
- A 10-minute input limit checked before encoding
- Original-file clipboard copy only when both size and format are compatible
- Shared MP4/H.264/AAC compatibility checks across every preset
- Tabbed Options/About window for X Premium limits, supporter credits, donation
  links, and library notices
- Dedicated per-user output cache with Open and Clear controls in Options
- Automatic updates checked only after a post action, at most once per day

## Install

Download `Shrink2Post-win-Setup.exe` from
[GitHub Releases](https://github.com/komm64/shrink2post/releases). The installer
adds the Explorer submenu for the current Windows user; administrator access is
not required.

Shrink2Post does not run in the background. There is no tray process, service,
scheduled task, or startup entry. If automatic updates are enabled, selecting a
post action may start one asynchronous GitHub Release check. A downloaded update
is applied after Shrink2Post exits.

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

Use **Add Explorer menu** in a development build to register the command for the
current user. Right-click a video, select **Shrink2Post** in the primary Windows
11 context menu, and choose a preset from its submenu. Processing starts
immediately and the resulting file is copied to the clipboard. A compatible
classic submenu remains available under **Show more options** and on Windows 10.
The submenu also provides **Options…** after a separator; About remains available
from Options and the main window. Options and About open the same tabbed window
at the relevant tab.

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
