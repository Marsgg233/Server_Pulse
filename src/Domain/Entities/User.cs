namespace GameServerManager.Domain.Entities;

/// <summary>
/// Пользователь панели ServerPulse.
/// Пароль хранится только в виде PBKDF2-хеша, открытый пароль в БД не попадает.
/// </summary>
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Operator";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
