namespace EgoPro.Duel;

public enum Outcome { TeamA, TeamB, Draw }

public sealed record SeatReport(int Seat, int Requests, int Replies, int Retries, int Actions, string Pending);

/// <summary>只公开计数、双方 LP 和核心终场信息，禁止携带私有区域或客户端原始帧。</summary>
public sealed record DuelReport(
    string Session, Outcome Winner, int Reason, int Turns, int TeamALp, int TeamBLp,
    int Summons, int Chains, int Attacks, int EmptyTurns, int CompletedTurns,
    int CheckedDraws, int SpectatorPrompts, IReadOnlyList<SeatReport> Seats, string FirstTeam = "");
