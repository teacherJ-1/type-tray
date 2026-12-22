# Contributing to TypeTray

Thank you for your interest in contributing to **TypeTray**!

## Engineering Guardrails
1. **Zero External Dependencies**: Must compile cleanly on stock Windows 10/11 using built-in `.NET Framework 4.x csc.exe` with `/warnaserror+`.
2. **Keep It Tiny**: Preserve the single-file lightweight footprint and zero-resident-window startup behavior (`Application.OpenForms.Count == 0` on launch).
3. **English-First i18n**: Any user-facing UI string must be added to `src/Localization.cs` in both English (default) and Simplified Chinese, keeping `NotifyIcon.Text` safely within 63 characters.

## Local Verification Gate
```powershell
.\scripts\build.ps1 -IncludeTests
.\dist\VerifyTrayRevision.exe
```

## Dual-Licensing Contributor Grant

**TypeTray** is dual-licensed under **GNU AGPL-3.0-only** and commercial licenses (see [LICENSE](LICENSE) and [ASSETS_LICENSE.md](ASSETS_LICENSE.md)). By submitting a pull request to this repository, you confirm that you have the right to contribute the code and grant the maintainer (`teacherJ-1`) a perpetual, worldwide, non-exclusive, royalty-free right to distribute and sublicense your contribution under both **AGPL-3.0-only** and commercial licensing terms.
