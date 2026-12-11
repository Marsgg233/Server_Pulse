using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform;
using GameServerManager.UI.ViewModels;

namespace GameServerManager.UI.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://GameServerManager.UI/Assets/ServerPulse.png")));
    }

    private void Password_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is LoginViewModel viewModel)
        {
            viewModel.LoginCommand.Execute(null);
            e.Handled = true;
        }
    }
}
