using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GameServerManager.Domain.Entities;
using GameServerManager.Infrastructure.Data;
using GameServerManager.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GameServerManager.WebAPI.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;

    public AuthController(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { message = "Укажите логин и пароль." });
        }

        string username = request.Username.Trim().ToLowerInvariant();
        User? user = await _db.Users.SingleOrDefaultAsync(x => x.Username == username, cancellationToken);

        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            // Не сообщаем, что именно неверно: это снижает риск перебора логинов.
            return Unauthorized(new { message = "Неверный логин или пароль." });
        }

        DateTime expiresAt = DateTime.UtcNow.AddMinutes(GetExpiryMinutes());
        string token = CreateToken(user, expiresAt);

        return Ok(new LoginResponse(
            token,
            user.Username,
            user.DisplayName,
            user.Role,
            expiresAt));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        string? username = User.Identity?.Name;
        User? user = await _db.Users.SingleOrDefaultAsync(x => x.Username == username, cancellationToken);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(new
        {
            user.Username,
            user.DisplayName,
            user.Role
        });
    }

    private string CreateToken(User user, DateTime expiresAt)
    {
        string key = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key не настроен.");
        string issuer = _configuration["Jwt:Issuer"] ?? "ServerPulse";
        string audience = _configuration["Jwt:Audience"] ?? "ServerPulse.Client";

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.GivenName, user.DisplayName),
            new(ClaimTypes.Role, user.Role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        ];

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private int GetExpiryMinutes()
    {
        return int.TryParse(_configuration["Jwt:ExpiryMinutes"], out int minutes) && minutes > 0
            ? minutes
            : 480;
    }
}

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(
    string Token,
    string Username,
    string DisplayName,
    string Role,
    DateTime ExpiresAt);
