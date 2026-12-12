using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>EgoAlterSphere 自由改图与跨场地反应脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraAlterSphereScriptHost
{
    int GridWidth { get; }
    int GridHeight { get; }
    int CurrentDay { get; }
    string CurrentTimeSlot { get; }
    int CycleIndex { get; }
    int TotalProsperity { get; }
    int PlacedTileCount { get; }
    int ActiveReactionCount { get; }
    int ReconstructionLevel { get; }
    int SupportGraceStacks { get; }
    long RemainingDebtDp { get; }
    double DebtProgressPercent { get; }
    string ManagementModeKey { get; }
    bool IsMonthlyBillDue { get; }
    int NextCollectionDay { get; }
    long AccruedInterestDp { get; }
    int InterestRolloverCount { get; }

    string GetTileIdAt(int x, int y);
    bool HasReactionActive(string reactionId);
    string GetResonanceTierAt(int x, int y);
    int GetAttractedCountAt(int x, int y);
    bool GrantTileCard(string tileDefId);
    bool SetTileLocked(int x, int y, bool locked, string reason);
    long CreditDebtRepaymentFromScript(long amountDp, string routeKey, string reason);
    string ResolveMonthlyBillFromScript(string reliefKey);
    bool RegisterDynamicReaction(
        string id,
        string name,
        string kindKey,
        int priority,
        string tagA,
        string tagB,
        string duelRuleId,
        string duelSummary,
        int dpBonus,
        int repBonus,
        int prosperityBonus);
}

/// <summary>EraScript <c>AlterSphere.*</c> 虚空星域自由改图与跨场地反应模块（Roslyn 零反射源生成）。</summary>
[EraModule("AlterSphere")]
public sealed partial class EraAlterSphereApiModule
{
    private readonly IEraAlterSphereScriptHost? _host;
    public EraAlterSphereApiModule(IEraAlterSphereScriptHost? host = null) => _host = host;

    public int GetWidth() => _host?.GridWidth ?? 4;
    public int GetHeight() => _host?.GridHeight ?? 4;
    public int GetDay() => _host?.CurrentDay ?? 1;
    public string GetTimeSlot() => _host?.CurrentTimeSlot ?? "morning";
    public int GetCycle() => _host?.CycleIndex ?? 1;
    public int GetProsperity() => _host?.TotalProsperity ?? 0;
    public int GetPlacedCount() => _host?.PlacedTileCount ?? 0;
    public int GetReactionCount() => _host?.ActiveReactionCount ?? 0;
    public int GetReconLevel() => _host?.ReconstructionLevel ?? 1;
    public int GetSupportGrace() => _host?.SupportGraceStacks ?? 0;
    public double GetRemainingDebt() => _host?.RemainingDebtDp ?? 200_000_000.0;
    public double GetDebtProgressPercent() => _host?.DebtProgressPercent ?? 0.0;
    public string GetManagementMode() => _host?.ManagementModeKey ?? "optional_standard";
    public bool IsMonthlyBillDue() => _host?.IsMonthlyBillDue ?? false;
    public int GetNextCollectionDay() => _host?.NextCollectionDay ?? 30;
    public double GetAccruedInterest() => _host?.AccruedInterestDp ?? 0.0;
    public int GetRolloverCount() => _host?.InterestRolloverCount ?? 0;
    public string ResolveMonthlyBill(string reliefKey = "rollover") =>
        _host?.ResolveMonthlyBillFromScript(reliefKey) ?? "";

    public string GetTileAt(int x, int y) => _host?.GetTileIdAt(x, y) ?? "";
    public bool HasReaction(string reactionId) => _host?.HasReactionActive(reactionId) ?? false;
    public string GetResonanceAt(int x, int y) => _host?.GetResonanceTierAt(x, y) ?? "none";
    public int GetAttractedCountAt(int x, int y) => _host?.GetAttractedCountAt(x, y) ?? 0;
    public bool GrantTileCard(string tileDefId) => _host?.GrantTileCard(tileDefId) ?? false;
    public bool SetTileLocked(int x, int y, bool locked, string reason = "脚本锁定") =>
        _host?.SetTileLocked(x, y, locked, reason) ?? false;
    public double CreditDebtRepayment(int amountDp, string routeKey = "bond_commission", string reason = "脚本委托减免") =>
        _host?.CreditDebtRepaymentFromScript(amountDp, routeKey, reason) ?? 0.0;
    public bool RegisterReaction(
        string id,
        string name,
        string kindKey,
        int priority,
        string tagA,
        string tagB,
        string duelRuleId,
        string duelSummary,
        int dpBonus = 30,
        int repBonus = 8,
        int prosperityBonus = 10) =>
        _host?.RegisterDynamicReaction(id, name, kindKey, priority, tagA, tagB, duelRuleId, duelSummary, dpBonus, repBonus, prosperityBonus) ?? false;
}
