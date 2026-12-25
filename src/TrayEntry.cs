using System;
using System.Threading;
using System.Windows.Forms;

internal static class TrayEntry
{
    private const string InstanceMutexName = "Local\\TypeTray_SingleInstance_Mutex";
    private const int HandoffTimeoutMilliseconds = 1500;

    private static Mutex instanceMutex;
    private static TrayTypingContext activeTray;
    private static int uiThreadId;
    private static int shuttingDown;

    [STAThread]
    private static void Main()
    {
        uiThreadId = Thread.CurrentThread.ManagedThreadId;
        bool createdNew;
        bool ownsMutex = false;
        instanceMutex = new Mutex(true, InstanceMutexName, out createdNew);
        ownsMutex = createdNew;
        if (!createdNew)
        {
            // Signal the prior instance to exit so an elevated restart seamlessly takes over.
            HotkeyWindow.RequestExistingInstanceExit();
            try
            {
                ownsMutex = instanceMutex.WaitOne(HandoffTimeoutMilliseconds, false);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }
            if (!ownsMutex)
            {
                instanceMutex.Dispose();
                return;
            }
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { ShutdownOnUiThread(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { ShutdownFromAnyThread(); };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            using (var tray = new TrayTypingContext())
            {
                activeTray = tray;
                Application.Run(tray);
            }
        }
        finally
        {
            activeTray = null;
            if (instanceMutex != null)
            {
                if (ownsMutex) { try { instanceMutex.ReleaseMutex(); } catch { } }
                instanceMutex.Dispose();
            }
        }
    }

    private static void ShutdownOnUiThread()
    {
        if (Interlocked.Exchange(ref shuttingDown, 1) != 0) return;
        try { if (activeTray != null) activeTray.Dispose(); } catch { }
        Application.Exit();
    }

    private static void ShutdownFromAnyThread()
    {
        if (Thread.CurrentThread.ManagedThreadId == uiThreadId)
        {
            ShutdownOnUiThread();
            return;
        }
        if (Interlocked.Exchange(ref shuttingDown, 1) != 0) return;
        // PostMessage is thread-safe; avoid touching WinForms controls from a background thread.
        try
        {
            TrayTypingContext tray = activeTray;
            if (tray != null) tray.RequestExitFromAnyThread();
        }
        catch { }
    }
}
