<p align="center">
  <img src="assets/hero-banner.svg" alt="Prism Pets — Zero-Injection Windows Desktop Pets" width="920" />
</p>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/license-GPL--3.0-d97757?style=flat-square" alt="GPL-3.0" />
  <img src="https://img.shields.io/badge/platform-Windows%2011%20x64%20%7C%20macOS%2013%2B%20Universal-1f6feb?style=flat-square" alt="Windows 11 x64 | macOS 13+ Universal" />
  <img src="https://img.shields.io/badge/injection-ZERO-2ea043?style=flat-square" alt="Zero Injection" />
  <img src="https://img.shields.io/badge/privacy-Raw%20Input%20Only-8957e5?style=flat-square" alt="Privacy-First" />
</p>

**Prism Pets** is a standalone, **zero-injection cross-platform desktop pet app** extracted and rebuilt from [`RMvdesi/obsidian-prism`](https://github.com/RMvdesi/obsidian-prism). On **Windows 11**, it uses .NET Framework 4.x, **DirectComposition**, and Edge WebView2 (`CoreWebView2CompositionController`). On **macOS 13+**, it uses native Swift 5, AppKit, and `WKWebView` (Universal `arm64 + x86_64`). It never attaches debug ports or injects code into any third-party process.

---

## Live Previews

<table>
  <tr>
    <td align="center"><img src="assets/demos/demo1.gif" alt="Drag and Ballistic Bounce" width="420" /></td>
    <td align="center"><img src="assets/demos/demo2.gif" alt="Dual-Pet Stacking" width="420" /></td>
  </tr>
  <tr>
    <td align="center"><strong>Drag &amp; Ballistic Bounce</strong></td>
    <td align="center"><strong>Dual-Pet Stacking</strong></td>
  </tr>
  <tr>
    <td align="center"><img src="assets/demos/demo3.gif" alt="Bump and Reaction Emotes" width="420" /></td>
    <td align="center"><img src="assets/demos/demo4.gif" alt="Quad Squad + Mini-Crabs 4-Tier Tower" width="420" /></td>
  </tr>
  <tr>
    <td align="center"><strong>Bump &amp; Reaction Emotes</strong></td>
    <td align="center"><strong>Quad Squad + Mini-Crabs 4-Tier Tower</strong></td>
  </tr>
</table>

---

## Why Standalone?

| Approach | Zero Process Injection | Per-Pixel Transparency | Privacy & AV Friendly | Idle Footprint |
| --- | :---: | :---: | :---: | :---: |
| **Prism Pets (this project)** | ✅ Independent process | ✅ `DirectComposition` 8-bit Alpha | ✅ Read-only `Raw Input`, no key logging | Very low (0 Hz when dozing) |
| CDP / Electron UI Injection | ❌ Requires debug port | Bound to host window | Can break on host updates | Higher |
| Global Keyboard Hook (`WH_KEYBOARD_LL`) | Depends | Often color-key artifacts | ⚠️ Can block/alter keys, higher AV flags | Low |

## Architecture Overview

```mermaid
flowchart LR
    subgraph OS["Read-Only Windows Signals"]
        RI["Raw Input (opt-in)"]
        WA["WASAPI Output Peak (opt-in)"]
        LI["GetLastInputInfo Idle Ms"]
        DW["DWMWA Window Rect / Fullscreen"]
    end

    subgraph HOST["PrismPets.exe (.NET 4.x + DirectComposition)"]
        CS["src/Program.cs<br/>SetWindowRgn · Boss Key · Fluent Menus"]
    end

    subgraph WEB["Edge WebView2 (Transparent Visual)"]
        RIG["web/dual-mascot-rig.js<br/>Physics · Stacking · Theaters"]
        UI["web/app.js · Signboard · Break Pill"]
    end

    RI -->|"type / ? / ! only"| CS
    WA -->|"peak 0..1 float"| CS
    LI -->|"idle ms only"| CS
    DW -->|"rect / bool only"| CS
    CS <-->|"PostWebMessage"| RIG
    CS <-->|"Hitbox sync"| UI
```

---

## Quick Start

Download the archive for your platform from **Releases** (with a unified `SHA256SUMS.txt`):

- **Windows 11 (x64)**: Download **`PrismPets-vX.Y.Z-win-x64.zip`**, extract anywhere, and run **`PrismPets.exe`** (built & verified on Windows 11 x64 with built-in Edge WebView2 Runtime).
  > **SmartScreen / Antivirus Notice**  
  > Because this is an unsigned indie open-source binary, newly released versions may trigger SmartScreen warnings. Release binaries **strip all screen-capture / self-test code (zero `CopyFromScreen` calls)** and ship with `SHA256SUMS.txt`. You can also build directly from [`src/Program.cs`](src/Program.cs) below.

- **macOS 13+ (Universal: Apple Silicon & Intel)**: Download **`PrismPets-vX.Y.Z-macos-universal.zip`**, extract **`PrismPets.app`** (optionally move to `/Applications`), and open it.
  > **First Launch (Unsigned App)**  
  > Because the macOS build is ad-hoc signed without a paid Apple Developer notarization certificate, click **Open Anyway** in *System Settings → Privacy & Security*, or run once:
  > ```bash
  > xattr -cr /Applications/PrismPets.app
  > ```
  > Opt-in **Typing Sync** requires granting *Input Monitoring* permission in *System Settings → Privacy & Security → Input Monitoring*.

> **Platform Note**: WASAPI music beat sync is currently Windows-only; all other core features (transparency, physics, stacking, typing sync, window perch, smart doze, boss key, fullscreen hide, battery cues, signboard, break reminders, bond codex) are supported on both platforms.

---

## Key Features

- **Mouse Physics & Interactions**: Click/poke combos, hover rub hearts, drag-and-throw bounces, head-stacking towers, right-click donut feeding, winter hat & scarf, rainbow cat mode, 11 time-aware habitat props, and an 18-item local bond codex (`data/bond.json`).
- **Privacy-Safe Typing Sync (Opt-in, Default Off)**: Read-only Windows `Raw Input` (`RIDEV_INPUTSINK`) emitting only anonymous `type` / `?` / `!` signals with 3-tier priority (**Typing > Manual Interactions > Idle Rotation**).
- **Balanced Idle Rotation & Smart Doze**:
  - 15s–20s rotation mixing 9 slash micro-theaters, interactive actions, duets, and daily clips.
  - 5-minute micro-nap (10s auto-wake), 15-minute global AFK doze (`GetLastInputInfo`), and PC wake-from-sleep doze with a 2.5s grace baseline (`WM_POWERBROADCAST`).
- **Window Perch & Edge Resizing**:
  - **Window Perch mode** sits pets atop the active window's title bar (`DWMWA_EXTENDED_FRAME_BOUNDS`).
  - Custom move mode supports 8-direction edge/corner resizing (min `300×160`), multi-monitor placement, and dynamic viewport-matched movement bounds.
  - `Shift + Right-Click` (or right-click habitat prop) opens a **native top-level Fluent menu** that is never clipped by short windows.
- **Desktop Avoidance & Companion Features**:
  - Fullscreen auto-hide (`SHQueryUserNotificationState`), global boss hotkey (`Ctrl+Alt+P`), and laptop charging / low-battery (`≤20%`) cues.
  - Optional WASAPI read-only peak music beat sync, custom focus signboard (pinned or periodic), and pixel Pomodoro / break reminders (`25 / 45 / 60 min`).

---

## Security & Privacy

See [`SECURITY.md`](SECURITY.md) for full details:
- Zero process injection, zero telemetry, zero outbound network requests at runtime.
- `HandleRawInput` in [`src/Program.cs`](src/Program.cs) never logs, stores, or transmits actual keystrokes.
- Local-only state files: `data/config.json` and `data/bond.json`.

---

## Build from Source & Automated Releases

Requirements: **Windows 11 x64** and Node.js ≥ 18 (compilation uses Windows' built-in `.NET Framework 4.x csc.exe`).

```powershell
npm run fetch:webview2
npm run check
npm run build
node scripts/package-release.mjs --version v1.0.0

# Optional 8-in-1 automated self-test
.\PrismPets.exe --self-test
# macOS 13+ local Universal build (requires Node.js + Xcode Command Line Tools)
bash macos/build.sh --version v1.1.0
```

- [`.github/workflows/ci.yml`](.github/workflows/ci.yml) builds both Windows 11 (`windows-latest`) and macOS Universal (`macos-latest`) artifacts on every push/PR.
- [`.github/workflows/release.yml`](.github/workflows/release.yml) publishes a unified GitHub Release with `PrismPets-<tag>-win-x64.zip`, `PrismPets-<tag>-macos-universal.zip`, and `SHA256SUMS.txt` whenever a `v*` tag is pushed.

---

## Acknowledgements

- Thanks to original author [`RMvdesi`](https://github.com/RMvdesi) and [`obsidian-prism`](https://github.com/RMvdesi/obsidian-prism) (along with all upstream contributors listed in [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)) for the pixel mascot artwork, animation engine, and bond codex.
- Thanks to **Antigravity** (Google DeepMind) for AI-assisted collaboration on the standalone architecture, implementation, debugging, and open-source release polish.

---

## License & Attribution

- Licensed under **GNU General Public License v3.0 (`GPL-3.0-only`)**.
- Mascot artwork, animation engine, and bond codex are derived from [`RMvdesi/obsidian-prism`](https://github.com/RMvdesi/obsidian-prism) (Copyright (C) 2026 RMvdesi). See [`LICENSE`](LICENSE), [`NOTICE`](NOTICE), and [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).
- Prism Pets is an independent open-source project and is not affiliated with or endorsed by RMvdesi or Google LLC.
