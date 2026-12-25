using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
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
        string rewrittenPaste = null;

        try
        {
            VerifySanitizerAndScancodes();
            VerifyIntegrityAndMouseHelpers();
            VerifyCommandLineParsing();
            VerifyLocalizationAndPersistence();

            Localization.SetPreferencesPath(Path.Combine(Path.GetTempPath(), "typetray-unused-" + Guid.NewGuid().ToString("N")));
            using (var tray = new TrayTypingContext(
                delegate { return sample; },
                delegate(string value) { rewrittenPaste = value; },
                false))
            {
                NotifyIcon icon = Get<NotifyIcon>(tray, "icon");
                Check(tray.MainForm == null && Application.OpenForms.Count == 0, "Tray process opens no form");
                Check(icon.Visible && Get<bool>(icon, "added"), "Windows accepted the tray icon");
                Check(icon.Icon != null && icon.Icon != SystemIcons.Application, "Custom Sketchbook GDI+ tray icon is active");
                Check(icon.Text.Length <= 63 && icon.Text.StartsWith("TypeTray | "), "Tray tooltip respects 63-char limit");

                UserPreferences guidePrefs = new UserPreferences();
                using (var guide = new SketchbookGuideForm(icon.Icon, delegate { return guidePrefs; }, delegate(UserPreferences next) { guidePrefs = next; }))
                {
                    Check(guide.AutoScaleDimensions.Width > 0, "Guide form enables DPI scaling");
                    guidePrefs.Language = UiLanguage.En;
                    guide.RefreshLanguage();
                    Size enSize = guide.PreferredSize;
                    guidePrefs.Language = UiLanguage.Zh;
                    guide.RefreshLanguage();
                    Size zhSize = guide.PreferredSize;
                    Check(enSize.Width > 0 && enSize.Height > 0 && zhSize.Width > 0 && zhSize.Height > 0, "Guide form recomputes layout cleanly across EN/ZH");
                }

                tray.SetLanguage(UiLanguage.En, false);
                Check(icon.Text.Contains("Ready"), "English default localization renders cleanly");
                tray.SetLanguage(UiLanguage.Zh, false);
                Check(icon.Text.Contains("就绪"), "Chinese localization toggle updates tooltip live");
                tray.SetLanguage(UiLanguage.En, false);

                IntPtr iconWindow = Get<NativeWindow>(icon, "window").Handle;
                IntPtr hotkeyWindow = Get<NativeWindow>(tray, "hotkeyWindow").Handle;
                Check(NativeKeyboard.GetWindowProcessId(hotkeyWindow) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id, "Window process ID is returned correctly");
                Check(MouseClickWatcher.IsOwnProcessWindow(hotkeyWindow), "Own process window is detected correctly");
                Check(!ProcessIntegrity.IsWindowBlockedByUipi(hotkeyWindow), "Own process window is never blocked by UIPI");

                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "Tray callback rejects empty sample");

                sample = "Example 123";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && !Get<bool>(tray, "paste"), "Tray callback arms single-line typing");
                Check(Get<string>(tray, "pendingText") == sample, "Single-line text is captured on arm");
                Check(Get<IntPtr>(Get<object>(tray, "mouse"), "hook") != IntPtr.Zero, "Mouse hook is registered");
                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "A second tray click cancels");

                // Global Arm hotkey arms and cancels cleanly.
                SendMessage(hotkeyWindow, HotkeyMessage, new IntPtr(HotkeyWindow.ArmHotkeyId), IntPtr.Zero);
                Check(Phase(tray) == "WaitingForClick", "Global Arm hotkey arms from clipboard");
                SendMessage(hotkeyWindow, HotkeyMessage, new IntPtr(HotkeyWindow.EscapeHotkeyId), IntPtr.Zero);
                Check(Phase(tray) == "Idle" && Get<TrayStatusKey>(tray, "lastStatus") == TrayStatusKey.Canceled, "Esc hotkey cancels WaitingForClick");

                // Right-click cancels during WaitingForClick and CheckingClick.
                ClickTray(iconWindow);
                Get<Timer>(tray, "timer").Stop();
                Run(tray, "OnMouseInput", MouseInputKind.RightDown, Point.Empty);
                Run(tray, "Tick", null, EventArgs.Empty);
                Check(Phase(tray) == "Idle" && Get<TrayStatusKey>(tray, "lastStatus") == TrayStatusKey.Canceled, "Right-click cancels WaitingForClick");

                ClickTray(iconWindow);
                Get<Timer>(tray, "timer").Stop();
                Run(tray, "OnMouseInput", MouseInputKind.LeftClick, new Point(200, 200));
                Check(Phase(tray) == "CheckingClick", "Left-click advances to CheckingClick");
                Run(tray, "OnMouseInput", MouseInputKind.RightDown, Point.Empty);
                Run(tray, "Tick", null, EventArgs.Empty);
                Check(Phase(tray) == "Idle" && Get<TrayStatusKey>(tray, "lastStatus") == TrayStatusKey.Canceled, "Right-click cancels CheckingClick");

                // Esc and Right-click also cancel Typing phase.
                ClickTray(iconWindow);
                Get<Timer>(tray, "timer").Stop();
                SetPhase(tray, "Typing");
                SendMessage(hotkeyWindow, HotkeyMessage, new IntPtr(HotkeyWindow.EscapeHotkeyId), IntPtr.Zero);
                Check(Phase(tray) == "Idle" && Get<TrayStatusKey>(tray, "lastStatus") == TrayStatusKey.Stopped, "Esc hotkey stops Typing");

                ClickTray(iconWindow);
                Get<Timer>(tray, "timer").Stop();
                SetPhase(tray, "Typing");
                Run(tray, "OnMouseInput", MouseInputKind.RightDown, Point.Empty);
                Run(tray, "Tick", null, EventArgs.Empty);
                Check(Phase(tray) == "Idle" && Get<TrayStatusKey>(tray, "lastStatus") == TrayStatusKey.InterruptedByClick, "Right-click interrupts Typing");

                // Multiline default uses paste; clean clipboard keeps pendingPasteText null.
                sample = "Line 1\r\nLine 2";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && Get<bool>(tray, "paste"), "Default multiline option selects paste");
                Check(Get<string>(tray, "pendingText") == null && Get<string>(tray, "pendingPasteText") == null, "Clean paste payload does not retain a text copy");
                SendMessage(hotkeyWindow, HotkeyMessage, new IntPtr(HotkeyWindow.StopHotkeyId), IntPtr.Zero);
                Check(Phase(tray) == "Idle", "Stop hotkey message clears the request");

                // Dirty paste payload (trailing newline / Bidi control) stages sanitized clipboard rewrite.
                sample = "echo\u202E ok\r\n";
                Get<ToolStripMenuItem>(tray, "pasteMode").Checked = true;
                ClickTray(iconWindow);
                Check(Get<bool>(tray, "paste") && Get<string>(tray, "pendingPasteText") == "echo ok", "Paste mode stages sanitized text without trailing newline or Bidi controls");
                Check(rewrittenPaste == null, "Clipboard is not modified before target confirmation");
                ClickTray(iconWindow);

                // Disabling Auto-Paste Multiline allows typing Enter/Tab directly.
                Get<ToolStripMenuItem>(tray, "pasteMode").Checked = false;
                Get<ToolStripMenuItem>(tray, "autoPasteMultiline").Checked = false;
                sample = "Line 1\r\nLine 2";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && !Get<bool>(tray, "paste"), "Unchecking Auto-Paste Multiline enables direct multiline typing");
                Check(Get<string>(tray, "pendingText") == "Line 1\nLine 2", "Multiline typing retains normalized newlines");
                ClickTray(iconWindow);
                Get<ToolStripMenuItem>(tray, "autoPasteMultiline").Checked = true;

                // Scancode mode & mutual exclusion with pasteMode + speed preset intervals.
                Get<ToolStripMenuItem>(tray, "pasteMode").Checked = true;
                Get<ToolStripMenuItem>(tray, "scancodeMode").Checked = true;
                Check(!Get<ToolStripMenuItem>(tray, "pasteMode").Checked, "Enabling Scancode mode disables single-line paste mode");
                tray.SetSpeed(TypingSpeed.Fast, false);
                sample = "VM_Console!123";
                ClickTray(iconWindow);
                Check(Get<bool>(tray, "useScancodeForRun") && Get<int>(tray, "typingIntervalForRun") == 20, "Scancode mode and Fast 20ms interval apply on arm");
                ClickTray(iconWindow);
                tray.SetSpeed(TypingSpeed.Slow, false);
                ClickTray(iconWindow);
                Check(Get<int>(tray, "typingIntervalForRun") == 110, "Slow 110ms interval applies on arm");
                ClickTray(iconWindow);

                Get<ToolStripMenuItem>(tray, "pasteMode").Checked = true;
                Check(!Get<ToolStripMenuItem>(tray, "scancodeMode").Checked, "Enabling paste mode disables Scancode mode");
                sample = "Single line in compatibility mode";
                ClickTray(iconWindow);
                Check(Phase(tray) == "WaitingForClick" && Get<bool>(tray, "paste"), "Compatibility mode uses paste for single-line text");

                // Stop the real timer so the test cannot dispatch text to the user's foreground app.
                Get<Timer>(tray, "timer").Stop();
                Run(tray, "OnMouseInput", MouseInputKind.LeftClick, new Point(-100000, -100000));
                Run(tray, "CheckClick", Get<long>(tray, "clickAt") + 900L);
                Check(Phase(tray) == "WaitingForClick", "Click without a matching foreground window keeps waiting");

                var nextPoint = new Point(200, 200);
                Run(tray, "OnMouseInput", MouseInputKind.LeftClick, nextPoint);
                Check(Phase(tray) == "CheckingClick" && Get<Point>(tray, "clickPoint") == nextPoint, "The next click starts a new target check");
                ClickTray(iconWindow);
                Check(Phase(tray) == "Idle", "A pending target check can be canceled");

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
                    if (reserved) NativeKeyboard.UnregisterHotKey(hotkeyWindow, 11);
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

    private static void VerifySanitizerAndScancodes()
    {
        Check(TextSanitizer.NormalizeLineEndings(null) == "", "Null text normalizes safely");
        Check(TextSanitizer.NormalizeLineEndings("a\r\nb\rc") == "a\nb\nc", "Line endings normalize consistently");
        string clean = TextSanitizer.StripControlAndInvalidSurrogates("a\0\x07\x0B\x1B\x7F\u200E\u202E\u2066\ud800b\t\n\ud83d\ude80\udc00");
        Check(clean == "ab\t\n\ud83d\ude80", "C0 controls, DEL, Bidi controls, and invalid surrogates are stripped while preserving tab/newline/emoji");
        Check(TextSanitizer.TrimTrailingLineBreaks("one\n\n") == "one", "Trailing line breaks are trimmed");
        Check(!TextSanitizer.ContainsMultilineOrTab(TextSanitizer.SanitizeForClipboard("one\n\n"))
            && TextSanitizer.ContainsMultilineOrTab(TextSanitizer.SanitizeForClipboard("one\ntwo")),
            "Only internal multiline content triggers multiline detection");
        Check(TextSanitizer.ContainsMultilineOrTab(TextSanitizer.SanitizeForClipboard("one\t")), "Tab text triggers multiline/tab detection");
        Check(TextSanitizer.GetTypingInterval(TypingSpeed.Fast) == 20
            && TextSanitizer.GetTypingInterval(TypingSpeed.Standard) == 55
            && TextSanitizer.GetTypingInterval(TypingSpeed.Slow) == 110,
            "Speed presets map to 20ms / 55ms / 110ms");

        ushort code;
        bool shift;
        for (int c = 0x20; c <= 0x7E; c++)
            Check(ScancodeMap.TryMap((char)c, out code, out shift) && code != 0, "Scancode exists for ASCII 0x" + c.ToString("X2"));
        Check(ScancodeMap.TryMap('\n', out code, out shift) && code == 0x1C && !shift, "Enter scancode maps to 0x1C");
        Check(ScancodeMap.TryMap('\t', out code, out shift) && code == 0x0F && !shift, "Tab scancode maps to 0x0F");
        Check(ScancodeMap.TryMap('a', out code, out shift) && code == 0x1E && !shift, "Lowercase 'a' maps to 0x1E unshifted");
        Check(ScancodeMap.TryMap('A', out code, out shift) && code == 0x1E && shift, "Uppercase 'A' maps to 0x1E shifted");
        Check(ScancodeMap.TryMap('!', out code, out shift) && code == 0x02 && shift, "Symbol '!' maps to 0x02 shifted");
        Check(ScancodeMap.TryMap('|', out code, out shift) && code == 0x2B && shift, "Symbol '|' maps to 0x2B shifted");
        Check(!ScancodeMap.TryMap('中', out code, out shift), "Non-ASCII returns false for Unicode fallback");
    }

    private static void VerifyIntegrityAndMouseHelpers()
    {
        uint myLevel;
        Check(ProcessIntegrity.TryGetCurrentIntegrityLevel(out myLevel) && myLevel >= ProcessIntegrity.IntegrityLow,
            "Current process integrity level is readable");
        Check(ProcessIntegrity.IsHigherIntegrity(ProcessIntegrity.IntegrityMedium, ProcessIntegrity.IntegrityHigh),
            "Medium to High is detected as UIPI-blocked");
        Check(!ProcessIntegrity.IsHigherIntegrity(ProcessIntegrity.IntegrityMedium, ProcessIntegrity.IntegrityMedium),
            "Equal integrity levels are allowed");
        Check(!ProcessIntegrity.IsHigherIntegrity(ProcessIntegrity.IntegrityHigh, ProcessIntegrity.IntegrityMedium),
            "Higher to lower integrity level is allowed");
        Check(!ProcessIntegrity.IsWindowBlockedByUipi(IntPtr.Zero), "Null window handle returns false safely");

        Check(!MouseClickWatcher.IsInjectedMouseFlags(0)
            && MouseClickWatcher.IsInjectedMouseFlags(0x01)
            && MouseClickWatcher.IsInjectedMouseFlags(0x02),
            "Injected low-level mouse hook flags are filtered");
        Check(MouseClickWatcher.ExceedsDragThreshold(new Point(0, 0), new Point(10, 0), new Size(4, 4), 96u),
            "10px move exceeds drag threshold at 96 DPI");
        Check(!MouseClickWatcher.ExceedsDragThreshold(new Point(0, 0), new Point(10, 0), new Size(4, 4), 192u),
            "10px tremor is tolerated at 192 DPI (200% scaling)");

        bool exitSignaled = false;
        var exitProbe = new HotkeyWindow(delegate { }, delegate { }, delegate { }, delegate { exitSignaled = true; }, false);
        try
        {
            Check(HotkeyWindow.RequestExitMessage != 0, "Single-instance exit message is registered");
            SendMessage(exitProbe.Handle, unchecked((uint)HotkeyWindow.RequestExitMessage), IntPtr.Zero, IntPtr.Zero);
            Check(exitSignaled, "Single-instance exit message triggers graceful shutdown callback");
        }
        finally
        {
            exitProbe.DestroyHandle();
        }
    }

    private static void VerifyCommandLineParsing()
    {
        string mode;
        string path;
        bool scancode;
        Check(CommandLine.TryParseArgs(new[] { "open", "sample.txt" }, out mode, out path, out scancode)
            && mode == "open" && path == "sample.txt" && !scancode, "CLI parses standard open command");
        Check(CommandLine.TryParseArgs(new[] { "open", "--scancode", "sample.txt" }, out mode, out path, out scancode)
            && mode == "open" && path == "sample.txt" && scancode, "CLI parses --scancode before file path");
        Check(CommandLine.TryParseArgs(new[] { "test", "sample.txt", "--scancode" }, out mode, out path, out scancode)
            && mode == "test" && path == "sample.txt" && scancode, "CLI parses --scancode after file path");
        Check(!CommandLine.TryParseArgs(new[] { "invalid", "sample.txt" }, out mode, out path, out scancode), "CLI rejects unknown subcommand");
        Check(!CommandLine.TryParseArgs(new[] { "open", "--unknown", "sample.txt" }, out mode, out path, out scancode), "CLI rejects unknown flag");
        Check(!CommandLine.TryParseArgs(new[] { "open", "--scancode", "--scancode" }, out mode, out path, out scancode), "CLI rejects missing file path");
    }

    private static void VerifyLocalizationAndPersistence()
    {
        string longTooltip = Localization.TruncateNotifyText(new string('x', 58) + "\ud83d\ude80" + new string('y', 10));
        Check(longTooltip.Length <= 63 && !(longTooltip.Length > 0 && char.IsHighSurrogate(longTooltip[longTooltip.Length - 1])),
            "Tooltip truncation preserves surrogate pairs");
        foreach (UiLanguage lang in Enum.GetValues(typeof(UiLanguage)))
            foreach (TrayStatusKey key in Enum.GetValues(typeof(TrayStatusKey)))
                Check(("TypeTray | " + Localization.StatusText(lang, key)).Length <= 63, "Status tooltip fits for " + lang + " " + key);

        Check(!HasCjk(Localization.StatusPrefix(UiLanguage.En))
            && !HasCjk(Localization.MenuArm(UiLanguage.En))
            && !HasCjk(Localization.MenuStop(UiLanguage.En))
            && !HasCjk(Localization.MenuScancodeMode(UiLanguage.En))
            && !HasCjk(Localization.MenuPasteMode(UiLanguage.En))
            && !HasCjk(Localization.MenuAutoPasteMultiline(UiLanguage.En))
            && !HasCjk(Localization.MenuSpeed(UiLanguage.En))
            && !HasCjk(Localization.SpeedOption(UiLanguage.En, TypingSpeed.Fast))
            && !HasCjk(Localization.SpeedOption(UiLanguage.En, TypingSpeed.Standard))
            && !HasCjk(Localization.SpeedOption(UiLanguage.En, TypingSpeed.Slow))
            && !HasCjk(Localization.MenuGuide(UiLanguage.En))
            && !HasCjk(Localization.MenuExit(UiLanguage.En))
            && !HasCjk(Localization.GuideTitle(UiLanguage.En))
            && !HasCjk(Localization.GuideSubtitle(UiLanguage.En))
            && !HasCjk(Localization.GuideStepsHeading(UiLanguage.En))
            && !HasCjk(Localization.GuideStepsBody(UiLanguage.En))
            && !HasCjk(Localization.GuideOptionsHeading(UiLanguage.En))
            && !HasCjk(Localization.GuideStopBadge(UiLanguage.En))
            && !HasCjk(Localization.GuideMultiLineNote(UiLanguage.En))
            && !HasCjk(Localization.GuideCloseButton(UiLanguage.En))
            && !HasCjk(Localization.GuideFooter(UiLanguage.En)),
            "All English UI strings contain zero CJK characters");
        foreach (TrayStatusKey key in Enum.GetValues(typeof(TrayStatusKey)))
            Check(!HasCjk(Localization.StatusText(UiLanguage.En, key)), "English status contains no CJK for " + key);

        string prefs = Path.Combine(Path.GetTempPath(), "typetray-prefs-" + Guid.NewGuid().ToString("N") + ".txt");
        Localization.SetPreferencesPath(prefs);
        Localization.SavePreferences(new UserPreferences
        {
            Language = UiLanguage.Zh,
            PasteMode = false,
            ScancodeMode = true,
            AutoPasteMultiline = false,
            Speed = TypingSpeed.Fast
        });
        Localization.SaveLanguage(UiLanguage.En);
        UserPreferences afterLang = Localization.LoadPreferences();
        Check(afterLang.Language == UiLanguage.En && afterLang.ScancodeMode && !afterLang.AutoPasteMultiline && afterLang.Speed == TypingSpeed.Fast,
            "Saving language preserves scancode, multiline, and speed preferences");

        Localization.SavePreferences(new UserPreferences
        {
            Language = UiLanguage.Zh,
            PasteMode = true,
            ScancodeMode = false,
            AutoPasteMultiline = true,
            Speed = TypingSpeed.Slow
        });
        UserPreferences loaded = Localization.LoadPreferences();
        Check(loaded.Language == UiLanguage.Zh && loaded.PasteMode && !loaded.ScancodeMode && loaded.AutoPasteMultiline && loaded.Speed == TypingSpeed.Slow,
            "All preferences persist atomically");

        File.WriteAllText(prefs, "zh", new UTF8Encoding(false));
        UserPreferences legacy = Localization.LoadPreferences();
        Check(legacy.Language == UiLanguage.Zh && legacy.AutoPasteMultiline && legacy.Speed == TypingSpeed.Standard,
            "Legacy single-line preferences remain compatible with safe defaults");
        File.Delete(prefs);
    }

    private static void ClickTray(IntPtr window)
    {
        SendMessage(window, TrayCallback, IntPtr.Zero, new IntPtr(LeftButtonUp));
    }

    private static bool HasCjk(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if ((c >= '\u4e00' && c <= '\u9fff') || (c >= '\u3000' && c <= '\u303f') || (c >= '\uff00' && c <= '\uffef'))
                return true;
        return false;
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

    private static void SetPhase(TrayTypingContext tray, string phaseName)
    {
        FieldInfo field = typeof(TrayTypingContext).GetField("phase", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(tray, Enum.Parse(field.FieldType, phaseName));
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
