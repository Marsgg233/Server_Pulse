using GameServerManager.Application.Interfaces;
using GameServerManager.Application.Models;

namespace GameServerManager.Infrastructure.Services;

/// <summary>
/// Демонстрационный адаптер Docker. Нужен, когда Docker Desktop не запущен:
/// интерфейс, авторизация и сценарии управления работают без реального демона.
/// Переключается через Docker:Mode = Demo в appsettings.json.
/// </summary>
public sealed class DemoDockerService : IDockerService
{
    private readonly object _sync = new();
    private readonly List<ContainerModel> _containers =
    [
        new()
        {
            Id = "demo-minecraft-01",
            Image = "itzg/minecraft-server:latest",
            State = "running",
            Status = "Up 2 hours",
            Names = "minecraft-survival",
            Ports = "25565:25565"
        },
        new()
        {
            Id = "demo-cs2-02",
            Image = "cm2network/cs2:latest",
            State = "exited",
            Status = "Exited (0) 40 minutes ago",
            Names = "cs2-public",
            Ports = "27015:27015"
        },
        new()
        {
            Id = "demo-terraria-03",
            Image = "ryshe/terraria:latest",
            State = "running",
            Status = "Up 15 minutes",
            Names = "terraria-friends",
            Ports = "7777:7777"
        }
    ];

    private readonly List<ImageModel> _images =
    [
        new() { Id = "a1b2c3d4e5f6", Repository = "itzg/minecraft-server", Tag = "latest", Created = "2026-12-10 18:20", Size = "612.4 MB" },
        new() { Id = "b2c3d4e5f6a1", Repository = "cm2network/cs2", Tag = "latest", Created = "2026-12-10 18:22", Size = "1.8 GB" },
        new() { Id = "c3d4e5f6a1b2", Repository = "ryshe/terraria", Tag = "latest", Created = "2026-12-10 18:25", Size = "148.7 MB" },
        new() { Id = "d4e5f6a1b2c3", Repository = "nginx", Tag = "alpine", Created = "2026-12-09 11:05", Size = "48.2 MB" }
    ];

    public Task<IEnumerable<ContainerModel>> GetContainersAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            return Task.FromResult<IEnumerable<ContainerModel>>(_containers.Select(Clone).ToList());
        }
    }

    public Task<string> CreateAndStartContainerAsync(
        string imageName,
        string? containerName = null,
        int? hostPort = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imageName);

        if (hostPort is < 1 or > 65535)
        {
            throw new InvalidOperationException("Порт должен быть в диапазоне 1–65535.");
        }

        lock (_sync)
        {
            if (hostPort is int port && _containers.Any(c => c.Ports.Contains($"{port}:", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException($"Порт {port} уже занят другим контейнером.");
            }

            string name = string.IsNullOrWhiteSpace(containerName)
                ? $"demo-server-{_containers.Count + 1}"
                : containerName.Trim();

            if (_containers.Any(c => c.Names.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("Контейнер с таким именем уже существует.");
            }

            string id = $"demo-{Guid.NewGuid():N}"[..17];
            _containers.Add(new ContainerModel
            {
                Id = id,
                Image = imageName,
                State = "running",
                Status = "Up 1 second",
                Names = name,
                Ports = hostPort is null ? string.Empty : $"{hostPort}:{hostPort}"
            });

            return Task.FromResult(id);
        }
    }

    public Task StartExistingContainerAsync(string containerId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ContainerModel container = Find(containerId);
            if (container.IsRunning)
            {
                return Task.CompletedTask;
            }

            container.State = "running";
            container.Status = "Up 1 second";
            return Task.CompletedTask;
        }
    }

    public Task StopContainerAsync(string containerId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ContainerModel container = Find(containerId);
            container.State = "exited";
            container.Status = "Exited (0) just now";
            return Task.CompletedTask;
        }
    }

    public Task RemoveContainerAsync(string containerId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ContainerModel container = Find(containerId);
            _containers.Remove(container);
            return Task.CompletedTask;
        }
    }

    public Task PruneContainersAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            _containers.RemoveAll(c => !c.IsRunning);
            return Task.CompletedTask;
        }
    }

    public Task<DockerContainerStats> GetContainerStatsAsync(
        string containerId,
        CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ContainerModel container = Find(containerId);

            if (!container.IsRunning)
            {
                return Task.FromResult(new DockerContainerStats());
            }

            double baseCpu = container.Names.Contains("minecraft", StringComparison.OrdinalIgnoreCase) ? 38 : 7;
            double baseMemory = container.Names.Contains("minecraft", StringComparison.OrdinalIgnoreCase)
                ? 1_850_000_000
                : 340_000_000;

            return Task.FromResult(new DockerContainerStats
            {
                CpuPercentage = Math.Round(baseCpu + Random.Shared.NextDouble() * 18, 2),
                MemoryBytes = (long)(baseMemory + Random.Shared.NextDouble() * 120_000_000)
            });
        }
    }

    public Task<string> GetContainerLogsAsync(string containerId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ContainerModel container = Find(containerId);
            string logs = container.Names.Contains("minecraft", StringComparison.OrdinalIgnoreCase)
                ? """
                  [18:02:11] [Server thread/INFO]: Starting minecraft server version 1.21.4
                  [18:02:12] [Server thread/INFO]: Preparing level "world"
                  [18:02:19] [Server thread/INFO]: Done (8.421s)! For help, type "help"
                  [18:04:02] [Server thread/INFO]: Steve joined the game
                  [18:04:18] [Server thread/INFO]: Alex joined the game
                  """
                : container.Names.Contains("cs2", StringComparison.OrdinalIgnoreCase)
                    ? """
                      L 12/11/2026 - 18:01:02: server.cpp: 481: Host activate: Server is not running
                      L 12/11/2026 - 18:01:02: server.cpp: 481: Use 'start' to launch the server
                      """
                    : """
                      Terraria Server v1.4.4.9
                      Listening on port 7777
                      Server started successfully.
                      """;

            return Task.FromResult(logs);
        }
    }

    public Task<string> ExecuteCommandAsync(string containerId, string command, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        lock (_sync)
        {
            ContainerModel container = Find(containerId);
            if (!container.IsRunning)
            {
                throw new InvalidOperationException("Контейнер остановлен. Запустите его перед выполнением команд.");
            }

            string result = command.StartsWith("say ", StringComparison.OrdinalIgnoreCase)
                ? $"Broadcast: {command[4..]}"
                : "OK (демонстрационный режим)";

            return Task.FromResult($"{result}\n");
        }
    }

    public Task<IEnumerable<ImageModel>> GetImagesAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            return Task.FromResult<IEnumerable<ImageModel>>(_images
                .Select(x => new ImageModel
                {
                    Id = x.Id,
                    Repository = x.Repository,
                    Tag = x.Tag,
                    Created = x.Created,
                    Size = x.Size
                })
                .ToList());
        }
    }

    public Task RemoveImageAsync(string imageId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            ImageModel? image = _images.FirstOrDefault(x => x.Id.Equals(imageId, StringComparison.OrdinalIgnoreCase));
            if (image is null)
            {
                throw new KeyNotFoundException($"Образ '{imageId}' не найден.");
            }

            _images.Remove(image);
            return Task.CompletedTask;
        }
    }

    private ContainerModel Find(string containerId)
    {
        ContainerModel? container = _containers.FirstOrDefault(x =>
            x.Id.Equals(containerId, StringComparison.OrdinalIgnoreCase) ||
            x.Names.Equals(containerId, StringComparison.OrdinalIgnoreCase));

        return container ?? throw new KeyNotFoundException($"Контейнер '{containerId}' не найден.");
    }

    private static ContainerModel Clone(ContainerModel source)
    {
        return new ContainerModel
        {
            Id = source.Id,
            Image = source.Image,
            State = source.State,
            Status = source.Status,
            Names = source.Names,
            Ports = source.Ports
        };
    }
}
