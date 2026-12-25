# Privacy policy

Effective: 2026-07-25

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Video processing and clipboard data

Shrink2Post processes input videos locally with FFmpeg. It does not upload
videos, filenames, file paths, clipboard contents, settings, or usage data.
Shrink2Post has no telemetry, analytics, advertising, account system, or
continuously resident process. In a minimal Linux session without a system
clipboard manager, a completed quick-action process stays hidden only while it
owns the copied file selection. It exits when another application replaces the
clipboard contents or the session ends.

Converted videos are stored in Shrink2Post's dedicated platform application-data
cache so clipboard paste continues to work after the conversion window closes.
On Windows this is normally
`%LOCALAPPDATA%\komm64\Shrink2Post\Cache`; on Linux it is normally
`~/.local/share/komm64/Shrink2Post/Cache`. The user can open or clear this folder
from Options. Cache clearing refuses to delete unrecognized entries or recurse
into subdirectories.

Every output video, even one that needs no conversion, is a new file without the
source's location, title, other tags, and chapters. Its name carries no ID of the
installation.

The output file is placed on the system clipboard. Other applications receive
the file only when the user pastes it or otherwise gives those applications
clipboard access.

## Network requests

Shrink2Post can make these user-controlled network requests:

- **Windows updates:** On Windows, when automatic updates are enabled and the
  user starts a post action, Shrink2Post may query the public GitHub Releases
  feed and download a newer release. It checks at most once in 24 hours and does
  not check while the application is idle. The user can also request a check
  directly from the About tab; manual checks ignore the automatic-check
  interval. Linux builds do not currently perform automatic update checks.
- **Links:** The Options/About window opens GitHub, GitHub Sponsors, Ko-fi, or a
  library website only after the user clicks the corresponding link.
- **Installation prerequisites:** Setup for version 0.2.5 and earlier may ask
  Microsoft services to download the .NET Desktop Runtime or Microsoft Visual
  C++ Runtime when it is not already installed. Later versions include what they
  need and make no such request.

As with any network connection, the destination service receives ordinary
connection data such as the user's IP address and request headers. Their
policies apply:

- [GitHub Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)
- [Microsoft Privacy Statement](https://privacy.microsoft.com/en-us/privacystatement)
- [Ko-fi Privacy Policy](https://more.ko-fi.com/privacy)

SignPath is used during the release build to sign Shrink2Post binaries. The
installed application does not communicate with SignPath.

## Local settings

On Windows, Shrink2Post stores X Premium preference, automatic-update
preference, Explorer menu state, and the last update-check time under the
current user's registry. On Linux, settings are stored in
`~/.config/komm64/Shrink2Post/settings.json` by default. Removing settings does
not delete converted cache videos.

## Changes

Material changes to this policy will be documented in the repository and release
notes before they take effect.
