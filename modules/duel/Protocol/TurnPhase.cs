using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>NewTurn 只更新回合方。等本回合的 NewPhase 到达，避免沿用上一回合的阶段。</summary>
internal sealed class TurnPhase
{
    public bool Pending { get; private set; }

    public void Observe(ReadOnlySpan<byte> packet)
    {
        if (packet is not [(byte)StocMessage.GameMsg, var op, ..]) return;
        switch ((GameMessage)op)
        {
            case GameMessage.NewTurn:
                Pending = true;
                break;
            case GameMessage.Start or GameMessage.NewPhase:
                Pending = false;
                break;
        }
    }
}
