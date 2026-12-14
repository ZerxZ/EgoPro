using System.Diagnostics;
using EgoPro.Domain;
using EgoPro.Duel.Cards;
using EgoPro.Duel.Protocol;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Server;

namespace EgoPro.Duel.Room;

internal sealed class SpectatorRoom(ArenaCatalog catalog, Deck[] decks, SeatFiles files, Action<SpectatorFrame>? publish,
    PlayerSeat? player, Action<SpectatorProgress>? progress)
{
    private readonly List<(int Seat, WindBotSession Bot)> _bots = [];
    private readonly SpectatorTrace _trace = new(decks.Length == 4);
    private readonly PublicBoard? _board = publish is null ? null : new(publish);
    private readonly RoomProgress _progress = new(decks.Length, progress);
    private const int ClientVersion = 0x1362;

    public async Task<DuelReport> RunAsync(IDuelFactory factory, CancellationToken ct)
    {
        bool tag = decks.Length == 4;
        var options = new ServerOptions
        {
            RootPath = files.DirectoryPath, ClientVersion = ClientVersion,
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
            CardRepository = catalog.Named, TickDelayMilliseconds = 2, DuelStartChatDelayMilliseconds = 0
        });

        using var duelist = player?.Join(_progress.Session, _progress.Seats[0].Attach(host), catalog, ClientVersion);
        if (duelist is null) await SeatAsync(0, host, service, ct);
        else await PlayerSeat.ReadyAsync(duelist, decks[0], ct);
        // 先确认观众已离开临时席位，再让剩余 AI 入座，避免满员自动开局丢失首帧。
        using var observer = new ObserverTransport(host.CreateLocalTransport(), _trace);
        using var session = new AgentDuelSession(_progress.Session, Guid.Empty, "Spectator", "local", "",
            observer, () => catalog.Named, ClientVersion, joinAsObserver: true, extendedJoinGame: true);
        await UntilAsync(() => session.GetObservation(AgentObservationDetail.None).IsObserver, "观众入座", ct);
        for (int i = 1; i < decks.Length; i++) await SeatAsync(i, host, service, ct);
        return await WatchAsync(session, duelist, ct);
    }

    private async Task SeatAsync(int seat, YGOProSharpServerHost host, WindBotService service, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var bot = new WindBotInfo
        {
            Name = $"AI-{seat + 1}", Deck = "Lucky", DeckFile = files.Write(seat, decks[seat]),
            Version = ClientVersion, Chat = false
        };
        _bots.Add((seat, service.StartBot(bot, _progress.Seats[seat].Attach(host), ct)));
        await UntilAsync(() => host.ExecuteSynchronized(() =>
            host.Game?.Players[seat]?.Name == bot.Name), $"席位 {seat} 入座", ct);
    }

    private async Task UntilAsync(Func<bool> ready, string stage, CancellationToken ct)
    {
        long start = Stopwatch.GetTimestamp();
        while (!ready())
        {
            CheckBots(ct);
            var wait = _progress.Sample();
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 8) throw new SpectatorTimeoutException(wait, stage, 0);
            await Task.Delay(5, ct);
        }
    }

    private async Task<DuelReport> WatchAsync(AgentDuelSession observer, AgentDuelSession? duelist, CancellationToken ct)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            CheckBots(ct);
            var view = observer.GetObservation(AgentObservationDetail.Minimal);
            _trace.Check(view);
            if (view.State == AgentSessionState.DuelEnded)
            {
                var report = _trace.Finish(view, _progress.Seats.Select(m => m.Snapshot()).ToArray());
                _board?.Observe(view, _trace.Turns);
                ct.ThrowIfCancellationRequested();
                if (duelist is null) return report;
                await UntilAsync(() => duelist.GetObservation(AgentObservationDetail.None).State == AgentSessionState.DuelEnded,
                    "真人席终场", ct);
                return player!.Finish(duelist.GetObservation(AgentObservationDetail.Full), report);
            }
            if (view.State == AgentSessionState.Disconnected)
                throw new InvalidDataException($"观众在终场前断线 session={_progress.Session}");
            _board?.Observe(view, _trace.Turns);
            var wait = _progress.Sample(view.LastEventSeq);
            if (duelist != null && await player!.StepAsync(duelist, ct))
            {
                _progress.ResumeAfterInput();
                continue;
            }
            if (wait.WaitTime.TotalSeconds > 12)
                throw new SpectatorTimeoutException(wait, view.State.ToString(), view.TurnCount);
            if (duelist is null && Stopwatch.GetElapsedTime(start).TotalSeconds > 90)
                throw new TimeoutException($"session={_progress.Session} turn={view.TurnCount} 观战超过 90 秒");
            await Task.Delay(8, ct);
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
