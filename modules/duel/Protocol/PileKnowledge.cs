using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>跟随播放进度标记上游无法还原的牌堆张数。只存可信度，不接触具体卡片。</summary>
internal sealed class PileKnowledge
{
    private readonly bool[] _deckUnknown = new bool[2];
    private readonly bool[] _graveUnknown = new bool[2];
    private int _self;

    public void Observe(ReadOnlySpan<byte> packet)
    {
        if (packet is not [(byte)StocMessage.GameMsg, var op, var side, ..]) return;
        if ((GameMessage)op == GameMessage.Start)
        {
            _self = side & 1;
            Array.Clear(_deckUnknown);
            Array.Clear(_graveUnknown);
            return;
        }
        if (side > 1) return;
        int team = side ^ _self;
        if ((GameMessage)op == GameMessage.SwapGraveDeck)
        {
            // 旧主卡组去了墓地，旧墓地中的额外怪兽另行归位。该消息未给出分流后的张数。
            _graveUnknown[team] = _deckUnknown[team];
            _deckUnknown[team] = true;
        }
        else if ((GameMessage)op == GameMessage.TagSwap && packet.Length >= 11 &&
                 packet[5] <= packet[4] && packet.Length == 11 + 4 * (packet[4] + packet[6]))
        {
            // 只重建新持牌人的主卡组和额外，墓地仍由队伍共享。
            _deckUnknown[team] = false;
        }
    }

    public SpectatorSide Project(int team, SpectatorSide side)
    {
        if (_deckUnknown[team]) side = side with { DeckCount = -1, ExtraCount = -1 };
        return _graveUnknown[team] ? side with { GraveCount = -1 } : side;
    }
}
