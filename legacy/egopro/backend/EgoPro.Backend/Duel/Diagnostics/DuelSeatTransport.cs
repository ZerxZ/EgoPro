using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;

namespace EgoPro.Backend;

internal enum DuelRequestKind { None, Hand, TurnOrder, Action, SideDeck }

/// <summary>与 CoreServer.CreateLocalTransport 使用同一种内存连接，保留 WindBot 对传输类型的判断。</summary>
internal static class DuelSeatTransport
{
    public static InMemoryNetworkTransport Connect(YGOProSharpServerHost host, DuelProgressTracker progress, int slot)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        // 在客户端和房间处理包之前记下到达顺序。端点只属于这一局，随上游关闭一同释放。
        client.DataReceived += data => ReadRequest(progress, slot, data);
        server.DataReceived += data => ReadReply(progress, slot, data);
        client.Disconnected += _ => progress.Disconnect(slot);
        host.AddClient(new YGOClient(server));
        return client;
    }

    internal static void ReadRequest(DuelProgressTracker progress, int slot, ReadOnlySpan<byte> packet)
    {
        if (packet.IsEmpty) return;
        var kind = (StocMessage)packet[0] switch
        {
            StocMessage.SelectHand => DuelRequestKind.Hand,
            StocMessage.SelectTp => DuelRequestKind.TurnOrder,
            StocMessage.ChangeSide => DuelRequestKind.SideDeck,
            StocMessage.GameMsg when packet.Length >= 2 && IsAction((GameMessage)packet[1]) => DuelRequestKind.Action,
            _ => DuelRequestKind.None,
        };
        if (kind != DuelRequestKind.None)
            progress.Request(slot, kind, kind == DuelRequestKind.Action && packet[1] == (byte)GameMessage.Retry);
    }

    // 仅识别需要回包的帧头。隐藏区相关的询问一律折叠为 Action。
    private static bool IsAction(GameMessage message) => message is
        GameMessage.Retry or GameMessage.SelectBattleCmd or GameMessage.SelectIdleCmd or
        GameMessage.SelectEffectYn or GameMessage.SelectYesNo or GameMessage.SelectOption or
        GameMessage.SelectCard or GameMessage.SelectChain or GameMessage.SelectPlace or
        GameMessage.SelectPosition or GameMessage.SelectTribute or GameMessage.SortChain or
        GameMessage.SelectCounter or GameMessage.SelectSum or GameMessage.SelectDisfield or
        GameMessage.SortCard or GameMessage.SelectUnselect or GameMessage.RockPaperScissors or
        GameMessage.AnnounceRace or GameMessage.AnnounceAttrib or GameMessage.AnnounceCard or
        GameMessage.AnnounceNumber or GameMessage.AnnounceCardFilter;

    internal static void ReadReply(DuelProgressTracker progress, int slot, ReadOnlySpan<byte> packet)
    {
        if (packet.IsEmpty) return;
        var kind = (CtosMessage)packet[0] switch
        {
            CtosMessage.HandResult => DuelRequestKind.Hand,
            CtosMessage.TpResult => DuelRequestKind.TurnOrder,
            CtosMessage.Response => DuelRequestKind.Action,
            CtosMessage.UpdateDeck => DuelRequestKind.SideDeck,
            _ => DuelRequestKind.None,
        };
        if (kind != DuelRequestKind.None) progress.Reply(slot, kind);
    }
}
