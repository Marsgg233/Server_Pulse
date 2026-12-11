using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameServerManager.UI.Services;

namespace GameServerManager.UI.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly ApiClient _api;
    private readonly Action<LoginResponse> _onSuccess;

    [ObservableProperty]
    private string _serverUrl = "http://localhost:5056";

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public LoginViewModel(ApiClient api, Action<LoginResponse> onSuccess)
    {
        _api = api;
        _onSuccess = onSuccess;

        string? lastUrl = AppSettings.Load().LastServerUrl;
        if (!string.IsNullOrWhiteSpace(lastUrl))
        {
            ServerUrl = lastUrl;
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(ServerUrl))
        {
            ErrorMessage = "Укажите адрес сервера.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Укажите логин и пароль.";
            return;
        }

        IsBusy = true;
        try
        {
            LoginResponse result = await _api.LoginAsync(ServerUrl, Username.Trim(), Password);
            AppSettings.Save(new AppSettings { LastServerUrl = _api.BaseUrl });
            _onSuccess(result);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
