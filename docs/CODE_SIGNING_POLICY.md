# Code signing policy

## Status

GMM is preparing an application to the SignPath Foundation free open-source code-signing program. **The application has not yet been approved, and no release is currently signed by SignPath Foundation.**

Planned attribution, to be used only after acceptance:

> Free code signing provided by SignPath.io, certificate by SignPath Foundation

## Project and signing scope

- Project: Game Metadata Manager (GMM)
- Source repository: https://github.com/chaosxplay/GameMetadataManager
- Distribution: https://github.com/chaosxplay/GameMetadataManager/releases
- License: GNU General Public License v3.0 (GPL-3.0)
- Target platform: Windows x64
- Signing scope: GMM-authored launcher and application binaries built from this repository.
- Third-party runtime and upstream components may be included in the distribution but will not be signed as if they were authored by GMM.

Only release artifacts built by the repository's GitHub Actions workflow from the public source repository may be submitted for signing. Release signing requests will require explicit manual approval. Build scripts, workflow changes, and source changes are part of the review scope.

## Team roles

This is currently maintained as a single-maintainer project.

- **Authors / committers:** [@chaosxplay](https://github.com/chaosxplay), the repository owner and current maintainer. Any future committer must be explicitly granted repository write access.
- **Reviewers:** [@chaosxplay](https://github.com/chaosxplay). Contributions from people who are not authorized committers must be reviewed before merging.
- **Approver:** [@chaosxplay](https://github.com/chaosxplay). Every release signing request must receive explicit approval before signing.

All project members participating in signing must use multi-factor authentication for GitHub and SignPath accounts.

## Build provenance and release controls

- Source code and build workflows are public in the repository linked above.
- Windows binaries are built by GitHub Actions on GitHub-hosted Windows runners.
- Only artifacts produced by the approved release workflow from the designated repository and release branch/tag may be submitted.
- Each release signing request is manually reviewed and approved.
- GMM will not submit binaries obtained from third-party downloads or built from unrelated repositories.
- SHA-256 checksum files are generated for release archives and packaged files.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

See [Privacy Policy](PRIVACY.md) for the external services used by GMM and the data involved.

## Distribution

Official Windows releases, when published, are available from:

https://github.com/chaosxplay/GameMetadataManager/releases
