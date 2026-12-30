<p align="center"><img src="assets/icon.png" width="76" alt=""></p>
<h1 align="center">Quota Leaf</h1>
<p align="center">Keep an eye on Codex usage from the Windows taskbar.</p>
<p align="center"><a href="README.ko.md">한국어</a> · <a href="#get-started">Get started</a> · <a href="#how-the-estimate-works">Estimates</a> · <a href="#build">Build</a></p>

<p align="center"><img src="assets/widget.png" width="520" alt="CPU, GPU, RAM, weekly quota, reset time and chat count"></p>

Click the left or middle section to see your remaining quota, reset time and token history. Click **Usage** to see which conversations account for the largest share of this week's activity.

<p align="center"><img src="assets/dashboard.png" width="47%" alt="Dashboard with sample data"> <img src="assets/chats.png" width="47%" alt="Weekly estimates with sample data"></p>

All screenshots use fictional examples. Quota Leaf is an independent community project, unaffiliated with OpenAI.

## Get started

1. On Windows 11 x64 with .NET Framework 4.8, open this repository's **Releases** and download **QuotaLeaf-v0.1.0-win-x64.zip**. If there is no published release yet, [build from source](#build).
2. Extract the ZIP to a folder you plan to keep. Run **QuotaLeaf.exe**. This portable build is unsigned. It needs no administrator account, API key or separate login.
3. Use Codex locally. The first scan can take a while. The app checks for appended session data every 30 seconds. **F5** refreshes the dashboard. A dash means a measurement is unavailable or a quota window has expired.
4. Right-click the widget or tray icon for English/Korean, individual displays, position, width, sign-in startup, alerts and chat titles. Startup, notifications and title lookup are off by default. The **×** button hides the window. Choose **Quit** to exit.

Uninstall by turning off **Start at sign-in**, quitting and deleting the extracted files. Settings and aggregate caches can be deleted separately. If you moved the executable first, check the QuotaLeaf shortcut in your Windows Startup folder.

Enable **Show chat and project names** to see the saved chat name above the project in the list and [details](assets/detail.png). If the name is missing, the older title may show the first message. The default view shows an alias and model instead.

## How the estimate works

The account percentage and reset time come from the most recent local Codex limit snapshot. A 5-hour window appears only when logged. The chart counts input including cached input plus output. The chat view estimates percentage points of the **full weekly allowance**.

1. For each change in cumulative usage, collect the last request's uncached input, cached input and output. Reasoning is already included in output. Group by session ID, model and reset window.
2. Multiply the three counts by their respective [Codex Standard credit rates](https://help.openai.com/en/articles/12642688-chatgpt-rate-card-for-plus-pro-and-business) and divide by one million. [Embedded rates](src/Usage.cs) were checked on 2026-12-30. Unknown rates disable percentage estimates.
3. Multiply the reported account usage percentage by each chat's share of local weighted credits. If the account has used 40% and one chat accounts for a quarter of local credits, it is assigned 10 percentage points.

This allocates the entire reported usage across visible local chats. Other devices, ChatGPT usage, multiple accounts, speed multipliers, agents, duplicate or missing events, rounding and stale logs can distort these numbers. Never use these estimates for billing. Archived sessions are included. Separate agent IDs can appear as separate chats.

## Local data and limitations

- The app reads compact JSONL in the sessions and archived_sessions folders under CODEX_HOME or the current user's .codex directory. It does not open auth.json or send telemetry. Session files can contain conversations. The parser retains aggregates rather than message bodies. Optional title lookup reads thread titles and project folders from the local state database in read-only mode.
- Settings and counts-v3-*.json under %LOCALAPPDATA%\QuotaLeaf contain display preferences, file identifiers, offsets, model names, token aggregates and quota snapshots. Clear the cache with the app closed to rebuild after a time-zone change. Never post real session files, caches or unredacted screenshots.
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
