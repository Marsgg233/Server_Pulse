using Docker.DotNet;
using GameServerManager.Application.Interfaces;
using GameServerManager.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.InteropServices;

namespace GameServerManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string mode = configuration["Docker:Mode"] ?? "Real";

        if (mode.Equals("Demo", StringComparison.OrdinalIgnoreCase))
        {
            // Режим для предзащиты и тестов: Docker не нужен.
            services.AddSingleton<IDockerService, DemoDockerService>();
            return services;
        }

        services.AddSingleton<IDockerClient>(_ =>
        {
            Uri endpointUri = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new Uri("npipe://./pipe/docker_engine")
                : new Uri("unix:///var/run/docker.sock");

            DockerClientConfiguration clientConfig = new DockerClientConfiguration(endpointUri);
            return clientConfig.CreateClient();
        });
        services.AddSingleton<IDockerService, DockerService>();
        return services;
    }
}
