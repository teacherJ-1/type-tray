using System;
using System.Runtime.InteropServices;

internal static class NativeKeyboard
{
    internal enum SendResult { Success, AccessDeniedUipi, Failed }

    private const uint KeyboardInputType = 1;
    private const uint KeyUp = 0x0002;
    private const uint UnicodeKey = 0x0004;
    private const uint ScanCodeKey = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const uint ModControlAltNoRepeat = 0x4003; // MOD_NOREPEAT | MOD_CONTROL | MOD_ALT
    private const ushort ReturnKey = 0x0D;
    private const ushort TabKey = 0x09;
    private const ushort ControlKey = 0x11;
    private const ushort VKey = 0x56;
    private const uint F10Key = 0x79;
    private const uint EscapeKey = 0x1B;
    private static readonly int[] Modifiers = { 0x10, 0x11, 0x12, 0x5B, 0x5C };
    private static readonly int InputSize = Marshal.SizeOf(typeof(Input));
    private static readonly int GuiThreadInfoSize = Marshal.SizeOf(typeof(GuiThreadInfo));

    internal static bool RegisterStopHotkey(IntPtr window, int id)
    {
        return RegisterHotKey(window, id, ModControlAltNoRepeat, F10Key);
    }

    internal static bool RegisterArmHotkey(IntPtr window, int id)
    {
        return RegisterHotKey(window, id, ModControlAltNoRepeat, VKey);
    }

    internal static bool RegisterEscapeHotkey(IntPtr window, int id)
    {
        return RegisterHotKey(window, id, ModNoRepeat, EscapeKey);
    }

    internal static IntPtr GetFocusedControl(IntPtr window)
    {
        if (window == IntPtr.Zero || GetForegroundWindow() != window) return IntPtr.Zero;
        var globalInfo = new GuiThreadInfo { Size = GuiThreadInfoSize };
        if (GetGUIThreadInfo(0, ref globalInfo) && globalInfo.Focus != IntPtr.Zero &&
            (globalInfo.Active == window || GetAncestor(globalInfo.Active, 2) == window)) return globalInfo.Focus;
        uint threadId = GetWindowThreadProcessId(window, IntPtr.Zero);
        var info = new GuiThreadInfo { Size = GuiThreadInfoSize };
        return threadId != 0 && GetGUIThreadInfo(threadId, ref info) ? info.Focus : IntPtr.Zero;
    }

    internal static uint GetWindowProcessId(IntPtr window)
    {
        uint pid;
        GetWindowThreadProcessId(window, out pid);
        return pid;
    }

    internal static bool ModifierIsPressed()
    {
        foreach (int modifier in Modifiers)
        {
            if ((GetAsyncKeyState(modifier) & 0x8000) != 0)
                return true;
        }
        return false;
    }

    internal static bool SendNextCharacter(string text, ref int offset)
    {
        SendResult result;
        return SendNextCharacter(text, ref offset, false, out result);
    }

    internal static bool SendNextCharacter(string text, ref int offset, out SendResult result)
    {
        return SendNextCharacter(text, ref offset, false, out result);
    }

    internal static bool SendNextCharacter(string text, ref int offset, bool useScancode, out SendResult result)
    {
        int length = char.IsSurrogatePair(text, offset) ? 2 : 1;
        if (useScancode && length == 1)
        {
            ushort scanCode;
            bool shift;
            if (ScancodeMap.TryMap(text[offset], out scanCode, out shift))
                result = SendScanCode(scanCode, shift);
            else
                result = SendUnicodeCharacter(text, offset, length);
        }
        else
        {
            result = SendUnicodeCharacter(text, offset, length);
        }
        if (result != SendResult.Success) return false;
        offset += length;
        return true;
    }

    internal static bool SendPaste()
    {
        SendResult result;
        return SendPaste(out result);
    }

    internal static bool SendPaste(out SendResult result)
    {
        var inputs = new[]
        {
            MakeVirtualKeyInput(ControlKey, 0),
            MakeVirtualKeyInput(VKey, 0),
            MakeVirtualKeyInput(VKey, KeyUp),
            MakeVirtualKeyInput(ControlKey, KeyUp)
        };
        result = DispatchChord(inputs);
        return result == SendResult.Success;
    }

    private static Input MakeVirtualKeyInput(ushort key, uint flags)
    {
        var keyboard = new KeyboardInput { VirtualKey = key, Flags = flags };
        return new Input { Type = KeyboardInputType, Data = new InputData { Keyboard = keyboard } };
    }

    private static Input MakeScanCodeInput(ushort scanCode, uint flags)
    {
        var keyboard = new KeyboardInput { VirtualKey = 0, ScanCode = scanCode, Flags = flags };
        return new Input { Type = KeyboardInputType, Data = new InputData { Keyboard = keyboard } };
    }

    private static SendResult SendScanCode(ushort scanCode, bool shift)
    {
        if (shift)
        {
            var chord = new[]
            {
                MakeScanCodeInput(ScancodeMap.LeftShiftScanCode, ScanCodeKey),
                MakeScanCodeInput(scanCode, ScanCodeKey),
                MakeScanCodeInput(scanCode, ScanCodeKey | KeyUp),
                MakeScanCodeInput(ScancodeMap.LeftShiftScanCode, ScanCodeKey | KeyUp)
            };
            return DispatchChord(chord);
        }

        var inputs = new[]
        {
            MakeScanCodeInput(scanCode, ScanCodeKey),
            MakeScanCodeInput(scanCode, ScanCodeKey | KeyUp)
        };
        return DispatchKeySequence(inputs);
    }

    private static SendResult SendUnicodeCharacter(string text, int offset, int length)
    {
        bool lineBreak = text[offset] == '\n';
        bool tab = text[offset] == '\t';
        var inputs = new Input[lineBreak || tab ? 2 : length * 2];
        if (lineBreak || tab)
        {
            inputs[0] = MakeVirtualKeyInput(lineBreak ? ReturnKey : TabKey, 0);
            inputs[1] = MakeVirtualKeyInput(lineBreak ? ReturnKey : TabKey, KeyUp);
        }
        else
        {
            for (int i = 0; i < length; i++)
            {
                var keyboard = new KeyboardInput
                {
                    VirtualKey = 0,
                    ScanCode = text[offset + i],
                    Flags = UnicodeKey
                };
                inputs[i * 2] = new Input { Type = KeyboardInputType, Data = new InputData { Keyboard = keyboard } };
                keyboard.Flags |= KeyUp;
                inputs[i * 2 + 1] = new Input { Type = KeyboardInputType, Data = new InputData { Keyboard = keyboard } };
            }
        }
        return DispatchKeySequence(inputs);
    }

    // Dispatches a 4-event modifier chord [modDown, keyDown, keyUp, modUp] and releases held keys on partial send.
    private static SendResult DispatchChord(Input[] inputs)
    {
        uint sent = SendInput((uint)inputs.Length, inputs, InputSize);
        int error = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        bool recovered = true;
        if (sent == 1 || sent == 3)
            recovered = SendInput(1, new[] { inputs[3] }, InputSize) == 1;
        else if (sent == 2)
            recovered = SendInput(2, new[] { inputs[2], inputs[3] }, InputSize) == 2;
        if (sent < inputs.Length && error == 5) return SendResult.AccessDeniedUipi;
        return sent == inputs.Length && recovered ? SendResult.Success : SendResult.Failed;
    }

    private static SendResult DispatchKeySequence(Input[] inputs)
    {
        uint sent = SendInput((uint)inputs.Length, inputs, InputSize);
        int error = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        if (sent == 1) SendInput(1, new[] { inputs[1] }, InputSize);
        else if (sent == 3 && inputs.Length >= 4) SendInput(1, new[] { inputs[3] }, InputSize);
        if (sent < inputs.Length && error == 5) return SendResult.AccessDeniedUipi;
        return sent == inputs.Length ? SendResult.Success : SendResult.Failed;
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        internal uint Type;
        internal InputData Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] internal KeyboardInput Keyboard;
        [FieldOffset(0)] private MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal uint Flags;
        private uint Time;
        private UIntPtr ExtraInfo;
    }

    // INPUT uses the largest member of the native union, even for keyboard events.
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        private int X;
        private int Y;
        private uint MouseData;
        private uint Flags;
        private uint Time;
        private UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        internal int Size;
        private uint Flags;
        internal IntPtr Active;
        internal IntPtr Focus;
        private IntPtr Capture;
        private IntPtr MenuOwner;
        private IntPtr MoveSize;
        private IntPtr Caret;
        private int CaretLeft;
        private int CaretTop;
        private int CaretRight;
        private int CaretBottom;
    }
}
