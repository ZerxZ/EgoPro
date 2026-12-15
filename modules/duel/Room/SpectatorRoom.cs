using EgoPro.Domain;
using EgoPro.Duel.Cards;
using EgoPro.Duel.Protocol;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Server;
using YGOProSharp.Protocol;

namespace EgoPro.Duel.Room;

internal sealed class SpectatorRoom(ArenaCatalog catalog, Deck[] decks, Action<SpectatorFrame>? publish,
    PlayerSeat? player, Action<SpectatorProgress>? progress, TimeProvider clock, Action<LocalWatchFrame>? local = null,
    bool matchBotExecutor = false)
{
    private readonly List<(int Seat, WindBotSession Bot)> _bots = [];
    private readonly PlayerInput? _input = player != null ? new() : null;
    private readonly SpectatorTrace _trace = new(decks.Length == 4);
    private readonly LocalHands? _hands = local != null ? new(decks.Length, false) :
        player?.Mode is PartnerMode.Share or PartnerMode.Control or PartnerMode.Guard ? new(4, true) : null;
    private readonly PlayerSeat? _partner = player?.Mode is PartnerMode.Control or PartnerMode.Guard
        ? player.PartnerSeat() : null;
    private readonly RoomProgress _progress = new(decks.Length, progress, clock);
    private const int ClientVersion = 0x1362;

    public async Task<DuelReport> RunAsync(IDuelFactory factory, CancellationToken ct)
    {
        using var input = _input; // 最后释放，确保所有连接的断开通知已经结束。
        bool tag = decks.Length == 4;
        var options = new ServerOptions
        {
            ClientVersion = ClientVersion,
            EnableNetworkListener = false, AutoLoadExpansions = false, EnableChatCommands = false,
            Game = new GameOptions
            {
                Mode = tag ? 2 : 0, Region = 3, MasterRule = 5, StartLp = tag ? 16000 : 8000,
                StartHand = 5, DrawCount = 1, GameTimer = 0, NoCheckDeck = true
            }
        };
        await using var host = new YGOProSharpServerHost(factory, catalog.Cards, options);
        host.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);
        await using var service = new WindBotService(new WindBotRuntimeOptions
        {
            CardRepository = catalog.Named, TickDelayMilliseconds = 2, DuelStartChatDelayMilliseconds = 0,
            EnableLuaDecks = false, EnableLuaDialogs = false
        });

        using var duelist = player?.Join(_progress.Session, Connect(0, host), catalog, ClientVersion, _hands);
        if (duelist is null) await SeatAsync(0, host, service, ct);
        else await ReadyAsync(duelist, decks[0], ct);
        // 先确认观众已离开临时席位，再让剩余 AI 入座，避免满员自动开局丢失首帧。
        using var observer = new ObserverTransport(host.CreateLocalTransport(), _trace, playback: publish != null || local != null,
            hands: local != null ? _hands : null);
        input?.Watch(observer);
        using var session = new AgentDuelSession(_progress.Session, Guid.Empty, "Spectator", "local", "",
            observer, () => catalog.Named, ClientVersion, joinAsObserver: true, extendedJoinGame: true);
        await UntilAsync(() => session.GetObservation(AgentObservationDetail.None).IsObserver, "观众入座", ct);
        var ally = _partner != null ? Connect(1, host) : null;
        var guard = player?.Mode == PartnerMode.Guard ? new PartnerGuard(ally!) : null;
        using var companion = _partner?.Join(_progress.Session, ally!, catalog, ClientVersion, _hands, guard);
        if (companion != null && guard == null)
            await ReadyAsync(companion, decks[1], ct);
        else await SeatAsync(1, host, service, ct, guard);
        for (int i = 2; i < decks.Length; i++) await SeatAsync(i, host, service, ct);
        return await WatchAsync(observer, session, duelist, companion, ct);
    }

    private InMemoryNetworkTransport Connect(int seat, YGOProSharpServerHost host)
    {
        var wire = _progress.Seats[seat].Attach(host);
        _input?.Watch(wire);
        if (_hands != null && (local != null || seat == 1))
            wire.DataReceived += packet => _hands.Observe(seat, packet);
        return wire;
    }

    private async Task SeatAsync(int seat, YGOProSharpServerHost host, WindBotService service, CancellationToken ct,
        INetworkTransport? connection = null)
    {
        ct.ThrowIfCancellationRequested();
        var deck = decks[seat];
        var bot = new WindBotInfo
        {
            Name = $"AI-{seat + 1}", Version = ClientVersion,
            Deck = "Lucky", DeckData = new(deck.Id, deck.Main, deck.Extra, [], []),
            // WindBot 关闭聊天仍会查找 default.json。显式选用已禁用的 Lua 源，口上完全交给 ERK。
            Chat = false, Dialog = "silent.lua"
        };
        if (matchBotExecutor)
        {
            // 仅本地来源的公共预组可按文件名匹配已注册的 C# 执行器，不从磁盘取牌。
            bot.Deck = service.GetAvailableDecks().FirstOrDefault(d => d.Kind == "csharp" &&
                string.Equals(d.File, deck.Tag, StringComparison.OrdinalIgnoreCase))?.Name ?? "Lucky";
        }
        _bots.Add((seat, service.StartBot(bot, connection ?? Connect(seat, host), ct)));
        await UntilAsync(() => host.ExecuteSynchronized(() =>
            host.Game?.Players[seat]?.Name == bot.Name), $"席位 {seat} 入座", ct);
    }

    private async Task ReadyAsync(AgentDuelSession session, Deck deck, CancellationToken ct)
    {
        await UntilAsync(() => session.GetObservation(AgentObservationDetail.None).State switch
        {
            AgentSessionState.Lobby or AgentSessionState.InDuel => true,
            AgentSessionState.Disconnected => throw new InvalidDataException("真人席入座前已断开"),
            _ => false
        }, "真人席入座", ct);
        await PlayerSeat.ReadyAsync(session, deck, ct);
    }

    private async Task UntilAsync(Func<bool> ready, string stage, CancellationToken ct)
    {
        long start = clock.GetTimestamp();
        while (!ready())
        {
            CheckBots(ct);
            var wait = _progress.Sample();
            if (clock.GetElapsedTime(start).TotalSeconds > 8) throw new SpectatorTimeoutException(wait, stage, 0);
            await Task.Delay(5, ct);
        }
    }

    private async Task<DuelReport> WatchAsync(ObserverTransport transport, AgentDuelSession observer,
        AgentDuelSession? duelist, AgentDuelSession? companion, CancellationToken ct)
    {
        WatchProjection? projection = local != null || publish != null
            ? new(transport, _trace.Turns, publish, local) : null;
        long start = clock.GetTimestamp();
        while (true)
        {
            CheckBots(ct);
            bool closed = _input?.Closed == true;
            var voice = transport.Advance();
            var view = observer.GetObservation(AgentObservationDetail.Minimal);
            _trace.Check(view);
            if (view.State == AgentSessionState.DuelEnded)
            {
                var report = _trace.Finish(view, _progress.Seats.Select(m => m.Snapshot()).ToArray());
                projection?.Present(view);
                ct.ThrowIfCancellationRequested();
                if (duelist is null) return report;
                await UntilAsync(() => player!.ReceivedEnd(duelist, ct),
                    "真人席终场", ct);
                return player!.Finish(duelist.GetObservation(AgentObservationDetail.Full), report);
            }
            if (view.State == AgentSessionState.Disconnected || closed && !_progress.Seats.Any(s => s.ReceivedEnd))
                throw new DuelDisconnectedException();
            projection?.Present(view, voice);
            var wait = _progress.Sample(view.LastEventSeq);
            if (!closed && _input != null && (duelist != null && await player!.StepAsync(duelist, _input, ct) ||
                companion != null && await _partner!.StepAsync(companion, _input, ct)))
            {
                _progress.ResumeAfterInput();
                continue;
            }
            if (wait.WaitTime.TotalSeconds > 12)
                throw new SpectatorTimeoutException(wait, view.State.ToString(), view.TurnCount);
            if (duelist is null && clock.GetElapsedTime(start).TotalSeconds > 90)
                throw new TimeoutException($"session={_progress.Session} turn={view.TurnCount} 观战超过 90 秒");
            if (voice is null) await Task.Delay(8, ct);
        }
    }

    private void CheckBots(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach (var (seat, bot) in _bots)
        {
            // 重试耗尽时 WindBot 可能直接断开且 LastError 为空。Win 之后交由观众核验真正的终场。
            if (bot.LastError == null && (bot.IsRunning || _progress.Seats[seat].ReceivedEnd)) continue;
            ct.ThrowIfCancellationRequested();
            throw new SpectatorBotException(seat);
        }
    }
}
