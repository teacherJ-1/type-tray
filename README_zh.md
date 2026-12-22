<div align="center">

![TypeTray 手绘横幅](assets/banner.jpg)

# TypeTray

**零第三方依赖、仅 37 KB 的 Windows 系统托盘工具：通过 Win32 `SendInput` 逐字输入剪贴板文本，搭配手绘本（Sketchbook）风格界面。**

[![CI](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml/badge.svg)](https://github.com/teacherJ-1/type-tray/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/teacherJ-1/type-tray?color=2563eb)](https://github.com/teacherJ-1/type-tray/releases/latest)
[![Windows 37 KB · Zero-Dep](https://img.shields.io/badge/Windows-37%20KB%20%C2%B7%20Zero--Dep-0f766e)]()
[![AGPL-3.0](https://img.shields.io/badge/License-AGPL--3.0-orange)](LICENSE)

[English](README.md) | **简体中文**

</div>

TypeTray 常驻于 Windows 系统托盘，通过原生 Win32 `SendInput` 将剪贴板文本逐字输入到当前聚焦的输入框，并提供配套命令行工具（`keyboard-text.exe`）与本地输入自测窗口。两个可执行文件均直接使用 Windows 内置的 .NET Framework 4.x C# 编译器（`csc.exe`）构建，无任何第三方运行时依赖。

## 工作原理

![TypeTray 工作原理](assets/how-it-works.jpg)

1. 将目标文本复制到 Windows 剪贴板，点击目标输入框（或按下全局热键）触发输入。
2. TypeTray 按当前模式清洗换行符与控制字符，并通过 Win32 `SendInput`（`KEYEVENTF_UNICODE`）逐字发送 Unicode 键盘事件。
3. 内置安全与交互保护：检测 UIPI 权限隔离（如普通权限向管理员窗口发送失败）、中止时自动释放修饰键避免卡键，并自动忽略拖拽动作与自身窗口内的点击。

## 输入方式与兼容性

Unicode 文本通过 `SendInput` 和 `KEYEVENTF_UNICODE`（`VK_PACKET`）发送，适用于绝大多数标准 Windows 控件、浏览器、编辑器以及禁用 `Ctrl+V` 的输入框。部分虚拟机控制台（如特定 VNC 或虚拟化管理台）会拦截或不支持 `VK_PACKET`，尤其是在无法共享剪贴板时；若目标环境允许剪贴板粘贴，可启用单行兼容粘贴选项。

## 构建与验证

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -OutDir dist -IncludeTests
.\build-tests\VerifyTrayRevision.exe
```

- 正式程序（`TypeTray.exe`、`keyboard-text.exe`）与 `SHA256SUMS.txt` 输出到 `dist/`。
- 验证程序（托盘回归测试套件 `VerifyTrayRevision.exe` 与手动输入验证窗口 `VerifyInputWindow.exe`）输出到 `build-tests/`。
- 托盘程序仅编译托盘专用源码，CLI 程序包含独立文本窗口；两者均面向 .NET Framework 4.x 并开启 `/warnaserror+`（警告视为错误）。
- CI 流水线同时校验 `keyboard-text.exe --help` 以及非法参数的退出码 `2`。

## 项目文件

- `src/` — C# 源码、托盘/CLI 独立程序集元数据及高分屏 DPI 清单。
- `scripts/build.ps1` — 零依赖构建脚本，自动生成可执行文件与 `SHA256SUMS.txt`。
- `tests/` — 自动化回归套件（`VerifyTrayRevision.cs`）与交互式 Windows 输入检查（`VerifyInputWindow.cs`）。
- `assets/` — 手绘横幅与工作原理示意图。

## 许可与商业授权

- **源码许可**：采用 [AGPL-3.0-only](LICENSE) 开源许可。
- **原创美术素材（`assets/`）**：保留所有权利（All Rights Reserved），详见 [ASSETS_LICENSE.md](ASSETS_LICENSE.md)。
- **商业授权**：如需在不遵守 AGPL-3.0 条款的情况下进行闭源集成或商业分发，请联系 `cj698221@gmail.com`。
