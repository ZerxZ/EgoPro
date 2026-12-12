using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>将带长度的现代单帧投影到 GameAnalyser 使用的旧事件格式。不可把 KCG 的扩展尾部当作新消息。</summary>
internal static partial class ModernEvents
{
    internal static byte[] Translate(ReadOnlySpan<byte> message)
    {
        var frame = new ProtocolCursor(message);
        var kind = (GameMessage)frame.Byte();
        frame.Write((byte)kind);
        switch (kind)
        {
            case GameMessage.Draw:
            case GameMessage.ShuffleHand:
            case GameMessage.ShuffleExtra:
            case GameMessage.ConfirmCards:
            case GameMessage.ConfirmDecktop:
            case GameMessage.ConfirmExtratop:
                Cards(ref frame, kind);
                break;
            case GameMessage.TagSwap:
                TagSwap(ref frame);
                break;
            case GameMessage.DeckTop:
                frame.Copy(1);
                frame.Write(frame.Narrow());
                VisibleCode(ref frame);
                break;
            case GameMessage.ShuffleSetCard:
                frame.Copy(1);
                byte pairs = frame.Byte();
                frame.Write(pairs);
                Locations(ref frame, pairs * 2);
                break;
            case GameMessage.Move:
                frame.Copy(4);
                Locations(ref frame, 2);
                frame.Copy(4);
                break;
            case GameMessage.Swap:
                SwappedCard(ref frame);
                SwappedCard(ref frame);
                break;
            case GameMessage.Set:
            case GameMessage.Summoning:
            case GameMessage.SpSummoning:
            case GameMessage.FlipSummoning:
                Card(ref frame);
                break;
            case GameMessage.Chaining:
                Card(ref frame);
                frame.Copy(2);
                frame.Write(frame.Narrow());
                frame.WriteUInt32(ModernPrompts.Description(frame.UInt64()));
                frame.Write(frame.Narrow());
                break;
            case GameMessage.CardSelected:
            case GameMessage.RandomSelected:
            case GameMessage.BecomeTarget:
                if (kind == GameMessage.CardSelected) frame.Write(0);
                if (kind == GameMessage.RandomSelected) frame.Copy(1);
                byte count = frame.Narrow();
                frame.Write(count);
                Locations(ref frame, count);
                break;
            case GameMessage.Equip:
            case GameMessage.CardTarget:
            case GameMessage.CancelTarget:
            case GameMessage.Attack:
                Locations(ref frame, 2);
                break;
            case GameMessage.Unequip:
                Location(ref frame);
                break;
            case GameMessage.Battle:
                Location(ref frame);
                frame.Copy(9);
                Location(ref frame);
                frame.Copy(9);
                break;
            case GameMessage.MissedEffect:
                Location(ref frame);
                frame.Copy(4);
                break;
            case GameMessage.CardHint:
                Location(ref frame);
                Hint(ref frame, kind);
                break;
            case GameMessage.PlayerHint:
            case GameMessage.Hint:
                Hint(ref frame, kind);
                break;
            case GameMessage.ReloadField:
                return Reload(message[1..]);
            case GameMessage.NewPhase:
                frame.Copy(2);
                break;
            case GameMessage.NewTurn:
                frame.Write((byte)(frame.Byte() & 1));
                break;
            case GameMessage.SwapGraveDeck:
                frame.Copy(1);
                break;
            case GameMessage.Damage:
            case GameMessage.Recover:
                frame.Copy(5);
                break;
            case (GameMessage)200: // KCG MSG_CHANGE 与旧协议 DuelWinner 撞号
            case (GameMessage)201: // KCG MSG_PICCHANGE
                return [];
            default:
                return message.ToArray();
        }
        // 帧尾可能有发起者、伤害原因等仅支持现代客户端的元数据。
        frame.Take(frame.Remaining);
        return frame.Finish();
    }

    private static void Hint(ref ProtocolCursor frame, GameMessage kind)
    {
        if (kind == GameMessage.PlayerHint) frame.Copy(1);
        byte type = frame.Byte();
        frame.Write(type);
        if (kind == GameMessage.Hint) frame.Copy(1);
        // HINT_EFFECT 是卡号，HINT_ZONE 是区域位图。只有描述键需要重新编码。
        bool description = kind == GameMessage.Hint ? type is >= 1 and <= 4 : type is 6 or 7;
        ulong value = frame.UInt64();
        frame.WriteUInt32(description ? ModernPrompts.Description(value) : (uint)value);
    }

    private static byte[] Reload(ReadOnlySpan<byte> data)
    {
        var legacy = new byte[data.Length + 1];
        return legacy[..ModernQueries.Field(data, legacy)];
    }
}
