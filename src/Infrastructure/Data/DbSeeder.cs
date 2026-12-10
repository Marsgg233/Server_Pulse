using GameServerManager.Domain.Entities;
using GameServerManager.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace GameServerManager.Infrastructure.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.EnsureCreatedAsync(cancellationToken);

        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Users.AddRange(
            new User
            {
                Username = "admin",
                DisplayName = "Администратор",
                PasswordHash = PasswordHasher.Hash("admin123"),
                Role = "Admin"
            },
            new User
            {
                Username = "operator",
                DisplayName = "Оператор смены",
                PasswordHash = PasswordHasher.Hash("operator123"),
                Role = "Operator"
            });

        await db.SaveChangesAsync(cancellationToken);
    }
}
