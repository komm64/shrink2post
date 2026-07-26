# Third-party notices

Shrink2Post is licensed under the MIT License. Release packages also contain
or install the following third-party components.

## FFmpeg and ffprobe

Shrink2Post Windows release packages include the unmodified FFmpeg and ffprobe
executables from the Gyan.dev FFmpeg 8.1.2 essentials build. That build is
licensed under GNU GPL version 3 and includes GPL components such as libx264.
Linux archives do not bundle FFmpeg; they use the FFmpeg installation supplied
by the user or Linux distribution.

- Project: https://ffmpeg.org/
- Windows build: https://www.gyan.dev/ffmpeg/builds/
- Exact FFmpeg source commit:
  https://github.com/FFmpeg/FFmpeg/commit/38b88335f99e76ed89ff3c93f877fdefce736c13

The original build README, complete configuration, and GPLv3 license are
installed under `licenses/ffmpeg`. A source archive for the exact FFmpeg
commit is attached to each Shrink2Post GitHub Release.

## Velopack

Velopack provides the Windows installer and automatic update framework.

- Project: https://github.com/velopack/velopack
- Version: 1.2.0
- License: MIT

## Avalonia

Avalonia provides the Linux desktop user interface.

- Project: https://github.com/AvaloniaUI/Avalonia
- Version: 12.1.0
- License: MIT

## .NET

Shrink2Post uses .NET 9. Windows packages use the Windows Desktop Runtime and
Windows Forms; the installer can obtain that runtime when it is not already
installed. Linux archives contain the self-contained .NET runtime.

- Runtime: https://github.com/dotnet/runtime
- Windows Forms: https://github.com/dotnet/winforms
- License: MIT
