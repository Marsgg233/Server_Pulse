using System;
using System.IO;
using System.Text.Json;

namespace GameServerManager.UI.Services;

/// <summary>
/// Локальные настройки клиента: последний адрес сервера.
/// Хранятся в %APPDATA%\ServerPulse\settings.json, чтобы на защите
/// не вводить IP заново после каждого перезапуска.
/// </summary>
public sealed class AppSettings
{
    public string? LastServerUrl { get; set; }

    private static string SettingsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ServerPulse");

    private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath))
                    ?? new AppSettings();
            }
        }
        catch
        {
            // Повреждённые настройки не должны мешать запуску клиента.
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(
                SettingsPath,
                JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Настройки не критичны для работы приложения.
        }
    }
}
