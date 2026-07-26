# Code signing policy

Free code signing provided by SignPath.io, certificate by SignPath Foundation.

- [SignPath.io](https://signpath.io/)
- [SignPath Foundation](https://signpath.org/)

## Scope

This policy covers official Shrink2Post Windows release artifacts produced from
the [`komm64/shrink2post`](https://github.com/komm64/shrink2post) repository by
the repository's GitHub Actions release workflow.

The release packages include unmodified upstream FFmpeg and ffprobe binaries.
Those upstream binaries are not signed with the Shrink2Post signing policy.
Only Shrink2Post release artifacts and binaries built by this project are
submitted for signing.

All signed binaries use `Shrink2Post` as the product name. Their product version
must equal the release version supplied to the build.

## Team roles

- **Author and committer:** [komm64](https://github.com/komm64)
- **Reviewer:** [komm64](https://github.com/komm64). Every contribution from a
  person without direct commit access must be reviewed before merge.
- **Approver:** [komm64](https://github.com/komm64). Every signing request
  requires a separate manual approval; the build cannot approve itself.

All people assigned to these roles must use multi-factor authentication for
both GitHub and SignPath.

## Build and approval

Official release binaries are built on GitHub-hosted runners. The unsigned
artifact is uploaded to GitHub Actions before it is submitted to SignPath so
that SignPath can verify its origin. Once Foundation access is configured, the
SignPath API token is stored as a GitHub Actions secret and is not available to
pull-request code.

A signing request may be approved only after the source revision, build result,
release version, checksums, dependency notices, and requested artifact have been
reviewed. Published release assets are never silently replaced; a corrected
binary uses a new release version.

## Privacy

See the [Shrink2Post privacy policy](PRIVACY.md).

## Verification

Users can inspect the Authenticode signature in Windows file properties or run:

```powershell
Get-AuthenticodeSignature .\Shrink2Post-win-Setup.exe
```

Official signed assets must report `Valid` and identify SignPath Foundation as
the certificate subject. Assets explicitly marked as unsigned are not covered
by this policy.
