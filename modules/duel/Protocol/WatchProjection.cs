using System.Collections.Immutable;
using YGOProSharp.AgentBridge;

namespace EgoPro.Duel.Protocol;

/// <summary>公开事件和本地明牌各自去重。只取播放已经消费到的快照。</summary>
internal sealed class WatchProjection(ObserverTransport transport, TurnOrder turns,
    Action<SpectatorFrame>? publish, Action<LocalWatchFrame>? local)
{
    private readonly PublicBoard _board = new(transport.Piles);
    private long _sequence;
    private ImmutableArray<SeatCards> _hands = [];

    public void Present(AgentObservation view, SpectatorVoice? voice = null)
    {
        var frame = _board.Observe(view, turns, transport.AwaitingPhase, voice, transport.Cues, transport.OpenChainId);
        if (frame == null) return;
        transport.AcknowledgeCues();
        bool changed = _sequence != frame.Sequence;
        if (changed) publish?.Invoke(frame);
        _sequence = frame.Sequence;
        if (local == null || !changed && _hands == transport.Seats) return;
        // 单独洗手时沿用原公开序号，不能重播上一帧的抽卡或发动口上。
        _hands = transport.Seats;
        local(new(changed ? frame : frame with { Voices = [], Cues = [] }, _hands));
    }
}
