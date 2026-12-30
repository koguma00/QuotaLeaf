# Releasing Quota Leaf

The repository is source only. Never upload your working directory, personal screenshots, local session logs or settings. The sample images come from tools/Examples.cs.

## Prepare

1. Review the MIT license and copyright line, the release version in build.ps1, src/Preferences.cs and both READMEs, and the rates in src/Usage.cs. Confirm the intended public Git author identity.
2. On Windows x64 run .\build.ps1 -Test -Package. The tests use private fixture directories inside build/ and a temporary shortcut there. They do not change the Windows Startup folder.
3. Test the extracted executable on a clean Windows profile. Check missing data, startup opt-in, title visibility, both languages and overlapping taskbar icons. Check drivers and display scaling where available.
4. Commit only the public source tree. For a new repository, use an empty GitHub repository named QuotaLeaf without a generated README. Push main after reviewing the staged file list.

## Publish

The Windows workflow runs on pull requests, main pushes, version tags and manual dispatch. It has read-only repository access and uploads a build artifact. It does not create a release. Review the run and download the artifact for the commit to be released.

Create a GitHub release using the matching tag (v0.1.0 for this build). Attach the inner QuotaLeaf-v0.1.0-win-x64.zip and SHA256SUMS.txt from the same build. Use the release notes below. Check the SHA-256 with Get-FileHash before publishing. Unsigned builds can differ across compilations. Do not mix checksums from different builds.

## v0.1.0 release notes

First portable preview for Windows 11 x64. Includes a bilingual taskbar overlay, monitor selection, resource readings, a two-week chart and estimated weekly quota shares. Chat titles, alerts and startup are opt-in.

The executable is unsigned. Usage is inferred from local Codex logs. Billing, speed adjustments and other-device usage cannot be reconstructed. Windows GPU Engine fallback needs broader hardware testing. Choose Above taskbar when icons overlap.
