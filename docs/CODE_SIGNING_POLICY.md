# Code signing and release verification policy

## Status

**Documentation reviewed:** 2026-12-24  
**Latest stable release at review:** [v1.3.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.3.0)

GMM uses **Sigstore keyless signing** for official Windows x64 GitHub Release archives. The signing workflow uses GitHub Actions OIDC to obtain a short-lived certificate from Fulcio and records the signing event in the Sigstore transparency log (Rekor).

Sigstore signing is separate from Windows Authenticode code signing. It provides verifiable artifact integrity, signer/workflow identity, and build provenance, but it does **not** cause Windows SmartScreen to treat GMM executables as Authenticode-signed or as having established publisher reputation.

No SignPath Foundation certificate or commercial Authenticode certificate is currently configured.

## Project and signing scope

- Project: Game Metadata Manager (GMM)
- Source repository: https://github.com/chaosxplay/GameMetadataManager
- Distribution: https://github.com/chaosxplay/GameMetadataManager/releases
- License: GNU General Public License v3.0 (GPL-3.0)
- Target platform: Windows x64
- Signed artifact: the final `GameMetadataManager-win-x64.zip` release archive.
- Additional release files: `GameMetadataManager-win-x64.zip.sha256` and `GameMetadataManager-win-x64.zip.sigstore.json`.
- Individual EXE/DLL files are not Authenticode-signed by Sigstore.

Only release archives produced by this repository's GitHub Actions workflow are signed. Signing runs for version-tag releases (`v*`) and for manually dispatched releases when a release tag is supplied. Ordinary branch builds, pull-request builds, and short-lived Actions test artifacts are not represented as signed official releases.

## Identity and trust

- GitHub Actions obtains an OIDC identity token using the workflow's `id-token: write` permission.
- Cosign uses keyless signing; no long-lived private signing key or certificate password is stored in repository secrets.
- Fulcio issues a short-lived signing certificate for the workflow identity.
- Rekor records the signing event in the public transparency log.
- The workflow verifies the generated bundle before publishing the release.

The expected certificate identity for a tag-triggered release is:

```text
https://github.com/chaosxplay/GameMetadataManager/.github/workflows/windows-build.yml@refs/tags/<RELEASE_TAG>
```

For a manually dispatched release from the `main` branch, the identity ends in `@refs/heads/main`.

## Verify a release on Windows

Install Cosign from the official [Sigstore Cosign releases](https://github.com/sigstore/cosign/releases), then download these two files from the same GitHub Release:

- `GameMetadataManager-win-x64.zip`
- `GameMetadataManager-win-x64.zip.sigstore.json`

For a release created from a version tag, run PowerShell from the download directory and replace `vX.Y.Z` with the actual release tag:

```powershell
cosign verify-blob "GameMetadataManager-win-x64.zip" `
  --bundle "GameMetadataManager-win-x64.zip.sigstore.json" `
  --certificate-identity "https://github.com/chaosxplay/GameMetadataManager/.github/workflows/windows-build.yml@refs/tags/vX.Y.Z" `
  --certificate-oidc-issuer "https://token.actions.githubusercontent.com"
```

A successful verification confirms that the archive matches the signature and that the signature is bound to the expected GitHub Actions workflow identity and Sigstore trust infrastructure. It does not mean that Windows Authenticode or SmartScreen will consider the EXE trusted.

To check the separate SHA-256 checksum:

```powershell
Get-FileHash ".\GameMetadataManager-win-x64.zip" -Algorithm SHA256
Get-Content ".\GameMetadataManager-win-x64.zip.sha256"
```

The hash printed by the first command must match the hash in the checksum file.

## Team roles and release controls

This is currently maintained as a single-maintainer project.

- **Authors / committers:** [@chaosxplay](https://github.com/chaosxplay), the repository owner and current maintainer. Any future committer must be explicitly granted repository write access.
- **Release authority:** the repository owner controls version tags and manual release dispatches.
- **Workflow scope:** only the repository's `.github/workflows/windows-build.yml` release path can request a Sigstore certificate through GitHub Actions OIDC.

Build scripts, workflow changes, and source changes are part of the public repository history. GMM will not sign binaries obtained from third-party downloads or built from unrelated repositories.

## Checksums and distribution

- The package includes `SHA256SUMS.txt` for files inside the unpacked application directory.
- Each official release also includes a SHA-256 checksum for the final ZIP archive.
- Official Windows releases are distributed at:

https://github.com/chaosxplay/GameMetadataManager/releases

## Privacy

Sigstore signing is performed only during official release workflows. The signing event publishes certificate identity and artifact-signing metadata to the public Rekor transparency log. No GMM user data, API credentials, ROM paths, or local application data are included in the signing operation.

See [Privacy Policy](PRIVACY.md) for the external services used by GMM at runtime.
