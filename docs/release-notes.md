# Shrink2Post 0.2.6

This release removes location and other private details from every pasted video,
fixes videos that failed or came out wrong, and puts .NET inside the Windows
installer. The changes are listed against 0.2.4, the previous public release.

## Privacy

- Location, title, comments, other tags and chapters are removed from every
  pasted video
- A video that needs no conversion is now pasted as a cleaned copy with the same
  picture and sound, not as the original file. If a camera wrote private data
  into the picture stream itself, the video is converted instead
- File names no longer contain an ID that was the same for all videos from one
  installation

## Video

- Portrait phone video keeps its full size: a 1080x1920 clip stays 1080x1920 for
  Discord, X and Bluesky instead of shrinking to 608x1080
- Phone recordings saved with rotation metadata are treated as portrait
- Phone videos recorded in full colour range no longer fail with every preset.
  This affected some iPhone and Android videos
- HDR (PQ and HLG) video is converted to standard SDR colour instead of looking
  washed out
- Small videos that only need a format change no longer fail with "could not
  bring this video below"
- Interlaced video no longer keeps comb lines with Discord, Bluesky, Square and
  Shorts
- The frame-rate cap also applies to variable-frame-rate clips that briefly reach
  120 fps
- Bluesky: videos up to 10 minutes are accepted, matching the Bluesky app (was 3
  minutes)
- Long file names with an emoji no longer make a conversion fail

## Windows

- Setup includes .NET and no longer needs the Visual C++ runtime. It downloads
  nothing, Windows does not ask for administrator approval, and an interrupted
  .NET download can no longer make Setup fail every time
- The installer grows from about 90 MB to about 132 MB
- **Clear cache** works while an update downloads, and update downloads time out
  after 10 minutes
- Setup saves the Explorer menu setting earlier and finishes within the
  installer's time limit

Shrink2Post no longer uses a .NET 9 Desktop Runtime installed by an earlier
Setup. If no other app needs it, you can remove it from Installed apps.

## Linux

- The copied file can be pasted until something else is copied, also with sway
  and Weston
- Shrink2Post no longer crashes when libX11 is missing
- File-manager menu entries work when the install path contains `%`, `"`, `$` or
  a backtick

Windows and Linux use .NET 10, which gets fixes until November 2028. Support for
.NET 9 ended in November 2026.

## Known limits

- On Windows 11 the submenu is under **Show more options** unless Developer Mode
  is on
- X: a very short clip with a very high bitrate can fail with "did not meet the
  selected service's format requirements"
- With **Fall back to Discord's 10 MB upload limit** switched on, a video longer
  than about 5:48 that has to be converted fails with "cannot fit below the
  selected size limit". This now includes a video that would fit as it is, but
  has private data inside the picture stream. Switch the option off to use the
  normal 20 MB limit
- Interlaced video that also carries 90-degree rotation metadata still keeps its
  comb lines
- Linux: a line break in a video's file name stops **Clear cache** from working

## Code signing policy

The Windows installer in this release is unsigned. Windows will report an
unknown publisher. It is not covered by the signed-release policy. The Linux
archives are not Authenticode artifacts.

Signed Windows releases will follow the
[Code signing policy](https://github.com/komm64/shrink2post/blob/main/CODE_SIGNING_POLICY.md).

Free code signing provided by SignPath.io, certificate by SignPath Foundation.
