using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>仅发给真人席。A 是本人，B 是电脑。手牌按协议顺序，未知卡号用 0。</summary>
public sealed record PlayerFrame(SpectatorFrame Board, ImmutableArray<int> Hand, PlayerPrompt? Prompt, string? Error,
    ImmutableArray<int> Grave, ImmutableArray<int> Banished, ImmutableArray<int> Extra,
    ImmutableArray<EffectActivation> Activations, ImmutableArray<int> OpponentGrave, ImmutableArray<int> OpponentRemoved);

public readonly record struct EffectActivation(string Side, int Code, int Index);

public sealed record PlayerPrompt(long Id, string Type, bool CanCancel, int Min, int Max, bool Multi,
    ImmutableArray<PlayerChoice> Choices, int CounterType = 0, SumRequirement? Sum = null);

/// <summary>已锁定的素材只公开其数值贡献，额外选择仍由当前询问与核心校验。</summary>
public sealed record SumRequirement(bool Exact, int Target, int FixedMin, int FixedMax);

/// <summary>Index 是本次询问中的动作序号，同卡同名动作也必须保留原序号。</summary>
public sealed record PlayerChoice(int Index, string Kind, string Label, int Code, string Zone, string Effect,
    string Side, int Slot, string Position, int Value = 0, int Alternative = 0);

/// <summary>携带局号与票据。排序按点选顺序，分配指示物时同一候选可重复，其他多选不得重复。</summary>
public sealed record PlayerReply(string Session, long PromptId, IReadOnlyList<int> Indices);
