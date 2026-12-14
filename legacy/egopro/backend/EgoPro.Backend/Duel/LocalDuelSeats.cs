using System.Diagnostics;
using EgoPro.Backend.Content;
using WindBot;
using YGOProSharp.AgentBridge;
using YGOProSharp.Server;

namespace EgoPro.Backend;

/// <summary>按服务器确认的席位顺序加入 WindBot。观战者也可以在创建客户端之前等待房间就绪。</summary>
internal sealed class LocalDuelSeats(YGOProSharpServerHost host, WindBotService bots, string locale,
    EraGameContentSnapshot content, DuelProgressTracker progress)
{
    public async Task JoinBotAsync(int slot, string name, string executor, string file, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        bots.StartBot(new WindBotInfo
        {
            Name = name,
            Deck = executor,
            DeckFile = file,
            Dialog = "default",
            Locale = locale,
            Version = (int)DuelBackendService.ProtocolClientVersion,
            Chat = true
        }, DuelSeatTransport.Connect(host, progress, slot));

        // 服务器可能在其他线程分配座位。只读席位是否被占用，不从房间获取对手卡组。
        bool Occupied() => host.ExecuteSynchronized(() =>
            host.Game is { } game && slot < game.Players.Length && game.Players[slot] is not null);
        await WaitUntilAsync(Occupied, content.FormatText("duel.launch.bot_seat_timeout", ("seat", slot + 1)), ct).ConfigureAwait(false);
    }

    public async Task StartAsHostAsync(AgentDuelSession client, bool isTag, CancellationToken ct)
    {
        int count = isTag ? 4 : 2;
        bool Ready()
        {
            var slots = client.GetObservation(AgentObservationDetail.Minimal).LobbySlots;
            if (slots.Count < count) return false;
            for (int i = 1; i < count; i++)
                if (!slots[i].IsReady) return false;
            return true;
        }

        await WaitUntilAsync(Ready, content.UiText("duel.launch.ready_timeout"), ct).ConfigureAwait(false);
        await client.SetReadyAsync(ready: true, startIfHost: true, AgentObservationDetail.Standard, ct)
            .ConfigureAwait(false);
    }

    private static async Task WaitUntilAsync(Func<bool> ready, string failure, CancellationToken ct)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (ready()) return;
            if (elapsed.Elapsed >= TimeSpan.FromSeconds(6)) throw new TimeoutException(failure);
            await Task.Delay(20, ct).ConfigureAwait(false);
        }
    }
}
