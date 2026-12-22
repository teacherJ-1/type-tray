using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
internal sealed class MouseClickWatcher : IDisposable
{
    private const int LowLevelMouseHook = 14;
    private const int LeftButtonDown = 0x0201;
    private const int LeftButtonUp = 0x0202;
    private const int RightButtonDown = 0x0204;
    private const int MiddleButtonDown = 0x0207;
    private const int XButtonDown = 0x020B;
    private const uint RootAncestor = 2;
    private Point downPoint;
    private bool hasDownPoint;

    private readonly Action<bool, Point> onMouseInput;
    private readonly HookCallback callback;
    private IntPtr hook;

    internal MouseClickWatcher(Action<bool, Point> onMouseInput)
    {
        this.onMouseInput = onMouseInput;
        callback = OnMouseEvent;
    }

    internal bool Start()
    {
        if (hook != IntPtr.Zero) Stop();
        hook = SetWindowsHookEx(LowLevelMouseHook, callback, GetModuleHandle(null), 0);
        return hook != IntPtr.Zero;
    }

    internal void Stop()
    {
        if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        hasDownPoint = false;
    }

    public void Dispose()
    {
        Stop();
    }

    ~MouseClickWatcher() { Stop(); }

    private IntPtr OnMouseEvent(int code, IntPtr message, IntPtr data)
    {
        try
        {
            if (code >= 0)
            {
                if (message == new IntPtr(LeftButtonDown)) { downPoint = ReadPoint(data); hasDownPoint = true; onMouseInput(false, Point.Empty); }
                else if (message == new IntPtr(LeftButtonUp))
                {
                    Point point = ReadPoint(data);
                    if (hasDownPoint && (Math.Abs(point.X - downPoint.X) > Math.Max(SystemInformation.DragSize.Width, 8) || Math.Abs(point.Y - downPoint.Y) > Math.Max(SystemInformation.DragSize.Height, 8))) hasDownPoint = false;
                    else { hasDownPoint = false; onMouseInput(true, point); }
                }
                else if (message == new IntPtr(RightButtonDown) || message == new IntPtr(MiddleButtonDown) || message == new IntPtr(XButtonDown)) onMouseInput(false, Point.Empty);
            }
        }
        catch { }
        return CallNextHookEx(hook, code, message, data);
    }

    private static Point ReadPoint(IntPtr data) { return new Point(Marshal.ReadInt32(data), Marshal.ReadInt32(data, sizeof(int))); }

    internal static IntPtr RootWindowAt(Point point)
    {
        IntPtr window = WindowFromPhysicalPoint(new NativePoint { X = point.X, Y = point.Y });
        if (window == IntPtr.Zero || (GetWindowLong(window, -20) & 0x20) != 0) return IntPtr.Zero;
        return GetAncestor(window, RootAncestor);
    }

    internal static bool PointInWindow(IntPtr window, Point point)
    { NativeRect r; return window != IntPtr.Zero && GetWindowRect(window, out r) && point.X >= r.Left && point.X < r.Right && point.Y >= r.Top && point.Y < r.Bottom; }

    internal static bool IsShellSurface(IntPtr window)
    {
        if (window == IntPtr.Zero || window == GetShellWindow())
            return true;
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        switch (name.ToString())
        {
            case "Shell_TrayWnd":
            case "Shell_SecondaryTrayWnd":
            case "NotifyIconOverflowWindow":
            case "TopLevelWindowForOverflowXamlIsland":
            case "#32768":
            case "Progman":
                return true;
            case "WorkerW": return FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero;
            default:
                return false;
        }
    }

    internal static bool IsOwnProcessWindow(IntPtr window)
    { return window != IntPtr.Zero && NativeKeyboard.GetWindowProcessId(window) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }

    private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        internal int X;
        internal int Y;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { internal int Left; internal int Top; internal int Right; internal int Bottom; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int type, HookCallback callback, IntPtr module, uint threadId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string name);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr WindowFromPhysicalPoint(NativePoint point);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

    [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
}
