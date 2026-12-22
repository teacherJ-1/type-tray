# Changelog

All notable changes to **TypeTray** are documented in this file.

## [1.0.0] - 2026-12-22

### Initial Public Release
- **Sketchbook Product UI (Zero External Dependencies)**: Pure GDI+ hand-drawn vector tray icon (warm paper idle state + orange armed/typing indicator) and on-demand Sketchbook **Guide & Settings** dialog with zero resident window clutter.
- **English-First Bilingual i18n**: Opens in English by default with a one-click **English / 简体中文** toggle persisted to `%LOCALAPPDATA%\TypeTray\prefs.txt`.
- **Rock-Solid Win32 Keystroke Engine**: Per-Monitor V2 DPI-aware target matching (`WindowFromPhysicalPoint`), tray overflow shell filtering (`IsShellSurface`), `KEYEVENTF_UNICODE` + UTF-16 surrogate pair support for CJK & emoji, clipboard sequence verification, modifier-key pause, and instant stop via `Ctrl+Alt+F10`, mouse click, or focus change.
- **CLI Companion & Self-Test**: Includes `keyboard-text.exe` (`open` / `test`) and automated `VerifyTrayRevision` verification suite.
- **Licensing & Governance**: Released under **GNU AGPL-3.0-only + Commercial Dual-Licensing**, with `ASSETS_LICENSE.md`, `SECURITY.md`, `CONTRIBUTING.md`, and structured Issue templates.
