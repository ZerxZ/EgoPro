using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

internal static partial class ModernEvents
{
    private static void Cards(ref ProtocolCursor frame, GameMessage kind)
    {
        frame.Copy(1);
        if (kind == GameMessage.ConfirmCards) frame.Write(0); // 旧协议的 skip_panel
        byte count = frame.Narrow();
        frame.Write(count);
        for (int i = 0; i < count; i++)
        {
            if (kind == GameMessage.Draw) VisibleCode(ref frame);
            else if (kind is GameMessage.ShuffleHand or GameMessage.ShuffleExtra) frame.Copy(4);
            else
            {
                frame.Copy(6);
                frame.Write(frame.Narrow());
            }
        }
    }

    private static void TagSwap(ref ProtocolCursor frame)
    {
        frame.Copy(1);
        frame.Write(frame.Narrow());
        byte extra = frame.Narrow();
        frame.Write(extra);
        frame.Write(frame.Narrow());
        byte hand = frame.Narrow();
        frame.Write(hand);
        frame.Copy(4);
        for (int i = 0; i < hand + extra; i++) VisibleCode(ref frame);
    }

    // 只有明牌可以设置旧协议的公开位。随后由房间按当前执子席位遮蔽。
    private static void VisibleCode(ref ProtocolCursor frame)
    {
        uint code = frame.UInt32() & 0x7fff_ffff;
        uint position = frame.UInt32();
        frame.WriteUInt32((position & 0x05) != 0 ? code | 0x8000_0000 : code);
    }

    private static void Card(ref ProtocolCursor frame)
    {
        frame.Copy(4);
        Location(ref frame);
    }

    // 房间向所有席位广播 SWAP。卡号置零保留客户端已知的牌，不揭露另一张盖牌。
    private static void SwappedCard(ref ProtocolCursor frame)
    {
        uint code = frame.UInt32();
        byte controller = frame.Byte();
        byte location = frame.Byte();
        byte sequence = frame.Narrow();
        byte position = frame.Narrow();
        frame.WriteUInt32((position & (byte)CardPosition.FaceUp) != 0 ? code : 0);
        frame.Write(controller);
        frame.Write(location);
        frame.Write(sequence);
        frame.Write(position);
    }

    private static void Locations(ref ProtocolCursor frame, int count)
    {
        for (int i = 0; i < count; i++) Location(ref frame);
    }

    private static void Location(ref ProtocolCursor frame)
    {
        frame.Copy(2);
        frame.Write(frame.Narrow());
        frame.Write(frame.Narrow());
    }
}
