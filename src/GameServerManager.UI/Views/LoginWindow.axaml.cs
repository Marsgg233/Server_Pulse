using Avalonia.Controls;
using Avalonia.Input;
using GameServerManager.UI.ViewModels;

namespace GameServerManager.UI.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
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
