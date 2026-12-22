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
internal sealed class UserPreferences { internal UiLanguage Language; internal bool PasteMode; }
internal static class Localization
{
    internal const string AppVersion = "1.0.0";
    internal const string ContactEmail = "cj698221@gmail.com";
    private const string TooltipPrefix = "TypeTray | ";
    private static string prefsPath = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TypeTray"), "prefs.txt");

    internal static void SetPreferencesPath(string path) { prefsPath = path; }
    internal static UiLanguage LoadLanguage() { return LoadPreferences().Language; }
    internal static UserPreferences LoadPreferences()
    {
        var value = new UserPreferences { Language = UiLanguage.En };
        try
        {
            if (!File.Exists(prefsPath)) return value;
            string[] lines = File.ReadAllLines(prefsPath, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw.Trim().ToLowerInvariant();
                if (line == "zh" || line == "lang=zh") value.Language = UiLanguage.Zh;
                else if (line == "en" || line == "lang=en") value.Language = UiLanguage.En;
                else if (line == "paste_mode=1") value.PasteMode = true;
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
            File.WriteAllText(temp, (value.Language == UiLanguage.Zh ? "lang=zh" : "lang=en") + Environment.NewLine + "paste_mode=" + (value.PasteMode ? "1" : "0"), new UTF8Encoding(false));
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
    internal static string MenuStop(UiLanguage lang) { return lang == UiLanguage.Zh ? "停止 / 取消" : "Stop / Cancel"; }
    internal static string MenuPasteMode(UiLanguage lang) { return lang == UiLanguage.Zh ? "单行也用粘贴（兼容模式）" : "Use Paste for Single-Line (Compat)"; }
    internal static string MenuGuide(UiLanguage lang) { return lang == UiLanguage.Zh ? "使用说明与设置..." : "Guide & Settings..."; }
    internal static string MenuToggleLanguage(UiLanguage lang) { return lang == UiLanguage.Zh ? "Language: Switch to English" : "语言：切换为简体中文"; }
    internal static string MenuExit(UiLanguage lang) { return lang == UiLanguage.Zh ? "退出" : "Exit"; }
    internal static string StatusText(UiLanguage lang, TrayStatusKey key)
    {
        bool zh = lang == UiLanguage.Zh;
        switch (key)
        {
            case TrayStatusKey.Ready: return zh ? "就绪，左键托盘图标开始" : "Ready. Left-click tray icon to arm.";
            case TrayStatusKey.Stopped: return zh ? "已停止" : "Stopped.";
            case TrayStatusKey.Canceled: return zh ? "已取消" : "Canceled.";
            case TrayStatusKey.ClipboardChangedRetry: return zh ? "剪贴板已变化，请重试" : "Clipboard changed. Click tray icon again.";
            case TrayStatusKey.ClipboardUnavailable: return zh ? "剪贴板暂不可用，请重试" : "Clipboard busy. Please try again.";
            case TrayStatusKey.CopyTextFirst: return zh ? "请先复制要输入的文字" : "Copy text to clipboard first.";
            case TrayStatusKey.MouseHookFailed: return zh ? "无法监听鼠标，请重试" : "Could not register mouse hook. Retry.";
            case TrayStatusKey.WaitingForClick: return zh ? "请在 30 秒内点击目标输入框" : "Click target input box within 30s.";
            case TrayStatusKey.WaitingForClickNoHotkey: return zh ? "请点击目标输入框（右键取消）" : "Click target input (right-click to cancel).";
            case TrayStatusKey.InterruptedByClick: return zh ? "检测到鼠标点击，已停止" : "Mouse click detected. Stopped.";
            case TrayStatusKey.ClickTimeout: return zh ? "等待点击超时，请重试" : "Timed out waiting for click. Retry.";
            case TrayStatusKey.NoTargetFocus: return zh ? "未获取目标焦点，请再点一次" : "Target not focused. Click input box again.";
            case TrayStatusKey.Typing: return zh ? "正在输入，按 Ctrl+Alt+F10 停止" : "Typing... Press Ctrl+Alt+F10 to stop.";
            case TrayStatusKey.TypingNoHotkey: return zh ? "正在输入，再点鼠标可停止" : "Typing... Click mouse anywhere to stop.";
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
        return lang == UiLanguage.Zh ? "1. 使用 Ctrl+C 复制文本。\r\n2. 左键点击 TypeTray 托盘图标。\r\n3. 30 秒内点击目标输入框。" : "1. Copy text to your clipboard (Ctrl+C).\r\n2. Left-click the TypeTray tray icon.\r\n3. Click the target input field within 30s.";
    }
    internal static string GuideOptionsHeading(UiLanguage lang) { return lang == UiLanguage.Zh ? "安全与兼容选项" : "Safety & Options"; }
    internal static string GuideStopBadge(UiLanguage lang) { return lang == UiLanguage.Zh ? "紧急停止：Ctrl+Alt+F10 | 点击鼠标 | 切换焦点" : "Stop: Ctrl+Alt+F10 | Mouse Click | Focus Change"; }
    internal static string GuideMultiLineNote(UiLanguage lang) { return lang == UiLanguage.Zh ? "提示：含换行或 Tab 的文本默认使用 Ctrl+V。" : "Note: Newlines or Tab use Ctrl+V automatically."; }
    internal static string GuideLangButton(UiLanguage lang) { return lang == UiLanguage.Zh ? "EN" : "中文"; }
    internal static string GuideCloseButton(UiLanguage lang) { return lang == UiLanguage.Zh ? "隐藏到托盘" : "Hide to Tray"; }
    internal static string GuideFooter(UiLanguage lang) { return "AGPL-3.0 + Commercial Dual-License | " + ContactEmail; }
}
