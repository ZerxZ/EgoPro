using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Backend.Tests;

/// <summary>仅观战。每一席的实际选择都由 WindBot 通过房间协议发送。</summary>
public sealed class OriginalSpectatorTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(true, 1, "B")]
    [InlineData(false, 2, "A")]
    [InlineData(true, 0x10, "A")]
    [InlineData(false, 0x10, "B")]
    public void SpectatorNamesTheRightTeam(bool won, int reason, string team)
    {
        var content = Content.EraGameContentRegistry.GetOrLoadDefault();
        var result = SpectatorResult.Reason(content, won, false, reason);
        Assert.Contains(content.UiText(team == "A" ? "duel.watch.side_a" : "duel.watch.side_b"), result);
        Assert.Equal(content.UiText("duel.watch.draw"), SpectatorResult.Reason(content, won, true, reason));
    }

    [Theory]
    [InlineData("astral_mecha", "lyra_magica", null, null)]
    [InlineData("lyra_magica", "chrono_dragon", null, null)]
    [InlineData("chrono_dragon", "astral_mecha", null, null)]
    [InlineData("astral_mecha", "lyra_magica", "chrono_dragon", "ego_resonance")]
    [InlineData("chrono_dragon", "astral_mecha", "vanguard_leon", "starlight_aria")]
    [InlineData("lyra_magica", "chrono_dragon", "ego_resonance", "astral_mecha")]
    public async Task YgoNativeAiTable(string left, string right, string? mate, string? other)
    {
        bool tag = mate is not null;
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        int cycles = int.TryParse(Environment.GetEnvironmentVariable("EGOPRO_AI_SAMPLES"), out var n)
            ? Math.Clamp(n, 1, 20) : 1;
        for (int i = 1; i <= cycles; i++)
        {
            int favor = service.AriaFavor;
            await service.StartDuelAsync(new StartDuelRequest(
                PlayerName: "决斗者", PlayerDeckId: "builtin:" + left, BotDeckId: "builtin:" + right,
                PartnerDeckId: tag ? "builtin:" + mate : "", Opponent2DeckId: tag ? "builtin:" + other : "",
                ChainMode: "auto", AiVsAiSpectate: true, EnableInteractiveVn: false, IsTag: tag,
                OcgEngine: "native"));
            var start = Assert.IsType<DuelProgress>(service.GetDuelProgress());
            Assert.Equal("native", start.Engine);
            Assert.True(start.Spectator);
            Assert.Equal(tag ? 4 : 2, start.Seats.Count);
            var events = new PublicTurns();
            var end = await Watch(service, start.SessionId, events);
            Assert.Equal(favor, service.AriaFavor);
            Assert.All(end.Seats, seat =>
            {
                Assert.Equal("windbot", seat.Role);
                Assert.Equal(seat.Requests, seat.Replies);
                Assert.True(seat.Replies > 0);
            });
            Assert.Equal(end.PresentedSeq, end.AcknowledgedSeq);
            output.WriteLine($"AI {left}+{mate} vs {right}+{other} run={i} {events} {end.Describe()}");
        }
    }

    private static async Task<DuelProgress> Watch(DuelBackendService service, string session, PublicTurns stats)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(80))
        {
            while (service.TryDequeueEvent(out var e))
            {
                if (e is null) continue;
                Assert.DoesNotContain(e.EventType, new[] { "duel_start_failed", "duel_runtime_error", "duel_action_rejected" });
                if (!Equals(e.Payload.GetValueOrDefault("session_id"), session)) continue;
                Assert.NotEqual(BackendEventChannel.DuelPrompt, e.Channel);
                if (e.Channel != BackendEventChannel.DuelPresentation) continue;
                service.AckPresentationSeq(e.Id);
                Assert.NotEqual("era_duel_cutin", e.EventType);
                if (e.EventType == "duel_step")
                    stats.Record(e);
                if (e.EventType != "duel_ended") continue;
                Assert.True(Assert.IsType<bool>(e.Payload["spectate"]));
                Assert.Equal("", e.Payload["solo_reward_message"]);
                int reason = Assert.IsType<int>(e.Payload["win_reason_code"]);
                var summary = SpectatorResult.Reason(service.EraContent,
                    Assert.IsType<bool>(e.Payload["won"]), Assert.IsType<bool>(e.Payload["is_draw"]), reason);
                Assert.Equal(summary, e.Payload["result"]);
                Assert.True(reason is 1 or 2 or >= 0x10, $"reason={reason}");
                Assert.True(stats.Attacks > 0);
                return service.GetDuelProgress()!;
            }
            await Task.Delay(20);
            var progress = service.GetDuelProgress()!;
            Assert.False(progress.IsStalled, progress.Describe());
        }
        throw new TimeoutException(service.GetDuelProgress()?.Describe());
    }

    // 只统计公开事件。只有阶段切换的完整回合可能是卡手，也可能是主动保留资源。
    private sealed class PublicTurns
    {
        private int _turn, _empty, _synchro, _xyz, _fusion, _summons, _chains;
        private readonly HashSet<int> _seats = [];
        private int _openings, _quietOpenings;
        private bool _acted, _firstTurn;
        public int Attacks { get; private set; }

        public void Record(BackendOutboundEvent message)
        {
            string? step = message.Payload["step_kind"]?.ToString();
            if (step == "turn_start")
            {
                if (_turn > 0 && !_acted) _empty++;
                if (_firstTurn)
                {
                    _openings++;
                    if (!_acted) _quietOpenings++;
                }
                _firstTurn = _seats.Add(Assert.IsType<int>(message.Payload["current_active_seat"]));
                _turn++;
                _acted = false;
                return;
            }
            // 只把上场及盖放计入主动移动，忽略抽牌、回收、回合结束的弃牌。
            if (step is "summon" or "chain_activate" or "attack" or "pos_change"
                || (step == "card_move" && message.Payload.GetValueOrDefault("is_to_center") is true)) _acted = true;
            if (step == "attack") Attacks++;
            if (step == "chain_activate") _chains++;
            if (step != "summon") return;
            string? summon = message.Payload.GetValueOrDefault("summon_category")?.ToString();
            _summons++;
            if (summon == "synchro") _synchro++;
            if (summon == "xyz") _xyz++;
            if (summon == "fusion") _fusion++;
        }

        public override string ToString() =>
            $"turns={_turn} empty={_empty} summons={_summons} chains={_chains} attacks={Attacks} synchro={_synchro} xyz={_xyz} fusion={_fusion} openings={_openings} quiet={_quietOpenings}";
    }
}
