using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class TrayTypingContext : ApplicationContext
{
    private enum Phase { Idle, WaitingForClick, CheckingClick, Typing }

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
    private readonly ToolStripMenuItem armItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem stop = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem scancodeMode = new ToolStripMenuItem { CheckOnClick = true };
    private readonly ToolStripMenuItem pasteMode = new ToolStripMenuItem { CheckOnClick = true };
    private readonly ToolStripMenuItem autoPasteMultiline = new ToolStripMenuItem { CheckOnClick = true };
    private readonly ToolStripMenuItem speedMenu = new ToolStripMenuItem();
    private readonly ToolStripMenuItem speedFast = new ToolStripMenuItem();
    private readonly ToolStripMenuItem speedStandard = new ToolStripMenuItem();
    private readonly ToolStripMenuItem speedSlow = new ToolStripMenuItem();
    private readonly ToolStripMenuItem guideItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem languageItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem exitItem = new ToolStripMenuItem();
    private readonly HotkeyWindow hotkeyWindow;
    private readonly MouseClickWatcher mouse;
    private readonly Func<string> readClipboard;
    private readonly Action<string> writeClipboard;

    private UiLanguage language;
    private TypingSpeed typingSpeed = TypingSpeed.Standard;
    private TrayStatusKey lastStatus = TrayStatusKey.Ready;
    private SketchbookGuideForm guideForm;
    private Phase phase;
    private string pendingText;
    private string pendingPasteText;
    private uint clipboardSequence;
    private bool paste;
    private bool useScancodeForRun;
    private int typingIntervalForRun = TextSanitizer.StandardTypingInterval;
    private bool armHotkeyRegistered;
    private bool stopHotkeyRegistered;
    private bool escapeHotkeyRegistered;
    private int offset;
    private Point clickPoint;
    private bool interruptedByClick;
    private bool canceledByRightClick;
    private long clickAt;
    private long nextCharacterAt;
    private long modifierHeldSince;
    private IntPtr targetWindow;
    private IntPtr targetFocus;
    private bool syncingOptions;

    internal TrayTypingContext()
        : this(
            delegate { return Clipboard.GetText(TextDataFormat.UnicodeText); },
            delegate(string value) { Clipboard.SetText(value, TextDataFormat.UnicodeText); },
            true)
    {
    }

    internal TrayTypingContext(Func<string> readClipboard)
        : this(readClipboard, delegate { }, false)
    {
    }

    internal TrayTypingContext(Func<string> readClipboard, Action<string> writeClipboard, bool advertiseControlWindow)
    {
        this.readClipboard = readClipboard;
        this.writeClipboard = writeClipboard;
        LoadInitialPreferences();

        icon.Icon = idleIcon;
        mouse = new MouseClickWatcher(OnMouseInput);
        hotkeyWindow = new HotkeyWindow(
            delegate { Finish(TrayStatusKey.Stopped); },
            delegate { TriggerArmOrCancel(); },
            delegate { CancelActive(); },
            delegate { ExitThread(); },
            advertiseControlWindow);
        armHotkeyRegistered = NativeKeyboard.RegisterArmHotkey(hotkeyWindow.Handle, HotkeyWindow.ArmHotkeyId);

        InitializeMenu();
        icon.ContextMenuStrip = menu;
        ApplyLanguage();
        icon.MouseClick += OnTrayClick;
        timer.Tick += Tick;
        icon.Visible = true;
    }

    internal void RequestExitFromAnyThread()
    {
        hotkeyWindow.PostExitFromAnyThread();
    }

    private void OnTrayClick(object sender, MouseEventArgs args)
    {
        if (args.Button != MouseButtons.Left) return;
        TriggerArmOrCancel();
    }

    private void TriggerArmOrCancel()
    {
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
                // Reading a delayed-rendered clipboard format can advance the sequence number.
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

    private void Arm(string rawText, uint sequence)
    {
        if (rawText == null) rawText = string.Empty;
        string sanitized = TextSanitizer.SanitizeForClipboard(rawText);
        if (sanitized.Length > TextSanitizer.MaxClipboardTextLength) { SetStatus(TrayStatusKey.TextTooLong); return; }
        if (sanitized.Length == 0) { SetStatus(TrayStatusKey.CopyTextFirst); return; }
        if (!mouse.Start()) { SetStatus(TrayStatusKey.MouseHookFailed); return; }

        stopHotkeyRegistered = NativeKeyboard.RegisterStopHotkey(hotkeyWindow.Handle, HotkeyWindow.StopHotkeyId);
        escapeHotkeyRegistered = NativeKeyboard.RegisterEscapeHotkey(hotkeyWindow.Handle, HotkeyWindow.EscapeHotkeyId);
        bool hasMultiline = TextSanitizer.ContainsMultilineOrTab(sanitized);
        paste = pasteMode.Checked || (autoPasteMultiline.Checked && hasMultiline);
        useScancodeForRun = !paste && scancodeMode.Checked;
        typingIntervalForRun = TextSanitizer.GetTypingInterval(typingSpeed);

        if (paste)
        {
            string pastePayload = sanitized.Replace("\n", "\r\n");
            pendingPasteText = string.Equals(rawText, pastePayload, StringComparison.Ordinal) ? null : pastePayload;
            pendingText = null;
        }
        else
        {
            pendingText = sanitized;
            pendingPasteText = null;
        }

        clipboardSequence = sequence;
        offset = 0;
        interruptedByClick = false;
        canceledByRightClick = false;
        phase = Phase.WaitingForClick;
        stop.Enabled = true;
        SetOptionsEnabled(false);
        icon.Icon = activeIcon;
        SetStatus(stopHotkeyRegistered ? TrayStatusKey.WaitingForClick : TrayStatusKey.WaitingForClickNoHotkey);
        clock.Restart();
        timer.Start();
    }

    private void CancelActive()
    {
        if (phase == Phase.Typing) Finish(TrayStatusKey.Stopped);
        else if (phase != Phase.Idle) Finish(TrayStatusKey.Canceled);
    }

    // The hook records input and lets Windows deliver it before the timer checks focus or aborts.
    private void OnMouseInput(MouseInputKind kind, Point point)
    {
        if (kind == MouseInputKind.RightDown)
        {
            if (phase == Phase.Typing) interruptedByClick = true;
            else if (phase == Phase.WaitingForClick || phase == Phase.CheckingClick) canceledByRightClick = true;
            return;
        }
        if (phase == Phase.Typing)
        {
            if (kind != MouseInputKind.LeftClick)
                interruptedByClick = true;
        }
        else if (kind == MouseInputKind.LeftClick && (phase == Phase.WaitingForClick || phase == Phase.CheckingClick))
        {
            clickPoint = point;
            clickAt = clock.ElapsedMilliseconds;
            phase = Phase.CheckingClick;
        }
    }

    private void Tick(object sender, EventArgs args)
    {
        if (canceledByRightClick) { Finish(TrayStatusKey.Canceled); return; }
        if (interruptedByClick) { Finish(TrayStatusKey.InterruptedByClick); return; }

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
        if (now - clickAt < FocusSettleDelay) return;
        IntPtr window = NativeKeyboard.GetForegroundWindow();
        IntPtr root = MouseClickWatcher.RootWindowAt(clickPoint);
        IntPtr focus = (root == window || (root == IntPtr.Zero && MouseClickWatcher.PointInWindow(window, clickPoint)))
            && !MouseClickWatcher.IsShellSurface(window)
            && !MouseClickWatcher.IsOwnProcessWindow(window)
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

        if (ProcessIntegrity.IsWindowBlockedByUipi(window))
        {
            Finish(TrayStatusKey.BlockedByAdminWindow);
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
        if (!TargetStillFocused()) { Finish(TrayStatusKey.FocusChanged); return; }
        if (NativeKeyboard.ModifierIsPressed())
        {
            if (modifierHeldSince == 0) modifierHeldSince = now;
            else if (now - modifierHeldSince >= ModifierHeldTimeout) Finish(TrayStatusKey.ModifierHeldTimeout);
            return;
        }
        modifierHeldSince = 0;
        if (now < nextCharacterAt) return;

        if (paste)
        {
            if (clipboardSequence == 0 || NativeKeyboard.GetClipboardSequenceNumber() != clipboardSequence)
            {
                Finish(TrayStatusKey.ClipboardChangedBeforePaste);
                return;
            }
            if (pendingPasteText != null)
            {
                try { writeClipboard(pendingPasteText); }
                catch (ExternalException) { Finish(TrayStatusKey.ClipboardUnavailable); return; }
                catch (System.Threading.ThreadStateException) { Finish(TrayStatusKey.ClipboardUnavailable); return; }
                catch (OutOfMemoryException) { Finish(TrayStatusKey.ClipboardUnavailable); return; }
            }
            NativeKeyboard.SendResult pasteResult;
            bool sent = NativeKeyboard.SendPaste(out pasteResult);
            Finish(pasteResult == NativeKeyboard.SendResult.AccessDeniedUipi
                ? TrayStatusKey.BlockedByAdminWindow
                : sent ? TrayStatusKey.PasteSent : TrayStatusKey.PasteFailed);
            return;
        }

        NativeKeyboard.SendResult sendResult;
        if (!NativeKeyboard.SendNextCharacter(pendingText, ref offset, useScancodeForRun, out sendResult))
        {
            Finish(sendResult == NativeKeyboard.SendResult.AccessDeniedUipi ? TrayStatusKey.BlockedByAdminWindow : TrayStatusKey.SendKeyFailed);
            return;
        }
        if (offset == pendingText.Length)
            Finish(TrayStatusKey.AllKeysSent);
        else
            nextCharacterAt = now + typingIntervalForRun;
    }

    private void Finish(TrayStatusKey status)
    {
        if (phase == Phase.Idle) return;
        timer.Stop();
        clock.Stop();
        mouse.Stop();
        if (stopHotkeyRegistered)
        {
            NativeKeyboard.UnregisterHotKey(hotkeyWindow.Handle, HotkeyWindow.StopHotkeyId);
            stopHotkeyRegistered = false;
        }
        if (escapeHotkeyRegistered)
        {
            NativeKeyboard.UnregisterHotKey(hotkeyWindow.Handle, HotkeyWindow.EscapeHotkeyId);
            escapeHotkeyRegistered = false;
        }
        pendingText = null;
        pendingPasteText = null;
        clipboardSequence = 0;
        interruptedByClick = false;
        canceledByRightClick = false;
        modifierHeldSince = 0;
        phase = Phase.Idle;
        stop.Enabled = false;
        SetOptionsEnabled(true);
        icon.Icon = idleIcon;
        SetStatus(status);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Finish(TrayStatusKey.Stopped);
            if (armHotkeyRegistered)
            {
                NativeKeyboard.UnregisterHotKey(hotkeyWindow.Handle, HotkeyWindow.ArmHotkeyId);
                armHotkeyRegistered = false;
            }
            if (guideForm != null && !guideForm.IsDisposed) guideForm.Dispose();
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
