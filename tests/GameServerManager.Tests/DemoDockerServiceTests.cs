using GameServerManager.Infrastructure.Services;

namespace GameServerManager.Tests;

public class DemoDockerServiceTests
{
    [Fact]
    public async Task GetContainers_ReturnsSeededDemoServers()
    {
        var service = new DemoDockerService();

        var containers = (await service.GetContainersAsync()).ToList();

        Assert.Equal(3, containers.Count);
        Assert.Contains(containers, c => c.Names == "minecraft-survival" && c.IsRunning);
    }

    [Fact]
    public async Task CreateAndStart_AddsRunningContainer()
    {
        var service = new DemoDockerService();

        string id = await service.CreateAndStartContainerAsync("itzg/minecraft-server:latest", "test-mc", 25566);

        var containers = (await service.GetContainersAsync()).ToList();
        var created = Assert.Single(containers, c => c.Id == id);
        Assert.Equal("test-mc", created.Names);
        Assert.True(created.IsRunning);
    }

    [Fact]
    public async Task CreateAndStart_RejectsBusyPort()
    {
        var service = new DemoDockerService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAndStartContainerAsync("nginx:alpine", "second-nginx", 25565));
    }

    [Fact]
    public async Task CreateAndStart_RejectsDuplicateName()
    {
        var service = new DemoDockerService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAndStartContainerAsync("nginx:alpine", "minecraft-survival", 8081));
    }

    [Fact]
    public async Task StopAndStart_ChangesState()
    {
        var service = new DemoDockerService();

        await service.StopContainerAsync("demo-minecraft-01");
        var stopped = (await service.GetContainersAsync()).Single(c => c.Id == "demo-minecraft-01");
        Assert.False(stopped.IsRunning);

        await service.StartExistingContainerAsync("demo-minecraft-01");
        var started = (await service.GetContainersAsync()).Single(c => c.Id == "demo-minecraft-01");
        Assert.True(started.IsRunning);
    }

    [Fact]
    public async Task ExecuteCommand_OnStoppedContainer_Throws()
    {
        var service = new DemoDockerService();
        await service.StopContainerAsync("demo-minecraft-01");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteCommandAsync("demo-minecraft-01", "say hello"));
    }

    [Fact]
    public async Task RemoveContainer_MissingId_ThrowsKeyNotFound()
    {
        var service = new DemoDockerService();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.RemoveContainerAsync("does-not-exist"));
    }
}
