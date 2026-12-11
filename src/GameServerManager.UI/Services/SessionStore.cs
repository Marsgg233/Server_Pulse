using System;
using System.IO;
using System.Text.Json;

namespace GameServerManager.UI.Services;

public sealed class SavedSession
{
    public string ServerUrl { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}

/// <summary>Сохранённая сессия клиента в %LOCALAPPDATA%\ServerPulse\config.</summary>
public static class SessionStore
{
    private static string ConfigDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ServerPulse",
        "config");

    private static string SessionPath => Path.Combine(ConfigDirectory, "session.json");

    public static SavedSession? Load()
    {
        try
        {
            if (!File.Exists(SessionPath))
            {
                return null;
            }

            return JsonSerializer.Deserialize<SavedSession>(File.ReadAllText(SessionPath));
        }
        catch
        {
            return null;
        }
    }

    public static void Save(LoginResponse login, string serverUrl)
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            var session = new SavedSession
            {
                ServerUrl = serverUrl,
                Token = login.Token,
                Username = login.Username,
                DisplayName = login.DisplayName,
                Role = login.Role,
                ExpiresAt = login.ExpiresAt
            };

            File.WriteAllText(
                SessionPath,
                JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Сохранение входа не должно мешать работе приложения.
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(SessionPath))
            {
                File.Delete(SessionPath);
            }
        }
        catch
        {
            // Не критично: при следующем входе файл будет перезаписан.
        }
    }
}
