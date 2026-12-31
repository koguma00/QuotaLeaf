<p align="center"><img src="assets/icon.png" width="76" alt=""></p>
<h1 align="center">Quota Leaf</h1>
<p align="center">Keep an eye on Codex usage from the Windows taskbar.</p>
<p align="center"><a href="README.ko.md">한국어</a> · <a href="#get-started">Get started</a> · <a href="#how-the-estimate-works">Estimates</a> · <a href="#build">Build</a></p>

<p align="center"><img src="assets/widget.png" width="520" alt="CPU, GPU, RAM, weekly quota, reset time and chat count"></p>

Click the left or middle section to see your remaining quota, reset time and token history. Click **Usage** to see which conversations account for the largest share of this week's activity.

<p align="center"><img src="assets/dashboard.png" width="47%" alt="Dashboard with sample data"> <img src="assets/chats.png" width="47%" alt="Weekly estimates with sample data"></p>

All screenshots use fictional examples. Quota Leaf is an independent community project, unaffiliated with OpenAI.

## Get started

1. On Windows 11 x64 with .NET Framework 4.8, [download the portable ZIP](https://github.com/koguma00/QuotaLeaf/releases/download/v0.3.0/QuotaLeaf-v0.3.0-win-x64.zip) or [build from source](#build).
2. Extract the ZIP to a folder you plan to keep. Run **QuotaLeaf.exe**. This portable build is unsigned. It needs no administrator account, API key or separate login.
3. Use Codex locally. The first scan can take a while. The app checks for appended session data every 30 seconds. **F5** refreshes the dashboard. A dash means a measurement is unavailable or a quota window has expired.
4. Right-click the widget or tray icon for English/Korean, individual displays, position, width, sign-in startup, alerts and chat titles. Startup, notifications and title lookup are off by default. The **×** button hides the window. Choose **Quit** to exit.

Uninstall by turning off **Start at sign-in**, quitting and deleting the extracted files. Settings and aggregate caches can be deleted separately. If you moved the executable first, check the QuotaLeaf shortcut in your Windows Startup folder.

Enable **Show chat and project names** to see the saved chat name above the project in the list and [details](assets/detail.png). If the name is missing, the older title may show the first message. The default view shows an alias and model instead.

## Connected Mode (optional)

**Local mode is the default.** To use your existing ChatGPT sign-in, sign in to the Codex Windows app, then right-click the widget or tray icon and enable **Connected Mode**. The choice persists. No API key is required. Turn it off in the same menu to stop account reads and discard the in-memory snapshot.

Quota Leaf starts the installed Codex app server over private standard input/output for each refresh. Codex authenticates and contacts its service. Quota Leaf requests rate limits and token activity, keeps the relevant fields in memory, and does not copy login tokens or send prompts. The Codex client handles its own logs and authentication. Only the packaged Windows app in the standard WindowsApps location is detected. A standalone CLI is insufficient.

- Account reads run about every two minutes. Use **F5** for a manual refresh. The dashboard shows the source and the last successful read time. A teal dot means connected, gray means connecting, amber means local fallback, and no dot means local mode.
- Available account data replaces local limits and summary metrics. Blue bars mark dates filled from local sessions while account activity is pending. Date boundaries can differ. Missing or expired limits, an unavailable client or a failed read switch the view to local estimates.
- Chat shares still come from local token logs. They are hidden when the weekly reset times differ by more than 60 seconds or the weekly window is unavailable. Keep one Codex account per local profile to reduce attribution errors.

**Upgrading from v0.1.0** — Quit the previous version from the tray, replace QuotaLeaf.exe in its existing folder and reopen it. Existing preferences are retained. Connected Mode starts off.

## How the estimate works

When the displayed quota reaches 0%, the taskbar shows remaining credits if reported. Open the dashboard for two decimal places and the reset time. Local mode can show an older balance from the session cache. A missing balance is never shown as zero.

The account percentage and reset time come from the latest local snapshot or the connected account. A 5-hour window appears only when logged. The chart counts input including cached input plus output. The chat view estimates percentage points of the **full weekly allowance**.

1. For each change in cumulative usage, collect the last request's uncached input, cached input and output. Reasoning is already included in output. Group by session ID, model and reset window.
2. Multiply the three counts by their respective [Codex Standard credit rates](https://help.openai.com/en/articles/12642688-chatgpt-rate-card-for-plus-pro-and-business) and divide by one million. [Embedded rates](src/Usage.cs) were checked on 2026-12-30. Unknown rates disable percentage estimates.
3. Multiply the reported account usage percentage by each chat's share of local weighted credits. If the account has used 40% and one chat accounts for a quarter of local credits, it is assigned 10 percentage points.
4. Freeze the weekly shares through the first local record of 0% remaining. Divide the net decrease from the balance at that point to the latest balance in proportion to each chat's weighted cost **after** that point. For example, a chat with 25% of the subsequent cost gets 20 estimated credits from an 80-credit decrease. Select a row to inspect the balances and weights.

A dash indicates insufficient data for that estimate. Top-ups, refunds and delayed balance updates can affect the net decrease. The next weekly window starts a fresh calculation.

This allocates the entire reported usage across visible local chats. Other devices, ChatGPT usage, multiple accounts, speed multipliers, agents, duplicate or missing events, rounding and stale logs can distort these numbers. Never use these estimates for billing. Archived sessions are included. Separate agent IDs can appear as separate chats.

## Local data and limitations

- The app reads compact JSONL in the sessions and archived_sessions folders under CODEX_HOME or the current user's .codex directory. It does not open auth.json or send telemetry. Session files can contain conversations. The parser retains aggregates rather than message bodies. Optional title lookup reads thread titles and project folders from the local state database in read-only mode.
- Settings and counts-v3-split-*.json under %LOCALAPPDATA%\QuotaLeaf contain display preferences, file identifiers, offsets, model names, token aggregates, event times and cost weights, opening balances and quota snapshots. Clear the cache with the app closed to rebuild after a time-zone change. Never post real session files, caches or unredacted screenshots.
- Local log formats can change. Compact event lines above 64 KiB, incomplete writes, unsupported layouts and missing model fields can reduce coverage. No local history means no live account data.
- The overlay uses horizontal Windows taskbars and samples one neighboring pixel to match the background. It does not reserve space. For left-aligned icons or narrow screens, choose **Displays and position → Above taskbar**, shrink the width or disable that display. Mixed DPI and auto-hide may affect positioning.
- CPU, GPU and RAM refresh about every two seconds. The GPU value uses the first NVIDIA device when NVML is available, otherwise the busiest Windows GPU Engine counter. Drivers without those counters show a dash. AMD and Intel hardware remain unverified.

## Build

From the repository root, run the following in PowerShell 7 on Windows x64. The portable app itself does not need PowerShell. If script execution is restricted, you can compile just the app with the following command in a Windows command prompt.

    "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Web.Extensions.dll /win32icon:assets\leaf.ico /out:QuotaLeaf.exe src\*.cs

For a tested package, use PowerShell 7.

    .\build.ps1 -Test -Package

The script uses the .NET Framework compiler included with Windows. The executable, portable ZIP and SHA-256 checksum are written under build/. No NuGet restore is needed. Run with -Examples to regenerate the icon and screenshots using synthetic fixtures only. See [release notes](RELEASING.md) for packaging and verification.

[MIT license](LICENSE)
