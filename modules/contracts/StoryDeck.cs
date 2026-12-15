using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>当前决斗者已保存的故事配方。初始配方仍独立保留，是持卡量的依据。</summary>
public sealed record StoryDeck(ImmutableArray<int> Main, ImmutableArray<int> Extra,
    ImmutableArray<int> Side, ImmutableArray<int> Pickups)
{
    // 离线读档仅需核对分区与同名限额。名称、效果、图像和来源路径不进档案。
    public ImmutableArray<StoryCardRule> External { get; init; } = [];
}

public readonly record struct StoryCardRule(int Id, int Limit, bool Extra, int AlsoCode);
