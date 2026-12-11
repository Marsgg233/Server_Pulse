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
    private bool _rememberMe;

    [ObservableProperty]
    private bool _isRegisterMode;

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

    public bool IsLoginMode
    {
        get => !IsRegisterMode;
        set
        {
            if (value)
            {
                IsRegisterMode = false;
            }
        }
    }

    public string SubmitText => IsRegisterMode ? "Зарегистрироваться" : "Войти";

    public string ModeHint => IsRegisterMode
        ? "Новый пользователь получит роль Operator. Логин от 3 символов, пароль от 6."
        : "Войдите под своей учётной записью ServerPulse.";

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    partial void OnIsRegisterModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsLoginMode));
        OnPropertyChanged(nameof(SubmitText));
        OnPropertyChanged(nameof(ModeHint));
        ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private void ShowLogin()
    {
        IsRegisterMode = false;
    }

    [RelayCommand]
    private void ShowRegister()
    {
        IsRegisterMode = true;
    }

    [RelayCommand]
    private async Task SubmitAsync()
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

        string username = Username.Trim();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Укажите логин и пароль.";
            return;
        }

        if (IsRegisterMode && username.Length < 3)
        {
            ErrorMessage = "Логин должен содержать минимум 3 символа.";
            return;
        }

        if (IsRegisterMode && Password.Length < 6)
        {
            ErrorMessage = "Пароль должен содержать минимум 6 символов.";
            return;
        }

        IsBusy = true;
        try
        {
            LoginResponse result = IsRegisterMode
                ? await _api.RegisterAsync(ServerUrl, username, Password)
                : await _api.LoginAsync(ServerUrl, username, Password);

            AppSettings.Save(new AppSettings { LastServerUrl = _api.BaseUrl });

            if (RememberMe)
            {
                SessionStore.Save(result, _api.BaseUrl ?? ServerUrl);
            }
            else
            {
                SessionStore.Clear();
            }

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
