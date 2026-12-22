using System;
using System.Windows.Forms;

internal sealed class HotkeyWindow : NativeWindow
{
    private const int HotkeyMessage = 0x0312;
    private readonly Action onStop;
    internal HotkeyWindow(Action onStop)
    {
        this.onStop = onStop;
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
    }
    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotkeyMessage && message.WParam == new IntPtr(1)) { onStop(); return; }
        base.WndProc(ref message);
    }
}
