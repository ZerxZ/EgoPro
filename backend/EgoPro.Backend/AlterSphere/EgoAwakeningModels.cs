using System;
using System.Collections.Generic;
using System.Linq;

namespace EgoPro.Backend.AlterSphere;

/// <summary>
/// 开局危机选卡三件套（完全原创多变形态本家系列）。
/// </summary>
public enum EgoArchetypeTriadKind
{
	TokusatsuMecha = 0,
	MagicalGirl = 1,
	ChronoDragon = 2,
}

/// <summary>
/// Ego 怪兽 / 特异点卡牌体系分类（不强求卡名带“Ego”，以原创专属字段与多变形态本家为主）。
/// </summary>
public enum EgoCardVariantKind
{
	Standard = 0,
	MultiFormBase = 1,
	MultiFormShift = 2,
	EgoAwakening = 3,
	BlankCard = 4,
	DarkCard = 5,
	SharedOrigin = 6,
}

/// <summary>
/// Ego 觉醒召唤允许调动素材的区域掩码：支持从场地、手牌与卡组调动原型与共鸣素体。
/// </summary>
[Flags]
public enum EgoMaterialSourceMask
{
	None = 0,
	Field = 1 << 0,
	Hand = 1 << 1,
	Deck = 1 << 2,
	FieldOrHand = Field | Hand,
	FieldHandOrDeck = Field | Hand | Deck,
}

/// <summary>
/// Ego 觉醒召唤素材候选描述符（用于纯 C# 规则校验与 UI 提示）。
/// </summary>
public sealed record EgoAwakeningMaterialCandidate(
	int CardCode,
	int Level,
	long Setcode,
	EgoMaterialSourceMask SourceZone,
	bool IsResonanceOrAwakeningUnit = false);

/// <summary>
/// 单张原创本家/特异点卡牌的形态与觉醒元数据（强类型 C#，零 JSON 配置）。
/// </summary>
public sealed record EgoCardFormMetadata(
	int CardCode,
	string ArchetypeKey,
	string ArchetypeName,
	string FormName,
	EgoCardVariantKind VariantKind,
	long Setcode,
	int RequiredTotalLevel = 0,
	int MinSubstrateCount = 0,
	EgoMaterialSourceMask AllowedMaterialSources = EgoMaterialSourceMask.None,
	bool RequiresSynchroAlignment = false,
	bool UsesOverlaySubstrate = false,
	int SharedOriginCounterpartCode = 0,
	string DarkCostSummary = "",
	string AwakeningRuleSummary = "");

/// <summary>
/// 开局危机选卡三件套完整档案（关联内置 40 张初始卡组 ID、多变形态链、Ego 觉醒王牌、黑暗同源体与危机响应文案）。
/// </summary>
public sealed record EgoStarterTriadProfile(
	EgoArchetypeTriadKind Kind,
	string DeckId,
	string ArchetypeKey,
	string Title,
	string ShortTag,
	string AccentHex,
	long Setcode,
	int BaseUnitCode,
	IReadOnlyList<int> MultiFormShiftCodes,
	int AwakeningAceCode,
	int DarkSharedOriginCode,
	string CrisisChoiceLabel,
	string CrisisAdaptationSummary,
	string PlaystyleSummary);

/// <summary>
/// Ego 觉醒召唤判定结果。
/// </summary>
public sealed record EgoAwakeningCheckResult(
	bool CanAwaken,
	string Reason,
	int AlignedLevelSum,
	int OverlaySubstrateCount,
	IReadOnlyList<int> ConsumedCardCodes,
	bool UsedDeckMaterial);

/// <summary>
/// 《EgoAlterSphere》完全原创多变形态三本家 + Ego 觉醒召唤 + 空白/黑暗/敌我同源强类型规则目录。
/// <para>
/// 严格遵循零官方版权卡名、零 JSON 配置、零 Godot 依赖铁律；所有怪兽卡默认无性别（<see cref="EraGender.Genderless"/>）。
/// </para>
/// </summary>
public static class EgoOriginalTriadCatalog
{
	public const long SetcodeAstralMecha = 0x0E61;
	public const long SetcodeLyraMagica = 0x0E62;
	public const long SetcodeChronoDragon = 0x0E63;
	public const long SetcodeSingularityCore = 0x0E60;

	public const string DeckIdAstralMecha = "builtin:astral_mecha";
	public const string DeckIdLyraMagica = "builtin:lyra_magica";
	public const string DeckIdChronoDragon = "builtin:chrono_dragon";

	// Shared Singularity Cards
	public const int CardBlankPactPrototype = 90000337;
	public const int CardEgoAwakeningArray = 90000338;
	public const int CardDarkEchoBacklash = 90000339;
	public const int CardSharedOriginMirror = 90000340;

	// Archetype 1: 星钢机神 (Tokusatsu Mecha)
	public const int CardMechaBase = 90000301;
	public const int CardMechaAssault = 90000302;
	public const int CardMechaCannon = 90000303;
	public const int CardMechaAero = 90000304;
	public const int CardMechaAwakeningColossus = 90000305;
	public const int CardMechaDarkOverload = 90000306;

	// Archetype 2: 星咏契约 (Magical Girl)
	public const int CardMagicaBase = 90000313;
	public const int CardMagicaDawn = 90000314;
	public const int CardMagicaCrimson = 90000315;
	public const int CardMagicaAria = 90000316;
	public const int CardMagicaAwakeningDiva = 90000317;
	public const int CardMagicaDarkEclipse = 90000318;

	// Archetype 3: 宙隙时龙 (Chrono Dragon)
	public const int CardDragonBase = 90000325;
	public const int CardDragonPast = 90000326;
	public const int CardDragonPresent = 90000327;
	public const int CardDragonFuture = 90000328;
	public const int CardDragonAwakeningSovereign = 90000329;
	public const int CardDragonDarkParadox = 90000330;

	private static readonly IReadOnlyList<EgoStarterTriadProfile> s_triadProfiles =
	[
		new EgoStarterTriadProfile(
			Kind: EgoArchetypeTriadKind.TokusatsuMecha,
			DeckId: DeckIdAstralMecha,
			ArchetypeKey: "astral_mecha",
			Title: "星钢机神 · 特摄多变形态",
			ShortTag: "特摄机甲 · 多形态合体",
			AccentHex: "#38BDF8",
			Setcode: SetcodeAstralMecha,
			BaseUnitCode: CardMechaBase,
			MultiFormShiftCodes: [CardMechaAssault, CardMechaCannon, CardMechaAero],
			AwakeningAceCode: CardMechaAwakeningColossus,
			DarkSharedOriginCode: CardMechaDarkOverload,
			CrisisChoiceLabel: "启动「星钢武装模组」——以特摄机甲多形态换装与合体巨神正面击穿危机！",
			CrisisAdaptationSummary: "空白契约已固化为原创特摄机甲本家「星钢机神」：可随时切换突击/重炮/疾风形态，叠加素体召唤合体巨神并直面黑钢过载同源体。",
			PlaystyleSummary: "多变武装形态切换 + 场地/手牌/卡组素体叠加合体巨神 + 特摄必杀爆发 + 黑钢过载同源反制"),
		new EgoStarterTriadProfile(
			Kind: EgoArchetypeTriadKind.MagicalGirl,
			DeckId: DeckIdLyraMagica,
			ArchetypeKey: "lyra_magica",
			Title: "星咏契约 · 魔法少女多变形态",
			ShortTag: "魔法少女 · 魔力连锁",
			AccentHex: "#F472B6",
			Setcode: SetcodeLyraMagica,
			BaseUnitCode: CardMagicaBase,
			MultiFormShiftCodes: [CardMagicaDawn, CardMagicaCrimson, CardMagicaAria],
			AwakeningAceCode: CardMagicaAwakeningDiva,
			DarkSharedOriginCode: CardMagicaDarkEclipse,
			CrisisChoiceLabel: "缔结「星咏共鸣契约」——以魔法少女多形态魔力连锁与灵动变招化解危机！",
			CrisisAdaptationSummary: "空白契约已固化为原创魔法少女本家「星咏契约」：可在晨光/绯月/苍穹圣歌形态间灵动变招，叠加共鸣素体觉醒圣歌姬并驾驭蚀月异变形态。",
			PlaystyleSummary: "多变契约形态切换 + 魔力抽滤与速攻变招连锁 + 场地/手牌/卡组共鸣觉醒 + 蚀月反噬高危同源"),
		new EgoStarterTriadProfile(
			Kind: EgoArchetypeTriadKind.ChronoDragon,
			DeckId: DeckIdChronoDragon,
			ArchetypeKey: "chrono_dragon",
			Title: "宙隙时龙 · 时空龙多变形态",
			ShortTag: "时空龙族 · 法则突破",
			AccentHex: "#F59E0B",
			Setcode: SetcodeChronoDragon,
			BaseUnitCode: CardDragonBase,
			MultiFormShiftCodes: [CardDragonPast, CardDragonPresent, CardDragonFuture],
			AwakeningAceCode: CardDragonAwakeningSovereign,
			DarkSharedOriginCode: CardDragonDarkParadox,
			CrisisChoiceLabel: "铭刻「宙隙时序印记」——以时空龙族多相位法则干涉与极速爆发撕裂危机！",
			CrisisAdaptationSummary: "空白契约已固化为原创时空龙族本家「宙隙时龙」：可在过去/现世/未来三相位间自由切换，调动卡组时序素体觉醒逆时主宰并掌控零时悖论暗体。",
			PlaystyleSummary: "过去/现世/未来三相位龙形态切换 + 时序法则干涉 + 高打点觉醒突破 + 崩坏悖论黑暗同源"),
	];

	private static readonly Dictionary<int, EgoCardFormMetadata> s_cardMetadata = BuildCardMetadata();

	public static IReadOnlyList<EgoStarterTriadProfile> TriadProfiles => s_triadProfiles;

	public static IReadOnlyDictionary<int, EgoCardFormMetadata> CardMetadata => s_cardMetadata;

	public static bool TryGetTriadByDeckId(string? deckId, out EgoStarterTriadProfile? profile)
	{
		if (string.IsNullOrWhiteSpace(deckId))
		{
			profile = null;
			return false;
		}
		string trimmed = deckId.Trim();
		profile = s_triadProfiles.FirstOrDefault(p =>
			string.Equals(p.DeckId, trimmed, StringComparison.OrdinalIgnoreCase) ||
			string.Equals(p.ArchetypeKey, trimmed, StringComparison.OrdinalIgnoreCase));
		return profile is not null;
	}

	public static bool TryGetCardMetadata(int cardCode, out EgoCardFormMetadata? meta) =>
		s_cardMetadata.TryGetValue(cardCode, out meta);

	/// <summary>
	/// 校验是否满足 <b>Ego 觉醒召唤</b> 条件：
	/// <list type="bullet">
	///   <item>同调式条件对齐：素材合计等级严格对齐目标觉醒体要求（默认 8 星）；</item>
	///   <item>超量式素体叠加：至少包含 2 枚素体且至少 1 枚为本家/共鸣原型怪兽（叠入觉醒体下方作为素体）；</item>
	///   <item>跨区调动素材：支持从 <b>场地 / 手牌 / 卡组</b> 调动符合条件的素材（卡组调动单次至多 1 枚防失衡）。</item>
	/// </list>
	/// </summary>
	public static EgoAwakeningCheckResult ValidateEgoAwakeningSummon(
		int targetAwakeningCode,
		IReadOnlyList<EgoAwakeningMaterialCandidate> materials)
	{
		if (!s_cardMetadata.TryGetValue(targetAwakeningCode, out EgoCardFormMetadata? target) ||
		    target.VariantKind != EgoCardVariantKind.EgoAwakening)
		{
			return new EgoAwakeningCheckResult(false, "目标卡并非可执行的 Ego 觉醒怪兽。", 0, 0, [], false);
		}

		if (materials is null || materials.Count < Math.Max(2, target.MinSubstrateCount))
		{
			return new EgoAwakeningCheckResult(
				false,
				$"素体数量不足：至少需要 {Math.Max(2, target.MinSubstrateCount)} 枚素材叠加为超量式素体。",
				0,
				materials?.Count ?? 0,
				[],
				false);
		}

		int levelSum = 0;
		int deckMatCount = 0;
		bool hasArchetypeOrResonance = false;
		var consumed = new List<int>(materials.Count);

		foreach (EgoAwakeningMaterialCandidate mat in materials)
		{
			if ((mat.SourceZone & target.AllowedMaterialSources) == EgoMaterialSourceMask.None)
			{
				return new EgoAwakeningCheckResult(false, $"素材卡 #{mat.CardCode} 所在区域不在允许的场地/手牌/卡组调动范围内。", levelSum, consumed.Count, consumed, deckMatCount > 0);
			}
			if (mat.SourceZone == EgoMaterialSourceMask.Deck)
				deckMatCount++;

			bool matchesArchetype = mat.Setcode == target.Setcode || mat.Setcode == SetcodeSingularityCore || mat.CardCode == CardBlankPactPrototype;
			if (matchesArchetype || mat.IsResonanceOrAwakeningUnit)
				hasArchetypeOrResonance = true;

			levelSum += Math.Max(0, mat.Level);
			consumed.Add(mat.CardCode);
		}

		if (deckMatCount > 1)
			return new EgoAwakeningCheckResult(false, "单次 Ego 觉醒召唤从卡组直接调动的素体素材至多为 1 枚。", levelSum, consumed.Count, consumed, true);

		if (!hasArchetypeOrResonance)
			return new EgoAwakeningCheckResult(false, "素材中至少需要包含 1 只对应本家原型或共鸣/空白特异点怪兽。", levelSum, consumed.Count, consumed, deckMatCount > 0);

		if (target.RequiresSynchroAlignment && target.RequiredTotalLevel > 0 && levelSum != target.RequiredTotalLevel)
		{
			return new EgoAwakeningCheckResult(
				false,
				$"同调式共鸣条件未对齐：当前素材等级合计 {levelSum}，需严格等于 {target.RequiredTotalLevel}。",
				levelSum,
				consumed.Count,
				consumed,
				deckMatCount > 0);
		}

		return new EgoAwakeningCheckResult(
			true,
			$"✦ Ego 觉醒召唤就绪：「{target.ArchetypeName} · {target.FormName}」（等级对齐 {levelSum} · 叠加素体×{consumed.Count}{(deckMatCount > 0 ? " · 含卡组调动" : "")}）！",
			levelSum,
			consumed.Count,
			consumed,
			deckMatCount > 0);
	}

	private static Dictionary<int, EgoCardFormMetadata> BuildCardMetadata()
	{
		var map = new Dictionary<int, EgoCardFormMetadata>();

		void Add(EgoCardFormMetadata m) => map[m.CardCode] = m;

		// 1. 星钢机神 (Tokusatsu Mecha)
		Add(new(CardMechaBase, "astral_mecha", "星钢机神", "素体核心", EgoCardVariantKind.MultiFormBase, SetcodeAstralMecha, SharedOriginCounterpartCode: CardMechaDarkOverload));
		Add(new(CardMechaAssault, "astral_mecha", "星钢机神", "突击形态", EgoCardVariantKind.MultiFormShift, SetcodeAstralMecha));
		Add(new(CardMechaCannon, "astral_mecha", "星钢机神", "重炮形态", EgoCardVariantKind.MultiFormShift, SetcodeAstralMecha));
		Add(new(CardMechaAero, "astral_mecha", "星钢机神", "苍穹疾风形态", EgoCardVariantKind.MultiFormShift, SetcodeAstralMecha));
		Add(new(CardMechaAwakeningColossus, "astral_mecha", "星钢机神", "合体巨神·黎明裁决者", EgoCardVariantKind.EgoAwakening, SetcodeAstralMecha,
			RequiredTotalLevel: 8, MinSubstrateCount: 2, AllowedMaterialSources: EgoMaterialSourceMask.FieldHandOrDeck,
			RequiresSynchroAlignment: true, UsesOverlaySubstrate: true, SharedOriginCounterpartCode: CardMechaDarkOverload,
			AwakeningRuleSummary: "以场地/手牌/卡组的星钢原型+武装形态合计8星对齐并叠加为素体觉醒合体"));
		Add(new(CardMechaDarkOverload, "astral_mecha", "星钢机神", "失控黑钢·噬星暴走体", EgoCardVariantKind.DarkCard, SetcodeAstralMecha,
			SharedOriginCounterpartCode: CardMechaAwakeningColossus,
			DarkCostSummary: "过载黑化代价：支付 1000 LP 换取毁灭级破坏与高攻爆发（敌我同源）"));

		// 2. 星咏契约 (Magical Girl)
		Add(new(CardMagicaBase, "lyra_magica", "星咏契约", "契约初响", EgoCardVariantKind.MultiFormBase, SetcodeLyraMagica, SharedOriginCounterpartCode: CardMagicaDarkEclipse));
		Add(new(CardMagicaDawn, "lyra_magica", "星咏契约", "晨光咏唱形态", EgoCardVariantKind.MultiFormShift, SetcodeLyraMagica));
		Add(new(CardMagicaCrimson, "lyra_magica", "星咏契约", "绯月剑舞形态", EgoCardVariantKind.MultiFormShift, SetcodeLyraMagica));
		Add(new(CardMagicaAria, "lyra_magica", "星咏契约", "苍穹圣歌形态", EgoCardVariantKind.MultiFormShift, SetcodeLyraMagica));
		Add(new(CardMagicaAwakeningDiva, "lyra_magica", "星咏契约", "圣歌姬·终焉共鸣体", EgoCardVariantKind.EgoAwakening, SetcodeLyraMagica,
			RequiredTotalLevel: 8, MinSubstrateCount: 2, AllowedMaterialSources: EgoMaterialSourceMask.FieldHandOrDeck,
			RequiresSynchroAlignment: true, UsesOverlaySubstrate: true, SharedOriginCounterpartCode: CardMagicaDarkEclipse,
			AwakeningRuleSummary: "以场地/手牌/卡组的星咏少女+契约形态合计8星共振对齐并叠加为素体觉醒"));
		Add(new(CardMagicaDarkEclipse, "lyra_magica", "星咏契约", "蚀月堕咏·镜面反噬体", EgoCardVariantKind.DarkCard, SetcodeLyraMagica,
			SharedOriginCounterpartCode: CardMagicaAwakeningDiva,
			DarkCostSummary: "异变堕咏代价：承受 900 LP 反噬换取强制清场与连锁增幅（敌我同源）"));

		// 3. 宙隙时龙 (Chrono Dragon)
		Add(new(CardDragonBase, "chrono_dragon", "宙隙时龙", "时序观测体", EgoCardVariantKind.MultiFormBase, SetcodeChronoDragon, SharedOriginCounterpartCode: CardDragonDarkParadox));
		Add(new(CardDragonPast, "chrono_dragon", "宙隙时龙", "过去回溯形态", EgoCardVariantKind.MultiFormShift, SetcodeChronoDragon));
		Add(new(CardDragonPresent, "chrono_dragon", "宙隙时龙", "现世斩界形态", EgoCardVariantKind.MultiFormShift, SetcodeChronoDragon));
		Add(new(CardDragonFuture, "chrono_dragon", "宙隙时龙", "未来观测形态", EgoCardVariantKind.MultiFormShift, SetcodeChronoDragon));
		Add(new(CardDragonAwakeningSovereign, "chrono_dragon", "宙隙时龙", "终焉龙·逆时主宰", EgoCardVariantKind.EgoAwakening, SetcodeChronoDragon,
			RequiredTotalLevel: 8, MinSubstrateCount: 2, AllowedMaterialSources: EgoMaterialSourceMask.FieldHandOrDeck,
			RequiresSynchroAlignment: true, UsesOverlaySubstrate: true, SharedOriginCounterpartCode: CardDragonDarkParadox,
			AwakeningRuleSummary: "以场地/手牌/卡组的宙隙雏龙+时序相位龙合计8星对齐并叠加为素体觉醒"));
		Add(new(CardDragonDarkParadox, "chrono_dragon", "宙隙时龙", "崩坏悖论龙·零时噬界体", EgoCardVariantKind.DarkCard, SetcodeChronoDragon,
			SharedOriginCounterpartCode: CardDragonAwakeningSovereign,
			DarkCostSummary: "零时悖论代价：消耗 1200 LP 强行干涉法则并发动高额穿刺压制（敌我同源）"));

		// 4. Shared Singularity / Blank / Awakening / Dark / Shared-Origin Core
		Add(new(CardBlankPactPrototype, "singularity_core", "特异点原胚", "空白契约卡", EgoCardVariantKind.BlankCard, SetcodeSingularityCore,
			AwakeningRuleSummary: "特异点未定原胚：临场响应任意原创本家形态与觉醒素材共鸣"));
		Add(new(CardEgoAwakeningArray, "singularity_core", "特异点原胚", "觉醒共鸣阵", EgoCardVariantKind.EgoAwakening, SetcodeSingularityCore,
			AllowedMaterialSources: EgoMaterialSourceMask.FieldHandOrDeck, RequiresSynchroAlignment: true, UsesOverlaySubstrate: true));
		Add(new(CardDarkEchoBacklash, "singularity_core", "特异点原胚", "黑暗残响", EgoCardVariantKind.DarkCard, SetcodeSingularityCore,
			DarkCostSummary: "以 1000 LP 代价引爆敌我同源黑暗脉冲破坏对方威胁"));
		Add(new(CardSharedOriginMirror, "singularity_core", "特异点原胚", "敌我同源镜", EgoCardVariantKind.SharedOrigin, SetcodeSingularityCore,
			AwakeningRuleSummary: "敌我同源法则：将敌方攻势转化为自身回复与抽卡变招"));

		return map;
	}
}
