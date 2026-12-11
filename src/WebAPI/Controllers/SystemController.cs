using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameServerManager.WebAPI.Controllers;

[ApiController]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    /// <summary>
    /// Публичный статус нужен экрану входа: клиент проверяет,
    /// что по указанному адресу действительно запущен ServerPulse.
    /// </summary>
    [HttpGet("status")]
    [AllowAnonymous]
    public IActionResult Status()
    {
        return Ok(new
        {
            app = "ServerPulse",
            version = "1.0.0",
            time = DateTime.UtcNow
        });
    }
}
