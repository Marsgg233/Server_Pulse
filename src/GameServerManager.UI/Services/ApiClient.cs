using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameServerManager.UI.Services;

public sealed class ApiClient
{
    // Pull Docker-образа может занимать несколько минут; 30 секунд недостаточно.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(10);

    public HttpClient Http { get; private set; } = CreateHttp("http://localhost:5056", null);

    public string? BaseUrl { get; private set; }

    public string? Token { get; private set; }

    public Task<LoginResponse> LoginAsync(
        string serverUrl,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        return AuthenticateAsync("api/auth/login", serverUrl, username, password, cancellationToken);
    }

    public Task<LoginResponse> RegisterAsync(
        string serverUrl,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        return AuthenticateAsync("api/auth/register", serverUrl, username, password, cancellationToken);
    }

    private async Task<LoginResponse> AuthenticateAsync(
        string endpoint,
        string serverUrl,
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        string normalized = NormalizeUrl(serverUrl);
        using var probe = new HttpClient
        {
            BaseAddress = new Uri(normalized + "/"),
            Timeout = TimeSpan.FromSeconds(10)
        };

        try
        {
            SystemStatus? status = await probe.GetFromJsonAsync<SystemStatus>(
                "api/system/status",
                cancellationToken);

            if (status is null || !status.App.Equals("ServerPulse", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("По этому адресу отвечает не ServerPulse.");
            }
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                $"Сервер недоступен по адресу {normalized}. Проверьте IP, запущен ли сервер и не блокирует ли порт файрвол. {ex.Message}",
                ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException($"Сервер {normalized} не ответил за 10 секунд.", ex);
        }

        HttpResponseMessage response = await probe.PostAsJsonAsync(
            endpoint,
            new { username, password },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            string message = await ReadErrorMessageAsync(response, cancellationToken);
            throw new InvalidOperationException(message);
        }

        LoginResponse? login = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
        if (login is null || string.IsNullOrWhiteSpace(login.Token))
        {
            throw new InvalidOperationException("Сервер вернул пустой ответ авторизации.");
        }

        BaseUrl = normalized;
        Token = login.Token;
        Http = CreateHttp(normalized, login.Token);
        return login;
    }

    public void RestoreSession(string serverUrl, string token)
    {
        string normalized = NormalizeUrl(serverUrl);
        BaseUrl = normalized;
        Token = token;
        Http = CreateHttp(normalized, token);
    }

    public void ClearSession()
    {
        BaseUrl = null;
        Token = null;
        Http = CreateHttp("http://localhost:5056", null);
    }

    public async Task<SessionUser?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(BaseUrl) || string.IsNullOrWhiteSpace(Token))
        {
            return null;
        }

        using var probe = CreateHttp(BaseUrl, Token);
        probe.Timeout = TimeSpan.FromSeconds(12);

        try
        {
            using HttpResponseMessage response = await probe.GetAsync("api/auth/me", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<SessionUser>(cancellationToken);
        }
        catch
        {
            // Недоступный сервер или истёкший токен: клиент покажет обычный вход.
            return null;
        }
    }

    private static HttpClient CreateHttp(string baseUrl, string? token)
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = RequestTimeout
        };

        if (!string.IsNullOrWhiteSpace(token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private static string NormalizeUrl(string serverUrl)
    {
        string value = serverUrl.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("Укажите адрес сервера.");
        }

        if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            value = "http://" + value;
        }

        value = value.TrimEnd('/');

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("Некорректный адрес сервера. Пример: http://192.168.0.10:5056");
        }

        return value;
    }

    private static async Task<string> ReadErrorMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if ((int)response.StatusCode == 429)
        {
            return "Слишком много попыток. Подождите минуту и попробуйте снова.";
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(body))
        {
            return response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? "Неверный логин или пароль."
                : $"Сервер вернул ошибку {(int)response.StatusCode}.";
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("message", out JsonElement message))
            {
                return message.GetString() ?? body;
            }

            if (document.RootElement.TryGetProperty("error", out JsonElement error))
            {
                return error.GetString() ?? body;
            }
        }
        catch (JsonException)
        {
            // Ниже вернём исходный текст.
        }

        return body;
    }
}

public sealed record LoginResponse(
    string Token,
    string Username,
    string DisplayName,
    string Role,
    DateTime ExpiresAt);

public sealed record SessionUser(
    string Username,
    string DisplayName,
    string Role);

public sealed record SystemStatus(
    string App,
    string Version,
    DateTime Time);
