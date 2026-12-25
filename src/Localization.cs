using System;
using System.IO;
using System.Text;

internal enum UiLanguage { En, Zh }

internal enum TrayStatusKey
{
    Ready, Stopped, Canceled, ClipboardChangedRetry, ClipboardUnavailable, CopyTextFirst,
    MouseHookFailed, WaitingForClick, WaitingForClickNoHotkey, InterruptedByClick,
    ClickTimeout, NoTargetFocus, Typing, TypingNoHotkey, FocusChanged,
    ClipboardChangedBeforePaste, PasteSent, PasteFailed, SendKeyFailed, AllKeysSent,
    BlockedByAdminWindow, TextTooLong, ModifierHeldTimeout
}

internal sealed class UserPreferences
{
    internal UiLanguage Language = UiLanguage.En;
    internal bool PasteMode;
    internal bool ScancodeMode;
    internal bool AutoPasteMultiline = true;
    internal TypingSpeed Speed = TypingSpeed.Standard;
}

internal static class Localization
{
    internal const string AppVersion = "1.0.0";
    internal const string ContactEmail = "cj698221@gmail.com";
    private const string TooltipPrefix = "TypeTray | ";
    private static string prefsPath = Path.Combine(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TypeTray"),
        "prefs.txt");

    internal static void SetPreferencesPath(string path) { prefsPath = path; }
    internal static UiLanguage LoadLanguage() { return LoadPreferences().Language; }

    internal static UserPreferences LoadPreferences()
    {
        var value = new UserPreferences();
        try
        {
            if (!File.Exists(prefsPath)) return value;
            string[] lines = File.ReadAllLines(prefsPath, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw.Trim().ToLowerInvariant();
                if (line == "zh" || line == "lang=zh") value.Language = UiLanguage.Zh;
                else if (line == "en" || line == "lang=en") value.Language = UiLanguage.En;
                else if (line == "paste_mode=1") { value.PasteMode = true; value.ScancodeMode = false; }
                else if (line == "paste_mode=0") value.PasteMode = false;
                else if (line == "scancode_mode=1") { value.ScancodeMode = true; value.PasteMode = false; }
                else if (line == "scancode_mode=0") value.ScancodeMode = false;
                else if (line == "auto_paste_multiline=1") value.AutoPasteMultiline = true;
                else if (line == "auto_paste_multiline=0") value.AutoPasteMultiline = false;
                else if (line == "speed=fast") value.Speed = TypingSpeed.Fast;
                else if (line == "speed=standard") value.Speed = TypingSpeed.Standard;
                else if (line == "speed=slow") value.Speed = TypingSpeed.Slow;
            }
        }
        catch { }
        return value;
    }

    internal static void SaveLanguage(UiLanguage lang)
    {
        UserPreferences prefs = LoadPreferences();
        prefs.Language = lang;
        SavePreferences(prefs);
    }

    internal static void SavePreferences(UserPreferences value)
    {
        string temp = prefsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            string dir = Path.GetDirectoryName(prefsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string speedToken = value.Speed == TypingSpeed.Fast ? "fast" : value.Speed == TypingSpeed.Slow ? "slow" : "standard";
            string payload =
                (value.Language == UiLanguage.Zh ? "lang=zh" : "lang=en") + Environment.NewLine +
                "paste_mode=" + (value.PasteMode ? "1" : "0") + Environment.NewLine +
                "scancode_mode=" + (value.ScancodeMode ? "1" : "0") + Environment.NewLine +
                "auto_paste_multiline=" + (value.AutoPasteMultiline ? "1" : "0") + Environment.NewLine +
                "speed=" + speedToken;
            File.WriteAllText(temp, payload, new UTF8Encoding(false));
            if (File.Exists(prefsPath)) File.Replace(temp, prefsPath, null); else File.Move(temp, prefsPath);
        }
        catch { }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }

    internal static string StatusPrefix(UiLanguage lang) { return lang == UiLanguage.Zh ? "状态：" : "Status: "; }
    internal static string TrayTooltip(UiLanguage lang, TrayStatusKey key) { return TruncateNotifyText(TooltipPrefix + StatusText(lang, key)); }

    internal static string TruncateNotifyText(string text)
    {
        if (string.IsNullOrEmpty(text)) return "TypeTray";
        if (text.Length <= 63) return text;
        int end = char.IsHighSurrogate(text[59]) ? 59 : 60;
        return text.Substring(0, end) + "...";
    }

    internal static string MenuArm(UiLanguage lang) { return lang == UiLanguage.Zh ? "从剪贴板待命输入 (Ctrl+Alt+V)" : "Arm from Clipboard (Ctrl+Alt+V)"; }
    internal static string MenuStop(UiLanguage lang) { return lang == UiLanguage.Zh ? "停止 / 取消 (Esc)" : "Stop / Cancel (Esc)"; }
    internal static string MenuScancodeMode(UiLanguage lang) { return lang == UiLanguage.Zh ? "硬件扫描码模式（VM / KVM）" : "Hardware Scancode Mode (VM / KVM)"; }
    internal static string MenuPasteMode(UiLanguage lang) { return lang == UiLanguage.Zh ? "单行也用粘贴（兼容模式）" : "Use Paste for Single-Line (Compat)"; }
    internal static string MenuAutoPasteMultiline(UiLanguage lang) { return lang == UiLanguage.Zh ? "多行文本自动粘贴 (Ctrl+V)" : "Auto-Paste Multiline (Ctrl+V)"; }
    internal static string MenuSpeed(UiLanguage lang) { return lang == UiLanguage.Zh ? "输入速度" : "Typing Speed"; }
    internal static string SpeedOption(UiLanguage lang, TypingSpeed speed)
    {
        bool zh = lang == UiLanguage.Zh;
        switch (speed)
        {
            case TypingSpeed.Fast: return zh ? "快速 (20 ms)" : "Fast (20 ms)";
            case TypingSpeed.Slow: return zh ? "慢速 (110 ms)" : "Slow (110 ms)";
            default: return zh ? "标准 (55 ms)" : "Standard (55 ms)";
        }
    }
    internal static string MenuGuide(UiLanguage lang) { return lang == UiLanguage.Zh ? "使用说明与设置..." : "Guide & Settings..."; }
    internal static string MenuToggleLanguage(UiLanguage lang) { return lang == UiLanguage.Zh ? "Language: Switch to English" : "Language: Switch to 中文"; }
    internal static string MenuExit(UiLanguage lang) { return lang == UiLanguage.Zh ? "退出" : "Exit"; }

    internal static string StatusText(UiLanguage lang, TrayStatusKey key)
    {
        bool zh = lang == UiLanguage.Zh;
        switch (key)
        {
            case TrayStatusKey.Ready: return zh ? "就绪，点托盘或按 Ctrl+Alt+V 开始" : "Ready. Click tray or Ctrl+Alt+V to arm.";
            case TrayStatusKey.Stopped: return zh ? "已停止" : "Stopped.";
            case TrayStatusKey.Canceled: return zh ? "已取消" : "Canceled.";
            case TrayStatusKey.ClipboardChangedRetry: return zh ? "剪贴板已变化，请重试" : "Clipboard changed. Re-arm and retry.";
            case TrayStatusKey.ClipboardUnavailable: return zh ? "剪贴板暂不可用，请重试" : "Clipboard busy. Please try again.";
            case TrayStatusKey.CopyTextFirst: return zh ? "请先复制要输入的文字" : "Copy text to clipboard first.";
            case TrayStatusKey.MouseHookFailed: return zh ? "无法监听鼠标，请重试" : "Could not register mouse hook. Retry.";
            case TrayStatusKey.WaitingForClick: return zh ? "30 秒内点击目标输入框（Esc/右键取消）" : "Click target input within 30s (Esc/R-Click cancel).";
            case TrayStatusKey.WaitingForClickNoHotkey: return zh ? "请点击目标输入框（Esc 或右键取消）" : "Click target input (Esc or right-click to cancel).";
            case TrayStatusKey.InterruptedByClick: return zh ? "检测到鼠标点击，已停止" : "Mouse click detected. Stopped.";
            case TrayStatusKey.ClickTimeout: return zh ? "等待点击超时，请重试" : "Timed out waiting for click. Retry.";
            case TrayStatusKey.NoTargetFocus: return zh ? "未获取目标焦点，请再点一次" : "Target not focused. Click input box again.";
            case TrayStatusKey.Typing: return zh ? "正在输入，Esc/右键/Ctrl+Alt+F10 停止" : "Typing... Esc, right-click, or Ctrl+Alt+F10 stops.";
            case TrayStatusKey.TypingNoHotkey: return zh ? "正在输入，点击鼠标即可停止" : "Typing... Click mouse anywhere to stop.";
            case TrayStatusKey.FocusChanged: return zh ? "焦点已切换，已停止" : "Window focus changed. Stopped.";
            case TrayStatusKey.ClipboardChangedBeforePaste: return zh ? "剪贴板已变化，请重新开始" : "Clipboard changed. Re-arm from tray.";
            case TrayStatusKey.PasteSent: return zh ? "已发送粘贴快捷键" : "Paste shortcut sent.";
            case TrayStatusKey.PasteFailed: return zh ? "Windows 未能发送粘贴快捷键" : "Windows blocked paste shortcut.";
            case TrayStatusKey.SendKeyFailed: return zh ? "按键发送失败，已停止" : "Windows blocked keystrokes. Stopped.";
            case TrayStatusKey.AllKeysSent: return zh ? "已发送全部按键" : "All keystrokes sent.";
            case TrayStatusKey.BlockedByAdminWindow: return zh ? "目标为管理员窗口，请提升 TypeTray 权限" : "Target requires elevated TypeTray permissions.";
            case TrayStatusKey.TextTooLong: return zh ? "剪贴板文本超过 65536 字符" : "Clipboard text exceeds 65536 characters.";
            case TrayStatusKey.ModifierHeldTimeout: return zh ? "修饰键持续按下，已停止" : "Modifier held too long. Stopped.";
            default: return zh ? "就绪" : "Ready";
        }
    }

    internal static string GuideTitle(UiLanguage lang) { return lang == UiLanguage.Zh ? "TypeTray | 使用说明与设置" : "TypeTray | Guide & Settings"; }
    internal static string GuideSubtitle(UiLanguage lang) { return (lang == UiLanguage.Zh ? "零依赖手绘风格托盘逐字输入工具 | v" : "Zero-bloat Sketchbook Tray Keystroke Utility | v") + AppVersion; }
    internal static string GuideStepsHeading(UiLanguage lang) { return lang == UiLanguage.Zh ? "快速三步" : "Quick 3-Step Flow"; }
    internal static string GuideStepsBody(UiLanguage lang)
    {
        return lang == UiLanguage.Zh
            ? "1. 使用 Ctrl+C 复制文本。\r\n2. 按 Ctrl+Alt+V 或左键点击 TypeTray 托盘图标。\r\n3. 30 秒内点击目标输入框即可逐字输入。"
            : "1. Copy text to your clipboard (Ctrl+C).\r\n2. Press Ctrl+Alt+V or left-click the TypeTray tray icon.\r\n3. Click the target input field within 30s.";
    }
    internal static string GuideOptionsHeading(UiLanguage lang) { return lang == UiLanguage.Zh ? "输入模式与安全选项" : "Input Modes & Safety"; }
    internal static string GuideStopBadge(UiLanguage lang) { return lang == UiLanguage.Zh ? "取消/停止：Esc | 右键 | Ctrl+Alt+F10 | 切换焦点" : "Cancel/Stop: Esc | Right-Click | Ctrl+Alt+F10 | Focus"; }
    internal static string GuideMultiLineNote(UiLanguage lang)
    {
        return lang == UiLanguage.Zh
            ? "扫描码模式针对 VMware/Hyper-V/KVM 使用美式硬件扫描码，非 ASCII 自动回退 Unicode；关闭“多行自动粘贴”后将直接输入 Enter/Tab。"
            : "Scancode mode sends US hardware scan codes for VM/KVM consoles (non-ASCII falls back to Unicode). Uncheck Auto-Paste Multiline to type Enter/Tab directly.";
    }
    internal static string GuideLangButton(UiLanguage lang) { return lang == UiLanguage.Zh ? "EN" : "中文"; }
    internal static string GuideCloseButton(UiLanguage lang) { return lang == UiLanguage.Zh ? "隐藏到托盘" : "Hide to Tray"; }
    internal static string GuideFooter(UiLanguage lang) { return "AGPL-3.0 + Commercial Dual-License | " + ContactEmail; }
}
