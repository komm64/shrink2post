# Releasing Shrink2Post

The release workflow deliberately creates a **draft** GitHub Release. It never
publishes a release automatically.

## Candidate

1. Re-check every source and test in
   `docs/video-platform-release-checklist.md`.
2. Update `docs/release-notes.md` so its heading contains the release version.
3. Refresh `data/supporters.json`.
4. Run the `release candidate` workflow with an `x.y.z` version.
5. Download its candidate artifact and install the exact
   `Shrink2Post-win-Setup.exe`.
6. Test the Windows 11 and classic Explorer submenus, clipboard output, an
   update from the previous stable version, and uninstall.

The workflow downloads the latest stable Velopack package before packing, so
later releases include a delta package. The first release has no delta.

## Signing gate

Do not publish a Windows installer until both the application and installer
have a trusted Authenticode signature. Velopack accepts signing configuration
through its `VPK_SIGN_PARAMS`, `VPK_SIGN_TEMPLATE`, or
`VPK_AZURE_TRUSTED_SIGN_FILE` environment variables.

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
