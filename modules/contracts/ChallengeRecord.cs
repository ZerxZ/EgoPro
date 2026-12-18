namespace EgoPro.Domain;

public enum ChallengeOutcome { Win, Loss, Draw }

/// <summary>保存最近一次完整终场及路线。Won 和 PersonalWon 分别保留借组与自组的首胜。</summary>
public sealed record ChallengeRecord(string ChallengeId, string Session, ChallengeOutcome Outcome, int Turns, bool Won)
{
    public string RivalId { get; init; } = "";
    public bool Personal { get; init; }
    public bool Local { get; init; }
    public bool PersonalWon { get; init; }
}
