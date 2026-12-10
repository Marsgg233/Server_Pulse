using GameServerManager.Infrastructure.Security;

namespace GameServerManager.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ProducesDifferentSaltsForSamePassword()
    {
        string first = PasswordHasher.Hash("admin123");
        string second = PasswordHasher.Hash("admin123");

        Assert.NotEqual(first, second);
        Assert.StartsWith("pbkdf2-sha256$", first);
    }

    [Fact]
    public void Verify_AcceptsCorrectPassword()
    {
        string hash = PasswordHasher.Hash("ServerPulse-2026");

        Assert.True(PasswordHasher.Verify("ServerPulse-2026", hash));
    }

    [Fact]
    public void Verify_RejectsWrongPassword()
    {
        string hash = PasswordHasher.Hash("ServerPulse-2026");

        Assert.False(PasswordHasher.Verify("serverpulse-2026", hash));
        Assert.False(PasswordHasher.Verify(string.Empty, hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text-password")]
    [InlineData("pbkdf2-sha256$not-a-number$c2FsdA==$aGFzaA==")]
    [InlineData("pbkdf2-sha256$1000$not-base64$not-base64")]
    public void Verify_RejectsMalformedHash(string storedHash)
    {
        Assert.False(PasswordHasher.Verify("admin123", storedHash));
    }
}
