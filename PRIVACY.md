# Privacy policy

Effective: 2026-07-25

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Video processing and clipboard data

Shrink2Post processes input videos locally with FFmpeg. It does not upload
videos, filenames, file paths, clipboard contents, settings, or usage data.
Shrink2Post has no telemetry, analytics, advertising, account system, or
background resident process.

Converted videos are stored under
`%LOCALAPPDATA%\komm64\Shrink2Post\Cache` so clipboard paste continues to work
after the conversion window closes. The user can open or clear this folder from
Options. Cache clearing refuses to delete unrecognized entries or recurse into
subdirectories.

The output file is placed on the Windows clipboard. Other applications receive
the file only when the user pastes it or otherwise gives those applications
clipboard access.

## Network requests

Shrink2Post can make these user-controlled network requests:

- **Updates:** When automatic updates are enabled and the user starts a post
  action, Shrink2Post may query the public GitHub Releases feed and download a
  newer release. It checks at most once in 24 hours and does not check while the
  application is idle.
- **Links:** The Options/About window opens GitHub, GitHub Sponsors, Ko-fi, or a
  library website only after the user clicks the corresponding link.
- **Installation prerequisites:** The installer may ask Microsoft services to
  download the .NET Desktop Runtime or Microsoft Visual C++ Runtime when a
  required runtime is not already installed.

As with any network connection, the destination service receives ordinary
connection data such as the user's IP address and request headers. Their
policies apply:

- [GitHub Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)
- [Microsoft Privacy Statement](https://privacy.microsoft.com/en-us/privacystatement)
- [Ko-fi Privacy Policy](https://more.ko-fi.com/privacy)

SignPath is used during the release build to sign Shrink2Post binaries. The
installed application does not communicate with SignPath.

## Local settings

Shrink2Post stores X Premium preference, automatic-update preference, Explorer
menu state, and the last update-check time under the current user's Windows
registry. Uninstalling Shrink2Post removes these settings but retains converted
cache videos to avoid unexpectedly deleting output files.

## Changes

Material changes to this policy will be documented in the repository and release
notes before they take effect.
