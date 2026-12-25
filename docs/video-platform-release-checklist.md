# Video platform release checklist

Last reviewed: 2026-12-23

Platform limits change independently of Shrink2Post. Before every public
release, open every primary source below and compare it with:

- `VideoPreset.cs`
- `VideoCompatibility.cs`
- `VideoProcessor.cs`
- the smoke tests
- Tutti's adapter constraints and platform matrix

Update the code, tests, this document, and the review date in the same commit.
Do not rely on search snippets or an older release note when the live primary
source is available.

## Current platform matrix

| Preset | Sources to re-check | Shrink2Post contract |
|---|---|---|
| Discord | [File Attachments FAQ](https://support.discord.com/hc/en-us/articles/25444343291031-File-Attachments-FAQ) | Default free/non-Nitro target is 20,000,000 bytes after Discord raised the free limit from 10 MB in August 2026. An opt-in emergency fallback targets 10,000,000 bytes for destinations still capped at 10 MB. Discord documents MOV and MP4, including H.264 video. Shrink2Post emits the conservative shared MP4/H.264 High/AAC-LC profile. Verify both available limits every release. |
| X | [Media upload best practices](https://docs.x.com/x-api/media/quickstart/best-practices), [web/Premium limits](https://help.x.com/en/using-x/x-videos) | MP4, H.264 High Profile, YUV 4:2:0, progressive scan, closed GOP, AAC-LC mono/stereo, up to 60 fps. Landscape up to 1920x1200, portrait up to 1200x1920: X documents no current portrait maximum, and 1080x1920 portrait uploads are accepted in practice. Standard target: 512,000,000 bytes and 140 seconds, from the web-help page. The API best-practices page now lists 20 minutes for default accounts and still states a `32x32`-`1280x1024` dimension range that 1080p web uploads exceed; Shrink2Post keeps following the web limits for posts made in the X app. Premium target: 16,000,000,000 bytes; Shrink2Post's separate safety limit remains 10 minutes. The older web-help table still says 40 fps; Shrink2Post intentionally follows the newer API best-practices value of 60 fps. |
| Bluesky | [Current social-app constants](https://github.com/bluesky-social/social-app/blob/main/src/lib/constants.ts) | Official client constants: 300,000,000 bytes, 10 minutes (`VIDEO_MAX_DURATION_MS`; raised from 180 seconds), and MP4/MPEG/WebM/QuickTime/GIF MIME inputs. Shrink2Post normalizes to the shared MP4 profile and caps output at 30 fps. No authoritative Bluesky frame-rate document was found; 30 fps is an empirical reliability rule and must be re-tested on bsky.app before release. |
| YouTube Shorts | [Shorts eligibility](https://support.google.com/youtube/answer/15424877?hl=en), [recommended upload encoding](https://support.google.com/youtube/answer/1722171?rd=1) | Vertical 1080x1920 MP4, at most 180 seconds. H.264 High, progressive, closed GOP, YUV 4:2:0, AAC-LC. YouTube recommends preserving the source frame rate and recognizes common rates through 60 fps, so Shrink2Post does not impose a Shorts frame-rate cap. |
| Square | [YouTube recommended upload encoding](https://support.google.com/youtube/answer/1722171?rd=1) | Generic 1080x1080 post-ready MP4. It is not tied to one service and therefore has no service-specific duration or frame-rate cap beyond Shrink2Post's 10-minute safety limit. |

## Tutti integration

Tutti already accepts image and video `File` items pasted into its popup
textarea. Shrink2Post places a Windows file-drop list on the clipboard, so the
minimal integration is:

1. Run a Shrink2Post Explorer preset.
2. Open Tutti and focus its post textarea.
3. Press Ctrl+V.
4. Confirm exactly one video preview appears with the expected filename,
   duration, and file size.
5. Run Tutti in preview mode for the selected platforms. Do not make a real
   post during a release smoke test unless that post was explicitly authorized.

Cross-project references:

- [Tutti clipboard paste handler](https://github.com/komm64/tutti/blob/main/entrypoints/popup/App.svelte)
- [Tutti media composer](https://github.com/komm64/tutti/blob/main/entrypoints/popup/components/MediaComposer.svelte)
- [Tutti platform matrix](https://github.com/komm64/tutti/blob/main/docs/platform-matrix.md)

Tutti currently has historical 60-second values in parts of its YouTube and
platform-matrix documentation. Reconcile those values with the current
three-minute Shorts source before a coordinated Shrink2Post/Tutti release.

## Release verification

- [ ] Re-open every primary source above and update `Last reviewed`.
- [ ] Run the C# smoke tests and native Explorer-command smoke test.
- [ ] Convert a 60 fps VP9/Opus WebM with the X preset; verify H.264 High,
      60 fps, yuv420p, progressive video and AAC-LC stereo audio.
- [ ] Convert the same WebM with Bluesky; verify the same profile at 30 fps.
- [ ] Verify a compatible under-limit MP4 is copied without encoding, and that
      the copy has no location or title.
- [ ] Verify default Discord output is strictly below 20,000,000 bytes and
      fallback output is strictly below 10,000,000 bytes.
- [ ] Verify Shorts rejects video over 180 seconds and produces 1080x1920.
- [ ] Run the Tutti clipboard-paste preview flow above.
- [ ] Install the exact CI artifact intended for release on a PC without .NET,
      confirm that Windows asks for no administrator approval, and re-check the
      primary and classic Explorer submenus.
- [ ] Upgrade an installed previous release with the candidate delta; verify
      the Explorer package and classic menu are restored.
- [ ] Confirm Shrink2Post has no resident process, service, scheduled task, or
      startup entry after processing and updating.
- [ ] Confirm the Setup executable has a `Valid` Authenticode signature.
- [ ] Confirm the GitHub Release is still a draft until the repository is
      public and the exact installer has passed the checks above.
