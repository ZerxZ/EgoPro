using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Backend.Tests;

/// <summary>同一宿主连续开四席观战。测试本身不读取权威房间、不替 AI 作答。</summary>
public sealed class DuelProgressSpectatorTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RepeatedTagSpectatorsReceiveRealRepliesAndRejectEarlierPlayback()
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        int cycles = int.TryParse(Environment.GetEnvironmentVariable("EGOPRO_DUEL_CYCLES"), out int n)
            ? Math.Clamp(n, 1, 20) : 1;
        var sessions = new HashSet<string>();
        int previousAck = 0;
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            foreach (string engine in new[] { "native", "ego_ocg", "edo", "kcg" })
            {
                service.SetDeveloperMode(engine == "ego_ocg");
                await service.StartDuelAsync(new StartDuelRequest(
                    PlayerName: "private-name", PlayerDeckId: "builtin:starlight_aria",
                    PartnerDeckId: "builtin:vanguard_leon", BotDeckId: "builtin:vanguard_leon",
                    Opponent2DeckId: "builtin:starlight_aria", ChainMode: "auto",
                    AiVsAiSpectate: true, EnableInteractiveVn: false, IsTag: true, OcgEngine: engine));
                var start = Assert.IsType<DuelProgress>(service.GetDuelProgress());
                Assert.Equal(engine, start.Engine);
                Assert.True(sessions.Add(start.SessionId));
                Assert.True(start.Spectator);
                service.AckPresentationSeq(previousAck);
                service.AckPresentationSeq(int.MaxValue);
                Assert.Equal(0, service.LastAckPresentationSeq);

                var result = await WatchAsync(service, start.SessionId);
                output.WriteLine($"cycle={cycle + 1} {result.Describe()}");
                Assert.DoesNotContain("private-name", result.Describe());
                Assert.Equal("ended", result.WaitingFor);
                Assert.True(result.Turn >= 4, result.Describe());
                Assert.Equal(4, result.Seats.Count);
                Assert.All(result.Seats, seat =>
                {
                    Assert.Equal("windbot", seat.Role);
                    Assert.True(seat.Replies > 0, result.Describe());
                    Assert.True(seat.Requests == seat.Replies, result.Describe());
                });
                Assert.True(result.AcknowledgedSeq > previousAck);
                previousAck = result.AcknowledgedSeq;
            }
        }
        await service.StopDuelAsync();
        Assert.Null(service.GetDuelProgress());
        Assert.Equal(0, service.LastAckPresentationSeq);
    }

    private static async Task<DuelProgress> WatchAsync(DuelBackendService service, string sessionId)
    {
        Stopwatch timer = Stopwatch.StartNew();
        int lastSeen = 0;
        while (timer.Elapsed < TimeSpan.FromSeconds(60))
        {
            while (service.TryDequeueEvent(out var e))
            {
                if (e is null) continue;
                if (e.EventType is "duel_start_failed" or "duel_runtime_error")
                    Assert.Fail($"{e.EventType} {service.GetDuelProgress()?.Describe()}");
                if (!Equals(e.Payload.GetValueOrDefault("session_id"), sessionId)) continue;
                Assert.NotEqual(BackendEventChannel.DuelPrompt, e.Channel);
                if (e.Channel != BackendEventChannel.DuelPresentation) continue;
                Assert.True(e.Id > lastSeen);
                lastSeen = e.Id;
                service.AckPresentationSeq(e.Id);
                if (e.EventType != "duel_ended") continue;
                int reason = Assert.IsType<int>(e.Payload["win_reason_code"]);
                var result = service.GetDuelProgress()!;
                Assert.True(reason is 1 or 2 or >= 0x10, $"reason={reason} {result.Describe()}");
                Assert.Equal(e.Id, result.AcknowledgedSeq);
                return result;
            }
            await Task.Delay(30);
            var sample = service.GetDuelProgress()!;
            if (sample.IsStalled) throw new TimeoutException(sample.Describe());
        }
        throw new TimeoutException(service.GetDuelProgress()?.Describe());
    }
}
