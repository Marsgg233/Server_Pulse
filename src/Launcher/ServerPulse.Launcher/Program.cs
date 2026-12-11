using System.Threading;

namespace ServerPulse.Launcher;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        using Mutex mutex = new(initiallyOwned: true, "ServerPulse.Launcher.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            return 0;
        }

        using LauncherContext launcher = new();
        return launcher.RunAsync().GetAwaiter().GetResult();
    }
}
