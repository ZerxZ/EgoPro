using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class EgoOcgFullDuelTests
{
    [Fact]
    public async Task Circuit_RealRoomPinsLoanUntilVerifiedResult()
    {
        using var temp = new TemporaryCircuitWorkspace();
        await using var service = new DuelBackendService(allowAutoDetectExternal: false, workspace:
            EgoProWorkspaceLocator.CreateExternalProjectScaffold(temp.Path));
        var world = service.RpgWorld;
        Assert.True(world.PerformCircuitAction("cup", "join", world.GetCircuitView("cup").Stamp).Success);
        var seat = service.ReserveCircuitSeat(world.GetCircuitView("cup").Stamp);
        Assert.NotNull(seat);
        var report = await RunFullDuelAsync(service,
            new StartDuelRequest(WorldDuelTicket: seat.Value.Ticket, PlayerDeckId: "nonexistent", StartLp: 1),
            TimeSpan.FromSeconds(60), "CircuitLoan");
        Assert.True(report.ReachedDuelEnded, string.Join(" / ", report.Anomalies));
        Assert.Equal(0, report.RuntimeErrors);
        var settled = service.TakeWorldResult(seat.Value.Ticket);
        Assert.True(settled.Circuit?.Success);
        Assert.Null(settled.Duel);
        Assert.Equal(1, world.ExportSaveDataCopy().Circuit.Seasons[0].Matches);
    }

    private sealed class TemporaryCircuitWorkspace : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("egopro-cup-");
        public string Path => _dir.FullName;
        public void Dispose() => _dir.Delete(true);
    }
}
