<div align="center">

![TypeTray Hand-Drawn Banner](assets/banner.jpg)

# TypeTray

**Zero-dependency 37 KB Windows tray utility that types clipboard text via Win32 `SendInput` with a hand-drawn sketchbook UI.**

[![CI](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml/badge.svg)](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/teacherJ-1/type-tray?color=2563eb)](https://github.com/teacherJ-1/type-tray/releases/latest)
[![Windows 37 KB · Zero-Dep](https://img.shields.io/badge/Windows-37%20KB%20%C2%B7%20Zero--Dep-0f766e)]()
[![AGPL-3.0](https://img.shields.io/badge/License-AGPL--3.0-orange)](LICENSE)

**English** | [简体中文](README_zh.md)

</div>

TypeTray sits quietly in the Windows system tray and types your clipboard text into the focused input field using native Win32 `SendInput`, paired with a companion CLI (`keyboard-text.exe`) and a local input self-test window. Both executables compile directly with the Windows inbox .NET Framework 4.x C# compiler (`csc.exe`) with zero third-party runtime dependencies.

## How it works

![How TypeTray Works](assets/how-it-works.jpg)

1. Copy text to the Windows clipboard, then click the target input field (or trigger the configured global hotkey).
2. TypeTray sanitizes line endings / control characters according to your mode and dispatches Unicode key events via Win32 `SendInput` (`KEYEVENTF_UNICODE`).
3. Built-in safety checks guard against UIPI privilege boundaries (e.g., typing into an elevated window from a standard process), recover stuck modifier keys on abort, and ignore accidental drags or clicks inside TypeTray's own window.

## Input behavior and compatibility

Unicode text is sent with Win32 `SendInput` and `KEYEVENTF_UNICODE` (`VK_PACKET`). This works reliably across most standard Windows controls, browsers, editors, and password fields that block `Ctrl+V`. Some virtual machine control consoles (for example certain VNC / hypervisor consoles) intercept or do not translate `VK_PACKET`, especially when clipboard sharing is unavailable. In environments where clipboard paste is accepted, use the single-line paste compatibility option.

## Build and verify

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -OutDir dist -IncludeTests
.\build-tests\VerifyTrayRevision.exe
```

- Production binaries (`TypeTray.exe`, `keyboard-text.exe`) and `SHA256SUMS.txt` are written to `dist/`.
- Verification binaries (`VerifyTrayRevision.exe` automated tray regression suite and `VerifyInputWindow.exe` manual Windows input check) are written to `build-tests/`.
- The tray build compiles only tray-specific source files, while the CLI build includes the standalone text window. Both target .NET Framework 4.x with `/warnaserror+`.
- CI also smoke-tests `keyboard-text.exe --help` and verifies exit code `2` on invalid arguments.

## Project files

- `src/` — C# source files, separate tray/CLI assembly metadata, and DPI-aware tray manifest.
- `scripts/build.ps1` — Zero-dependency build script generating binaries and `SHA256SUMS.txt`.
- `tests/` — Automated regression suite (`VerifyTrayRevision.cs`) and interactive input verifier (`VerifyInputWindow.cs`).
- `assets/` — Hand-drawn banner and workflow artwork.

## License and commercial licensing

- **Source code**: Licensed under [AGPL-3.0-only](LICENSE).
- **Original artwork (`assets/`)**: All Rights Reserved — see [ASSETS_LICENSE.md](ASSETS_LICENSE.md).
- **Commercial licensing**: For proprietary distribution or commercial licensing inquiries without AGPL-3.0 obligations, contact `cj698221@gmail.com`.
