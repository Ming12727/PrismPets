# Changelog

All notable changes to **Prism Pets** are documented in this file.

## [1.1.2] - 2026-12-31

Windows 11 click-through & hit-testing hotfix release (supersedes `v1.1.1`):

- **Fixed Windows 11 pet clickability (`WS_EX_LAYERED` alpha initialization)**: Added `SetLayeredWindowAttributes(Handle, 0, 255, LWA_ALPHA)` on handle creation and load so Win32 hit-testing recognizes pets reliably while keeping DirectComposition per-pixel transparency intact, and tightened dynamic hit-test polling to `16ms`.
- **Fixed Windows 11 desktop shortcut click-through (`msedgewebview2.exe` shadow window)**: Added `EnsureWebView2ShadowClickThrough()` to patch `WS_EX_LAYERED | WS_EX_TRANSPARENT` onto our own WebView2 browser process's `Chrome_WidgetWin_*` helper window (`BrowserProcessId`), stopping it from intercepting clicks over desktop icons (`Progman` / `SysListView32`).
- **Fixed right-click drag-state edge case (`web/app.js`)**: Restricted `isDraggingNow` to primary left-button drags only and cleared it on `contextmenu` and window `blur`.
- **Strengthened Windows `--self-test`**: Empty-space pass-through checks now strictly verify that neither `PrismPets.exe` nor its `msedgewebview2.exe` process blocks clicks on transparent regions.

## [1.1.1] - 2026-12-30

Interactive audio & Windows 11 transparency/visibility refinement release:

- **5-Stage Interactive Click Sound Effects (`点击音效`)** (Windows 11 & macOS): Zero-dependency Web Audio synthesizer mapped 1-to-1 to the 5-stage click/poke cycle (`1st` 星星 spark, `2nd` 音符 note, `3rd` 问号 question, `4th` 感叹号 exclaim, `5th` 生气 angry), with distinct character pitch profiles, plus rising head-stack arpeggio and soft drop chime; toggleable in tray/menu bar and `Shift + Right-Click` menu (enabled by default).
- **Windows 11 True Click-Through Fix**: Added `WS_EX_LAYERED` alongside `WS_EX_NOREDIRECTIONBITMAP` and replaced static `SetWindowRgn` + airborne full-window blocking with 30ms dynamic `WS_EX_TRANSPARENT` cursor hit-testing so desktop shortcuts and underlying windows behind transparent regions are always clickable.
- **Windows 11 Empty-Desktop & `Win+D` Visibility Fix**: Excluded desktop/shell windows (`Progman`, `WorkerW`, `Shell_TrayWnd`, `TaskListThumbnailWnd`, `XamlExplorerHostIslandWindow`) before fullscreen detection, removed false-positive `QUNS_BUSY` hiding, swallowed `WM_SYSCOMMAND (SC_MINIMIZE)`, and added `EnsureVisibleAboveDesktop()` Z-order guard so pets stay visible on an empty desktop and after `Win+D`.

## [1.1.0] - 2026-12-29

Cross-platform release adding native **macOS 13+ Universal (`arm64` + `x86_64`)** support alongside Windows 11 (x64):

- **Native macOS app (`macos/`)**: Zero-dependency Swift 5 + AppKit + `WKWebView` transparent overlay reusing 100% of `web/` animations, physics, habitat props, and bond codex.
  - Selective click-through, move mode & 8-direction edge resizing, multi-monitor support, menu bar template icon, and unclipped native `Shift + Right-Click` menu.
  - Boss hotkey (`Cmd+Option+P`), fullscreen auto-hide, 15m AFK doze, sleep/wake doze with 2.5s grace, MacBook battery cues, focus signboard, break reminders, and opt-in typing sync & window perch.
  - Note: WASAPI music beat sync remains Windows-only in this release.
- **Dual-platform host bridge (`web/app.js`)**: Supports both WebView2 (`window.chrome.webview`) and WKWebView (`window.webkit.messageHandlers.prismPets`).
- **Automated dual-platform GitHub Actions**: CI and Release workflows now build both `PrismPets-<tag>-win-x64.zip` and `PrismPets-<tag>-macos-universal.zip` with a combined `SHA256SUMS.txt`.

## [1.0.1] - 2026-12-29

Maintenance & trust-improvement release aimed at reducing false-positive antivirus warnings:

- **Stripped screenshot/self-test code from Release binary**: Isolated `--self-test` and `Graphics.CopyFromScreen` behind `#if SELFTEST` (`node src/build.mjs --selftest`). The published `PrismPets.exe` contains zero screen-capture APIs.
- **Added complete PE assembly metadata**: `AssemblyTitle`, `AssemblyProduct`, `AssemblyCompany` (`Ming12727`), `AssemblyDescription`, `AssemblyCopyright`, and version `1.0.1.0`.
- **CI script fix**: Fixed PowerShell hash literal formatting in `scripts/fetch-webview2.mjs`.
- **Documentation**: Added SmartScreen / antivirus verification note and build-from-source guidance.

## [1.0.0] - 2026-12-29

First public open-source release of **Prism Pets** — a zero-injection standalone **Windows 11 (x64)** desktop pet app adapted from [`RMvdesi/obsidian-prism`](https://github.com/RMvdesi/obsidian-prism) (GPL-3.0-only).

### Highlights
- **True Per-Pixel Transparency & Selective Click-Through**
  - DirectComposition visual hosting (`WS_EX_NOREDIRECTIONBITMAP` + `dcomp.dll` + `CoreWebView2CompositionController`) with zero black/white border artifacts.
  - Dynamic `SetWindowRgn` + `WM_NCHITTEST` forwarding so empty pixels pass through while pets remain interactive and draggable.
- **Full Pet Physics & Interactions**
  - Click/poke combos, hover rub hearts, drag & throw ballistic bounces, head-stacking towers, right-click donut feeding, winter hat & scarf, rainbow cat resonance, 11 time-aware habitat props, and local 18-item bond codex (`data/bond.json`).
  - 4 selectable rosters (Clawd + Cat, + mini-crabs, quad squad, quad + mini-crabs) and 9 slash micro-theaters.
- **Privacy-Safe Typing Sync (Opt-in)**
  - Read-only Windows `Raw Input` (`RIDEV_INPUTSINK`), emitting only anonymous `type` / `?` / `!` signals with 3-tier priority: **Typing > Manual Interactions > Idle Rotation**.
- **Idle Rotation & Smart Doze**
  - 15s–20s balanced rotation mixing slash theaters, interactive actions, duets, and daily clips.
  - 5-minute micro-nap (10s auto-wake), 15-minute global AFK doze (`GetLastInputInfo`), and PC resume-from-sleep doze with 2.5s wake-event grace baseline (`WM_POWERBROADCAST`).
- **Window Perch & Edge Resizing**
  - Custom move mode with 8-direction edge/corner resizing (min `300×160`), multi-monitor support, and dynamic viewport-matched movement bounds.
  - **Window Perch mode** sitting pets atop the active window's title bar (`DWMWA_EXTENDED_FRAME_BOUNDS`), with unclipped native Fluent `Shift + Right-Click` popup menus.
- **Desktop Smart Avoidance & Companion Features**
  - Single-instance Mutex with wake broadcast, fullscreen auto-hide (`SHQueryUserNotificationState`), global boss hotkey (`Ctrl+Alt+P`), and battery/charging cues.
  - Optional WASAPI read-only peak music beat sync, custom focus signboard (pinned or periodic), and pixel Pomodoro / break reminder (`25 / 45 / 60 min`).
- **Open-Source Release Polish**
  - Automated NuGet WebView2 fetcher (`scripts/fetch-webview2.mjs`), clean zip + SHA-256 packager (`scripts/package-release.mjs`), GitHub Actions CI & tag-triggered Release workflows, bilingual READMEs, and `SECURITY.md`.
