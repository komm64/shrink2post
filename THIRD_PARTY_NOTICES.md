# Third-party notices

Shrink2Post is licensed under the MIT License. Release packages also contain
or install the following third-party components.

## FFmpeg and ffprobe

Shrink2Post release packages include the unmodified FFmpeg and ffprobe
executables from the Gyan.dev FFmpeg 8.1.2 essentials build. That build is
licensed under GNU GPL version 3 and includes GPL components such as libx264.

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

## .NET

Shrink2Post uses the .NET 9 Windows Desktop Runtime and Windows Forms.
The installer can obtain the runtime from Microsoft when it is not already
installed.

- Runtime: https://github.com/dotnet/runtime
- Windows Forms: https://github.com/dotnet/winforms
- License: MIT
