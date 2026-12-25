<div align="center">

![TypeTray Hand-Drawn Banner](assets/banner.jpg)

# TypeTray

**Zero-dependency Windows tray utility that types clipboard text via Win32 `SendInput` (Unicode & Hardware Scancode) with a hand-drawn sketchbook UI.**

[![CI](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml/badge.svg)](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/teacherJ-1/type-tray?color=2563eb)](https://github.com/teacherJ-1/type-tray/releases/latest)
[![Windows · Zero-Dep](https://img.shields.io/badge/Windows-Zero--Dep-0f766e)]()
[![AGPL-3.0](https://img.shields.io/badge/License-AGPL--3.0-orange)](LICENSE)

**English** | [简体中文](README_zh.md)

</div>

TypeTray sits quietly in the Windows system tray and types your clipboard text into the focused input field using native Win32 `SendInput`, paired with a companion CLI (`keyboard-text.exe`) and a local input self-test window. Both executables compile directly with the Windows inbox .NET Framework 4.x C# compiler (`csc.exe`) with zero third-party runtime dependencies.

## How it works

![How TypeTray Works](assets/how-it-works.jpg)

1. Copy text to the Windows clipboard, then press **`Ctrl+Alt+V`** (or left-click the TypeTray tray icon) to arm.
2. Click the target input field within 30 seconds. TypeTray strips C0/DEL and Unicode Bidi control characters, normalizes line endings, and dispatches keystrokes at your chosen speed preset (**Fast 20 ms**, **Standard 55 ms**, or **Slow 110 ms**).
3. Cancel or stop at any time with **`Esc`**, **Right-Click**, **`Ctrl+Alt+F10`**, any mouse click while typing, or switching window focus.

## Input modes and compatibility

- **Unicode mode (default)**: Sends `KEYEVENTF_UNICODE` (`VK_PACKET`) events for full multilingual and emoji support across standard Windows controls, browsers, editors, and paste-blocked password fields.
- **Hardware Scancode mode (`VM / KVM`)**: Sends US-layout Set-1 hardware scan codes (`KEYEVENTF_SCANCODE`) with explicit `LSHIFT` (`0x2A`) down/up chords for printable ASCII (`0x20..0x7E`), Enter (`0x1C`), and Tab (`0x0F`)—designed for VMware, Hyper-V, Proxmox noVNC, and IPMI/KVM consoles that ignore `VK_PACKET`. Non-ASCII characters cleanly fall back to `KEYEVENTF_UNICODE` so nothing is silently dropped. Also available in the CLI via `keyboard-text open --scancode <file>`.
- **Multiline control**: **Auto-Paste Multiline (`Ctrl+V`)** is enabled by default to avoid unexpected Enter execution in terminals, and sanitizes control/Bidi characters and trailing line breaks before pasting. Uncheck it in the tray menu or settings dialog to type multiline configs or keys directly into paste-blocked fields.
- **UIPI & elevation handoff**: Before typing or pasting, TypeTray inspects the target window's process integrity level (`GetTokenInformation(TokenIntegrityLevel)`) against its own process token so elevated targets are detected immediately rather than silently dropped. Launching an elevated TypeTray instance automatically signals any running standard instance to exit cleanly and takes over.

## Build and verify

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -OutDir dist -IncludeTests
.\build-tests\VerifyTrayRevision.exe
```

- Production binaries (`TypeTray.exe`, `keyboard-text.exe`) and `SHA256SUMS.txt` are written to `dist/`.
- Verification binaries (`VerifyTrayRevision.exe` automated tray regression suite and `VerifyInputWindow.exe` manual Windows input check) are written to `build-tests/`.
- Both executables target .NET Framework 4.x with `/warnaserror+` and zero external dependencies.
- CI also smoke-tests `keyboard-text.exe --help` and verifies exit code `2` on invalid arguments.

## Project files

- `src/` — C# source files (`ScancodeMap.cs`, `ProcessIntegrity.cs`, `NativeKeyboard.cs`, `TextSanitizer.cs`, `TrayTypingContext.cs`, `SketchbookUI.cs`, `Localization.cs`, `MouseClickWatcher.cs`, `HotkeyWindow.cs`, `TrayEntry.cs`, `CommandLine.cs`, `KeyboardTextTool.cs`), assembly metadata, and Per-Monitor V2 DPI manifest.
- `scripts/build.ps1` — Zero-dependency build script generating binaries and `SHA256SUMS.txt`.
- `tests/` — Automated regression suite (`VerifyTrayRevision.cs`) and interactive input verifier (`VerifyInputWindow.cs`).
- `assets/` — Hand-drawn banner and workflow artwork.

## License and commercial licensing

- **Source code**: Licensed under [AGPL-3.0-only](LICENSE).
- **Original artwork (`assets/`)**: All Rights Reserved — see [ASSETS_LICENSE.md](ASSETS_LICENSE.md).
- **Commercial licensing**: For proprietary distribution or commercial licensing inquiries without AGPL-3.0 obligations, contact `cj698221@gmail.com`.
