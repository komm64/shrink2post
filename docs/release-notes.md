# Shrink2Post 0.2.6

This release puts .NET inside the Windows installer, so Setup has nothing left
to download.

- Windows: Setup includes .NET and no longer needs the Visual C++ runtime.
  Windows does not ask for administrator approval, and an interrupted .NET
  download can no longer make Setup fail every time
- Windows: the installer grows from about 90 MB to about 132 MB
- Windows: update downloads now time out after 10 minutes instead of 5
- Phone videos recorded in full colour range no longer fail with every preset.
  This affected some iPhone and Android videos
- Small videos that only need a format change no longer fail with "could not
  bring this video below"
- Location, title, other tags and chapters are removed from every pasted video
- Windows and Linux use .NET 10, which gets fixes until November 2028. Support
  for .NET 9 ended in November 2026
- Linux: with sway or Weston, the copied file can now be pasted until something
  else is copied. Before, it was lost about a second after processing

Shrink2Post no longer uses a .NET 9 Desktop Runtime installed by an earlier
Setup. If no other app needs it, you can remove it from Installed apps.

## Known limits

- On Windows 11 the submenu is under **Show more options** unless Developer Mode
  is on

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
