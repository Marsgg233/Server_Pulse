namespace GameServerManager.UI.Models;

/// <summary>
/// Готовый шаблон игрового сервера: заполняет образ и порт одним кликом.
/// </summary>
public sealed record GameTemplate(string Name, string Image, int Port, string Description);
