using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>按收包顺序冻结的公开演出。仅携带公开卡面、场上位置与公开数值。</summary>
/// <param name="ChainId">局内独立连锁序号，配合 Link 定位一环。无归属为 0。</param>
/// <param name="DestinationSide">到达的牌堆、场格所属方或攻击目标方，未确定时为空。</param>
/// <param name="TargetCode">宣言（attack）或战斗计算（strike）各自当时的目标公开卡号，直攻、里侧或未知为 0。</param>
public readonly record struct DuelCue(string Kind, string Side, string Zone = "", int Slot = -1,
    int Code = 0, int Link = 0, string Destination = "", int Amount = 0,
    EffectActivation? Activation = null, int TargetSlot = -1,
    long ChainId = 0, string DestinationSide = "", int TargetCode = 0)
{
    /// <summary>处理或无效通知到达时正在处理的环。Link 始终指向事件本身作用的环。</summary>
    public int ResolvingLink { get; init; }

    /// <summary>控制权转移或攻击时目标格的公开朝向。守备不代表卡面可见。</summary>
    public bool TargetDefending { get; init; }

    /// <summary>仅本次伤害将已知的正 LP 扣至零。胜负另由终局协议确认。</summary>
    public bool Depleted { get; init; }

    /// <summary>仅交锋紧接的公开伤害将目标方正 LP 扣至零。不是胜负预告。</summary>
    public bool FinalBlow { get; init; }

    /// <summary>在本次处理提示之前已收到 ChainSolved 且未被无效的环。按处理顺序冻结。</summary>
    public ImmutableArray<int> FinishedLinks { get; init; } = [];
}
