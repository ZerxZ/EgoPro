namespace EgoPro.Backend;

/// <summary>Slot 是入座序号，保持不变。只记录询问类别与计数，绝不携带具体动作、卡号或玩家名。</summary>
public sealed record DuelSeatProgress(
    int Slot, string Role, string Pending, long WaitingMs,
    int Requests, int Replies, int Retries, bool Disconnected);

/// <summary>同一次取样中的通信状态与演出进度。读取时无需取得房间锁，允许在房间无响应时取样。</summary>
public sealed record DuelProgress(
    string SessionId, string Engine, bool Spectator, string State, int Turn,
    string WaitingFor, long WaitingMs, long LocalPromptId, int AfterSeq,
    int PresentedSeq, int AcknowledgedSeq, long PlaybackIdleMs,
    int LastReplySlot, long LastReplyAgeMs, int StaleActions,
    IReadOnlyList<DuelSeatProgress> Seats)
{
    // 决斗者自主思考、换备与正常结束均不计入无进展警报。
    public bool IsStalled => WaitingMs >= 12_000 && WaitingFor is
        "windbot" or "dummy" or "dispatch" or "room" or "disconnected";

    // 暂停、卡片检视与剧情均可有意停住演出，单独记录，不判定为房间错误。
    public bool IsPlaybackDelayed => PlaybackIdleMs >= 12_000;

    public string Describe()
    {
        string seats = string.Join(" ", Seats.Select(s =>
            $"#{s.Slot}/{s.Role}={s.Pending}@{s.WaitingMs}ms({s.Requests}/{s.Replies}/{s.Retries})" +
            (s.Disconnected ? "[closed]" : "")));
        return $"session={SessionId} engine={Engine} spectator={Spectator} state={State} turn={Turn} " +
            $"wait={WaitingFor} age={WaitingMs}ms prompt={LocalPromptId} after={AfterSeq} " +
            $"ack={AcknowledgedSeq}/{PresentedSeq} playbackIdle={PlaybackIdleMs}ms " +
            $"lastReply=#{LastReplySlot}@{LastReplyAgeMs}ms stale={StaleActions} seats[req/res/retry] {seats}";
    }
}
