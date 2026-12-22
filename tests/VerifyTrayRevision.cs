using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows.Forms;

internal static class VerifyTrayRevision
{
    private const int TrayCallback = 0x0800;
    private const int LeftButtonUp = 0x0202;
    private const int HotkeyMessage = 0x0312;

    [STAThread]
    private static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string sample = "";

        try
        {
            Check(TextSanitizer.NormalizeLineEndings(null) == "", "Null text normalizes safely");
            Check(TextSanitizer.NormalizeLineEndings("a\r\nb\rc") == "a\nb\nc", "Line endings normalize consistently");
            string clean = TextSanitizer.StripControlAndInvalidSurrogates("a\0\ud800b\ud83d\ude80\udc00");
            Check(clean == "ab\ud83d\ude80", "NUL and invalid surrogate code units are removed");
            Check(TextSanitizer.TrimTrailingLineBreaks("one\n\n") == "one", "Trailing line breaks are trimmed");
            Check(!TextSanitizer.RequiresPasteMode("one\n\n") && TextSanitizer.RequiresPasteMode("one\ntwo"), "Only meaningful multiline content selects paste mode");
            Check(TextSanitizer.RequiresPasteMode("one\t"), "Tab text selects paste mode");
            string longTooltip = Localization.TruncateNotifyText(new string('x', 58) + "\ud83d\ude80" + new string('y', 10));
            Check(longTooltip.Length <= 63 && !(longTooltip.Length > 0 && char.IsHighSurrogate(longTooltip[longTooltip.Length - 1])), "Tooltip truncation preserves surrogate pairs");
            foreach (UiLanguage lang in Enum.GetValues(typeof(UiLanguage)))
                foreach (TrayStatusKey key in Enum.GetValues(typeof(TrayStatusKey)))
                    Check(("TypeTray | " + Localization.StatusText(lang, key)).Length <= 63, "Status tooltip fits for " + lang + " " + key);
            string prefs = Path.Combine(Path.GetTempPath(), "typetray-prefs-" + Guid.NewGuid().ToString("N") + ".txt");
            Localization.SetPreferencesPath(prefs);
            Localization.SavePreferences(new UserPreferences { Language = UiLanguage.Zh, PasteMode = true });
            Localization.SaveLanguage(UiLanguage.En);
            Check(Localization.LoadPreferences().PasteMode, "Saving language preserves paste preference");
            Localization.SavePreferences(new UserPreferences { Language = UiLanguage.Zh, PasteMode = true });
            UserPreferences loaded = Localization.LoadPreferences();
            Check(loaded.Language == UiLanguage.Zh && loaded.PasteMode, "Language and paste preference persist atomically");
            File.WriteAllText(prefs, "zh", new System.Text.UTF8Encoding(false));
            Check(Localization.LoadPreferences().Language == UiLanguage.Zh, "Legacy single-line preferences remain compatible");
            File.Delete(prefs);
            Localization.SetPreferencesPath(Path.Combine(Path.GetTempPath(), "typetray-unused-" + Guid.NewGuid().ToString("N")));
            using (var tray = new TrayTypingContext(delegate { return sample; }))
            {
                NotifyIcon icon = Get<NotifyIcon>(tray, "icon");
                Check(tray.MainForm == null && Application.OpenForms.Count == 0, "Tray process opens no form");
                Check(icon.Visible && Get<bool>(icon, "added"), "Windows accepted the tray icon");
                Check(icon.Icon != null && icon.Icon != SystemIcons.Application, "Custom Sketchbook GDI+ tray icon is active");
                Check(icon.Text.Length <= 63 && icon.Text.StartsWith("TypeTray | "), "Tray tooltip respects 63-char limit");
                using (var guide = new SketchbookGuideForm(icon.Icon, delegate { return UiLanguage.En; }, delegate { }, delegate { return false; }, delegate { }))
                    Check(guide.AutoScaleDimensions.Width > 0, "Guide form enables DPI scaling");
                tray.SetLanguage(UiLanguage.En, false);
                Check(icon.Text.Contains("Ready"), "English default localization renders cleanly");
                tray.SetLanguage(UiLanguage.Zh, false);
                Check(icon.Text.Contains("就绪"), "Chinese localization toggle updates tooltip live");
                tray.SetLanguage(UiLanguage.En, false);
                IntPtr iconWindow = Get<NativeWindow>(icon, "window").Handle;
                IntPtr hotkeyWindow = Get<NativeWindow>(tray, "hotkeyWindow").Handle;
                Check(NativeKeyboard.GetWindowProcessId(hotkeyWindow) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id, "Window process ID is returned correctly");
                Check(MouseClickWatcher.IsOwnProcessWindow(hotkeyWindow), "Own process window is detected correctly");

                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "Tray callback rejects empty sample");
                sample = "Example 123";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && !Get<bool>(tray, "paste"), "Tray callback arms single-line typing");
                Check(Get<string>(tray, "pendingText") == sample, "Single-line text is captured on arm");
                Check(Get<IntPtr>(Get<object>(tray, "mouse"), "hook") != IntPtr.Zero, "Mouse hook is registered");
                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "A second tray click cancels");

                sample = "Line 1\r\nLine 2";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && Get<bool>(tray, "paste"), "Line breaks select paste without Enter");
                Check(Get<string>(tray, "pendingText") == null, "Paste mode does not retain a text copy");
                SendMessage(hotkeyWindow, HotkeyMessage, new IntPtr(1), IntPtr.Zero);
                Check(Phase(tray) == "Idle", "Stop hotkey message clears the request");

                Get<ToolStripMenuItem>(tray, "pasteMode").Checked = true;
                sample = "Single line in compatibility mode";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && Get<bool>(tray, "paste"), "Compatibility mode uses paste for single-line text");

                // Stop the real timer so the test cannot dispatch text to the user's foreground app.
                Get<Timer>(tray, "timer").Stop();
                Run(tray, "OnMouseInput", true, new Point(-100000, -100000));
                Run(tray, "CheckClick", Get<long>(tray, "clickAt") + 900L);
                Check(Phase(tray) == "WaitingForClick", "Click without a matching foreground window keeps waiting");

                var nextPoint = new Point(200, 200);
                Run(tray, "OnMouseInput", true, nextPoint);
                Check(Phase(tray) == "CheckingClick" && Get<Point>(tray, "clickPoint") == nextPoint,
                    "The next click starts a new target check");
                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "A pending target check can be cancelled");

                bool reserved = NativeKeyboard.RegisterStopHotkey(hotkeyWindow, 11);
                try
                {
                    ClickTray(iconWindow);
                    Check(Phase(tray) == "WaitingForClick", "An unavailable stop hotkey does not block input");
                    Check(!Get<bool>(tray, "stopHotkeyRegistered"), "Hotkey collision is detected");
                    ClickTray(iconWindow);
                    Check(Get<IntPtr>(Get<object>(tray, "mouse"), "hook") == IntPtr.Zero, "Cancellation removes the mouse hook");
                }
                finally
                {
                    if (reserved)
                        NativeKeyboard.UnregisterHotKey(hotkeyWindow, 11);
                }
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void ClickTray(IntPtr window)
    {
        SendMessage(window, TrayCallback, IntPtr.Zero, new IntPtr(LeftButtonUp));
    }

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
    }

    private static string Phase(TrayTypingContext tray)
    {
        return Get<object>(tray, "phase").ToString();
    }

    private static T Get<T>(object instance, string name)
    {
        return (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
    }

    private static void Run(TrayTypingContext tray, string name, params object[] args)
    {
        tray.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(tray, args);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
