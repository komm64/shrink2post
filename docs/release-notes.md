# Shrink2Post 0.2.3

Discord raised its free upload limit to 20 MB, so 20 MB is now the Discord
default for everyone and 10 MB becomes an emergency fallback.

- The Discord preset targets 20 MB by default
- Existing installations move to 20 MB even if the old 20 MB option was off
- Options replaces the 20 MB opt-in with a 10 MB emergency fallback for
  destinations that still reject a 20 MB upload
- Preset names and Windows and Linux file-manager menus show the active limit
- Existing installed commands remain compatible with either limit
- Self-contained Linux x64 and ARM64 archives remain available

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
