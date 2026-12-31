# Releasing Quota Leaf

The repository is source only. Never upload your working directory, personal screenshots, local session logs or settings. The sample images come from tools/Examples.cs.

## Prepare

1. Review the MIT license and copyright line, the release version in build.ps1, src/Preferences.cs and both READMEs, and the rates in src/Usage.cs. Confirm the intended public Git author identity.
2. On Windows x64 in PowerShell 7 run .\build.ps1 -Test -Package. The tests use private fixture directories inside build/ and a temporary shortcut there. They do not change the Windows Startup folder.
3. Test the extracted executable on a clean Windows profile. Check missing data, startup opt-in, title visibility, both languages and overlapping taskbar icons. Check drivers and display scaling where available.
4. Commit only the public source tree. For a new repository, use an empty GitHub repository named QuotaLeaf without a generated README. Push main after reviewing the staged file list.

## Publish

The Windows workflow runs on pull requests, main pushes, version tags and manual dispatch. It has read-only repository access and uploads a build artifact. It does not create a release. Review the run and download the artifact for the commit to be released.

Create a GitHub release using the matching tag (v0.3.0 for this build). Attach the inner QuotaLeaf-v0.3.0-win-x64.zip and SHA256SUMS.txt from the same build. Use the release notes below. Check the SHA-256 with Get-FileHash before publishing. Unsigned builds can differ across compilations. Do not mix checksums from different builds.

## Quota Leaf v0.3.0 · Credit tracking

[Download for Windows x64](https://github.com/koguma00/QuotaLeaf/releases/download/v0.3.0/QuotaLeaf-v0.3.0-win-x64.zip) · [SHA-256](https://github.com/koguma00/QuotaLeaf/releases/download/v0.3.0/SHA256SUMS.txt)

- When the weekly allowance runs out, the taskbar and dashboard show the remaining credit balance if available.
- Open **Usage** to see each chat's weekly share and estimated extra credits side by side. Select a chat to inspect the balances and token costs used in the calculation.
- Weekly shares freeze at the first local record of 0% remaining. The app divides the net balance decrease by each chat's share of subsequent weighted token costs. The calculation restarts with the next weekly allowance.

Top-ups, refunds, other devices and delayed updates can affect estimates. A dash means there is insufficient data.

**Upgrade** — Quit Quota Leaf, extract the ZIP and replace QuotaLeaf.exe in the same folder. The first launch rebuilds the usage cache. Requires Windows 11 x64 and .NET Framework 4.8. The executable is unsigned.

### 한국어

- 주간 한도를 다 쓰면 작업표시줄과 대시보드에 남은 크레딧이 표시됩니다. 잔액은 계정이나 로컬 기록에서 확인할 수 있을 때 표시됩니다.
- 작업표시줄 오른쪽을 누르면 채팅별 주간 한도 소진량과 추가 크레딧 추정치를 함께 볼 수 있습니다. 채팅을 선택하면 계산에 사용한 잔액과 토큰 비용을 확인할 수 있습니다.
- 처음 잔여량이 0%로 기록된 시점에 주간 비율을 고정하고, 이후 잔액 순감소분을 채팅별 토큰 비용 비중으로 나눕니다. 새 주가 시작되면 다시 집계합니다.

충전, 환불, 다른 기기 사용, 잔액 반영 지연으로 실제 차감액과 다를 수 있습니다. 계산에 필요한 정보가 부족한 항목은 —로 표시합니다.

**업데이트** — 기존 앱을 종료한 뒤 압축을 풀고 같은 위치에 QuotaLeaf.exe를 덮어쓰세요. 첫 실행 시 사용량 캐시를 다시 만듭니다. 디지털 서명이 없는 실행 파일입니다. [한국어 사용 안내](https://github.com/koguma00/QuotaLeaf/blob/v0.3.0/README.ko.md)
