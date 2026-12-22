using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class TrayTypingContext : ApplicationContext
{
    private enum Phase { Idle, WaitingForClick, CheckingClick, Typing }

    private const int StopHotkeyId = 1;
    private const int ClickTimeout = 30000;
    private const int FocusSettleDelay = 260;
    private const int FocusCheckTimeout = 800;
    private const int ModifierHeldTimeout = 4000;

    private readonly Timer timer = new Timer { Interval = 15 };
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Icon idleIcon = SketchbookUI.CreateTrayIcon(false);
    private readonly Icon activeIcon = SketchbookUI.CreateTrayIcon(true);
    private readonly NotifyIcon icon = new NotifyIcon();
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripLabel statusItem = new ToolStripLabel();
    private readonly ToolStripMenuItem stop = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem pasteMode = new ToolStripMenuItem { CheckOnClick = true };
    private readonly ToolStripMenuItem guideItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem languageItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem exitItem = new ToolStripMenuItem();
    private readonly HotkeyWindow hotkeyWindow;
    private readonly MouseClickWatcher mouse;
    private readonly Func<string> readClipboard;

    private UiLanguage language;
    private TrayStatusKey lastStatus = TrayStatusKey.Ready;
    private SketchbookGuideForm guideForm;
    private Phase phase;
    private string pendingText;
    private uint clipboardSequence;
    private bool paste;
    private bool stopHotkeyRegistered;
    private int offset;
    private Point clickPoint;
    private bool interruptedByClick;
    private long clickAt;
    private long nextCharacterAt;
    private long modifierHeldSince;
    private IntPtr targetWindow;
    private IntPtr targetFocus;
    private bool initializing;

    internal TrayTypingContext() : this(delegate { return Clipboard.GetText(TextDataFormat.UnicodeText); })
    {
    }

    internal TrayTypingContext(Func<string> readClipboard)
    {
        this.readClipboard = readClipboard;
        UserPreferences preferences = Localization.LoadPreferences();
        language = preferences.Language;
        initializing = true;
        pasteMode.Checked = preferences.PasteMode;
        initializing = false;
        icon.Icon = idleIcon;
        mouse = new MouseClickWatcher(OnMouseInput);
        hotkeyWindow = new HotkeyWindow(delegate { Finish(TrayStatusKey.Stopped); });
        stop.Click += delegate { Finish(TrayStatusKey.Stopped); };
        pasteMode.CheckedChanged += delegate
        {
            if (!initializing)
                Localization.SavePreferences(new UserPreferences { Language = language, PasteMode = pasteMode.Checked });
            if (guideForm != null && !guideForm.IsDisposed)
                guideForm.SyncPasteCheckbox();
        };
        guideItem.Click += delegate { ShowGuideForm(); };
        languageItem.Click += delegate { ToggleLanguage(); };
        exitItem.Click += delegate { ExitThread(); };

        menu.Items.Add(statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(stop);
        menu.Items.Add(pasteMode);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(guideItem);
        menu.Items.Add(languageItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);
        icon.ContextMenuStrip = menu;
        ApplyLanguage();
        icon.MouseClick += OnTrayClick;
        timer.Tick += Tick;
        icon.Visible = true;
    }

    private void OnTrayClick(object sender, MouseEventArgs args)
    {
        if (args.Button != MouseButtons.Left)
            return;
        if (phase != Phase.Idle)
        {
            Finish(TrayStatusKey.Canceled);
            return;
        }

        string text;
        uint sequence;
        try
        {
            sequence = NativeKeyboard.GetClipboardSequenceNumber();
            text = readClipboard();
            uint currentSequence = NativeKeyboard.GetClipboardSequenceNumber();
            if (currentSequence != sequence)
            {
                // Reading a delayed-rendered clipboard format can change the sequence.
                sequence = currentSequence;
                text = readClipboard();
                if (NativeKeyboard.GetClipboardSequenceNumber() != sequence)
                {
                    SetStatus(TrayStatusKey.ClipboardChangedRetry);
                    return;
                }
            }
        }
        catch (ExternalException) { SetStatus(TrayStatusKey.ClipboardUnavailable); return; }
        catch (System.Threading.ThreadStateException) { SetStatus(TrayStatusKey.ClipboardUnavailable); return; }
        catch (OutOfMemoryException) { SetStatus(TrayStatusKey.ClipboardUnavailable); return; }
        Arm(text, sequence);
    }

    private void Arm(string text, uint sequence)
    {
        if (text == null) text = string.Empty;
        text = TextSanitizer.TrimTrailingLineBreaks(TextSanitizer.StripControlAndInvalidSurrogates(TextSanitizer.NormalizeLineEndings(text)));
        if (text.Length > TextSanitizer.MaxClipboardTextLength) { SetStatus(TrayStatusKey.TextTooLong); return; }
        if (text.Length == 0)
        {
            SetStatus(TrayStatusKey.CopyTextFirst);
            return;
        }
        if (!mouse.Start())
        {
            SetStatus(TrayStatusKey.MouseHookFailed);
            return;
        }

        stopHotkeyRegistered = NativeKeyboard.RegisterStopHotkey(hotkeyWindow.Handle, StopHotkeyId);
        paste = pasteMode.Checked || text.IndexOf('\n') >= 0 || text.IndexOf('\t') >= 0;
        pendingText = paste ? null : text;
        clipboardSequence = sequence;
        offset = 0;
        phase = Phase.WaitingForClick;
        stop.Enabled = true;
        pasteMode.Enabled = false;
        if (guideForm != null && !guideForm.IsDisposed) guideForm.SetOptionsEnabled(false);
        icon.Icon = activeIcon;
        SetStatus(stopHotkeyRegistered ? TrayStatusKey.WaitingForClick : TrayStatusKey.WaitingForClickNoHotkey);
        clock.Restart();
        timer.Start();
    }

    // The hook records the click and lets Windows deliver it before the timer checks focus.
    private void OnMouseInput(bool leftButtonReleased, Point point)
    {
        if (phase == Phase.Typing)
        {
            if (!leftButtonReleased)
                interruptedByClick = true;
        }
        else if (leftButtonReleased && (phase == Phase.WaitingForClick || phase == Phase.CheckingClick))
        {
            clickPoint = point;
            clickAt = clock.ElapsedMilliseconds;
            phase = Phase.CheckingClick;
        }
    }

    private void Tick(object sender, EventArgs args)
    {
        if (interruptedByClick)
        {
            Finish(TrayStatusKey.InterruptedByClick);
            return;
        }

        long now = clock.ElapsedMilliseconds;
        if (phase == Phase.WaitingForClick && now >= ClickTimeout)
        {
            Finish(TrayStatusKey.ClickTimeout);
            return;
        }
        switch (phase)
        {
            case Phase.CheckingClick:
                CheckClick(now);
                break;
            case Phase.Typing:
                TypeNext(now);
                break;
        }
    }

    private void CheckClick(long now)
    {
        if (now - clickAt < FocusSettleDelay)
            return;
        IntPtr window = NativeKeyboard.GetForegroundWindow();
        IntPtr root = MouseClickWatcher.RootWindowAt(clickPoint);
        IntPtr focus = (root == window || root == IntPtr.Zero && MouseClickWatcher.PointInWindow(window, clickPoint)) && !MouseClickWatcher.IsShellSurface(window) && !MouseClickWatcher.IsOwnProcessWindow(window)
            ? NativeKeyboard.GetFocusedControl(window)
            : IntPtr.Zero;
        if (focus == IntPtr.Zero)
        {
            if (now - clickAt >= FocusCheckTimeout)
            {
                // Clicking outside the overflow can dismiss it without activating the target.
                phase = Phase.WaitingForClick;
                SetStatus(TrayStatusKey.NoTargetFocus);
            }
            return;
        }

        targetWindow = window;
        targetFocus = focus;
        phase = Phase.Typing;
        nextCharacterAt = now;
        SetStatus(stopHotkeyRegistered ? TrayStatusKey.Typing : TrayStatusKey.TypingNoHotkey);
    }

    private bool TargetStillFocused()
    {
        return NativeKeyboard.GetForegroundWindow() == targetWindow &&
            NativeKeyboard.GetFocusedControl(targetWindow) == targetFocus;
    }

    private void TypeNext(long now)
    {
        if (!TargetStillFocused())
        {
            Finish(TrayStatusKey.FocusChanged);
            return;
        }
        if (NativeKeyboard.ModifierIsPressed()) { if (modifierHeldSince == 0) modifierHeldSince = now; else if (now - modifierHeldSince >= ModifierHeldTimeout) Finish(TrayStatusKey.ModifierHeldTimeout); return; }
        modifierHeldSince = 0;
        if (now < nextCharacterAt) return;
        if (paste)
        {
            if (clipboardSequence == 0 || NativeKeyboard.GetClipboardSequenceNumber() != clipboardSequence)
                Finish(TrayStatusKey.ClipboardChangedBeforePaste);
            else { NativeKeyboard.SendResult pasteResult; bool sent = NativeKeyboard.SendPaste(out pasteResult); Finish(pasteResult == NativeKeyboard.SendResult.AccessDeniedUipi ? TrayStatusKey.BlockedByAdminWindow : sent ? TrayStatusKey.PasteSent : TrayStatusKey.PasteFailed); }
            return;
        }
        NativeKeyboard.SendResult sendResult;
        if (!NativeKeyboard.SendNextCharacter(pendingText, ref offset, out sendResult))
        {
            Finish(sendResult == NativeKeyboard.SendResult.AccessDeniedUipi ? TrayStatusKey.BlockedByAdminWindow : TrayStatusKey.SendKeyFailed);
            return;
        }
        if (offset == pendingText.Length)
            Finish(TrayStatusKey.AllKeysSent);
        else
            nextCharacterAt = now + TextSanitizer.StandardTypingInterval;
    }

    private void Finish(TrayStatusKey status)
    {
        if (phase == Phase.Idle)
            return;
        timer.Stop();
        clock.Stop();
        mouse.Stop();
        if (stopHotkeyRegistered)
        {
            NativeKeyboard.UnregisterHotKey(hotkeyWindow.Handle, StopHotkeyId);
            stopHotkeyRegistered = false;
        }
        pendingText = null;
        clipboardSequence = 0;
        interruptedByClick = false;
        modifierHeldSince = 0;
        phase = Phase.Idle;
        stop.Enabled = false;
        pasteMode.Enabled = true;
        if (guideForm != null && !guideForm.IsDisposed) guideForm.SetOptionsEnabled(true);
        icon.Icon = idleIcon;
        SetStatus(status);
    }

    private void ToggleLanguage()
    {
        SetLanguage(language == UiLanguage.En ? UiLanguage.Zh : UiLanguage.En, true);
    }

    internal void SetLanguage(UiLanguage nextLanguage, bool persist)
    {
        language = nextLanguage;
        if (persist)
            Localization.SavePreferences(new UserPreferences { Language = language, PasteMode = pasteMode.Checked });
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        stop.Text = Localization.MenuStop(language);
        pasteMode.Text = Localization.MenuPasteMode(language);
        guideItem.Text = Localization.MenuGuide(language);
        languageItem.Text = Localization.MenuToggleLanguage(language);
        exitItem.Text = Localization.MenuExit(language);
        SetStatus(lastStatus);
        if (guideForm != null && !guideForm.IsDisposed)
            guideForm.RefreshLanguage();
    }

    private void ShowGuideForm()
    {
        if (guideForm == null || guideForm.IsDisposed)
        {
            guideForm = new SketchbookGuideForm(
                idleIcon,
                delegate { return language; },
                ToggleLanguage,
                delegate { return pasteMode.Checked; },
                delegate(bool val) { pasteMode.Checked = val; });
        }
        guideForm.RefreshLanguage();
        guideForm.Show();
        guideForm.BringToFront();
        guideForm.Activate();
    }

    private void SetStatus(TrayStatusKey status)
    {
        lastStatus = status;
        icon.Text = Localization.TrayTooltip(language, status);
        statusItem.Text = Localization.StatusPrefix(language) + Localization.StatusText(language, status);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Finish(TrayStatusKey.Stopped);
            if (guideForm != null && !guideForm.IsDisposed)
                guideForm.Dispose();
            icon.Visible = false;
            icon.Dispose();
            idleIcon.Dispose();
            activeIcon.Dispose();
            menu.Dispose();
            timer.Dispose();
            mouse.Dispose();
            hotkeyWindow.DestroyHandle();
        }
        base.Dispose(disposing);
    }
}
