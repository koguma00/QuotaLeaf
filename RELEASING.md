# Releasing Quota Leaf

The repository is source only. Never upload your working directory, personal screenshots, local session logs or settings. The sample images come from tools/Examples.cs.

## Prepare

1. Review the MIT license and copyright line, the release version in build.ps1, src/Preferences.cs and both READMEs, and the rates in src/Usage.cs. Confirm the intended public Git author identity.
2. On Windows x64 in PowerShell 7 run .\build.ps1 -Test -Package. The tests use private fixture directories inside build/ and a temporary shortcut there. They do not change the Windows Startup folder.
3. Test the extracted executable on a clean Windows profile. Check missing data, startup opt-in, title visibility, both languages and overlapping taskbar icons. Check drivers and display scaling where available.
4. Commit only the public source tree. For a new repository, use an empty GitHub repository named QuotaLeaf without a generated README. Push main after reviewing the staged file list.

## Publish

The Windows workflow runs on pull requests, main pushes, version tags and manual dispatch. It has read-only repository access and uploads a build artifact. It does not create a release. Review the run and download the artifact for the commit to be released.

Create a GitHub release using the matching tag (v0.4.0 for this build). Attach the inner QuotaLeaf-v0.4.0-win-x64.zip and SHA256SUMS.txt from the same build. Use the release notes below. Check the SHA-256 with Get-FileHash before publishing. Unsigned builds can differ across compilations. Do not mix checksums from different builds.

## Quota Leaf v0.4.0 · Codex sign-in required

[Download for Windows x64](https://github.com/koguma00/QuotaLeaf/releases/download/v0.4.0/QuotaLeaf-v0.4.0-win-x64.zip) · [SHA-256](https://github.com/koguma00/QuotaLeaf/releases/download/v0.4.0/SHA256SUMS.txt)

**Sign-in change** — This version automatically uses the ChatGPT sign-in in the packaged Codex Windows app. Account checks start on launch even if Connected Mode was previously off. A standalone CLI or API key is insufficient.

- Limits, balances and token statistics come exclusively from your account. Missing data stays blank or pending. Local mode and automatic fallback have been removed.
- If prompted, select **Open Codex**, sign in there and press **F5** in Quota Leaf.
- Weekly shares and extra credits by chat remain estimates based on session metadata on this PC. They are hidden while disconnected or if the weekly windows do not match.

Quit Quota Leaf, extract the ZIP and replace QuotaLeaf.exe in the same folder. Requires Windows 11 x64 and .NET Framework 4.8. This executable is unsigned.

### 한국어

**Windows용 Codex의 ChatGPT 로그인이 필요합니다.** 이전에 Connected Mode를 꺼 두었어도 실행하면 기존 로그인으로 계정 조회를 시작합니다. 로그인 안내가 뜨면 **Codex 열기**를 눌러 로그인한 후 Quota Leaf에서 **F5**를 누르세요.

- 로컬 모드와 자동 전환을 제거했습니다. 한도, 크레딧 잔액, 일별 토큰과 누적 통계는 계정 응답만 표시합니다.
- 채팅별 주간 소진량과 추가 크레딧은 이 PC의 사용 기록을 바탕으로 추정합니다. 계정 조회 실패 시 또는 주간 초기화 시각이 일치하지 않을 때는 숨깁니다.

기존 앱을 종료하고 같은 위치에 실행 파일을 덮어쓰세요. 디지털 서명이 없는 실행 파일입니다. [한국어 사용 안내](https://github.com/koguma00/QuotaLeaf/blob/v0.4.0/README.ko.md)
