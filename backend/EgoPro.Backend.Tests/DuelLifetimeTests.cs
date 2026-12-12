using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class DuelLifetimeTests
{
    [Fact]
    public async Task Shutdown_DrainsQueuedLaunchAndStop_AndRejectsLateCalls()
    {
        var service = new DuelBackendService(allowAutoDetectExternal: false);
        var request = new StartDuelRequest(EnableInteractiveVn: false, AiVsAiSpectate: true);
        Task first = service.StartDuelAsync(request);
        Task queued = service.StartDuelAsync(request);
        Task stop = service.StopDuelAsync();
        Task shutdown = service.DisposeAsync().AsTask();
        Task again = service.DisposeAsync().AsTask();
        await Task.WhenAll(first, queued, stop, shutdown, again).WaitAsync(TimeSpan.FromSeconds(10));

        // 在外部卡库切换后旧场景仍可能发送最后一次停止或开局。
        await service.StopDuelAsync();
        await service.StartDuelAsync(request);
        Assert.Null(service.GetCurrentObservation());
        service.Dispose();
    }

    [Fact]
    public async Task CallerCancellation_IsNotSwallowedAsShutdown()
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.StartDuelAsync(new StartDuelRequest(EnableInteractiveVn: false), cts.Token));
        Assert.Null(service.GetCurrentObservation());
    }
}
