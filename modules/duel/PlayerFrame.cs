using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>仅发给真人席。A 是本人，B 是电脑。手牌按协议顺序，未知卡号用 0。</summary>
public sealed record PlayerFrame(SpectatorFrame Board, ImmutableArray<int> Hand, PlayerPrompt? Prompt, string? Error,
    ImmutableArray<int> Grave, ImmutableArray<int> Banished, ImmutableArray<int> Extra,
    ImmutableArray<EffectActivation> Activations, ImmutableArray<int> OpponentGrave, ImmutableArray<int> OpponentRemoved,
    OpeningHands? Opening = null)
{
    public int LocalSeat { get; init; }
    public int OpponentSeat { get; init; } = 1;
    public SeatCards? Partner { get; init; }
    public bool Reviewing { get; init; }
    public bool Manual { get; init; }
    /// <summary>A2 本次提议的完整候选序号。只允许在同一询问内使用，空数组代表需要手选。</summary>
    public ImmutableArray<int> Proposal { get; init; } = [];
    public int Suggested => Proposal.Length == 1 ? Proposal[0] : -1;
    /// <summary>仅限本次搭档发动提议。实际扣费由核心确认。</summary>
    public PartnerLpPreview? SharedCost { get; init; }
    public ImmutableArray<CardIdentity> Instances { get; init; } = [];
    public ImmutableArray<DuelCue> Cues { get; init; } = [];
    /// <summary>本帧末仍在组链或结算的独立连锁序号。0 表示已无连锁。</summary>
    public long OpenChainId { get; init; }
}

public sealed record PartnerLpPreview(int Before, int Amount, bool Half)
{
    public int After => Math.Max(0, Before - Amount);
}

/// <summary>服务器已同时揭示的双方手势，按本席询问序号表示。0 剪刀、1 石头、2 布。</summary>
public sealed record OpeningHands(int Mine, int Opponent)
{
    public string Outcome => Mine == Opponent ? "draw" : (Mine + 1) % 3 == Opponent ? "lose" : "win";
}

/// <summary>已确认的发动。Side 是发动者，Instance 为 0 时仅供战报使用。</summary>
public readonly record struct EffectActivation(string Side, int Code, int Index, long Instance = 0);

/// <summary>本席可见且仍能定位的实体。Slot 为协议位置，DisplaySlot 是过滤暗卡后的列表位置。</summary>
public readonly record struct CardIdentity(string Side, string Zone, int Slot, int Code, long Instance)
{
    public int DisplaySlot { get; init; } = Slot;
}

public sealed record PlayerPrompt(long Id, string Type, bool CanCancel, int Min, int Max, bool Multi,
    ImmutableArray<PlayerChoice> Choices, int CounterType = 0, SumRequirement? Sum = null, string Purpose = "")
{
    public bool? FreeChainWindow { get; init; }
    /// <summary>仅在可响应时附上最近一环已确认的发动与当时公开的对象。</summary>
    public ChainResponse? ResponseTo { get; init; }
    /// <summary>询问到达时已确认且正在处理的环。发动费用阶段可能尚未公开。</summary>
    public EffectActivation? ResolvingEffect { get; init; }

    public MaterialSelection AnalyzeSum(IReadOnlyList<int> picks) => Protocol.MaterialSums.Analyze(this, picks);
}

public sealed record ChainResponse(DuelCue Source, ImmutableArray<DuelCue> Targets);

/// <summary>已锁定素材只保留数值，不能将两个可能的等级解释为其间的任意整数。</summary>
public sealed record SumRequirement(bool Exact, int Target, ImmutableArray<MaterialValue> Fixed)
{
    public int FixedMin => Fixed.Sum(card => card.Minimum);
    public int FixedMax => Fixed.Sum(card => card.Maximum);
}

public readonly record struct MaterialValue(int Value, int Alternative = 0)
{
    internal int Minimum => Alternative > 0 ? Math.Min(Value, Alternative) : Value;
    internal int Maximum => Math.Max(Value, Alternative);
}

/// <summary>Selectable 仅含可追加的候选。搜索超限时保留未排除项，CanSubmit 始终精确复核。</summary>
public sealed record MaterialSelection(bool CanSubmit, bool HasCompletion, ImmutableArray<int> Selectable,
    ImmutableArray<int> Totals, bool TotalsTruncated = false, bool Exhaustive = true);

/// <summary>Index 是本次询问中的动作序号，同卡同名动作也必须保留原序号。</summary>
public sealed record PlayerChoice(int Index, string Kind, string Label, int Code, string Zone, string Effect,
    string Side, int Slot, string Position, int Value = 0, int Alternative = 0)
{
    public int EffectIndex { get; init; } = -1;
}

/// <summary>携带局号与票据。排序按点选顺序，分配指示物时同一候选可重复，其他多选不得重复。</summary>
public sealed record PlayerReply(string Session, long PromptId, IReadOnlyList<int> Indices);
