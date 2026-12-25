using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

internal static class Program
{
    internal const int StandardTypingInterval = TextSanitizer.StandardTypingInterval;

    internal static int Run(string initialText, bool selfTest)
    {
        return Run(initialText, selfTest, false);
    }

    internal static int Run(string initialText, bool selfTest, bool scancodeMode)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var window = new TypingWindow(initialText, selfTest, scancodeMode))
        {
            Application.Run(window);
            return selfTest && !window.TestPassed ? 1 : 0;
        }
    }
}

internal sealed class TypingWindow : Form
{
    private const int CountdownMilliseconds = 3000;
    private const int TestResultDelayMilliseconds = 150;
    private const int ModifierHeldTimeout = 4000;
    private const int StopHotkeyId = 1;
    private const int HotkeyMessage = 0x0312;
    private static readonly int[] TypingIntervals =
    {
        TextSanitizer.FastTypingInterval,
        TextSanitizer.StandardTypingInterval,
        TextSanitizer.SlowTypingInterval
    };

    private readonly TextBox source = new TextBox();
    private readonly TextBox testOutput;
    private readonly string testExpected;
    private readonly ComboBox speed = new ComboBox();
    private readonly CheckBox sendLineBreaks = new CheckBox();
    private readonly CheckBox useScancode = new CheckBox();
    private readonly Button start = new Button();
    private readonly Button stop = new Button();
    private readonly Label status = new Label();
    private readonly Timer timer = new Timer();
    private readonly Stopwatch clock = new Stopwatch();
    private Font ownedFont;
    private string pendingText;
    private int offset;
    private int sentCharacters;
    private int interval;
    private bool scancodeForRun;
    private long nextCharacterAt;
    private long modifierHeldSince;
    private IntPtr targetWindow;
    private IntPtr targetFocus;
    internal bool TestPassed { get; private set; }

    internal TypingWindow(string initialText, bool selfTest, bool scancodeMode)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = selfTest ? "TypeTray | Local Self-Test" : "TypeTray CLI";
        StartPosition = FormStartPosition.CenterScreen;
        ownedFont = new Font("Segoe UI", 10F);
        Font = ownedFont;
        ClientSize = new Size(690, 430);
        MinimumSize = new Size(590, 360);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(15), ColumnCount = 1, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label
        {
            AutoSize = true,
            Text = selfTest
                ? "Top is source text. Bottom receives simulated keystrokes."
                : "Enter text, then focus a target field within three seconds."
        }, 0, 0);

        string cleanedInitial = TextSanitizer.StripControlAndInvalidSurrogates(TextSanitizer.NormalizeLineEndings(initialText));
        ConfigureTextBox(source, "Source text");
        source.Text = cleanedInitial.Replace("\n", "\r\n");
        source.ReadOnly = selfTest;
        if (selfTest)
        {
            testExpected = cleanedInitial;
            testOutput = new TextBox();
            ConfigureTextBox(testOutput, "Self-test receiver");
            var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            fields.Controls.Add(source, 0, 0);
            fields.Controls.Add(testOutput, 0, 1);
            layout.Controls.Add(fields, 0, 1);
        }
        else
        {
            layout.Controls.Add(source, 0, 1);
        }

        var options = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        options.Controls.Add(new Label { AutoSize = true, Text = "Speed", Margin = new Padding(0, 7, 4, 0) });
        speed.DropDownStyle = ComboBoxStyle.DropDownList;
        speed.Width = 115;
        speed.Items.AddRange(new object[] { "Fast (20 ms)", "Standard (55 ms)", "Slow (110 ms)" });
        speed.SelectedIndex = 1;
        options.Controls.Add(speed);

        useScancode.AutoSize = true;
        useScancode.Text = "Hardware scancode (VM/KVM)";
        useScancode.Checked = scancodeMode;
        useScancode.Margin = new Padding(10, 5, 4, 0);
        options.Controls.Add(useScancode);

        sendLineBreaks.AutoSize = true;
        sendLineBreaks.Text = "Allow Enter line breaks";
        sendLineBreaks.Margin = new Padding(10, 5, 4, 0);
        if (!selfTest) options.Controls.Add(sendLineBreaks);
        layout.Controls.Add(options, 0, 2);

        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        start.AutoSize = true;
        start.Text = "Start (3s delay)";
        start.Click += delegate { BeginTyping(); };
        actions.Controls.Add(start);
        stop.AutoSize = true;
        stop.Text = "Stop";
        stop.Enabled = false;
        stop.Click += delegate { FinishTyping("Stopped"); };
        actions.Controls.Add(stop);
        actions.Controls.Add(new Label { AutoSize = true, Text = "Stop hotkey Ctrl+Alt+F10", Margin = new Padding(8, 8, 3, 0) });
        layout.Controls.Add(actions, 0, 3);

        status.AutoSize = true;
        status.Text = "Ready";
        layout.Controls.Add(status, 0, 4);

        Controls.Add(layout);
        ActiveControl = source;
        timer.Interval = 15;
        timer.Tick += TypingTick;
        ResumeLayout(false);
    }

    private static void ConfigureTextBox(TextBox box, string name)
    {
        box.AccessibleName = name;
        box.Multiline = true;
        box.AcceptsReturn = true;
        box.AcceptsTab = true;
        box.ScrollBars = ScrollBars.Vertical;
        box.Dock = DockStyle.Fill;
    }

    private void BeginTyping()
    {
        string text = testExpected ?? TextSanitizer.StripControlAndInvalidSurrogates(TextSanitizer.NormalizeLineEndings(source.Text));
        if (text.Length == 0) { status.Text = "Enter text first."; return; }
        if (testOutput == null && !sendLineBreaks.Checked && text.IndexOf('\n') >= 0) { status.Text = "Enable Enter line breaks for multi-line text."; return; }
        if (NativeKeyboard.GetForegroundWindow() != Handle) { status.Text = "Activate this window first."; return; }
        if (!NativeKeyboard.RegisterStopHotkey(Handle, StopHotkeyId)) { status.Text = "Stop hotkey is unavailable."; return; }

        pendingText = text;
        offset = 0;
        sentCharacters = 0;
        modifierHeldSince = 0;
        interval = TypingIntervals[speed.SelectedIndex];
        scancodeForRun = useScancode.Checked;
        source.ReadOnly = true;
        speed.Enabled = false;
        useScancode.Enabled = false;
        sendLineBreaks.Enabled = false;
        start.Enabled = false;
        stop.Enabled = true;
        if (testOutput != null) { TestPassed = false; testOutput.Clear(); testOutput.Focus(); }
        status.Text = "Focus target now. Typing starts in three seconds.";
        clock.Restart();
        timer.Start();
    }

    private void TypingTick(object sender, EventArgs args)
    {
        long now = clock.ElapsedMilliseconds;
        if (now < CountdownMilliseconds) return;
        if (testOutput != null && offset == pendingText.Length)
        {
            if (now >= nextCharacterAt)
            {
                TestPassed = TextSanitizer.NormalizeLineEndings(testOutput.Text) == pendingText;
                FinishTyping(TestPassed ? "Self-test passed." : "Self-test failed.");
            }
            return;
        }

        IntPtr window = NativeKeyboard.GetForegroundWindow();
        IntPtr focus = NativeKeyboard.GetFocusedControl(window);
        if (targetWindow == IntPtr.Zero)
        {
            bool valid = testOutput == null ? window != Handle && focus != IntPtr.Zero : window == Handle && focus == testOutput.Handle;
            if (!valid) { FinishTyping("No input target focused."); return; }
            if (testOutput == null && ProcessIntegrity.IsWindowBlockedByUipi(window))
            {
                FinishTyping("Target requires elevated permissions.");
                return;
            }
            targetWindow = window;
            targetFocus = focus;
            nextCharacterAt = now;
            status.Text = "Typing...";
        }

        if (window != targetWindow || focus != targetFocus) { FinishTyping("Focus changed. Stopped."); return; }
        if (NativeKeyboard.ModifierIsPressed())
        {
            if (modifierHeldSince == 0) modifierHeldSince = now;
            else if (now - modifierHeldSince >= ModifierHeldTimeout) FinishTyping("Modifier held too long. Stopped.");
            return;
        }
        modifierHeldSince = 0;
        if (now < nextCharacterAt) return;

        NativeKeyboard.SendResult result;
        if (!NativeKeyboard.SendNextCharacter(pendingText, ref offset, scancodeForRun, out result))
        {
            FinishTyping(result == NativeKeyboard.SendResult.AccessDeniedUipi ? "Target requires elevated permissions." : "Keystroke failed.");
            return;
        }
        sentCharacters++;
        if (offset < pendingText.Length) nextCharacterAt = now + interval;
        else if (testOutput != null) nextCharacterAt = now + TestResultDelayMilliseconds;
        else FinishTyping("All text sent.");
    }

    private void FinishTyping(string result)
    {
        timer.Stop();
        clock.Stop();
        NativeKeyboard.UnregisterHotKey(Handle, StopHotkeyId);
        pendingText = null;
        modifierHeldSince = 0;
        targetWindow = IntPtr.Zero;
        targetFocus = IntPtr.Zero;
        source.ReadOnly = testOutput != null;
        speed.Enabled = true;
        useScancode.Enabled = true;
        sendLineBreaks.Enabled = true;
        start.Enabled = true;
        stop.Enabled = false;
        status.Text = result + " Characters sent: " + sentCharacters + ".";
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotkeyMessage && message.WParam == new IntPtr(StopHotkeyId) && timer.Enabled)
        {
            FinishTyping("Stopped.");
            return;
        }
        base.WndProc(ref message);
    }

    protected override void OnFormClosed(FormClosedEventArgs args)
    {
        if (timer.Enabled) NativeKeyboard.UnregisterHotKey(Handle, StopHotkeyId);
        timer.Dispose();
        if (sendLineBreaks.Parent == null) sendLineBreaks.Dispose();
        if (ownedFont != null) { ownedFont.Dispose(); ownedFont = null; }
        base.OnFormClosed(args);
    }
}
