using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GameServerManager.UI.Services;
using GameServerManager.UI.ViewModels;
using GameServerManager.UI.Views;

namespace GameServerManager.UI;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Окна входа и главное окно сменяют друг друга,
            // поэтому завершением приложения управляем явно.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            ApiClient api = new();
            LoginWindow loginWindow = new();

            LoginViewModel loginViewModel = new(api, login =>
            {
                MainWindowViewModel mainViewModel = new(api, login);
                MainWindow mainWindow = new()
                {
                    DataContext = mainViewModel
                };

                mainWindow.Closed += (_, _) => desktop.Shutdown();
                desktop.MainWindow = mainWindow;
                mainWindow.Show();
                _ = mainViewModel.LoadContainersAsync();
                loginWindow.Close();
            });

            loginWindow.DataContext = loginViewModel;
            loginWindow.Closed += (_, _) =>
            {
                if (ReferenceEquals(desktop.MainWindow, loginWindow))
                {
                    desktop.Shutdown();
                }
            };

            desktop.MainWindow = loginWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
