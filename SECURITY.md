# Security & Privacy Policy / 安全与隐私说明

Prism Pets is designed from the ground up to be **auditable, zero-injection, and privacy-first**.

## Privacy & Architecture Guarantees

1. **Zero Process Injection**
   - Prism Pets runs as a completely independent Windows desktop process (`PrismPets.exe`).
   - It never attaches to, injects into, patches, or opens debugging ports on any third-party application.
2. **Read-Only Typing Sync (Opt-in, Default Off)**
   - **Windows**: Uses `Raw Input` (`RIDEV_INPUTSINK`) instead of `SetWindowsHookEx(WH_KEYBOARD_LL)`. Cannot block, modify, log, store, or transmit keystrokes.
   - **macOS**: Uses `NSEvent.addGlobalMonitorForEvents(matching: .keyDown)` (requires explicit user opt-in under *System Settings → Privacy & Security → Input Monitoring*).
   - Both hosts (`HandleRawInput` in [`src/Program.cs`](src/Program.cs) and `setKeyboardSyncEnabled` in [`macos/PrismPetsMac.swift`](macos/PrismPetsMac.swift)) only map key presses in memory to 3 anonymous signals (`type`, `?`, `!`) and ignore modifier shortcuts.
3. **Read-Only Audio Peak Meter (Opt-in, Default Off)**
   - Uses Windows WASAPI `IAudioMeterInformation::GetPeakValue` to read a single scalar peak float.
   - Never opens a microphone, records audio streams, or stores/sends audio data.
4. **Local-Only Storage & No Telemetry**
   - Preferences live in `data/config.json` and interaction bond progress lives in `data/bond.json`.
   - Zero analytics, zero crash telemetry, and zero outbound network requests from the running application (the web view maps local files via `SetVirtualHostNameToFolderMapping`).
5. **Reproducible Builds**
   - Compiled directly from a single readable C# file (`src/Program.cs`) using Windows' built-in .NET Framework 4.x `csc.exe`, with GitHub Actions generating `SHA256SUMS.txt` on every release.

## Reporting a Security Issue

Please do **not** open a public issue with sensitive details or exploits. Instead, report privately via GitHub **Security Advisories** (if enabled on the repository fork) or contact the repository maintainer directly. Please include:

- Affected version / release tag
- Windows version and steps to reproduce
- Potential impact and suggested mitigation (if known)
