using System;
using System.Threading;
using System.Windows.Forms;

internal static class TrayEntry
{
    private static Mutex instanceMutex;
    private static TrayTypingContext activeTray;
    [STAThread]
    private static void Main()
    {
        bool createdNew;
        instanceMutex = new Mutex(true, "Local\\TypeTray_SingleInstance_Mutex", out createdNew);
        if (!createdNew) return;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { Shutdown(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Shutdown(); };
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
            if (instanceMutex != null) instanceMutex.Dispose();
        }
    }
    private static void Shutdown()
    {
        try { if (activeTray != null) activeTray.Dispose(); } catch { }
        Application.Exit();
    }
}
