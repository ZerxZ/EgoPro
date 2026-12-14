using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.NativeApi.Kcg;
using YGOProSharp.Server;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>通过房间的公开接口补齐提示路由和卡片刷新。可见性检查仍由服务器执行。</summary>
internal sealed class ModernRoomEvents : AddonBase
{
    public ModernRoomEvents(Game game) : base(game) => game.OnBeforeDuelStart += Attach;

    private void Attach(object sender, DuelStartContext context)
    {
        if (context.Session is ModernSession session) session.RoomEvents = this;
    }

    internal bool Handle(ReadOnlySpan<byte> frame)
    {
        switch ((KcgMessageType)frame[0])
        {
            case KcgMessageType.Hint:
                return RouteHint(frame);
            case KcgMessageType.Change:
            case KcgMessageType.PicChange:
                // KCG 的 200 与旧协议的胜负事件撞号。只查询原位置，不能用图片编号改写卡号。
                if (RefreshTarget(frame) is { } target)
                    Game.RefreshSingle(target.Player, target.Location, target.Sequence);
                return true;
            case KcgMessageType.SwapGraveDeck:
                // 合成 Move 已处理完毕。按核心实际顺序重排额外区，继续让房间处理墓地交换。
                Game.RefreshExtra(frame[1]);
                return false;
            default:
                return false;
        }
    }

    internal static (byte Player, byte Location, byte Sequence)? RefreshTarget(ReadOnlySpan<byte> frame)
    {
        var cursor = new ProtocolCursor(frame);
        cursor.Take(5); // 消息号和卡号或图片编号
        byte player = cursor.Byte();
        var location = (CardLocation)cursor.Byte();
        byte sequence = cursor.Narrow();
        cursor.Take(4);
        if (player > 1 || location is 0 or CardLocation.Deck) return null;
        // 素材的信息跟随宿主。独立查询素材会把素材序号误作位置。
        location &= ~CardLocation.Overlay;
        return location is CardLocation.Hand or CardLocation.MonsterZone or CardLocation.SpellZone
            or CardLocation.Grave or CardLocation.Removed or CardLocation.Extra
            ? (player, (byte)location, sequence) : null;
    }

    internal enum Audience { Default, Others, Team, Everyone }

    internal static Audience Recipients(ReadOnlySpan<byte> message) => message switch
    {
        [(byte)GameMessage.Hint, 4 or 11, 0 or 1, ..] => Audience.Others,
        [(byte)GameMessage.Hint, 200, 0 or 1, ..] => Audience.Team,
        [(byte)GameMessage.Hint, 201 or 202 or 203, ..] => Audience.Everyone,
        _ => Audience.Default
    };

    private bool RouteHint(ReadOnlySpan<byte> frame)
    {
        var audience = Recipients(frame);
        if (audience == Audience.Default) return false;
        var message = ModernEvents.Translate(frame);
        using var packet = GamePacketFactory.Create(GameMessage.Hint);
        packet.Write(message.AsSpan(1));
        if (audience == Audience.Others) Game.SendToAllBut(packet, message[2]);
        else if (audience == Audience.Team) Game.SendToTeam(packet, message[2]);
        else Game.SendToAll(packet);
        return true;
    }

    public override void Dispose()
    {
        Game.OnBeforeDuelStart -= Attach;
        base.Dispose();
    }
}
