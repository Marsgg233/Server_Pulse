using System.Threading;

namespace ServerPulse.Launcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using Mutex mutex = new(initiallyOwned: true, "ServerPulse.Launcher.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "ServerPulse уже запущен. Иконка приложения находится в области уведомлений (трее).",
                "ServerPulse",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        Application.Run(new LauncherForm());
    }
}
