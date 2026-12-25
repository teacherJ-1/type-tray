<div align="center">

![TypeTray 手绘横幅](assets/banner.jpg)

# TypeTray

**零第三方依赖的 Windows 系统托盘工具：通过 Win32 `SendInput`（Unicode 与硬件扫描码双模式）逐字输入剪贴板文本，搭配手绘本（Sketchbook）风格界面。**

[![CI](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml/badge.svg)](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/teacherJ-1/type-tray?color=2563eb)](https://github.com/teacherJ-1/type-tray/releases/latest)
[![Windows · Zero-Dep](https://img.shields.io/badge/Windows-Zero--Dep-0f766e)]()
[![AGPL-3.0](https://img.shields.io/badge/License-AGPL--3.0-orange)](LICENSE)

[English](README.md) | **简体中文**

</div>

TypeTray 常驻于 Windows 系统托盘，通过原生 Win32 `SendInput` 将剪贴板文本逐字输入到当前聚焦的输入框，并提供配套命令行工具（`keyboard-text.exe`）与本地输入自测窗口。两个可执行文件均直接使用 Windows 内置的 .NET Framework 4.x C# 编译器（`csc.exe`）构建，无任何第三方运行时依赖。

## 工作原理

![TypeTray 工作原理](assets/how-it-works.jpg)

1. 将目标文本复制到 Windows 剪贴板，按下全局热键 **`Ctrl+Alt+V`**（或左键点击 TypeTray 托盘图标）进入待命状态。
2. 30 秒内点击目标输入框即可按所选速度预设（**快速 20 ms** / **标准 55 ms** / **慢速 110 ms**）逐字输入；输入前会自动剥离 C0/DEL 及 Unicode 双向（Bidi）控制字符并规范换行符。
3. 在等待点击、焦点确认与输入全过程中，随时可按 **`Esc`**、**鼠标右键**、**`Ctrl+Alt+F10`**、点击鼠标或切换窗口焦点立即取消/停止。

## 输入模式与兼容性

- **Unicode 模式（默认）**：使用 `KEYEVENTF_UNICODE`（`VK_PACKET`），支持中英文与 Emoji，适用于绝大多数标准 Windows 控件、浏览器、编辑器以及禁用 `Ctrl+V` 的输入框。
- **硬件扫描码模式（`VM / KVM`）**：针对 VMware、Hyper-V、Proxmox noVNC 与 IPMI/KVM 控制台，使用美式布局 Set-1 硬件扫描码（`KEYEVENTF_SCANCODE`）及显式 `LSHIFT`（`0x2A`）组合发送可打印 ASCII（`0x20..0x7E`）、回车（`0x1C`）与制表符（`0x0F`）；遇到非 ASCII 字符时自动回退至 `KEYEVENTF_UNICODE`，不会静默丢字。命令行工具同样支持 `keyboard-text open --scancode <file>`。
- **多行文本控制**：默认开启**多行文本自动粘贴（`Ctrl+V`）**以避免在终端误触发回车，并在粘贴前剥离控制字符与末尾换行；关闭该选项后可直接向禁用粘贴的网页或控制台逐字输入多行配置与密钥。
- **UIPI 完整性检测与提权接管**：输入或粘贴前直接对比当前进程与目标窗口进程的令牌完整性级别（`GetTokenInformation(TokenIntegrityLevel)`），第一时间识别管理员窗口隔离；以管理员身份重新启动 TypeTray 时，会自动通知已运行的普通权限实例平滑退出并无缝接管。

## 构建与验证

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -OutDir dist -IncludeTests
.\build-tests\VerifyTrayRevision.exe
```

- 正式程序（`TypeTray.exe`、`keyboard-text.exe`）与 `SHA256SUMS.txt` 输出到 `dist/`。
- 验证程序（托盘回归测试套件 `VerifyTrayRevision.exe` 与手动输入验证窗口 `VerifyInputWindow.exe`）输出到 `build-tests/`。
- 两个可执行文件均面向 .NET Framework 4.x 并开启 `/warnaserror+`（警告视为错误），零第三方依赖。
- CI 流水线同时校验 `keyboard-text.exe --help` 以及非法参数的退出码 `2`。

## 项目文件

- `src/` — C# 源码（`ScancodeMap.cs`、`ProcessIntegrity.cs`、`NativeKeyboard.cs`、`TextSanitizer.cs`、`TrayTypingContext.cs`、`SketchbookUI.cs`、`Localization.cs`、`MouseClickWatcher.cs`、`HotkeyWindow.cs`、`TrayEntry.cs`、`CommandLine.cs`、`KeyboardTextTool.cs`）、程序集元数据与 Per-Monitor V2 DPI 清单。
- `scripts/build.ps1` — 零依赖构建脚本，自动生成可执行文件与 `SHA256SUMS.txt`。
- `tests/` — 自动化回归套件（`VerifyTrayRevision.cs`）与交互式 Windows 输入检查（`VerifyInputWindow.cs`）。
- `assets/` — 手绘横幅与工作原理示意图。

## 许可与商业授权

- **源码许可**：采用 [AGPL-3.0-only](LICENSE) 开源许可。
- **原创美术素材（`assets/`）**：保留所有权利（All Rights Reserved），详见 [ASSETS_LICENSE.md](ASSETS_LICENSE.md)。
- **商业授权**：如需在不遵守 AGPL-3.0 条款的情况下进行闭源集成或商业分发，请联系 `cj698221@gmail.com`。
