using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class HotkeyWindow : NativeWindow
{
    internal const int StopHotkeyId = 1;
    internal const int ArmHotkeyId = 2;
    internal const int EscapeHotkeyId = 3;
    internal const string ControlWindowTitle = "TypeTray_ControlWindow_v1";

    private const int HotkeyMessage = 0x0312;
    private static readonly IntPtr MessageOnlyParent = new IntPtr(-3);
    internal static readonly int RequestExitMessage = unchecked((int)RegisterWindowMessage("TypeTray_RequestExit"));

    private readonly Action onStop;
    private readonly Action onArm;
    private readonly Action onCancel;
    private readonly Action onRequestExit;

    internal HotkeyWindow(Action onStop, Action onArm, Action onCancel, Action onRequestExit, bool advertiseControlWindow)
    {
        this.onStop = onStop;
        this.onArm = onArm;
        this.onCancel = onCancel;
        this.onRequestExit = onRequestExit;
        var cp = new CreateParams { Parent = MessageOnlyParent };
        if (advertiseControlWindow)
            cp.Caption = ControlWindowTitle;
        CreateHandle(cp);
    }

    internal static bool RequestExistingInstanceExit()
    {
        if (RequestExitMessage == 0) return false;
        uint currentPid = (uint)Process.GetCurrentProcess().Id;
        bool signaled = false;
        IntPtr current = IntPtr.Zero;
        while (true)
        {
            // FindWindow skips HWND_MESSAGE windows; FindWindowEx with HWND_MESSAGE enumerates them.
            current = FindWindowEx(MessageOnlyParent, current, null, ControlWindowTitle);
            if (current == IntPtr.Zero) break;
            if (NativeKeyboard.GetWindowProcessId(current) == currentPid) continue;
            if (PostMessage(current, (uint)RequestExitMessage, IntPtr.Zero, IntPtr.Zero))
                signaled = true;
        }
        return signaled;
    }

    internal void PostExitFromAnyThread()
    {
        IntPtr handle = Handle;
        if (handle != IntPtr.Zero && RequestExitMessage != 0)
            PostMessage(handle, (uint)RequestExitMessage, IntPtr.Zero, IntPtr.Zero);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotkeyMessage)
        {
            int id = message.WParam.ToInt32();
            if (id == StopHotkeyId) { onStop(); return; }
            if (id == ArmHotkeyId) { onArm(); return; }
            if (id == EscapeHotkeyId) { onCancel(); return; }
        }
        if (RequestExitMessage != 0 && message.Msg == RequestExitMessage)
        {
            if (onRequestExit != null) onRequestExit();
            return;
        }
        base.WndProc(ref message);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
