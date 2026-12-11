using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using GameServerManager.Application.Interfaces;
using GameServerManager.Application.Models;
using Docker.DotNet;

namespace GameServerManager.WebAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/servers")]
public sealed class ServersController : ControllerBase
{
    private readonly IDockerService _dockerService;

    public ServersController(IDockerService dockerService)
    {
        _dockerService = dockerService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ContainerModel>>> GetContainers(CancellationToken cancellationToken)
    {
        try
        {
            IEnumerable<ContainerModel> containers = await _dockerService.GetContainersAsync(cancellationToken);
            return Ok(containers);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("start")]
    public async Task<IActionResult> StartContainer([FromBody] StartContainerRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ImageName))
            return BadRequest("Image name is required.");

        if (request.Port is < 1 or > 65535)
            return BadRequest("Порт должен быть в диапазоне 1–65535.");

        try
        {
            string containerId = await _dockerService.CreateAndStartContainerAsync(
                request.ImageName,
                request.ContainerName,
                request.Port,
                request.IsUdp,
                request.EnvironmentVariables,
                cancellationToken);

            return Ok(new { id = containerId });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{id}/start-existing")]
    public async Task<IActionResult> StartExistingContainer(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _dockerService.StartExistingContainerAsync(id, cancellationToken);
            return Ok();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{id}/stop")]
    public async Task<IActionResult> StopContainer(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _dockerService.StopContainerAsync(id, cancellationToken);
            return Ok();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> RemoveContainer(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _dockerService.RemoveContainerAsync(id, cancellationToken);
            return Ok();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("prune")]
    public async Task<IActionResult> PruneContainers(CancellationToken cancellationToken)
    {
        try
        {
            await _dockerService.PruneContainersAsync(cancellationToken);
            return Ok();
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{id}/stats")]
    public async Task<ActionResult<DockerContainerStats>> GetStats(string id, CancellationToken cancellationToken)
    {
        try
        {
            DockerContainerStats stats = await _dockerService.GetContainerStatsAsync(id, cancellationToken);
            return Ok(stats);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{id}/logs")]
    public async Task<ActionResult<string>> GetLogs(string id, CancellationToken cancellationToken)
    {
        try
        {
            string logs = await _dockerService.GetContainerLogsAsync(id, cancellationToken);
            return Ok(logs);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{id}/exec")]
    public async Task<ActionResult<string>> ExecuteCommand(string id, [FromBody] ExecuteCommandRequest request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Command))
        {
            return BadRequest("Command is required.");
        }

        try
        {
            string result = await _dockerService.ExecuteCommandAsync(id, request.Command, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("images")]
    public async Task<ActionResult<IEnumerable<ImageModel>>> GetImages(CancellationToken cancellationToken)
    {
        try
        {
            IEnumerable<ImageModel> images = await _dockerService.GetImagesAsync(cancellationToken);
            return Ok(images);
        }
        catch (DockerApiException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("images/{id}")]
    public async Task<IActionResult> RemoveImage(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _dockerService.RemoveImageAsync(id, cancellationToken);
            return Ok();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { error = "Docker operation timed out.", details = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }
}

public sealed class StartContainerRequest
{
    public string ImageName { get; init; } = string.Empty;
    public string? ContainerName { get; init; }
    public int? Port { get; init; }
    public bool IsUdp { get; init; }
    public List<string>? EnvironmentVariables { get; init; }
}

public sealed class ExecuteCommandRequest
{
    public string Command { get; init; } = string.Empty;
}