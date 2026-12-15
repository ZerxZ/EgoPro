using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>按原生收包顺序保存公开场格。攻击和取对象只带位置，等快照生成时该格可能已换牌。</summary>
internal sealed class PublicFieldFaces
{
    private readonly int[,,] _codes = new int[2, 2, 8];

    public static bool IsField(ReadOnlySpan<byte> loc) => loc[0] <= 1 && (CardLocation)loc[1] switch
    {
        CardLocation.MonsterZone => loc[2] < 7,
        CardLocation.SpellZone => loc[2] < 8,
        _ => false
    };

    public static bool FaceUp(byte position) => (CardPosition)position is
        CardPosition.FaceUpAttack or CardPosition.FaceUpDefence or CardPosition.FaceUp;

    // 传统核心的 MSG_SWAP 携带两个原位置，AgentBridge 却按目的位置设置表示形式。
    // 必须按原朝向遮蔽卡号，再交换朝向字节。只对交给 AgentBridge 的副本做这一步。
    public static bool PrepareSwapForAgent(Span<byte> packet)
    {
        if (packet.Length != 18 || !IsField(packet[6..]) || !IsField(packet[14..])) return false;
        if (!FaceUp(packet[9])) packet.Slice(2, 4).Clear();
        if (!FaceUp(packet[17])) packet.Slice(10, 4).Clear();
        (packet[9], packet[17]) = (packet[17], packet[9]);
        return true;
    }

    private static int Row(ReadOnlySpan<byte> loc) => loc[1] == (byte)CardLocation.MonsterZone ? 0 : 1;

    public int At(ReadOnlySpan<byte> loc) =>
        IsField(loc) && FaceUp(loc[3]) ? _codes[loc[0], Row(loc), loc[2]] : 0;

    private void Put(ReadOnlySpan<byte> loc, int code)
    {
        if (IsField(loc)) _codes[loc[0], Row(loc), loc[2]] = code;
    }

    public static int Visible(ReadOnlySpan<byte> card, byte position) =>
        FaceUp(position) ? Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(card)) : 0;

    public void Observe(GameMessage message, ReadOnlySpan<byte> body)
    {
        switch (message)
        {
            case GameMessage.Move when body.Length == 16:
                Put(body[4..], 0);
                Put(body[8..], Visible(body, body[11]));
                break;
            case GameMessage.PosChange when body.Length == 9:
                Put(body[4..], Visible(body, body[8]));
                break;
            case GameMessage.Summoning or GameMessage.SpSummoning or GameMessage.FlipSummoning when body.Length == 8:
                Put(body[4..], Visible(body, body[7]));
                break;
            case GameMessage.Swap when body.Length == 16:
                // 两个位置和朝向都是交换之前的，里侧卡随身携带的卡号不可信。
                Put(body[4..], Visible(body[8..], body[15]));
                Put(body[12..], Visible(body, body[7]));
                break;
            case GameMessage.Set when body.Length == 8:
                Put(body[4..], 0);
                break;
            case GameMessage.ShuffleSetCard when body.Length >= 2 && body.Length == 2 + body[1] * 8:
                for (int i = 2; i < body.Length; i += 4) Put(body[i..], 0);
                break;
            // 重载或不完整的位置消息后，宁可只报场格也不沿用旧卡号。
            case GameMessage.Start or GameMessage.ReloadField or GameMessage.Move or GameMessage.PosChange
                or GameMessage.Summoning or GameMessage.SpSummoning or GameMessage.FlipSummoning
                or GameMessage.Swap or GameMessage.Set or GameMessage.ShuffleSetCard:
                Array.Clear(_codes);
                break;
        }
    }
}
