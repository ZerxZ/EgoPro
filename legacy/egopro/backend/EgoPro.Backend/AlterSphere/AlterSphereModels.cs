using System.Collections.Generic;

namespace EgoPro.Backend.AlterSphere;

/// <summary>
/// EgoAlterSphere 地块与领域共鸣属性枚举（纯 C# 强类型，零 Godot 依赖）。
/// </summary>
public enum AlterSphereAttribute
{
	Light = 0,
	Dark = 1,
	Water = 2,
	Fire = 3,
	Wind = 4,
	Earth = 5,
	Divine = 6,
}

/// <summary>
/// 同属性正交连通共鸣阶梯：
/// <list type="bullet">
///   <item><see cref="None"/>：单格孤立；</item>
///   <item><see cref="Initial"/>：正交同属性连通块 &gt;= 2（初阶共鸣）；</item>
///   <item><see cref="Domain"/>：正交同属性连通块 &gt;= 3（领域共鸣）。</item>
/// </list>
/// </summary>
public enum AlterSphereResonanceTier
{
	None = 0,
	Initial = 1,
	Domain = 2,
}

/// <summary>
/// EgoAlterSphere 周期演化与 Gal 互动时间段。
/// </summary>
public enum AlterSphereTimeSlot
{
	Morning = 0,
	Noon = 1,
	Dusk = 2,
	Night = 3,
}

/// <summary>
/// 场地地块功能设施定位（驱动 SLG 经营产出与轻度 RPG 探索交互）。
/// </summary>
public enum AlterSphereFacilityKind
{
	Sanctuary = 0,
	Synthesis = 1,
	Archive = 2,
	Abyssal = 3,
	Market = 4,
	Hazard = 5,
	Observatory = 6,
}

/// <summary>
/// 跨场地反应类型：融合升格 vs 冲突异变 vs 阈限轮转。
/// </summary>
public enum AlterSphereReactionKind
{
	Fusion = 0,
	Conflict = 1,
	Threshold = 2,
}

/// <summary>
/// 地块上的 Gal 互动动作类型（影响共情/好感、值班经营加成、委托减免与个人剧情推进）。
/// </summary>
public enum AlterSphereGalActionKind
{
	Talk = 0,
	Gift = 1,
	JointDuty = 2,
	TeamUp = 3,
}

/// <summary>
/// 经营玩法姿态（经营为可选路线，绝不绑死玩家）：
/// <list type="bullet">
///   <item><see cref="OptionalStandard"/>：默认「经营可选 · 自由沙盒」模式，支持自由改图、无强迫账单，空场/不经营亦有基础运转保底；</item>
///   <item><see cref="HandsOffAuto"/>：「轻松托管 · 零盯盘」模式，周期推进时自动结算全部地块基础产出并直抵债务，改图零未结算弹窗干扰；</item>
///   <item><see cref="ActiveTycoon"/>：「深度经营 · SLG 主力」模式，手算拼阵与商业连携结算享 +35% 经营红利与都市繁荣度分红。</item>
/// </list>
/// </summary>
public enum AlterSphereManagementMode
{
	OptionalStandard = 0,
	HandsOffAuto = 1,
	ActiveTycoon = 2,
}

/// <summary>
/// 2 亿 DP 债务并行清偿路线（打牌 / 探索 / 羁绊委托 / 可选经营 / 钱包直还自由组合，互不卡死）。
/// </summary>
public enum AlterSphereDebtRoute
{
	Management = 0,
	DuelBounty = 1,
	Exploration = 2,
	BondCommission = 3,
	DirectWallet = 4,
}

/// <summary>
/// 涂山三姐妹「每月上门催债」的应对与利息缓释途径（绝不因还不上债强制破产死局）：
/// <list type="bullet">
///   <item><see cref="PayFromWallet"/>：用钱包可用 DP 偿还当月账单；不足部分自动转入利息滚动；</item>
///   <item><see cref="InterestRolloverExtend"/>：利息滚动延期 30 日，留足空间继续打牌/探索/委托；</item>
///   <item><see cref="QingzhiInterestRestructure"/>：涂山清芷 · 利息重组与账房杂务抵扣（大幅削减滚存利息并留活路）；</item>
///   <item><see cref="FeiyingDuelOffset"/>：涂山绯樱 · 实战决斗胜场抵息（凭牌技与斗志直接核销利息并冲抵本金）；</item>
///   <item><see cref="RuotaoCommissionOffset"/>：涂山若桃 · 委托与日常情报折算利息（折免利息并附赠生活补给）。</item>
/// </list>
/// </summary>
public enum AlterSphereDebtReliefKind
{
	PayFromWallet = 0,
	InterestRolloverExtend = 1,
	QingzhiInterestRestructure = 2,
	FeiyingDuelOffset = 3,
	RuotaoCommissionOffset = 4,
}

/// <summary>
/// 语义化地形/场地标签常量（用于 6+ 组跨场地相邻反应、角色吸引与外部 Mod / EraScript 扩展）。
/// </summary>
public static class AlterSphereTags
{
	public const string GraveSeal = "grave_seal";
	public const string UndeadRealm = "undead_realm";
	public const string FusionGate = "fusion_gate";
	public const string NatureBio = "nature_bio";
	public const string WaterDomain = "water_domain";
	public const string OceanExpanse = "ocean_expanse";
	public const string SunkenMetropolis = "sunken_metropolis";
	public const string LightSanctum = "light_sanctum";
	public const string DarkCorridor = "dark_corridor";
	public const string SkySanctuary = "sky_sanctuary";
	public const string FlameForge = "flame_forge";
	public const string StarlightHub = "starlight_hub";
	public const string AncientRuins = "ancient_ruins";
	public const string DragonAerie = "dragon_aerie";
}

/// <summary>
/// 强类型场地魔法地块静态定义（可由 C# 内置目录与 EraScript <c>field_tile</c> <c>.erc</c> 声明热重载合并，零 JSON 配置）。
/// </summary>
public sealed record AlterSphereTileDef(
	string Id,
	string Name,
	string Subtitle,
	AlterSphereAttribute Attribute,
	AlterSphereFacilityKind FacilityKind,
	string AccentHex,
	string IconKey,
	IReadOnlyList<string> Tags,
	int BaseDpYield,
	int BaseRepYield,
	int BaseProsperity,
	int HazardLevel,
	string DuelFieldHookId,
	string DuelFieldSummary,
	IReadOnlyList<string> AttractedCharacterIds,
	IReadOnlyList<AlterSphereTimeSlot> PreferredTimeSlots,
	string Description = "",
	string SourceFile = "<builtin>");

/// <summary>
/// 强类型跨场地相邻反应规则定义（支持融合/冲突/阈限与显式 <see cref="Priority"/> 优先级排序）。
/// </summary>
public sealed record AlterSphereReactionDef(
	string Id,
	string Name,
	AlterSphereReactionKind Kind,
	int Priority,
	string RequiredTagA,
	string RequiredTagB,
	string AccentHex,
	string Description,
	string DuelRuleId,
	string DuelRuleSummary,
	string ExplorationEffectSummary,
	int DpBonusDelta,
	int RepBonusDelta,
	int ProsperityBonusDelta,
	int HazardDelta,
	IReadOnlyList<string> AttractedCharacterTags,
	bool RestrictsGraveyard = false,
	bool AcceleratesFusion = false,
	bool AppliesWaterPressure = false,
	bool FlipsPolarityCost = false,
	bool RotatesStormState = false,
	bool EnablesMutantFusion = false,
	string SourceFile = "<builtin>");

/// <summary>
/// 角色地形吸引规则（映射原创角色 / 外部 Mod 客串角色在哪些地形标签、反应与时间段现身）。
/// </summary>
public sealed record AlterSphereCharacterAttractionDef(
	string CharacterId,
	string DisplayName,
	string Title,
	string AccentHex,
	bool IsGuestOrMod,
	IReadOnlyList<string> PreferredTags,
	IReadOnlyList<AlterSphereAttribute> PreferredAttributes,
	IReadOnlyList<AlterSphereTimeSlot> ActiveTimeSlots,
	string SynergyNote,
	string PreferredDeckId = "");

/// <summary>
/// 网格上实际摆放的地块实例状态（平移/互换/收回时完整携带等级、进度、未结算产出与值班角色）。
/// </summary>
public sealed class AlterSpherePlacedTile
{
	public string InstanceId { get; set; } = "";
	public string TileDefId { get; set; } = "";
	public int X { get; set; }
	public int Y { get; set; }
	public int Level { get; set; } = 1;
	public int Progress { get; set; }
	public bool IsLocked { get; set; }
	public string LockReason { get; set; } = "";
	public int PendingYieldDp { get; set; }
	public int PendingYieldRep { get; set; }
	public bool IsDimensionalMerged { get; set; }
	public List<string> AssignedNpcIds { get; set; } = [];

	public AlterSpherePlacedTile Clone() => new()
	{
		InstanceId = InstanceId,
		TileDefId = TileDefId,
		X = X,
		Y = Y,
		Level = Level,
		Progress = Progress,
		IsLocked = IsLocked,
		LockReason = LockReason,
		PendingYieldDp = PendingYieldDp,
		PendingYieldRep = PendingYieldRep,
		IsDimensionalMerged = IsDimensionalMerged,
		AssignedNpcIds = [.. AssignedNpcIds],
	};
}

/// <summary>
/// 构筑箱 / 手牌中的待放置地块卡实例（收回、覆盖退回与低耗重铸均保留实例标识与等级进度）。
/// </summary>
public sealed class AlterSphereTileCardInstance
{
	public string InstanceId { get; set; } = "";
	public string TileDefId { get; set; } = "";
	public int Level { get; set; } = 1;
	public int Progress { get; set; }
	public bool IsPinned { get; set; }
	public bool IsDimensionalMerged { get; set; }

	public AlterSphereTileCardInstance Clone() => new()
	{
		InstanceId = InstanceId,
		TileDefId = TileDefId,
		Level = Level,
		Progress = Progress,
		IsPinned = IsPinned,
		IsDimensionalMerged = IsDimensionalMerged,
	};
}

/// <summary>
/// 持久化运行时网格状态（仅保存玩家局内运行时进度，绝不作为静态规则配置文件）。
/// </summary>
public sealed class AlterSphereSaveData
{
	public const long DefaultInitialDebtDp = 200_000_000L;
	public const int DebtCycleDays = 30;
	public const int MonthlyInterestRateBasisPoints = 150; // 1.5% / 月，配合软上限与三姐妹抵息机制绝不死局

	public int SchemaVersion { get; set; } = 3;
	public int Width { get; set; } = 4;
	public int Height { get; set; } = 4;
	public int Day { get; set; } = 1;
	public AlterSphereTimeSlot TimeSlot { get; set; } = AlterSphereTimeSlot.Morning;
	public int CycleIndex { get; set; } = 1;
	public int ReconstructionLevel { get; set; } = 1;
	public int ReconstructionXp { get; set; }
	public int ConsecutiveDefeats { get; set; }
	public int SupportGraceStacks { get; set; }
	public int SoftlockRescueDayClaimed { get; set; }
	public int NextInstanceSequence { get; set; } = 1;
	public int RngSeed { get; set; } = 20260410;
	public AlterSphereManagementMode ManagementMode { get; set; } = AlterSphereManagementMode.OptionalStandard;
	public long InitialDebtDp { get; set; } = DefaultInitialDebtDp;
	public long PaidViaManagementDp { get; set; }
	public long PaidViaDuelBountyDp { get; set; }
	public long PaidViaExplorationDp { get; set; }
	public long PaidViaBondCommissionDp { get; set; }
	public long PaidViaDirectWalletDp { get; set; }
	public int DebtMilestoneStage { get; set; }
	public int NextCollectionDay { get; set; } = DebtCycleDays;
	public int MonthlyCollectionCount { get; set; }
	public int InterestRolloverCount { get; set; }
	public long AccruedInterestDp { get; set; }
	public long MonthlyMinimumDueDp { get; set; }
	public bool MonthlyBillDuePending { get; set; }
	public string LastCollectionSummary { get; set; } = "";
	public List<AlterSpherePlacedTile> PlacedTiles { get; set; } = [];
	public List<AlterSphereTileCardInstance> HandCards { get; set; } = [];
	public List<string> DrawPoolTileIds { get; set; } = [];
	public List<string> SameDayClaimedInstanceIds { get; set; } = [];
	public List<string> SameDayBondCommissionNpcIds { get; set; } = [];
	public Dictionary<string, int> NpcEmpathyBonus { get; set; } = new(StringComparer.OrdinalIgnoreCase);

	public long TotalPaidDebtDp =>
		Math.Max(0L, PaidViaManagementDp) +
		Math.Max(0L, PaidViaDuelBountyDp) +
		Math.Max(0L, PaidViaExplorationDp) +
		Math.Max(0L, PaidViaBondCommissionDp) +
		Math.Max(0L, PaidViaDirectWalletDp);

	public long TotalDebtWithInterestDp => Math.Max(1L, InitialDebtDp) + Math.Max(0L, AccruedInterestDp);

	public long RemainingDebtDp => Math.Max(0L, TotalDebtWithInterestDp - TotalPaidDebtDp);

	public AlterSphereSaveData Clone() => new()
	{
		SchemaVersion = SchemaVersion,
		Width = Width,
		Height = Height,
		Day = Day,
		TimeSlot = TimeSlot,
		CycleIndex = CycleIndex,
		ReconstructionLevel = ReconstructionLevel,
		ReconstructionXp = ReconstructionXp,
		ConsecutiveDefeats = ConsecutiveDefeats,
		SupportGraceStacks = SupportGraceStacks,
		SoftlockRescueDayClaimed = SoftlockRescueDayClaimed,
		NextInstanceSequence = NextInstanceSequence,
		RngSeed = RngSeed,
		ManagementMode = ManagementMode,
		InitialDebtDp = InitialDebtDp > 0 ? InitialDebtDp : DefaultInitialDebtDp,
		PaidViaManagementDp = PaidViaManagementDp,
		PaidViaDuelBountyDp = PaidViaDuelBountyDp,
		PaidViaExplorationDp = PaidViaExplorationDp,
		PaidViaBondCommissionDp = PaidViaBondCommissionDp,
		PaidViaDirectWalletDp = PaidViaDirectWalletDp,
		DebtMilestoneStage = DebtMilestoneStage,
		NextCollectionDay = NextCollectionDay > 0 ? NextCollectionDay : DebtCycleDays,
		MonthlyCollectionCount = MonthlyCollectionCount,
		InterestRolloverCount = InterestRolloverCount,
		AccruedInterestDp = Math.Max(0L, AccruedInterestDp),
		MonthlyMinimumDueDp = Math.Max(0L, MonthlyMinimumDueDp),
		MonthlyBillDuePending = MonthlyBillDuePending,
		LastCollectionSummary = LastCollectionSummary ?? "",
		PlacedTiles = PlacedTiles.ConvertAll(static t => t.Clone()),
		HandCards = HandCards.ConvertAll(static c => c.Clone()),
		DrawPoolTileIds = [.. DrawPoolTileIds],
		SameDayClaimedInstanceIds = [.. SameDayClaimedInstanceIds],
		SameDayBondCommissionNpcIds = [.. SameDayBondCommissionNpcIds],
		NpcEmpathyBonus = new Dictionary<string, int>(NpcEmpathyBonus, StringComparer.OrdinalIgnoreCase),
	};
}

/// <summary>
/// 幂等重算产出的同属性正交连通块。
/// </summary>
public sealed record AlterSphereResonanceGroup(
	string GroupId,
	AlterSphereAttribute Attribute,
	AlterSphereResonanceTier Tier,
	IReadOnlyList<(int X, int Y)> Cells,
	string EnvModifierTitle,
	string DuelModifierSummary,
	int YieldBonusPercent,
	int AttributeAtkBonus);

/// <summary>
/// 幂等重算产出的单条已激活跨场地反应实例（按 <see cref="Priority"/> 降序排列）。
/// </summary>
public sealed record AlterSphereActiveReaction(
	string ReactionId,
	string Name,
	AlterSphereReactionKind Kind,
	int Priority,
	(int X, int Y) CellA,
	(int X, int Y) CellB,
	string TileNameA,
	string TileNameB,
	string AccentHex,
	string DuelRuleId,
	string DuelRuleSummary,
	string ExplorationEffectSummary,
	int DpBonusDelta,
	int RepBonusDelta,
	int ProsperityBonusDelta,
	int HazardDelta);

/// <summary>
/// 被特定地块/反应吸引驻留的原创角色或外部 Mod 客串角色。
/// </summary>
public sealed record AlterSphereAttractedCharacter(
	string CharacterId,
	string DisplayName,
	string Title,
	string AccentHex,
	bool IsGuestOrMod,
	int AffinityScore,
	string ReasonSummary,
	bool IsPreferredTimeSlot,
	string PreferredDeckId = "");

/// <summary>
/// 传递给决斗层（YGOProSharp / EraDuelBridgeService / EraScript 钩子）的完整规则修正包。
/// </summary>
public sealed record AlterSphereDuelModifierBundle(
	int X,
	int Y,
	string TileDefId,
	string TileName,
	AlterSphereAttribute PrimaryAttribute,
	AlterSphereResonanceTier ResonanceTier,
	int ResonanceClusterSize,
	int AttributeAtkBonus,
	string FieldHookId,
	string FieldSummary,
	IReadOnlyList<AlterSphereActiveReaction> ActiveReactions,
	IReadOnlyList<string> RuleHookIds,
	bool RestrictsGraveyard,
	bool AcceleratesFusion,
	bool AppliesWaterPressure,
	bool FlipsPolarityCost,
	bool RotatesStormState,
	bool EnablesMutantFusion,
	int SupportGraceStacks,
	int BonusStartLp,
	int BonusStartHand,
	int ReconstructionLevel,
	string PartnerNpcId,
	string ScriptOverrideNote = "")
{
	public string BuildCompactSummary()
	{
		var parts = new List<string>(6) { $"[{TileName}]" };
		if (ResonanceTier == AlterSphereResonanceTier.Domain)
			parts.Add($"领域共鸣({PrimaryAttribute} ATK+{AttributeAtkBonus})");
		else if (ResonanceTier == AlterSphereResonanceTier.Initial)
			parts.Add($"初阶共鸣({PrimaryAttribute} ATK+{AttributeAtkBonus})");
		foreach (AlterSphereActiveReaction rx in ActiveReactions)
			parts.Add($"⚡{rx.Name}(P{rx.Priority})");
		if (SupportGraceStacks > 0)
			parts.Add($"🛡支援缓和×{SupportGraceStacks}(LP+{BonusStartLp}{(BonusStartHand > 0 ? $",手牌+{BonusStartHand}" : "")})");
		if (!string.IsNullOrWhiteSpace(ScriptOverrideNote))
			parts.Add(ScriptOverrideNote);
		return string.Join(" · ", parts);
	}
}

/// <summary>
/// 单个网格单元的完整只读快照（放置状态 + 无状态幂等重算出的派生状态）。
/// </summary>
public sealed record AlterSphereCellSnapshot(
	int X,
	int Y,
	bool HasTile,
	string InstanceId,
	string TileDefId,
	string TileName,
	string TileSubtitle,
	AlterSphereAttribute Attribute,
	AlterSphereFacilityKind FacilityKind,
	string AccentHex,
	string IconKey,
	int Level,
	int Progress,
	bool IsLocked,
	string LockReason,
	bool IsDimensionalMerged,
	int PendingYieldDp,
	int PendingYieldRep,
	bool ClaimedDailyPlacementToday,
	AlterSphereResonanceTier ResonanceTier,
	string ResonanceGroupId,
	int ResonanceClusterSize,
	int ProjectedDpYield,
	int ProjectedRepYield,
	int ProjectedProsperity,
	int EffectiveHazardLevel,
	IReadOnlyList<string> Tags,
	IReadOnlyList<AlterSphereActiveReaction> ActiveReactions,
	IReadOnlyList<string> DuelRuleHookIds,
	IReadOnlyList<AlterSphereAttractedCharacter> AttractedCharacters,
	IReadOnlyList<string> AssignedNpcIds);

/// <summary>
/// 构筑箱 / 手牌区单张地块卡的只读视图。
/// </summary>
public sealed record AlterSphereHandCardSnapshot(
	string InstanceId,
	string TileDefId,
	string Name,
	string Subtitle,
	AlterSphereAttribute Attribute,
	AlterSphereFacilityKind FacilityKind,
	string AccentHex,
	string IconKey,
	int Level,
	int Progress,
	bool IsPinned,
	bool IsDimensionalMerged,
	bool ClaimedDailyPlacementToday,
	int BaseDpYield,
	int BaseRepYield,
	int BaseProsperity,
	IReadOnlyList<string> Tags,
	string Description);

/// <summary>
/// 改图或重算前后的精确变更差异（专供 UI 增量高亮、电报提示与自动化测试断言）。
/// </summary>
public sealed record AlterSphereRecalcDiff(
	IReadOnlyList<(int X, int Y)> ChangedCells,
	IReadOnlyList<string> GainedReactionIds,
	IReadOnlyList<string> LostReactionIds,
	IReadOnlyList<string> ResonanceChanges,
	IReadOnlyList<string> ArrivedCharacterIds,
	IReadOnlyList<string> DepartedCharacterIds,
	int TotalProsperityDelta,
	int TotalProjectedDpDelta,
	int TotalProjectedRepDelta,
	IReadOnlyList<string> SummaryLines)
{
	public static readonly AlterSphereRecalcDiff Empty = new([], [], [], [], [], [], 0, 0, 0, []);

	public bool HasAnyChange =>
		ChangedCells.Count > 0 ||
		GainedReactionIds.Count > 0 ||
		LostReactionIds.Count > 0 ||
		ResonanceChanges.Count > 0 ||
		ArrivedCharacterIds.Count > 0 ||
		DepartedCharacterIds.Count > 0 ||
		TotalProsperityDelta != 0 ||
		TotalProjectedDpDelta != 0 ||
		TotalProjectedRepDelta != 0;
}

/// <summary>
/// 2D 网格悬停连锁预览结果（由后端无副作用沙箱克隆推演，UI 零重算逻辑）。
/// </summary>
public sealed record AlterSphereHoverPreview(
	bool IsValid,
	string OperationLabel,
	string BlockedReason,
	int TargetX,
	int TargetY,
	bool WouldSwap,
	bool WouldOverwrite,
	bool WouldWarnPendingYield,
	bool DailyPlacementBonusAvailable,
	AlterSphereResonanceTier PredictedTargetResonance,
	IReadOnlyList<string> GainedReactionNames,
	IReadOnlyList<string> LostReactionNames,
	IReadOnlyList<string> PredictedAttractedNames,
	int ProsperityDelta,
	int ProjectedDpDelta,
	int ProjectedRepDelta,
	IReadOnlyList<string> PreviewLines);

/// <summary>
/// 2 亿 DP 箱庭债务与四路线并行还债账本快照（只读，供 2D UI 与 EraScript 消费）。
/// </summary>
public sealed record AlterSphereDebtLedgerSnapshot(
	long InitialDebtDp,
	long RemainingDebtDp,
	long TotalPaidDp,
	double ProgressRatio,
	bool IsDebtCleared,
	int MilestoneStage,
	string MilestoneLabel,
	long PaidViaManagementDp,
	long PaidViaDuelBountyDp,
	long PaidViaExplorationDp,
	long PaidViaBondCommissionDp,
	long PaidViaDirectWalletDp,
	string PrimaryRouteLabel,
	int NextCollectionDay = AlterSphereSaveData.DebtCycleDays,
	int DaysUntilCollection = AlterSphereSaveData.DebtCycleDays - 1,
	int MonthlyCollectionCount = 0,
	int InterestRolloverCount = 0,
	long AccruedInterestDp = 0,
	long MonthlyMinimumDueDp = 0,
	bool MonthlyBillDuePending = false,
	string LastCollectionSummary = "");

/// <summary>
/// EgoAlterSphere 全局只读快照（供 BackendBridge / 2D UI 视图零逻辑消费）。
/// </summary>
public sealed record AlterSphereSnapshot(
	int Revision,
	int Width,
	int Height,
	int Day,
	AlterSphereTimeSlot TimeSlot,
	string TimeSlotLabel,
	int CycleIndex,
	int ReconstructionLevel,
	int ReconstructionXp,
	int ReconstructionXpToNext,
	int TotalProsperity,
	int TotalProjectedDpYield,
	int TotalProjectedRepYield,
	int TotalPendingDpYield,
	int TotalPendingRepYield,
	int PlacedTileCount,
	int SupportGraceStacks,
	int ConsecutiveDefeats,
	bool EmergencyRescueAvailable,
	string ActiveWeatherCycleLabel,
	IReadOnlyList<AlterSphereCellSnapshot> Cells,
	IReadOnlyList<AlterSphereHandCardSnapshot> HandCards,
	IReadOnlyList<AlterSphereResonanceGroup> ResonanceGroups,
	IReadOnlyList<AlterSphereActiveReaction> ActiveReactions,
	IReadOnlyList<AlterSphereAttractedCharacter> AllAttractedCharacters,
	AlterSphereRecalcDiff LastDiff,
	string LastStatusMessage,
	AlterSphereManagementMode ManagementMode = AlterSphereManagementMode.OptionalStandard,
	string ManagementModeLabel = "经营可选",
	AlterSphereDebtLedgerSnapshot? DebtLedger = null);

/// <summary>
/// 所有改图 / 周期演化 / SLG-Gal-RPG / 多路线还债动作的统一返回契约。
/// </summary>
public sealed record AlterSphereActionOutcome(
	bool Success,
	string Message,
	AlterSphereSnapshot Snapshot,
	AlterSphereRecalcDiff Diff,
	bool RequiresConfirmation = false,
	string ConfirmationPrompt = "",
	bool DailyRewardGranted = false,
	int GrantedDp = 0,
	int GrantedRep = 0,
	int GrantedXp = 0,
	int GrantedFavor = 0,
	AlterSphereDuelModifierBundle? DuelModifiers = null,
	long DebtPaidDp = 0,
	AlterSphereDebtRoute? DebtRoute = null);

public static class AlterSphereFormatters
{
	public static string GetAttributeLabel(AlterSphereAttribute attr) => attr switch
	{
		AlterSphereAttribute.Light => "光",
		AlterSphereAttribute.Dark => "暗",
		AlterSphereAttribute.Water => "水",
		AlterSphereAttribute.Fire => "炎",
		AlterSphereAttribute.Wind => "风",
		AlterSphereAttribute.Earth => "地",
		AlterSphereAttribute.Divine => "神",
		_ => "无",
	};

	public static string GetAttributeHex(AlterSphereAttribute attr) => attr switch
	{
		AlterSphereAttribute.Light => "#FDE68A",
		AlterSphereAttribute.Dark => "#C084FC",
		AlterSphereAttribute.Water => "#38BDF8",
		AlterSphereAttribute.Fire => "#FB7185",
		AlterSphereAttribute.Wind => "#34D399",
		AlterSphereAttribute.Earth => "#F59E0B",
		AlterSphereAttribute.Divine => "#FACC15",
		_ => "#94A3B8",
	};

	public static string GetTimeSlotLabel(AlterSphereTimeSlot slot) => slot switch
	{
		AlterSphereTimeSlot.Morning => "清晨",
		AlterSphereTimeSlot.Noon => "午间",
		AlterSphereTimeSlot.Dusk => "黄昏",
		AlterSphereTimeSlot.Night => "深夜",
		_ => "清晨",
	};

	public static AlterSphereTimeSlot ParseTimeSlot(string? raw)
	{
		string s = (raw ?? "").Trim().ToLowerInvariant();
		if (s.Contains("night") || s.Contains("夜") || s.Contains("深夜")) return AlterSphereTimeSlot.Night;
		if (s.Contains("dusk") || s.Contains("evening") || s.Contains("黄昏") || s.Contains("傍晚")) return AlterSphereTimeSlot.Dusk;
		if (s.Contains("noon") || s.Contains("afternoon") || s.Contains("午") || s.Contains("正午")) return AlterSphereTimeSlot.Noon;
		return AlterSphereTimeSlot.Morning;
	}

	public static AlterSphereAttribute ParseAttribute(string? raw, AlterSphereAttribute fallback = AlterSphereAttribute.Light) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"light" or "光" => AlterSphereAttribute.Light,
			"dark" or "暗" => AlterSphereAttribute.Dark,
			"water" or "水" => AlterSphereAttribute.Water,
			"fire" or "炎" or "火" => AlterSphereAttribute.Fire,
			"wind" or "风" => AlterSphereAttribute.Wind,
			"earth" or "地" => AlterSphereAttribute.Earth,
			"divine" or "神" => AlterSphereAttribute.Divine,
			_ => fallback,
		};

	public static AlterSphereFacilityKind ParseFacilityKind(string? raw, AlterSphereFacilityKind fallback = AlterSphereFacilityKind.Sanctuary) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"sanctuary" or "圣域" => AlterSphereFacilityKind.Sanctuary,
			"synthesis" or "合成" or "融合" => AlterSphereFacilityKind.Synthesis,
			"archive" or "秘库" or "墓地" => AlterSphereFacilityKind.Archive,
			"abyssal" or "深海" or "水域" => AlterSphereFacilityKind.Abyssal,
			"market" or "市集" or "经营" => AlterSphereFacilityKind.Market,
			"hazard" or "险域" or "秘境" => AlterSphereFacilityKind.Hazard,
			"observatory" or "观测" => AlterSphereFacilityKind.Observatory,
			_ => fallback,
		};

	public static AlterSphereReactionKind ParseReactionKind(string? raw, AlterSphereReactionKind fallback = AlterSphereReactionKind.Fusion) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"conflict" or "冲突" => AlterSphereReactionKind.Conflict,
			"threshold" or "阈限" or "轮转" => AlterSphereReactionKind.Threshold,
			_ => AlterSphereReactionKind.Fusion,
		};

	public static string GetManagementModeLabel(AlterSphereManagementMode mode) => mode switch
	{
		AlterSphereManagementMode.HandsOffAuto => "轻松托管",
		AlterSphereManagementMode.ActiveTycoon => "深度经营",
		_ => "经营可选",
	};

	public static AlterSphereManagementMode ParseManagementMode(string? raw, AlterSphereManagementMode fallback = AlterSphereManagementMode.OptionalStandard) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"hands_off" or "auto" or "托管" or "轻松托管" => AlterSphereManagementMode.HandsOffAuto,
			"active" or "tycoon" or "slg" or "深度经营" => AlterSphereManagementMode.ActiveTycoon,
			"optional" or "standard" or "sandbox" or "经营可选" => AlterSphereManagementMode.OptionalStandard,
			_ => fallback,
		};

	public static string GetDebtRouteLabel(AlterSphereDebtRoute route) => route switch
	{
		AlterSphereDebtRoute.Management => "箱庭经营流",
		AlterSphereDebtRoute.DuelBounty => "打牌赏金流",
		AlterSphereDebtRoute.Exploration => "探索淘金流",
		AlterSphereDebtRoute.BondCommission => "Gal 羁绊委托流",
		AlterSphereDebtRoute.DirectWallet => "钱包直还",
		_ => "自由混合",
	};

	public static AlterSphereDebtRoute ParseDebtRoute(string? raw, AlterSphereDebtRoute fallback = AlterSphereDebtRoute.DuelBounty) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"management" or "slg" or "经营" => AlterSphereDebtRoute.Management,
			"duel" or "duel_bounty" or "bounty" or "打牌" or "赏金" => AlterSphereDebtRoute.DuelBounty,
			"exploration" or "rpg" or "探索" or "淘金" => AlterSphereDebtRoute.Exploration,
			"bond" or "bond_commission" or "gal" or "羁绊" or "委托" => AlterSphereDebtRoute.BondCommission,
			"wallet" or "direct" or "manual" or "钱包" => AlterSphereDebtRoute.DirectWallet,
			_ => fallback,
		};

	public static string GetDebtMilestoneLabel(int stage) => stage switch
	{
		>= 5 => "全额清偿 · 自我异界主宰",
		4 => "半数清偿 · 箱庭特异点",
		3 => "四分之一清偿 · 异界共鸣",
		2 => "信用认可 · 自由航线",
		1 => "初破枷锁 · 信用解冻",
		_ => "负债起航 · 2 亿 DP 自由还债",
	};

	public static string GetDebtReliefLabel(AlterSphereDebtReliefKind kind) => kind switch
	{
		AlterSphereDebtReliefKind.PayFromWallet => "钱包直付当月账单",
		AlterSphereDebtReliefKind.QingzhiInterestRestructure => "涂山清芷 · 利息重组/杂务抵扣",
		AlterSphereDebtReliefKind.FeiyingDuelOffset => "涂山绯樱 · 决斗胜场抵息",
		AlterSphereDebtReliefKind.RuotaoCommissionOffset => "涂山若桃 · 委托/日常折息",
		_ => "利息滚动延期（次月再结）",
	};

	public static AlterSphereDebtReliefKind ParseDebtRelief(string? raw, AlterSphereDebtReliefKind fallback = AlterSphereDebtReliefKind.InterestRolloverExtend) =>
		(raw ?? "").Trim().ToLowerInvariant() switch
		{
			"wallet" or "pay" or "pay_wallet" or "钱包" => AlterSphereDebtReliefKind.PayFromWallet,
			"qingzhi" or "restructure" or "ledger" or "清芷" => AlterSphereDebtReliefKind.QingzhiInterestRestructure,
			"feiying" or "duel" or "duel_offset" or "绯樱" => AlterSphereDebtReliefKind.FeiyingDuelOffset,
			"ruotao" or "commission" or "apartment" or "若桃" => AlterSphereDebtReliefKind.RuotaoCommissionOffset,
			"rollover" or "extend" or "interest_rollover" or "滚动" or "延期" => AlterSphereDebtReliefKind.InterestRolloverExtend,
			_ => fallback,
		};

	public static string FormatCompactDp(long dp)
	{
		long v = Math.Max(0L, dp);
		if (v >= 100_000_000L)
			return $"{v / 100_000_000.0:0.##}亿";
		if (v >= 10_000L)
			return $"{v / 10_000.0:0.##}万";
		return v.ToString("N0");
	}
}
