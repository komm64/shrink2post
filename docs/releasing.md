# Releasing Shrink2Post

The release workflow deliberately creates a **draft** GitHub Release. It never
publishes a release automatically.

## Candidate

1. Re-check every source and test in
   `docs/video-platform-release-checklist.md`.
2. Update `docs/release-notes.md` so its heading contains the release version.
3. Refresh `data/supporters.json`.
4. Run the `release candidate` workflow with an `x.y.z` version. It builds the
   Windows installer plus Linux x64 and ARM64 archives.
5. Download its candidate artifact and install the exact
   `Shrink2Post-win-Setup.exe` on a PC without .NET. Windows must not ask for
   administrator approval.
6. Test the Windows 11 and classic Explorer submenus, clipboard output, an
   update from the previous stable version, and uninstall.
7. Extract each Linux archive, run `./Shrink2Post --diagnostics`, and run the
   package integration test against at least one Linux archive. For changes to
   file-manager integration, also verify the affected native menu on Linux.
8. Confirm `SHA256SUMS.txt` contains the Windows installer, update packages,
   Linux archives, and source-compliance archive.

The workflow downloads the latest stable Velopack package before packing, so
later releases include a delta package. The first release has no delta.

## .NET updates

Windows and Linux packages contain their own .NET runtime, so a .NET security
fix reaches users only through a new Shrink2Post release. .NET is patched on the
second Tuesday of the month: read the
[.NET 10 release notes](https://github.com/dotnet/core/tree/main/release-notes/10.0)
and publish a new version when a fix affects Shrink2Post. CI builds with the
newest 10.0 SDK, and the build log shows the bundled version after
`Bundled .NET runtime:`. .NET 10 is supported until November 14, 2028.

## Signing gate

Once SignPath Foundation access is configured, routine Windows releases must
not be published until both the application and installer have a trusted
Authenticode signature.

Before Foundation access is approved and configured, a bootstrap release needed
to establish and demonstrate the project may be published only when it is
marked **unsigned** in its release notes and passes every other release gate.
Published assets must not be replaced later. After SignPath approval, publish a
new version containing the first signed build.

SignPath requirements are documented in
[`CODE_SIGNING_POLICY.md`](../CODE_SIGNING_POLICY.md). The GitHub Actions
integration must upload the unsigned artifact before submitting its artifact ID
to SignPath, use GitHub-hosted runners, and require manual signing approval.

### SignPath signing topology

Signing is a two-stage process because the Velopack package and installer must
contain the already-signed Shrink2Post binaries:

1. Build the publish directory and upload `Shrink2Post.exe` and
   `Shrink2PostShell.dll` as a GitHub Actions artifact.
2. Submit that artifact to SignPath and manually approve it.
3. Replace the two unsigned build outputs with the returned signed files.
4. Build the Velopack full/delta packages and installer.
5. Upload `Shrink2Post-win-Setup.exe` as a second GitHub Actions artifact,
   submit it to SignPath, and manually approve it.
6. Replace the unsigned installer, regenerate checksums, and create the draft
   GitHub Release.

The first artifact configuration must sign only `Shrink2Post.exe` and
`Shrink2PostShell.dll`. It must not sign Velopack's execution stubs, Squirrel,
FFmpeg, or ffprobe. These are upstream binaries and may be included unsigned
inside the signed Shrink2Post package.

Configure the workflow only after SignPath provides the organization ID,
project slug, signing-policy slug, artifact-configuration slugs, and API token.
Store the API token in `SIGNPATH_API_TOKEN`; use GitHub repository variables for
the non-secret IDs and slugs.

Before publishing, verify:

```powershell
Get-AuthenticodeSignature .\Shrink2Post-win-Setup.exe
```

The status must be `Valid`. Also install the candidate on a clean Windows
account and check the actual SmartScreen experience.

## Public release

1. Audit the current tree and all Git history for credentials, private files,
   generated media, and local paths.
2. Confirm the GitHub Release is still a draft.
3. Make the repository public.
4. Publish the already-tested draft Release manually.
5. Install that public Release and perform one post action. Confirm the updater
   can read the public GitHub release feed.

The order matters: end-user builds use anonymous GitHub Release access and
cannot update from a private repository.
