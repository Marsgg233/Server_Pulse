using System;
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
    private MainWindow? _mainWindow;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ApiClient api = new();
            MainWindowViewModel viewModel = new(api);

            MainWindow window = new()
            {
                DataContext = viewModel
            };

            _mainWindow = window;
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Если сохранён токен, приложение сразу откроет панель без повторного ввода.
            _ = viewModel.RestoreSessionAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void TrayIcon_Clicked(object? sender, EventArgs e)
    {
        ShowMainWindow();
    }

    private void TrayShow_Click(object? sender, EventArgs e)
    {
        ShowMainWindow();
    }

    private void TrayExit_Click(object? sender, EventArgs e)
    {
        // Полное завершение — только через «Выход» в меню трея.
        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }
}
