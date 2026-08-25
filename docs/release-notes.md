# Shrink2Post 0.2.4

This release makes the Windows Explorer menu more reliable and makes its
installation state clear while Windows updates the extension.

- Prevents slow work in Explorer's menu-building process, avoiding menu hangs
  and disappearing commands
- Keeps the classic right-click fallback available if Windows package
  registration is delayed or fails
- Shows an indeterminate progress indicator while adding or removing the
  Explorer menu and allows up to two minutes for Windows to finish
- Limits the modern Windows 11 menu registration to supported video formats
- Launches Shrink2Post from Explorer without waiting for the app process
- Fixes clipped text and scrolling across the Windows options and processing
  windows
- Adds WMV to the supported Windows Explorer menu formats
- Self-contained Linux x64 and ARM64 archives remain available

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
