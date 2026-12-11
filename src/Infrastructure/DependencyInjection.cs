using System;
using Docker.DotNet;
using GameServerManager.Application.Interfaces;
using GameServerManager.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.InteropServices;

namespace GameServerManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IDockerClient>(_ =>
        {
            Uri endpointUri = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new Uri("npipe://./pipe/docker_engine")
                : new Uri("unix:///var/run/docker.sock");

            DockerClientConfiguration clientConfig = new(
                endpointUri,
                credentials: null,
                defaultTimeout: TimeSpan.FromMinutes(15),
                namedPipeConnectTimeout: TimeSpan.FromSeconds(10),
                defaultHttpRequestHeaders: null);
            return clientConfig.CreateClient();
        });
        services.AddSingleton<IDockerService, DockerService>();
        return services;
    }
}
