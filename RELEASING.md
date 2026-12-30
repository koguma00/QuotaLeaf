# Releasing Quota Leaf

The repository is source only. Never upload your working directory, personal screenshots, local session logs or settings. The sample images come from tools/Examples.cs.

## Prepare

1. Review the MIT license and copyright line, the release version in build.ps1, src/Preferences.cs and both READMEs, and the rates in src/Usage.cs. Confirm the intended public Git author identity.
2. On Windows x64 in PowerShell 7 run .\build.ps1 -Test -Package. The tests use private fixture directories inside build/ and a temporary shortcut there. They do not change the Windows Startup folder.
3. Test the extracted executable on a clean Windows profile. Check missing data, startup opt-in, title visibility, both languages and overlapping taskbar icons. Check drivers and display scaling where available.
4. Commit only the public source tree. For a new repository, use an empty GitHub repository named QuotaLeaf without a generated README. Push main after reviewing the staged file list.

## Publish

The Windows workflow runs on pull requests, main pushes, version tags and manual dispatch. It has read-only repository access and uploads a build artifact. It does not create a release. Review the run and download the artifact for the commit to be released.

Create a GitHub release using the matching tag (v0.2.0 for this build). Attach the inner QuotaLeaf-v0.2.0-win-x64.zip and SHA256SUMS.txt from the same build. Use the release notes below. Check the SHA-256 with Get-FileHash before publishing. Unsigned builds can differ across compilations. Do not mix checksums from different builds.

## Quota Leaf v0.2.0 · Connected Mode

[Download for Windows x64](https://github.com/koguma00/QuotaLeaf/releases/download/v0.2.0/QuotaLeaf-v0.2.0-win-x64.zip) · [SHA-256](https://github.com/koguma00/QuotaLeaf/releases/download/v0.2.0/SHA256SUMS.txt)

Right-click the widget or tray icon and choose **Connected Mode** to use your existing Codex sign-in. Local mode remains the default. No API key is needed.

- Check account limits, reset times, daily tokens and activity totals about every two minutes. Press **F5** to refresh.
- If a read fails, the app falls back to local records. Blue bars show local figures for dates missing from the account summary.
- Chat-level percentages remain estimates. Mismatched weekly reset windows suppress them.

**Upgrade** — Quit v0.1.0, extract the ZIP and replace QuotaLeaf.exe in the same folder. Requires Windows 11 x64 and .NET Framework 4.8. Connected Mode requires the packaged Codex Windows app in its standard location. This executable is unsigned.

### 한국어

기존 앱을 종료하고 같은 위치에 새 실행 파일을 덮어쓰세요. 위젯을 오른쪽 클릭해 **Connected Mode**를 켜면 Codex 로그인으로 한도와 계정 통계를 조회합니다. 기본값은 로컬 모드이며 연결이 끊기면 로컬 정보로 전환합니다. 채팅별 비율은 추정치입니다. [한국어 사용 안내](https://github.com/koguma00/QuotaLeaf/blob/v0.2.0/README.ko.md)
