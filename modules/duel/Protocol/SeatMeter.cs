using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;

namespace EgoPro.Duel.Protocol;

internal enum Question { None, Hand, TurnOrder, Action }

/// <summary>仅用每席传输的帧头配对询问和答复。隐藏的候选、牌号或回复内容不会进入观察结果。</summary>
internal sealed class SeatMeter(int seat, Action<int, bool>? activity = null)
{
    private readonly Lock _sync = new();
    private Question _pending;
    private int _requests, _replies, _retries, _actions;
    private volatile bool _receivedEnd;

    public bool ReceivedEnd => _receivedEnd;

    public InMemoryNetworkTransport Attach(YGOProSharpServerHost host)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        client.DataReceived += ObserveRequest;
        server.DataReceived += ObserveAnswer;
        host.AddClient(new YGOClient(server));
        return client;
    }

    internal static Question Identify(ReadOnlySpan<byte> packet) => packet switch
    {
        [(byte)StocMessage.SelectHand, ..] => Question.Hand,
        [(byte)StocMessage.SelectTp, ..] => Question.TurnOrder,
        [(byte)StocMessage.GameMsg, var message, ..] when IsDecision((GameMessage)message) => Question.Action,
        _ => Question.None
    };

    private static bool IsDecision(GameMessage m) => m is GameMessage.Retry or
        GameMessage.SelectBattleCmd or GameMessage.SelectIdleCmd or GameMessage.SelectEffectYn or
        GameMessage.SelectYesNo or GameMessage.SelectOption or GameMessage.SelectCard or GameMessage.SelectChain or
        GameMessage.SelectPlace or GameMessage.SelectPosition or GameMessage.SelectTribute or GameMessage.SortChain or
        GameMessage.SelectCounter or GameMessage.SelectSum or GameMessage.SelectDisfield or GameMessage.SortCard or
        GameMessage.SelectUnselect or GameMessage.RockPaperScissors or GameMessage.AnnounceRace or
        GameMessage.AnnounceAttrib or GameMessage.AnnounceCard or GameMessage.AnnounceNumber or GameMessage.AnnounceCardFilter;

    internal void ObserveRequest(byte[] packet)
    {
        if (packet is [(byte)StocMessage.DuelEnd, ..] or
            [(byte)StocMessage.GameMsg, (byte)GameMessage.Win, _, _, ..])
            _receivedEnd = true;
        var kind = Identify(packet);
        if (kind == Question.None) return;
        lock (_sync)
        {
            _requests++;
            _pending = kind;
            if (kind == Question.Action) _actions++;
            if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Retry, ..]) _retries++;
            activity?.Invoke(seat, true);
        }
    }

    internal void ObserveAnswer(byte[] packet)
    {
        if (packet.Length == 0) return;
        var kind = (CtosMessage)packet[0] switch
        {
            CtosMessage.HandResult => Question.Hand,
            CtosMessage.TpResult => Question.TurnOrder,
            CtosMessage.Response => Question.Action,
            _ => Question.None
        };
        lock (_sync)
        {
            if (kind == Question.None || kind != _pending) return;
            _pending = Question.None;
            _replies++;
            activity?.Invoke(seat, false);
        }
    }

    internal SeatReport Snapshot()
    {
        lock (_sync) return new SeatReport(seat, _requests, _replies, _retries, _actions, _pending.ToString());
    }
}
