# Code Signing & Release Verification Policy

## Current Release Verification Status

- **Authenticode Code Signing**: **Not yet active** — published release binaries are currently unsigned. An OSS certificate application (e.g., [SignPath Foundation](https://signpath.org/)) is deferred until the project establishes broader community adoption, or a dedicated publisher certificate is provisioned.
- **Active Integrity Controls**:
  - **Reproducible Tag Builds**: Official releases are compiled from version-controlled source on GitHub Actions (`.github/workflows/ci.yml`) triggered by release tags (`v*`).
  - **SHA-256 Verification**: Every release publishes `SHA256SUMS.txt`; `AutoUpdater` enforces fail-closed SHA-256 verification before extracting or applying updates (plus Authenticode signer continuity once signed builds ship).
  - **SLSA Build Provenance Attestation**: Public tag releases attach GitHub Build Provenance Attestations, verifiable with `gh attestation verify AIUsageWatcher.exe --owner silvkn1`.

## Source Repository & Trusted Builds

- **Repository**: `https://github.com/silvkn1/ai-usage-watcher`
- **Build System**: GitHub Actions ([`.github/workflows/ci.yml`](.github/workflows/ci.yml))
- Only binaries compiled directly from version-controlled source on GitHub Actions from tagged releases (`v*`) are published on GitHub Releases with `SHA256SUMS.txt` and SLSA provenance attestations (and ready for Authenticode signing via `SIGNPATH_ENABLED=true` once a certificate is provisioned). Locally built binaries are never published as official releases.

## Team Roles

- **Authors / Maintainers**: `silvkn1`
- **Reviewers**: `silvkn1`
- **Approvers**: `silvkn1`

Pull requests and release tags are reviewed by the project maintainer prior to release publishing.

## Privacy Policy

AI Usage Watcher runs locally on the user's machine and includes no analytics, crash telemetry, or tracking servers operated by the author.

- Local usage metrics are read directly from local configuration/session files (Claude Code / OpenCode).
- Optional external requests (such as Claude usage API sync, user-configured Discord/Slack webhooks, or GitHub release update checks) are sent directly to the respective third-party endpoint only when explicitly configured or triggered by the user.
- For additional details on local data handling, see [`README.md`](README.md).
