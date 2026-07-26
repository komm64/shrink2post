# Shrink2Post 0.2.0

Shrink2Post now supports Linux alongside Windows.

- Self-contained Linux x64 and ARM64 builds
- Native video right-click integration for Dolphin/Krusader, Thunar,
  PCManFM/PCManFM-Qt, Nautilus, Nemo, Caja, and Pantheon Files
- Script and conditional Open With fallbacks for other Linux file managers
- The same Discord, X, Bluesky, Square, and Shorts actions on both platforms
- One-click processing followed by a file clipboard copy
- Portable processing core separated from the Windows and Linux interfaces
- Atomic Linux updates that also work while a clipboard-owning quick action is
  still running
- Existing Windows 10/11 Explorer integration and automatic updates retained

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
