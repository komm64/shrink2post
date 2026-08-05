# Shrink2Post 0.2.2

This patch prepares Shrink2Post for Discord's larger upload limit while keeping
the current limit safe by default.

- Discord continues to target 10 MB by default
- Options now includes an opt-in 20 MB Discord upload limit
- Preset names and Windows and Linux file-manager menus show the active limit
- Existing installed commands remain compatible when switching limits
- Launching Shrink2Post now opens About with right-click usage instructions
- Removed the standalone file picker; video actions start from file-manager menus
- Windows upgrades no longer risk timing out while refreshing Explorer integration
- Self-contained Linux x64 and ARM64 archives remain available

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
