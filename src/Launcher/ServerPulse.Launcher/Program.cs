using System.Threading;
using System.Windows.Forms;

namespace ServerPulse.Launcher;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        try
        {
            using Mutex mutex = new(initiallyOwned: true, "ServerPulse.Launcher.SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                LauncherContext.WriteLauncherLog("Another launcher instance is already running; exiting.");
                MessageBox.Show(
                    "ServerPulse уже запущен. Откройте окно двойным кликом по значку в трее.",
                    "ServerPulse",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            using LauncherContext launcher = new();
            return launcher.RunAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            LauncherContext.WriteLauncherLog("FATAL (Program): " + ex);
            MessageBox.Show(
                "Не удалось запустить ServerPulse. Подробности: %LOCALAPPDATA%\\ServerPulse\\launcher.log",
                "ServerPulse",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }
}
