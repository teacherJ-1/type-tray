using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal enum MouseInputKind { LeftDown, LeftClick, RightDown, OtherButtonDown }

internal sealed class MouseClickWatcher : IDisposable
{
    private const int LowLevelMouseHook = 14;
    private const int LeftButtonDown = 0x0201;
    private const int LeftButtonUp = 0x0202;
    private const int RightButtonDown = 0x0204;
    private const int MiddleButtonDown = 0x0207;
    private const int XButtonDown = 0x020B;
    private const uint LlmhfInjected = 0x00000001;
    private const uint LlmhfLowerIlInjected = 0x00000002;
    private const uint RootAncestor = 2;
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    private Point downPoint;
    private bool hasDownPoint;

    private readonly Action<MouseInputKind, Point> onMouseInput;
    private readonly HookCallback callback;
    private IntPtr hook;

    internal MouseClickWatcher(Action<MouseInputKind, Point> onMouseInput)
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
        GC.SuppressFinalize(this);
    }

    ~MouseClickWatcher() { Stop(); }

    internal static bool IsInjectedMouseFlags(uint flags)
    {
        return (flags & (LlmhfInjected | LlmhfLowerIlInjected)) != 0;
    }

    internal static bool ExceedsDragThreshold(Point down, Point up, Size dragSize, uint monitorDpi)
    {
        uint effectiveDpi = monitorDpi < 96u ? 96u : monitorDpi;
        int scaledFloor = (int)Math.Ceiling(8.0 * effectiveDpi / 96.0);
        int limitX = Math.Max(dragSize.Width, scaledFloor);
        int limitY = Math.Max(dragSize.Height, scaledFloor);
        return Math.Abs(up.X - down.X) > limitX || Math.Abs(up.Y - down.Y) > limitY;
    }

    private IntPtr OnMouseEvent(int code, IntPtr message, IntPtr data)
    {
        try
        {
            if (code >= 0)
            {
                var info = (MsllHookStruct)Marshal.PtrToStructure(data, typeof(MsllHookStruct));
                if (!IsInjectedMouseFlags(info.Flags))
                {
                    var point = new Point(info.Point.X, info.Point.Y);
                    if (message == new IntPtr(LeftButtonDown))
                    {
                        downPoint = point;
                        hasDownPoint = true;
                        onMouseInput(MouseInputKind.LeftDown, point);
                    }
                    else if (message == new IntPtr(LeftButtonUp))
                    {
                        bool dragged = hasDownPoint && ExceedsDragThreshold(downPoint, point, SystemInformation.DragSize, GetMonitorDpiAt(downPoint));
                        hasDownPoint = false;
                        if (!dragged) onMouseInput(MouseInputKind.LeftClick, point);
                    }
                    else if (message == new IntPtr(RightButtonDown))
                    {
                        hasDownPoint = false;
                        onMouseInput(MouseInputKind.RightDown, point);
                    }
                    else if (message == new IntPtr(MiddleButtonDown) || message == new IntPtr(XButtonDown))
                    {
                        hasDownPoint = false;
                        onMouseInput(MouseInputKind.OtherButtonDown, point);
                    }
                }
            }
        }
        catch { }
        return CallNextHookEx(hook, code, message, data);
    }

    private static uint GetMonitorDpiAt(Point physicalPoint)
    {
        try
        {
            IntPtr monitor = MonitorFromPoint(new NativePoint { X = physicalPoint.X, Y = physicalPoint.Y }, MonitorDefaultToNearest);
            if (monitor != IntPtr.Zero)
            {
                uint dpiX;
                uint dpiY;
                if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out dpiX, out dpiY) == 0 && dpiX >= 96u)
                    return Math.Max(dpiX, dpiY);
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return 96u;
    }

    internal static IntPtr RootWindowAt(Point point)
    {
        IntPtr window = WindowFromPhysicalPoint(new NativePoint { X = point.X, Y = point.Y });
        if (window == IntPtr.Zero || (GetWindowLong(window, -20) & 0x20) != 0) return IntPtr.Zero;
        return GetAncestor(window, RootAncestor);
    }

    internal static bool PointInWindow(IntPtr window, Point point)
    {
        NativeRect r;
        return window != IntPtr.Zero && GetWindowRect(window, out r) && point.X >= r.Left && point.X < r.Right && point.Y >= r.Top && point.Y < r.Bottom;
    }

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
            case "WorkerW":
                return FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero;
            default:
                return false;
        }
    }

    internal static bool IsOwnProcessWindow(IntPtr window)
    {
        return window != IntPtr.Zero && NativeKeyboard.GetWindowProcessId(window) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    }

    private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsllHookStruct
    {
        internal NativePoint Point;
        internal uint MouseData;
        internal uint Flags;
        internal uint Time;
        internal UIntPtr ExtraInfo;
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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
