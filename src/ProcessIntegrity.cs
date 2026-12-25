using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class ProcessIntegrity
{
    internal const uint IntegrityUntrusted = 0x0000;
    internal const uint IntegrityLow = 0x1000;
    internal const uint IntegrityMedium = 0x2000;
    internal const uint IntegrityHigh = 0x3000;
    internal const uint IntegritySystem = 0x4000;

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenIntegrityLevelClass = 25;
    private const int ErrorAccessDenied = 5;
    private const int ErrorInsufficientBuffer = 122;

    private static readonly uint CurrentPid = (uint)Process.GetCurrentProcess().Id;
    private static bool currentIntegrityCached;
    private static uint cachedCurrentIntegrity;

    internal static bool IsHigherIntegrity(uint currentLevel, uint targetLevel)
    {
        return targetLevel > currentLevel;
    }

    // Windows 10/11 SendInput frequently returns full event count while silently dropping
    // keystrokes targeted at higher-integrity windows, so compare token ILs directly first.
    internal static bool IsWindowBlockedByUipi(IntPtr targetWindow)
    {
        if (targetWindow == IntPtr.Zero) return false;
        uint targetPid = NativeKeyboard.GetWindowProcessId(targetWindow);
        if (targetPid == 0 || targetPid == CurrentPid) return false;

        uint currentLevel;
        if (!TryGetCurrentIntegrityLevel(out currentLevel)) return false;

        uint targetLevel;
        bool accessDenied;
        if (TryGetProcessIntegrityLevel(targetPid, out targetLevel, out accessDenied))
            return IsHigherIntegrity(currentLevel, targetLevel);

        return accessDenied && currentLevel < IntegritySystem;
    }

    internal static bool TryGetCurrentIntegrityLevel(out uint level)
    {
        if (currentIntegrityCached)
        {
            level = cachedCurrentIntegrity;
            return true;
        }
        bool accessDenied;
        if (TryReadProcessHandleIntegrity(GetCurrentProcess(), out level, out accessDenied))
        {
            cachedCurrentIntegrity = level;
            currentIntegrityCached = true;
            return true;
        }
        return false;
    }

    internal static bool TryGetProcessIntegrityLevel(uint processId, out uint level, out bool accessDenied)
    {
        level = 0;
        accessDenied = false;
        IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            accessDenied = Marshal.GetLastWin32Error() == ErrorAccessDenied;
            return false;
        }
        try
        {
            return TryReadProcessHandleIntegrity(process, out level, out accessDenied);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private static bool TryReadProcessHandleIntegrity(IntPtr processHandle, out uint level, out bool accessDenied)
    {
        level = 0;
        accessDenied = false;
        IntPtr token;
        if (!OpenProcessToken(processHandle, TokenQuery, out token))
        {
            accessDenied = Marshal.GetLastWin32Error() == ErrorAccessDenied;
            return false;
        }
        IntPtr buffer = IntPtr.Zero;
        try
        {
            uint needed;
            GetTokenInformation(token, TokenIntegrityLevelClass, IntPtr.Zero, 0, out needed);
            if (needed == 0 || Marshal.GetLastWin32Error() != ErrorInsufficientBuffer)
                return false;

            buffer = Marshal.AllocHGlobal((int)needed);
            if (!GetTokenInformation(token, TokenIntegrityLevelClass, buffer, needed, out needed))
                return false;

            IntPtr sid = Marshal.ReadIntPtr(buffer);
            if (sid == IntPtr.Zero) return false;

            IntPtr countPtr = GetSidSubAuthorityCount(sid);
            if (countPtr == IntPtr.Zero) return false;
            byte count = Marshal.ReadByte(countPtr);
            if (count == 0) return false;

            IntPtr ridPtr = GetSidSubAuthority(sid, (uint)(count - 1));
            if (ridPtr == IntPtr.Zero) return false;
            level = unchecked((uint)Marshal.ReadInt32(ridPtr));
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            CloseHandle(token);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        IntPtr tokenInformation,
        uint tokenInformationLength,
        out uint returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint subAuthority);
}
