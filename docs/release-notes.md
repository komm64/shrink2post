# Shrink2Post 0.2.1

This patch makes size targeting more efficient and Windows updates more
reliable.

- Size-capped presets now target 94% of the limit on the first pass
- An oversize result is recalculated from its measured size with 5% retry
  headroom
- Automatic Windows updates are scheduled as soon as the download finishes,
  even when the main window stays open
- Failed update checks can retry instead of being suppressed for a day
- About now includes a manual **Check for updates** button
- Self-contained Linux x64 and ARM64 archives remain available

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
