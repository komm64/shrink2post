# Shrink2Post 0.2.5

This release fixes portrait, variable-frame-rate and HDR video, and makes the
Linux and Windows desktop integration more reliable.

- Keeps portrait phone video at full size: a 1080x1920 clip stays 1080x1920
  for Discord, X and Bluesky instead of shrinking to 608x1080
- Treats phone recordings saved with rotation metadata as portrait
- Bluesky: accepts videos up to 10 minutes, matching the current Bluesky
  client limit (was 3 minutes)
- Applies the frame-rate cap to variable-frame-rate clips that briefly reach
  120 fps
- Converts HDR (PQ and HLG) video to standard SDR colour instead of posting it
  washed out
- Linux: no longer crashes when libX11 is missing, and keeps the copied file
  pasteable for up to 10 minutes when clipboard ownership cannot be observed
- Linux: file-manager menu entries work when the install path contains `%`,
  `"`, `$` or a backtick
- Windows: Clear cache works while an update downloads, and update downloads
  time out after 5 minutes
- Windows: the installer saves the Explorer menu setting earlier and finishes
  within the installer's time limit
- Self-contained Linux x64 and ARM64 archives remain available

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
