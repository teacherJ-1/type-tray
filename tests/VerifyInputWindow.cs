using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class VerifyInputWindow
{
    private const string Sample = "KTT-20261125 中文 🚀";

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var tray = new TrayTypingContext(delegate { return Sample; }))
        using (var form = new Form())
        using (var timeout = new Timer { Interval = 120000 })
        using (var monitor = new Timer { Interval = 30 })
        {
            var status = (ToolStripLabel)typeof(TrayTypingContext).GetField(
                "statusItem", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(tray);
            string lastStatus = null;
            TextBox input = null;
            monitor.Tick += delegate
            {
                if (status.Text != lastStatus)
                {
                    lastStatus = status.Text;
                    Record(lastStatus);
                    if (status.Text.Contains("Target not focused"))
                    {
                        Point point = (Point)typeof(TrayTypingContext).GetField(
                            "clickPoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(tray);
                        Point physical;
                        GetPhysicalCursorPos(out physical);
                        IntPtr foreground = NativeKeyboard.GetForegroundWindow();
                        Record("Hook point " + point + ", physical cursor " + physical +
                            ", foreground=" + foreground + ", focus=" + NativeKeyboard.GetFocusedControl(foreground) +
                            ", test root=" + form.Handle + ", receiver=" + input.Handle +
                            ", root at hook point=" + MouseClickWatcher.RootWindowAt(point) +
                            ", root at physical cursor=" + MouseClickWatcher.RootWindowAt(physical));
                    }
                }
            };
            form.Text = "TypeTray E2E Verification";
            form.ClientSize = new Size(430, 142);
            form.StartPosition = FormStartPosition.CenterScreen;
            form.TopMost = true;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            var instructions = new Label
            {
                AutoSize = true,
                Location = new Point(16, 16),
                Text = "Arm the tray, then click the empty test input."
            };
            var arm = new Button
            {
                Text = "Arm test tray",
                AccessibleName = "Arm test tray",
                Bounds = new Rectangle(16, 44, 140, 27),
            };
            input = new TextBox
            {
                AccessibleName = "Test input receiver",
                Bounds = new Rectangle(16, 89, 395, 29)
            };
            form.Controls.AddRange(new Control[] { instructions, arm, input });
            arm.Click += delegate
            {
                Record("Arm button click heard");
                var icon = (NotifyIcon)typeof(TrayTypingContext).GetField(
                    "icon", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(tray);
                var window = (NativeWindow)typeof(NotifyIcon).GetField(
                    "window", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(icon);
                SendMessage(window.Handle, 0x0800, IntPtr.Zero, new IntPtr(0x0202));
                Record(status.Text);
            };
            input.GotFocus += delegate { Record("Receiver focused"); };
            input.MouseUp += delegate { Record("Receiver mouse released"); };
            input.TextChanged += delegate
            {
                Record("Receiver text length " + input.TextLength);
                if (input.Text == Sample)
                {
                    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "input-e2e.txt"),
                        "PASS Windows mouse click focused the receiver and Windows delivered the exact ASCII, Chinese and emoji sample.");
                    form.BeginInvoke(new Action(form.Close));
                }
            };
            timeout.Tick += delegate { form.Close(); };
            form.Shown += delegate { timeout.Start(); monitor.Start(); };
            Application.Run(form);
        }
    }

    private static void Record(string message)
    {
        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "input-e2e-trace.txt"),
            DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetPhysicalCursorPos(out Point point);
}
