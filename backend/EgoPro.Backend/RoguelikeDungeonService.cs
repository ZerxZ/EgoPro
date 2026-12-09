using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public enum DungeonNodeKind
{
	NormalDuel = 0,
	EliteDuel = 1,
	RestSite = 2,
	Treasure = 3,
	MysteryEvent = 4,
	BossDuel = 5,
	Merchant = 6,
}

public sealed record DungeonRelicDef(
	string Id,
	string Name,
	string ShortTag,
	string Description,
	string AccentHex,
	string IconKey = "gem",
	int Price = 165,
	int MaxLpBonus = 0,
	int PostWinHeal = 0,
	int StartHandBonus = 0,
	float DpBonusMultiplier = 0f);

public sealed record DungeonMysteryDef(
	string Id,
	string Title,
	string Body,
	string OptionALabel,
	string OptionADesc,
	string OptionBLabel,
	string OptionBDesc,
	string OptionCLabel = "",
	string OptionCDesc = "");

public sealed class DungeonMerchantCardItemState
{
	public int OfferIndex { get; set; }
	public int CardCode { get; set; }
	public int PriceDp { get; set; }
	public bool IsOnSale { get; set; }
	public bool Sold { get; set; }
}

public sealed class DungeonMerchantRelicItemState
{
	public string RelicId { get; set; } = "";
	public int PriceDp { get; set; }
	public bool Sold { get; set; }
}

public sealed class DungeonNodeState
{
	public string NodeId { get; set; } = "";
	public int Floor { get; set; }
	public int Column { get; set; }
	public float NormalizedX { get; set; } = 0.5f;
	public float JitterY { get; set; }
	public DungeonNodeKind Kind { get; set; }
	public string Title { get; set; } = "";
	public string OpponentName { get; set; } = "";
	public string BotDeckId { get; set; } = "builtin:vanguard_leon";
	public List<string> NextNodeIds { get; set; } = [];
	public bool Cleared { get; set; }
}

public sealed class RoguelikeDungeonRun
{
	public string RunId { get; set; } = "";
	public int Seed { get; set; }
	public long StartedAtUnixSeconds { get; set; }
	public bool IsActive { get; set; }
	public bool IsCompleted { get; set; }
	public bool IsFailed { get; set; }
	public int CurrentFloor { get; set; } = -1;
	public string CurrentNodeId { get; set; } = "";
	public string ActiveDuelNodeId { get; set; } = "";
	public int CurrentLp { get; set; } = 8000;
	public int MaxLp { get; set; } = 8000;
	public int StartHandBonus { get; set; }
	public int EarnedDp { get; set; }
	public int BattlesWon { get; set; }
	public int PurgesUsed { get; set; }
	public string SourceDeckId { get; set; } = "builtin:ego_resonance";
	public string SourceDeckName { get; set; } = "Ego · 自我共鸣";
	public List<int> RunMainDeck { get; set; } = [];
	public List<int> RunExtraDeck { get; set; } = [];
	public List<int> RunSideDeck { get; set; } = [];
	public List<string> RelicIds { get; set; } = [];
	public List<DungeonNodeState> Nodes { get; set; } = [];
	public string PendingEventKind { get; set; } = ""; // "" | "rest" | "treasure" | "mystery" | "merchant"
	public string PendingEventNodeId { get; set; } = "";
	public List<string> PendingRelicOptions { get; set; } = [];
	public string PendingMysteryId { get; set; } = "";
	public List<DungeonMerchantCardItemState> PendingMerchantCards { get; set; } = [];
	public List<DungeonMerchantRelicItemState> PendingMerchantRelics { get; set; } = [];
	public bool MerchantPurgeUsed { get; set; }
	public List<string> RunLog { get; set; } = [];
}

public sealed class RoguelikeDungeonSaveData
{
	public int SchemaVersion { get; set; } = 2;
	public int TotalRunsStarted { get; set; }
	public int TotalClears { get; set; }
	public int BestFloorReached { get; set; }
	public RoguelikeDungeonRun? ActiveRun { get; set; }
}

public sealed record DungeonNodeSnapshot(
	string NodeId,
	int Floor,
	int Column,
	DungeonNodeKind Kind,
	string KindGlyph,
	string Title,
	string OpponentName,
	string AccentHex,
	bool Cleared,
	bool IsCurrent,
	bool IsReachable,
	IReadOnlyList<string> NextNodeIds,
	float NormalizedX = 0.5f,
	float JitterY = 0f);

public sealed record DungeonDeckCardSummary(
	int CardCode,
	string CardName,
	int Quantity,
	int CardType = 0,
	int Attribute = 0,
	int Level = 0,
	int Attack = 0,
	int Defense = 0,
	bool IsExtra = false);

public sealed record DungeonMerchantCardOffer(
	int OfferIndex,
	int CardCode,
	string CardName,
	int CardType,
	int Attribute,
	int Level,
	int Attack,
	int Defense,
	bool IsExtra,
	int PriceDp,
	bool IsOnSale,
	bool Sold);

public sealed record DungeonMerchantRelicOffer(
	string RelicId,
	DungeonRelicDef Relic,
	int PriceDp,
	bool Sold);

public sealed record DungeonRunSnapshot(
	bool HasActiveRun,
	bool IsCompleted,
	bool IsFailed,
	int TotalRunsStarted,
	int TotalClears,
	int BestFloorReached,
	int CurrentFloor,
	int TotalFloors,
	int CurrentLp,
	int MaxLp,
	int StartHand,
	int EarnedDp,
	int BattlesWon,
	string SourceDeckName,
	int MainDeckCount,
	int ExtraDeckCount,
	IReadOnlyList<DungeonRelicDef> OwnedRelics,
	IReadOnlyList<DungeonNodeSnapshot> Nodes,
	string PendingEventKind,
	string PendingEventNodeId,
	IReadOnlyList<DungeonRelicDef> PendingRelicChoices,
	DungeonMysteryDef? PendingMystery,
	IReadOnlyList<DungeonDeckCardSummary> PurgeableDeckCards,
	IReadOnlyList<string> RunLog,
	string LastStatusMessage,
	int WalletCoins = 0,
	string SeedCode = "",
	int ElapsedSeconds = 0,
	IReadOnlyList<DungeonDeckCardSummary>? AllRunDeckCards = null,
	IReadOnlyList<DungeonMerchantCardOffer>? PendingMerchantCards = null,
	IReadOnlyList<DungeonMerchantRelicOffer>? PendingMerchantRelics = null,
	int MerchantPurgeCost = 75,
	bool MerchantPurgeUsed = false);

public sealed record DungeonLaunchDuelDescriptor(
	string NodeId,
	int Floor,
	DungeonNodeKind Kind,
	string OpponentName,
	string BotDeckId,
	int StartLp,
	int StartHand,
	YdkDeckData InlineDeck);

public sealed record DungeonActionOutcome(
	bool Success,
	string Message,
	DungeonRunSnapshot Snapshot,
	DungeonLaunchDuelDescriptor? DuelLaunch = null,
	bool TriggeredSpiritResonance = false);

/// <summary>
/// Pure C# 14 / .NET 10 Roguelike Branching Dungeon Duel Tower (15-floor × 6-column planar non-crossing DAG,
/// EraScript <c>data/dungeon/tower.erc</c> data-driven relics/mysteries/opponents, synchronized Treasure &amp; Pre-Boss Rest floors,
/// and mid-run Dungeon Card Merchant; zero Godot dependencies, zero copyrighted content).
/// </summary>
public sealed class RoguelikeDungeonService
{
	public const int TotalFloors = 15;
	public const int ColumnsPerFloor = 6;
	public const int TreasureFloorIndex = 7; // 8th floor: synchronized treasure chest row
	public const int PreBossRestFloorIndex = 13; // 14th floor: pre-Boss campfire row
	public const int MinRunMainDeckSize = 15;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly IReadOnlyList<DungeonRelicDef> s_fallbackRelics =
	[
		new("relic_starlight_core", "星辉生命炉心", "+2000 LP", "最大 LP +2000，拾取时立即回复 2000 LP。", "#4ADEB8", "heart", 155, MaxLpBonus: 2000),
		new("relic_duelist_crest", "先驱战术徽章", "起手+1", "每场迷宫决斗起手手牌额外 +1。", "#38E1FF", "layers", 210, StartHandBonus: 1),
		new("relic_phoenix_feather", "苍穹不灭羽", "胜后回血", "每次迷宫决斗获胜后自动回复 1200 LP。", "#F4A261", "flame", 170, PostWinHeal: 1200),
		new("relic_golden_dice", "星商黄金骰", "DP +40%", "迷宫战斗与奇遇获得的 DP 赏金提升 +40%。", "#E6C682", "coins", 145, DpBonusMultiplier: 0.40f),
		new("relic_ego_prism", "Ego 共鸣棱镜", "上限+回血", "最大 LP +1500，且每次战斗获胜额外回复 600 LP。", "#C4B5FD", "gem", 185, MaxLpBonus: 1500, PostWinHeal: 600),
		new("relic_astral_hourglass", "星轨逆时沙漏", "起手+赏金", "起手手牌 +1，且战斗获胜 DP 赏金提升 +20%。", "#67E8F9", "hourglass", 230, StartHandBonus: 1, DpBonusMultiplier: 0.20f),
		new("relic_obsidian_aegis", "黑曜守护圣盾", "+2500 LP", "最大 LP +2500，拾取时回复 2500 LP。", "#93C5FD", "shield", 190, MaxLpBonus: 2500, PostWinHeal: 400),
		new("relic_crown_of_sparks", "星芒冠冕", "回血+DP", "每次战斗胜利回复 900 LP，且 DP 赏金提升 +30%。", "#FBBF24", "crown", 205, MaxLpBonus: 500, PostWinHeal: 900, DpBonusMultiplier: 0.30f),
	];

	private static readonly IReadOnlyList<DungeonMysteryDef> s_fallbackMysteries =
	[
		new(
			"mys_vending_shrine",
			"古代星轨自动贩卖祭坛",
			"在幽暗的回廊转角，一座铭刻着星辉纹章的古老终端仍在闪烁微光。你可以献出生命能量换取珍稀星币与王牌卡，或安全汲取残余圣水修复伤势。",
			"献出 1500 LP：获得 +260 DP 并抽入 1 张原创高罕卡加入远征卡组", "高风险高回报，强化经济与卡组上限",
			"汲取终端圣水：安全回复 1800 LP", "稳妥恢复基本分",
			"拆解外壳零件：稳妥回收 +110 DP 后离开", "无损获取星辉币"),
		new(
			"mys_wandering_smith",
			"迷宫流亡锻卡师",
			"一位披着星尘斗篷的锻卡匠人正围着蓝色炉火敲击金属卡框：『牌手，臃肿的卡组只会拖慢你的神抽，要让我帮你精炼一张牌，还是买下我的护身遗物？』",
			"炉火淬炼：随机精简移除 1 张主卡组卡牌，并回复 1200 LP", "压缩卡组厚度并恢复体力",
			"交易星尘：花费 1000 LP 换取 1 件随机未拥有遗物", "以基本分换取永久遗物加成",
			"倾听心得：获得 +120 DP 战术津贴", "平稳获取补给资金"),
		new(
			"mys_mirror_echo",
			"箱庭镜像回响",
			"悬浮在虚空中的棱镜映照出你手中卡组的倒影，共鸣波动正在不断攀升。若强行同步棱镜，你将承受冲击但突破上限。",
			"强行共鸣：消耗 1200 LP，永久提升本局最大 LP +2000 并获 +180 DP", "大幅拓展生命上限与星币储备",
			"温和调律：回复 1500 LP 并获得 +90 DP", "均衡恢复状态与补给",
			"谨慎绕行：不冒风险，保持当前状态继续攀登", "安全通过该奇遇节点"),
		new(
			"mys_abandoned_vault",
			"封存的星辉藏卡匣",
			"石室中央摆着一只半掩的秘银卡匣，锁孔上残留着微弱的电弧防护。你可以强行破拆获取遗物，或只拾取散落在外的星辉币。",
			"顶着电弧破拆：承受 1400 LP 伤害，直接获得 1 件随机遗物与 +150 DP", "承受电弧反噬换取强力遗物",
			"稳妥拾取外围星币：不受伤获得 +165 DP", "零风险补充商队资金",
			"利用电弧充能护盾：回复 1600 LP", "转化残余能量修复基本分"),
	];

	private static readonly IReadOnlyList<EraDungeonEnemyDef> s_fallbackEnemies =
	[
		new("norm_guard_alpha", "normal", "星轨守卫 · 阿尔法", "常规决斗室", "builtin:vanguard_leon"),
		new("norm_patrol_beta", "normal", "巡游牌手 · 贝塔", "常规决斗室", "builtin:starlight_aria"),
		new("norm_tactical_drone", "normal", "蓝宿战术构筑机", "常规决斗室", "builtin:vanguard_leon"),
		new("norm_obsidian_scout", "normal", "黑曜先锋斥候", "常规决斗室", "builtin:ego_resonance"),
		new("norm_prism_warden", "normal", "棱镜回廊守备员", "常规决斗室", "builtin:starlight_aria"),
		new("elite_starfall_knight", "elite", "塔层精锐 · 星陨重骑", "精锐强敌室", "builtin:ego_resonance"),
		new("elite_arbiter_gamma", "elite", "高阶仲裁体 · 伽马", "精锐强敌室", "builtin:ego_resonance"),
		new("elite_shadow_captain", "elite", "黑曜精锐统领 · 影刃", "精锐强敌室", "builtin:vanguard_leon"),
		new("boss_astral_observer", "boss", "星轨塔主 · 终焉观测者", "星轨塔顶王座", "builtin:ego_resonance"),
	];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly INamedCardRepository _namedCards;
	private readonly PlayerCardShopService _cardShop;
	private List<DungeonRelicDef> _relics = [];
	private List<DungeonMysteryDef> _mysteries = [];
	private List<EraDungeonEnemyDef> _enemies = [];
	private RoguelikeDungeonSaveData _save = new();
	private string _lastStatusMessage = "欢迎踏入「星轨分支迷宫卷轴」：携带远征卡组攀登 15 层分支路线，基本分与遗物跨战继承！";

	public RoguelikeDungeonService(
		string saveFilePath,
		INamedCardRepository namedCards,
		PlayerCardShopService cardShop,
		EraGameContentSnapshot? initialContent = null)
	{
		_saveFilePath = saveFilePath;
		_namedCards = namedCards;
		_cardShop = cardShop;
		ReloadFromContent(initialContent ?? EraGameContentRegistry.GetOrLoadDefault());
		LoadStateSafe();
	}

	public static IReadOnlyList<DungeonRelicDef> AllRelics => s_fallbackRelics;

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		lock (_sync)
		{
			if (content is { DungeonRelics.Count: > 0 })
			{
				_relics = content.DungeonRelics.Select(static r => new DungeonRelicDef(
					Id: r.Id,
					Name: r.Name,
					ShortTag: BuildRelicShortTag(r),
					Description: r.Description,
					AccentHex: r.AccentHex,
					IconKey: r.IconKey,
					Price: Math.Max(60, r.Price),
					MaxLpBonus: r.MaxLpBonus,
					PostWinHeal: r.PostWinHeal,
					StartHandBonus: r.StartHandBonus,
					DpBonusMultiplier: r.DpBonusMultiplier)).ToList();
			}
			else if (_relics.Count == 0)
			{
				_relics = [.. s_fallbackRelics];
			}

			if (content is { DungeonMysteries.Count: > 0 })
			{
				_mysteries = content.DungeonMysteries.Select(static m => new DungeonMysteryDef(
					Id: m.Id,
					Title: m.Title,
					Body: m.Body,
					OptionALabel: m.OptionALabel,
					OptionADesc: "高风险高收益路线",
					OptionBLabel: m.OptionBLabel,
					OptionBDesc: "均衡稳健抉择",
					OptionCLabel: m.OptionCLabel,
					OptionCDesc: "保守续航抉择")).ToList();
			}
			else if (_mysteries.Count == 0)
			{
				_mysteries = [.. s_fallbackMysteries];
			}

			if (content is { DungeonEnemies.Count: > 0 })
			{
				_enemies = [.. content.DungeonEnemies];
			}
			else if (_enemies.Count == 0)
			{
				_enemies = [.. s_fallbackEnemies];
			}
		}
	}

	private static string BuildRelicShortTag(EraDungeonRelicDef r)
	{
		if (r.StartHandBonus > 0) return $"起手+{r.StartHandBonus}";
		if (r.MaxLpBonus > 0) return $"+{r.MaxLpBonus} LP";
		if (r.PostWinHeal > 0) return $"胜后+{r.PostWinHeal}";
		if (r.DpBonusMultiplier > 0.01f) return $"DP +{(int)MathF.Round(r.DpBonusMultiplier * 100f)}%";
		return "星轨遗物";
	}

	public RoguelikeDungeonSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(_save, s_jsonOptions);
			return JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions) ?? new RoguelikeDungeonSaveData();
		}
	}

	public void ImportSaveData(RoguelikeDungeonSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			_save = JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions) ?? new RoguelikeDungeonSaveData();
			EnsureNodeCoordinatesHydrated(_save.ActiveRun);
			_lastStatusMessage = _save.ActiveRun is { IsActive: true }
				? $"已恢复星轨迷宫远征进度（第 {Math.Max(1, _save.ActiveRun.CurrentFloor + 1)} 层 · LP {_save.ActiveRun.CurrentLp}）。"
				: "已同步迷宫塔档案，可随时开启新一轮爬塔。";
			SaveStateSafe();
		}
	}

	public void ResetForNewGame()
	{
		lock (_sync)
		{
			_save = new RoguelikeDungeonSaveData();
			_lastStatusMessage = "欢迎踏入「星轨分支迷宫卷轴」：携带远征卡组攀登 15 层分支路线，基本分与遗物跨战继承！";
			SaveStateSafe();
		}
	}

	public DungeonRunSnapshot GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	public DungeonActionOutcome StartNewRun(string sourceDeckId, YdkDeckData sourceDeck, int? explicitSeed = null)
	{
		ArgumentNullException.ThrowIfNull(sourceDeck);
		lock (_sync)
		{
			int seed = explicitSeed ?? Random.Shared.Next(100000, 9999999);
			var rng = new Random(seed);
			List<DungeonNodeState> nodes = GenerateBranchingMap(rng);

			List<int> mainCopy = sourceDeck.Main.Count > 0 ? [.. sourceDeck.Main] : BuildFallbackRunDeck();
			List<int> extraCopy = [.. sourceDeck.Extra];
			List<int> sideCopy = [.. sourceDeck.Side];
			long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

			var run = new RoguelikeDungeonRun
			{
				RunId = $"tower_{seed}_{nowUnix}",
				Seed = seed,
				StartedAtUnixSeconds = nowUnix,
				IsActive = true,
				IsCompleted = false,
				IsFailed = false,
				CurrentFloor = -1,
				CurrentNodeId = "",
				ActiveDuelNodeId = "",
				CurrentLp = 8000,
				MaxLp = 8000,
				StartHandBonus = 0,
				EarnedDp = 0,
				BattlesWon = 0,
				PurgesUsed = 0,
				SourceDeckId = string.IsNullOrWhiteSpace(sourceDeckId) ? "builtin:ego_resonance" : sourceDeckId,
				SourceDeckName = string.IsNullOrWhiteSpace(sourceDeck.Name) ? "远征卡组" : sourceDeck.Name,
				RunMainDeck = mainCopy,
				RunExtraDeck = extraCopy,
				RunSideDeck = sideCopy,
				RelicIds = [],
				Nodes = nodes,
				RunLog = [$"开启第 {_save.TotalRunsStarted + 1} 次星轨天穹塔远征（种子 {FormatSeedCode(seed)}，卡组「{(string.IsNullOrWhiteSpace(sourceDeck.Name) ? "远征卡组" : sourceDeck.Name)}」共 {mainCopy.Count} 张）。"],
			};

			_save.TotalRunsStarted++;
			_save.ActiveRun = run;
			_lastStatusMessage = "全息天穹星图已展开！请点击底部 SEC-01 出发层任意闪烁的信标跃迁。";
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome EnterNode(string nodeId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive || run.IsCompleted || run.IsFailed)
				return new DungeonActionOutcome(false, "请先开启一次新的天穹塔远征。", BuildSnapshotInternal());

			if (!string.IsNullOrEmpty(run.PendingEventKind))
				return new DungeonActionOutcome(false, "请先完成当前扇区的调律舱/牌商/共鸣核心/次元异象交互！", BuildSnapshotInternal());

			DungeonNodeState? target = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, nodeId, StringComparison.Ordinal));
			if (target is null)
				return new DungeonActionOutcome(false, $"未找到迷宫节点：{nodeId}", BuildSnapshotInternal());

			if (!IsNodeReachableInternal(run, target))
				return new DungeonActionOutcome(false, "该节点尚未与当前路线连通，请选择虚线高亮的下一层可达节点。", BuildSnapshotInternal());

			switch (target.Kind)
			{
				case DungeonNodeKind.NormalDuel:
				case DungeonNodeKind.EliteDuel:
				case DungeonNodeKind.BossDuel:
				{
					run.ActiveDuelNodeId = target.NodeId;
					DungeonLaunchDuelDescriptor launch = BuildLaunchDescriptorInternal(run, target);
					_lastStatusMessage = $"踏入第 {target.Floor + 1} 层【{target.Title}】，迎战「{target.OpponentName}」（当前远征 LP {run.CurrentLp}）！";
					AppendRunLog(run, $"第 {target.Floor + 1} 层：迎战「{target.OpponentName}」。");
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), DuelLaunch: launch);
				}

				case DungeonNodeKind.RestSite:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "rest";
					run.PendingEventNodeId = target.NodeId;
					_lastStatusMessage = $"抵达第 {target.Floor + 1} 层【星轨篝火营地】：可围炉休整回复 +2400 LP，或精简移除 1 张远征卡组卡牌。";
					AppendRunLog(run, $"抵达第 {target.Floor + 1} 层篝火营地。");
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.Treasure:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "treasure";
					run.PendingEventNodeId = target.NodeId;
					run.PendingRelicOptions = RollRelicChoicesInternal(run, 3);
					if (run.PendingRelicOptions.Count == 0)
					{
						target.Cleared = true;
						run.PendingEventKind = "";
						run.PendingEventNodeId = "";
						int bonus = 240;
						run.EarnedDp += bonus;
						_cardShop.GrantStorytellerReward(bonus, 6, 0, CardShopRarity.SR, "迷宫塔星辉宝库");
						_lastStatusMessage = $"已集齐全部遗物！星辉宝箱转化为 +{bonus} DP 赏金！";
						AppendRunLog(run, $"宝箱转化赏金 +{bonus} DP。");
					}
					else
					{
						_lastStatusMessage = $"开启第 {target.Floor + 1} 层【星辉遗物宝箱】：请从 3 件遗物中选择 1 件带走！";
						AppendRunLog(run, $"开启第 {target.Floor + 1} 层遗物宝箱。");
					}
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.Merchant:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "merchant";
					run.PendingEventNodeId = target.NodeId;
					run.MerchantPurgeUsed = false;
					RollMerchantInventoryInternal(run, target);
					_lastStatusMessage = $"造访第 {target.Floor + 1} 层【迷宫行商】：可使用星辉币采购补强单卡、星轨遗物或精简卡组。";
					AppendRunLog(run, $"造访第 {target.Floor + 1} 层迷宫行商。");
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.MysteryEvent:
				default:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "mystery";
					run.PendingEventNodeId = target.NodeId;
					var rng = new Random(run.Seed ^ (target.Floor * 7919 + target.Column * 104729));
					DungeonMysteryDef mys = _mysteries[rng.Next(_mysteries.Count)];
					run.PendingMysteryId = mys.Id;
					_lastStatusMessage = $"第 {target.Floor + 1} 层未知奇遇：【{mys.Title}】";
					AppendRunLog(run, $"触发未知奇遇「{mys.Title}」。");
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}
			}
		}
	}

	public DungeonActionOutcome ResolveRestHeal()
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "rest", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前没有待处理的篝火营地。", BuildSnapshotInternal());

			int before = run.CurrentLp;
			int healAmount = Math.Max(2400, (int)MathF.Round(run.MaxLp * 0.30f / 100f) * 100);
			run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + healAmount);
			int gained = run.CurrentLp - before;
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"篝火休整完毕：恢复 +{gained} LP（当前 {run.CurrentLp}/{run.MaxLp}）。";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveRestPurgeCard(int cardCode)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "rest", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前没有待处理的篝火营地。", BuildSnapshotInternal());

			if (run.RunMainDeck.Count <= MinRunMainDeckSize)
				return new DungeonActionOutcome(false, $"远征主卡组最少需保留 {MinRunMainDeckSize} 张卡片，无法继续精简。", BuildSnapshotInternal());

			int idx = run.RunMainDeck.IndexOf(cardCode);
			if (idx < 0)
				return new DungeonActionOutcome(false, "远征卡组中未找到该卡片。", BuildSnapshotInternal());

			run.RunMainDeck.RemoveAt(idx);
			run.PurgesUsed++;
			string cname = ResolveCardName(cardCode);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"牌组淬炼完成：已从本次远征卡组移除「{cname}」×1（当前主卡组 {run.RunMainDeck.Count} 张）。";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveTreasurePickRelic(string relicId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "treasure", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前没有待领取的遗物宝箱。", BuildSnapshotInternal());

			DungeonRelicDef? relic = FindRelicById(relicId);
			if (relic is null || !run.PendingRelicOptions.Contains(relic.Id, StringComparer.Ordinal))
				return new DungeonActionOutcome(false, "无效的遗物选项。", BuildSnapshotInternal());

			ApplyRelicInternal(run, relic);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"获得星轨遗物【{relic.Name}】：{relic.Description}";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantBuyCard(int offerIndex)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前不在迷宫行商摊位中。", BuildSnapshotInternal());

			DungeonMerchantCardItemState? item = run.PendingMerchantCards.FirstOrDefault(c => c.OfferIndex == offerIndex);
			if (item is null || item.Sold)
				return new DungeonActionOutcome(false, "该单卡已售罄。", BuildSnapshotInternal());

			string cname = ResolveCardName(item.CardCode);
			if (!_cardShop.TrySpendCoins(item.PriceDp, $"迷宫行商购入「{cname}」"))
				return new DungeonActionOutcome(false, $"星辉币不足（需要 {item.PriceDp} DP）。", BuildSnapshotInternal());

			item.Sold = true;
			bool isExtra = _namedCards.TryGetCard(item.CardCode, out NamedCard? nc) && nc is not null && nc.IsExtraCard();
			if (isExtra)
				run.RunExtraDeck.Add(item.CardCode);
			else
				run.RunMainDeck.Add(item.CardCode);

			_lastStatusMessage = $"从迷宫行商处花费 {item.PriceDp} DP 购入「{cname}」，已加入本次远征{(isExtra ? "额外" : "主")}卡组！";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantBuyRelic(string relicId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前不在迷宫行商摊位中。", BuildSnapshotInternal());

			DungeonMerchantRelicItemState? item = run.PendingMerchantRelics.FirstOrDefault(r => string.Equals(r.RelicId, relicId, StringComparison.Ordinal));
			if (item is null || item.Sold)
				return new DungeonActionOutcome(false, "该遗物已售罄。", BuildSnapshotInternal());

			DungeonRelicDef? relic = FindRelicById(relicId);
			if (relic is null)
				return new DungeonActionOutcome(false, "未找到该遗物定义。", BuildSnapshotInternal());

			if (!_cardShop.TrySpendCoins(item.PriceDp, $"迷宫行商购入遗物「{relic.Name}」"))
				return new DungeonActionOutcome(false, $"星辉币不足（需要 {item.PriceDp} DP）。", BuildSnapshotInternal());

			item.Sold = true;
			ApplyRelicInternal(run, relic);
			_lastStatusMessage = $"花费 {item.PriceDp} DP 购得遗物【{relic.Name}】：{relic.Description}";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantPurgeCard(int cardCode)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前不在迷宫行商摊位中。", BuildSnapshotInternal());

			if (run.MerchantPurgeUsed)
				return new DungeonActionOutcome(false, "本层行商的删卡服务已使用过一次。", BuildSnapshotInternal());

			if (run.RunMainDeck.Count <= MinRunMainDeckSize)
				return new DungeonActionOutcome(false, $"远征主卡组最少需保留 {MinRunMainDeckSize} 张卡片。", BuildSnapshotInternal());

			int idx = run.RunMainDeck.IndexOf(cardCode);
			if (idx < 0)
				return new DungeonActionOutcome(false, "远征主卡组中未找到该卡片。", BuildSnapshotInternal());

			int cost = ComputeMerchantPurgeCost(run);
			string cname = ResolveCardName(cardCode);
			if (!_cardShop.TrySpendCoins(cost, $"迷宫行商精简删卡「{cname}」"))
				return new DungeonActionOutcome(false, $"星辉币不足（删卡服务需要 {cost} DP）。", BuildSnapshotInternal());

			run.RunMainDeck.RemoveAt(idx);
			run.PurgesUsed++;
			run.MerchantPurgeUsed = true;
			_lastStatusMessage = $"花费 {cost} DP 委托行商移除「{cname}」×1（主卡组剩余 {run.RunMainDeck.Count} 张）。";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMerchantLeave()
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "merchant", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前不在迷宫行商摊位中。", BuildSnapshotInternal());

			CompletePendingNodeInternal(run);
			_lastStatusMessage = "告别迷宫行商，继续向星轨塔顶进发。";
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMysteryChoice(string choiceKey)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !string.Equals(run.PendingEventKind, "mystery", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, "当前没有待抉择的未知奇遇。", BuildSnapshotInternal());

			DungeonMysteryDef mys = _mysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal))
				?? _mysteries[0];
			string normalized = (choiceKey ?? "option_b").Trim().ToLowerInvariant();
			bool isA = normalized == "option_a";
			bool isC = normalized == "option_c";
			float dpMult = ComputeTotalDpMultiplier(run);

			string msg;
			switch (mys.Id)
			{
				case "mys_vending_shrine":
				case "mys_prism_altar":
					if (isA)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1500);
						int dp = (int)MathF.Round(260 * dpMult);
						run.EarnedDp += dp;
						int addedCard = PickRewardCardCode(run.Seed ^ run.CurrentFloor);
						AddCardToRunDeckInternal(run, addedCard);
						_cardShop.GrantStorytellerReward(dp, 5, addedCard, CardShopRarity.SR, mys.Title);
						msg = $"献出生命能量（-1500 LP）：获得 +{dp} DP，并将「{ResolveCardName(addedCard)}」加入远征卡组！";
					}
					else if (isC)
					{
						int dp = (int)MathF.Round(110 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 2, 0, CardShopRarity.N, mys.Title);
						msg = $"稳妥拆解终端零件，回收 +{dp} DP。";
					}
					else
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 1800);
						msg = $"汲取圣水调息，恢复至 {run.CurrentLp}/{run.MaxLp} LP。";
					}
					break;

				case "mys_wandering_smith":
				case "mys_vagrant_smith":
					if (isA)
					{
						string purgeNote = "";
						if (run.RunMainDeck.Count > MinRunMainDeckSize)
						{
							var rng = new Random(run.Seed ^ (run.CurrentFloor * 313));
							int rmIdx = rng.Next(run.RunMainDeck.Count);
							int rmCode = run.RunMainDeck[rmIdx];
							run.RunMainDeck.RemoveAt(rmIdx);
							purgeNote = $"精炼移除了「{ResolveCardName(rmCode)}」，并";
						}
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 1200);
						msg = $"炉火淬炼：{purgeNote}恢复 +1200 LP（当前 {run.CurrentLp}/{run.MaxLp}）。";
					}
					else if (!isC)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1000);
						List<string> avail = RollRelicChoicesInternal(run, 1);
						if (avail.Count > 0 && FindRelicById(avail[0]) is { } rel)
						{
							ApplyRelicInternal(run, rel);
							msg = $"以 1000 LP 换得锻卡师珍藏遗物【{rel.Name}】！";
						}
						else
						{
							int dp = (int)MathF.Round(180 * dpMult);
							run.EarnedDp += dp;
							_cardShop.GrantStorytellerReward(dp, 4, 0, CardShopRarity.R, mys.Title);
							msg = $"锻卡师赠予 +{dp} DP 星尘补贴。";
						}
					}
					else
					{
						int dp = (int)MathF.Round(120 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 3, 0, CardShopRarity.R, mys.Title);
						msg = $"倾听锻卡师战术心得，获赠 +{dp} DP 远征津贴。";
					}
					break;

				case "mys_mirror_echo":
				case "mys_echo_fountain":
					if (isA)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1200);
						run.MaxLp += 2000;
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 800);
						int dp = (int)MathF.Round(180 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 5, 0, CardShopRarity.R, mys.Title);
						msg = $"强行共鸣成功：最大 LP 永久提升至 {run.MaxLp}，并获得 +{dp} DP！";
					}
					else if (isC)
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 600);
						msg = $"谨慎绕行棱镜回廊，平复气息恢复 +600 LP。";
					}
					else
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 1500);
						int dp = (int)MathF.Round(90 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 3, 0, CardShopRarity.N, mys.Title);
						msg = $"温和调律：回复 +1500 LP 并获得 +{dp} DP。";
					}
					break;

				default:
					if (isA)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1400);
						int dp = (int)MathF.Round(150 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 6, 0, CardShopRarity.SR, mys.Title);
						List<string> avail = RollRelicChoicesInternal(run, 1);
						if (avail.Count > 0 && FindRelicById(avail[0]) is { } rel)
						{
							ApplyRelicInternal(run, rel);
							msg = $"顶着电弧破拆卡匣（-1400 LP）：获得遗物【{rel.Name}】与 +{dp} DP！";
						}
						else
						{
							int card = PickRewardCardCode(run.Seed + 77);
							AddCardToRunDeckInternal(run, card);
							msg = $"破拆卡匣（-1400 LP）：获得「{ResolveCardName(card)}」与 +{dp} DP！";
						}
					}
					else if (isC)
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 1600);
						msg = $"利用残余电弧充能护盾，基本分恢复至 {run.CurrentLp}/{run.MaxLp}。";
					}
					else
					{
						int dp = (int)MathF.Round(165 * dpMult);
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 3, 0, CardShopRarity.R, mys.Title);
						msg = $"稳妥拾取散落星辉币，入账 +{dp} DP。";
					}
					break;
			}

			CompletePendingNodeInternal(run);
			_lastStatusMessage = msg;
			AppendRunLog(run, msg);
			SaveStateSafe();
			return new DungeonActionOutcome(true, msg, BuildSnapshotInternal());
		}
	}

	public DungeonLaunchDuelDescriptor? GetPendingLaunchForNode(string nodeId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive)
				return null;
			DungeonNodeState? node = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, nodeId, StringComparison.Ordinal));
			if (node is null)
				return null;
			return BuildLaunchDescriptorInternal(run, node);
		}
	}

	public DungeonActionOutcome RecordDuelResult(string nodeId, bool playerWon, int remainingPlayerLp, int turns)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive)
				return new DungeonActionOutcome(false, "当前没有进行中的迷宫远征。", BuildSnapshotInternal());

			string resolvedId = !string.IsNullOrWhiteSpace(nodeId) ? nodeId : run.ActiveDuelNodeId;
			DungeonNodeState? node = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, resolvedId, StringComparison.Ordinal));
			if (node is null)
				return new DungeonActionOutcome(false, "未找到对应的迷宫决斗节点。", BuildSnapshotInternal());

			run.ActiveDuelNodeId = "";
			if (!playerWon)
			{
				run.IsActive = false;
				run.IsFailed = true;
				run.CurrentLp = 0;
				int reached = Math.Max(1, node.Floor + 1);
				if (reached > _save.BestFloorReached)
					_save.BestFloorReached = reached;

				int consolation = 60 + run.BattlesWon * 25;
				run.EarnedDp += consolation;
				_cardShop.GrantStorytellerReward(consolation, 4, 0, CardShopRarity.R, $"迷宫塔第 {reached} 层探索结算");
				_lastStatusMessage = $"迷宫远征止步于第 {reached} 层【{node.Title}】（{Math.Max(1, turns)} 回合），获得探索补贴 +{consolation} DP。";
				AppendRunLog(run, _lastStatusMessage);
				SaveStateSafe();
				return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
			}

			node.Cleared = true;
			run.CurrentNodeId = node.NodeId;
			run.CurrentFloor = node.Floor;
			run.BattlesWon++;
			int floorNum = node.Floor + 1;
			if (floorNum > _save.BestFloorReached)
				_save.BestFloorReached = floorNum;

			int postWinHeal = ComputeTotalPostWinHeal(run);
			int carryLp = remainingPlayerLp > 0 ? Math.Clamp(remainingPlayerLp, 500, run.MaxLp) : Math.Max(500, run.CurrentLp);
			if (postWinHeal > 0)
				carryLp = Math.Min(run.MaxLp, carryLp + postWinHeal);
			run.CurrentLp = carryLp;

			float dpMult = ComputeTotalDpMultiplier(run);
			int baseDp = node.Kind switch
			{
				DungeonNodeKind.BossDuel => 650,
				DungeonNodeKind.EliteDuel => 230,
				_ => 105 + node.Floor * 14,
			};
			int dpGain = (int)MathF.Round(baseDp * dpMult);
			int repGain = node.Kind switch
			{
				DungeonNodeKind.BossDuel => 45,
				DungeonNodeKind.EliteDuel => 18,
				_ => 6,
			};
			int bonusCard = node.Kind == DungeonNodeKind.BossDuel
				? OriginalEgoArchetypePack.EgoAceDragonCode
				: (node.Kind == DungeonNodeKind.EliteDuel ? 90000207 : 0);
			CardShopRarity bonusRarity = node.Kind == DungeonNodeKind.BossDuel ? CardShopRarity.SER : CardShopRarity.UR;

			run.EarnedDp += dpGain;
			_cardShop.GrantStorytellerReward(dpGain, repGain, bonusCard, bonusRarity, $"迷宫塔第 {floorNum} 层·{node.Title}");

			bool resonance = node.Kind is DungeonNodeKind.EliteDuel or DungeonNodeKind.BossDuel;

			if (node.Kind == DungeonNodeKind.BossDuel)
			{
				run.IsActive = false;
				run.IsCompleted = true;
				_save.TotalClears++;
				_lastStatusMessage = $"登顶第 {TotalFloors} 层星轨塔顶！击败塔主「{node.OpponentName}」，斩获 +{dpGain} DP、口碑 +{repGain} 与 [SER]「Ego·终焉箱庭龙」×1！";
				AppendRunLog(run, _lastStatusMessage);
			}
			else
			{
				string healNote = postWinHeal > 0 ? $"（遗物回复 +{postWinHeal} LP）" : "";
				if (node.Kind == DungeonNodeKind.EliteDuel)
				{
					List<string> opts = RollRelicChoicesInternal(run, 3);
					if (opts.Count > 0)
					{
						run.PendingEventKind = "treasure";
						run.PendingEventNodeId = node.NodeId;
						run.PendingRelicOptions = opts;
					}
				}
				_lastStatusMessage = $"突破第 {floorNum} 层【{node.Title}】！获得 +{dpGain} DP，剩余 LP {run.CurrentLp}{healNote}。";
				AppendRunLog(run, _lastStatusMessage);
			}

			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), TriggeredSpiritResonance: resonance);
		}
	}

	public DungeonActionOutcome AbandonActiveRun()
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not null)
			{
				_save.ActiveRun.IsActive = false;
				_save.ActiveRun.IsFailed = true;
				_save.ActiveRun.PendingEventKind = "";
			}
			_lastStatusMessage = "已撤离当前星轨迷宫远征，可随时展开新的卷轴路线。";
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	private DungeonRelicDef? FindRelicById(string id) =>
		_relics.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal))
		?? s_fallbackRelics.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal));

	private void ApplyRelicInternal(RoguelikeDungeonRun run, DungeonRelicDef relic)
	{
		if (!run.RelicIds.Contains(relic.Id, StringComparer.Ordinal))
			run.RelicIds.Add(relic.Id);

		if (relic.MaxLpBonus > 0)
		{
			run.MaxLp += relic.MaxLpBonus;
			run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + relic.MaxLpBonus);
		}
		if (relic.StartHandBonus > 0)
		{
			run.StartHandBonus += relic.StartHandBonus;
		}
	}

	private int ComputeTotalPostWinHeal(RoguelikeDungeonRun run)
	{
		int total = 0;
		foreach (string id in run.RelicIds)
		{
			if (FindRelicById(id) is { PostWinHeal: > 0 } r)
				total += r.PostWinHeal;
			else if (string.Equals(id, "aegis_core", StringComparison.Ordinal))
				total += 1200;
		}
		return total;
	}

	private float ComputeTotalDpMultiplier(RoguelikeDungeonRun run)
	{
		float mult = 1.0f;
		foreach (string id in run.RelicIds)
		{
			if (FindRelicById(id) is { DpBonusMultiplier: > 0f } r)
				mult += r.DpBonusMultiplier;
			else if (string.Equals(id, "bounty_seal", StringComparison.Ordinal))
				mult += 0.35f;
		}
		return mult;
	}

	private static int ComputeMerchantPurgeCost(RoguelikeDungeonRun run) =>
		75 + run.PurgesUsed * 25;

	private void RollMerchantInventoryInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		var rng = new Random(run.Seed ^ (node.Floor * 48611 + node.Column * 9973));
		run.PendingMerchantCards.Clear();
		run.PendingMerchantRelics.Clear();

		int[] curatedPool =
		[
			90000201, 90000202, 90000203, 90000204, 90000205, 90000206, 90000207, 90000208,
			90000209, 90000210, 90000211, 90000212, 90000213, 90000214, 90000215,
			90000101, 90000102, 90000103, 90000104, 90000105, 90000106, 90000107, 90000108,
		];
		var repoCards = _namedCards.GetAllCards()
			.Where(static c => (c.Type & 0x4000) == 0 && !string.IsNullOrWhiteSpace(c.Name))
			.Select(static c => c.Id)
			.ToList();
		IReadOnlyList<int> sourcePool = repoCards.Count >= 6 ? repoCards : curatedPool;

		var usedCodes = new HashSet<int>();
		int saleIndex = rng.Next(4);
		for (int i = 0; i < 4; i++)
		{
			int picked = sourcePool[rng.Next(sourcePool.Count)];
			for (int tries = 0; tries < 8 && !usedCodes.Add(picked); tries++)
				picked = sourcePool[rng.Next(sourcePool.Count)];

			bool isAce = _namedCards.TryGetCard(picked, out NamedCard? nc) && nc is not null && (nc.IsExtraCard() || nc.Attack >= 2400 || nc.Level >= 7);
			int basePrice = isAce ? rng.Next(135, 195) : rng.Next(65, 118);
			bool onSale = i == saleIndex;
			if (onSale)
				basePrice = Math.Max(35, (int)MathF.Round(basePrice * 0.65f / 5f) * 5);
			else
				basePrice = (int)MathF.Round(basePrice / 5f) * 5;

			run.PendingMerchantCards.Add(new DungeonMerchantCardItemState
			{
				OfferIndex = i,
				CardCode = picked,
				PriceDp = basePrice,
				IsOnSale = onSale,
				Sold = false,
			});
		}

		List<string> relPicks = RollRelicChoicesInternal(run, 2);
		foreach (string rid in relPicks)
		{
			if (FindRelicById(rid) is { } def)
			{
				run.PendingMerchantRelics.Add(new DungeonMerchantRelicItemState
				{
					RelicId = def.Id,
					PriceDp = Math.Max(90, def.Price),
					Sold = false,
				});
			}
		}
	}

	private int PickRewardCardCode(int seedVal)
	{
		int[] egoHighlights = [90000206, 90000207, 90000208, 90000209, 90000210, 90000212, 90000215];
		var rng = new Random(seedVal);
		int preferred = egoHighlights[rng.Next(egoHighlights.Length)];
		if (_namedCards.TryGetCard(preferred, out _))
			return preferred;
		var all = _namedCards.GetAllCards().Where(static c => (c.Type & 0x4000) == 0).ToList();
		return all.Count > 0 ? all[rng.Next(all.Count)].Id : preferred;
	}

	private void AddCardToRunDeckInternal(RoguelikeDungeonRun run, int cardCode)
	{
		bool isExtra = _namedCards.TryGetCard(cardCode, out NamedCard? nc) && nc is not null && nc.IsExtraCard();
		if (isExtra)
			run.RunExtraDeck.Add(cardCode);
		else
			run.RunMainDeck.Add(cardCode);
	}

	private void CompletePendingNodeInternal(RoguelikeDungeonRun run)
	{
		DungeonNodeState? node = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, run.PendingEventNodeId, StringComparison.Ordinal));
		if (node is not null)
		{
			node.Cleared = true;
			int floorNum = node.Floor + 1;
			if (floorNum > _save.BestFloorReached)
				_save.BestFloorReached = floorNum;
		}
		run.PendingEventKind = "";
		run.PendingEventNodeId = "";
		run.PendingRelicOptions.Clear();
		run.PendingMysteryId = "";
		run.PendingMerchantCards.Clear();
		run.PendingMerchantRelics.Clear();
		run.MerchantPurgeUsed = false;
	}

	private List<string> RollRelicChoicesInternal(RoguelikeDungeonRun run, int count)
	{
		var unowned = _relics
			.Where(r => !run.RelicIds.Contains(r.Id, StringComparer.Ordinal))
			.Select(static r => r.Id)
			.ToList();
		if (unowned.Count <= count)
			return unowned;

		var rng = new Random(run.Seed ^ (Math.Max(0, run.CurrentFloor) * 31337 + run.RelicIds.Count * 97));
		var picks = new List<string>(count);
		while (picks.Count < count && unowned.Count > 0)
		{
			int idx = rng.Next(unowned.Count);
			picks.Add(unowned[idx]);
			unowned.RemoveAt(idx);
		}
		return picks;
	}

	private DungeonLaunchDuelDescriptor BuildLaunchDescriptorInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		var inlineDeck = new YdkDeckData(
			$"{run.SourceDeckName} [迷宫 F{node.Floor + 1}]",
			[.. run.RunMainDeck],
			[.. run.RunExtraDeck],
			[.. run.RunSideDeck],
			[]);
		int startHand = Math.Clamp(5 + run.StartHandBonus, 5, 8);
		return new DungeonLaunchDuelDescriptor(
			NodeId: node.NodeId,
			Floor: node.Floor,
			Kind: node.Kind,
			OpponentName: node.OpponentName,
			BotDeckId: node.BotDeckId,
			StartLp: Math.Clamp(run.CurrentLp, 500, 32000),
			StartHand: startHand,
			InlineDeck: inlineDeck);
	}

	private static bool IsNodeReachableInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		if (!run.IsActive || run.IsCompleted || run.IsFailed || !string.IsNullOrEmpty(run.PendingEventKind))
			return false;
		if (node.Cleared)
			return false;

		if (string.IsNullOrEmpty(run.CurrentNodeId))
			return node.Floor == 0;

		DungeonNodeState? cur = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, run.CurrentNodeId, StringComparison.Ordinal));
		if (cur is null || !cur.Cleared)
			return false;

		return cur.NextNodeIds.Contains(node.NodeId, StringComparer.Ordinal);
	}

	/// <summary>
	/// Generates a 15-floor × 6-column planar non-crossing Slay-the-Spire-style ascending DAG:
	/// <list type="bullet">
	///   <item>Floor 0: 3–4 starting <see cref="DungeonNodeKind.NormalDuel"/> entry nodes;</item>
	///   <item>Floor 7 (8th floor): synchronized <see cref="DungeonNodeKind.Treasure"/> chest floor;</item>
	///   <item>Floor 13 (14th floor): synchronized <see cref="DungeonNodeKind.RestSite"/> campfire floor;</item>
	///   <item>Floor 14 (15th floor): single central <see cref="DungeonNodeKind.BossDuel"/> crowning the top of the scroll;</item>
	///   <item>Guaranteed <see cref="DungeonNodeKind.Merchant"/> nodes + organic per-node X/Y jitter with zero crossing edges.</item>
	/// </list>
	/// </summary>
	private List<DungeonNodeState> GenerateBranchingMap(Random rng)
	{
		int normalFloors = TotalFloors - 1; // Floors 0..13
		bool[,] active = new bool[normalFloors, ColumnsPerFloor];
		var edges = new HashSet<(int Floor, int FromCol, int ToCol)>();

		// Pick 4 spread starting columns on Floor 0 (or 5 walkers merging across 6 columns)
		int[] startCols = rng.Next(2) == 0 ? [0, 2, 3, 5] : [1, 2, 4, 5];
		int walkerCount = 6;
		for (int w = 0; w < walkerCount; w++)
		{
			int col = w < startCols.Length ? startCols[w] : startCols[rng.Next(startCols.Length)];
			active[0, col] = true;

			for (int f = 0; f < normalFloors - 1; f++)
			{
				var candidates = new List<int>(3);
				for (int dc = -1; dc <= 1; dc++)
				{
					int nc = col + dc;
					if (nc < 0 || nc >= ColumnsPerFloor)
						continue;
					// Planar non-crossing constraint: forbid (col -> nc) if an opposite diagonal crosses it!
					if (dc == 1 && edges.Contains((f, col + 1, col)))
						continue;
					if (dc == -1 && edges.Contains((f, col - 1, col)))
						continue;
					candidates.Add(nc);
				}

				int nextCol = candidates.Count > 0 ? candidates[rng.Next(candidates.Count)] : col;
				edges.Add((f, col, nextCol));
				active[f + 1, nextCol] = true;
				col = nextCol;
			}
		}

		// Double-check non-crossing helper for extra tactical branch opportunities
		for (int f = 0; f < normalFloors - 1; f++)
		{
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				if (!active[f, c]) continue;
				if (rng.Next(100) >= 34) continue;

				int dc = rng.Next(2) == 0 ? -1 : 1;
				int nc = c + dc;
				if (nc < 0 || nc >= ColumnsPerFloor || !active[f + 1, nc])
					continue;
				if (dc == 1 && edges.Contains((f, c + 1, c)))
					continue;
				if (dc == -1 && edges.Contains((f, c - 1, c)))
					continue;
				edges.Add((f, c, nc));
			}
		}

		var normalEnemies = _enemies.Where(static e => e.Tier.Equals("normal", StringComparison.OrdinalIgnoreCase)).ToList();
		var eliteEnemies = _enemies.Where(static e => e.Tier.Equals("elite", StringComparison.OrdinalIgnoreCase)).ToList();
		var bossEnemies = _enemies.Where(static e => e.Tier.Equals("boss", StringComparison.OrdinalIgnoreCase)).ToList();
		if (normalEnemies.Count == 0) normalEnemies = s_fallbackEnemies.Where(static e => e.Tier == "normal").ToList();
		if (eliteEnemies.Count == 0) eliteEnemies = s_fallbackEnemies.Where(static e => e.Tier == "elite").ToList();
		if (bossEnemies.Count == 0) bossEnemies = s_fallbackEnemies.Where(static e => e.Tier == "boss").ToList();

		var grid = new DungeonNodeState?[TotalFloors, ColumnsPerFloor];
		var nodes = new List<DungeonNodeState>(56);
		bool hasEarlyMerchant = false;
		bool hasLateMerchant = false;

		for (int f = 0; f < normalFloors; f++)
		{
			var activeColsOnFloor = new List<int>(ColumnsPerFloor);
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				if (active[f, c])
					activeColsOnFloor.Add(c);
			}

			int forcedMerchantCol = -1;
			if (f == 4 && !hasEarlyMerchant && activeColsOnFloor.Count > 0)
				forcedMerchantCol = activeColsOnFloor[rng.Next(activeColsOnFloor.Count)];
			if (f == 10 && !hasLateMerchant && activeColsOnFloor.Count > 0)
				forcedMerchantCol = activeColsOnFloor[rng.Next(activeColsOnFloor.Count)];

			foreach (int c in activeColsOnFloor)
			{
				DungeonNodeKind kind = c == forcedMerchantCol
					? DungeonNodeKind.Merchant
					: PickNodeKindForFloor(f, c, rng);

				if (kind == DungeonNodeKind.Merchant)
				{
					if (f <= 6) hasEarlyMerchant = true;
					else hasLateMerchant = true;
				}

				string opp = "";
				string deck = "";
				string title = FormatNodeTitle(kind);
				if (kind == DungeonNodeKind.NormalDuel)
				{
					EraDungeonEnemyDef pick = normalEnemies[rng.Next(normalEnemies.Count)];
					opp = pick.Name;
					deck = pick.BotDeckId;
					title = pick.NodeTitle;
				}
				else if (kind == DungeonNodeKind.EliteDuel)
				{
					EraDungeonEnemyDef pick = eliteEnemies[rng.Next(eliteEnemies.Count)];
					opp = pick.Name;
					deck = pick.BotDeckId;
					title = pick.NodeTitle;
				}

				float baseX = 0.11f + (c / (float)(ColumnsPerFloor - 1)) * 0.78f;
				float jitterX = ((float)rng.NextDouble() * 2f - 1f) * 0.034f;
				float jitterY = f == 0 ? 0f : ((float)rng.NextDouble() * 2f - 1f) * 0.17f;

				var node = new DungeonNodeState
				{
					NodeId = $"f{f}_c{c}",
					Floor = f,
					Column = c,
					NormalizedX = Math.Clamp(baseX + jitterX, 0.075f, 0.925f),
					JitterY = jitterY,
					Kind = kind,
					Title = title,
					OpponentName = opp,
					BotDeckId = deck,
				};
				grid[f, c] = node;
				nodes.Add(node);
			}
		}

		// Floor 14: Single Crowning Apex Boss
		EraDungeonEnemyDef bossDef = bossEnemies[rng.Next(bossEnemies.Count)];
		var boss = new DungeonNodeState
		{
			NodeId = $"f{TotalFloors - 1}_c2",
			Floor = TotalFloors - 1,
			Column = 2,
			NormalizedX = 0.50f,
			JitterY = 0f,
			Kind = DungeonNodeKind.BossDuel,
			Title = bossDef.NodeTitle,
			OpponentName = bossDef.Name,
			BotDeckId = bossDef.BotDeckId,
		};
		grid[TotalFloors - 1, 2] = boss;
		nodes.Add(boss);

		// Wire edges for Floors 0..12 -> 1..13
		foreach ((int f, int fromC, int toC) in edges.OrderBy(static e => e.Floor).ThenBy(static e => e.FromCol).ThenBy(static e => e.ToCol))
		{
			DungeonNodeState? src = grid[f, fromC];
			DungeonNodeState? dst = grid[f + 1, toC];
			if (src is not null && dst is not null && !src.NextNodeIds.Contains(dst.NodeId, StringComparer.Ordinal))
				src.NextNodeIds.Add(dst.NodeId);
		}

		// Connect all Floor 13 Pre-Boss Campfires directly into Floor 14 Apex Boss
		for (int c = 0; c < ColumnsPerFloor; c++)
		{
			if (grid[normalFloors - 1, c] is { } preBossNode)
				preBossNode.NextNodeIds.Add(boss.NodeId);
		}

		return nodes;
	}

	private static DungeonNodeKind PickNodeKindForFloor(int floor, int col, Random rng)
	{
		if (floor == 0)
			return DungeonNodeKind.NormalDuel;
		if (floor == TreasureFloorIndex)
			return DungeonNodeKind.Treasure;
		if (floor == PreBossRestFloorIndex)
			return DungeonNodeKind.RestSite;

		int roll = rng.Next(100);
		if (floor >= 3 && floor != PreBossRestFloorIndex - 1 && roll < 17)
			return DungeonNodeKind.EliteDuel;
		if (roll < 52)
			return DungeonNodeKind.NormalDuel;
		if (roll < 74)
			return DungeonNodeKind.MysteryEvent;
		if (floor >= 2 && roll < 87)
			return DungeonNodeKind.Merchant;
		if (floor >= 3 && floor != PreBossRestFloorIndex - 1)
			return DungeonNodeKind.RestSite;

		return (col & 1) == 0 ? DungeonNodeKind.NormalDuel : DungeonNodeKind.MysteryEvent;
	}

	private static void EnsureNodeCoordinatesHydrated(RoguelikeDungeonRun? run)
	{
		if (run is null || run.Nodes.Count == 0)
			return;

		int maxCol = Math.Max(2, run.Nodes.Max(static n => n.Column));
		int maxFloor = Math.Max(1, run.Nodes.Max(static n => n.Floor));
		foreach (DungeonNodeState n in run.Nodes)
		{
			if (n.Kind == DungeonNodeKind.BossDuel || n.Floor == maxFloor)
			{
				n.NormalizedX = 0.50f;
				continue;
			}
			if (n.NormalizedX is <= 0.01f or >= 0.99f || MathF.Abs(n.NormalizedX - 0.5f) < 0.0001f && n.Column != maxCol / 2)
			{
				n.NormalizedX = Math.Clamp(0.12f + (n.Column / (float)Math.Max(1, maxCol)) * 0.76f, 0.08f, 0.92f);
			}
		}
	}

	private static string FormatSeedCode(int seed) =>
		$"STR-{Math.Abs(seed):X6}";

	private static string FormatNodeTitle(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "实战决斗区",
		DungeonNodeKind.EliteDuel => "王牌强敌区",
		DungeonNodeKind.RestSite => "星轨调律舱",
		DungeonNodeKind.Treasure => "共鸣核心秘匣",
		DungeonNodeKind.MysteryEvent => "次元相位异象",
		DungeonNodeKind.Merchant => "星轨巡游牌商",
		DungeonNodeKind.BossDuel => "星轨天穹王座",
		_ => "星轨扇区",
	};

	private static string FormatNodeGlyph(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "战",
		DungeonNodeKind.EliteDuel => "王",
		DungeonNodeKind.RestSite => "调",
		DungeonNodeKind.Treasure => "匣",
		DungeonNodeKind.MysteryEvent => "异",
		DungeonNodeKind.Merchant => "商",
		DungeonNodeKind.BossDuel => "枢",
		_ => "·",
	};

	private static string FormatNodeAccent(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "#38BDF8",
		DungeonNodeKind.EliteDuel => "#F43F5E",
		DungeonNodeKind.RestSite => "#10B981",
		DungeonNodeKind.Treasure => "#F59E0B",
		DungeonNodeKind.MysteryEvent => "#C084FC",
		DungeonNodeKind.Merchant => "#A3E635",
		DungeonNodeKind.BossDuel => "#FBBF24",
		_ => "#64748B",
	};

	private static List<int> BuildFallbackRunDeck()
	{
		var deck = new List<int>(24);
		int[] core = [90000201, 90000202, 90000203, 90000204, 90000205, 90000206, 90000207, 90000208, 90000209, 90000210, 90000211, 90000212];
		for (int i = 0; i < 2; i++)
			deck.AddRange(core);
		return deck;
	}

	private string ResolveCardName(int code) =>
		_namedCards.TryGetCard(code, out NamedCard? nc) && nc is not null && !string.IsNullOrWhiteSpace(nc.Name)
			? nc.Name
			: $"卡牌 #{code}";

	private DungeonDeckCardSummary BuildCardSummary(int code, int qty, bool forceExtra = false)
	{
		_namedCards.TryGetCard(code, out NamedCard? nc);
		string name = nc is not null && !string.IsNullOrWhiteSpace(nc.Name) ? nc.Name : $"卡牌 #{code}";
		return new DungeonDeckCardSummary(
			CardCode: code,
			CardName: name,
			Quantity: qty,
			CardType: nc?.Type ?? 0x21,
			Attribute: nc?.Attribute ?? 0x10,
			Level: nc?.Level ?? 4,
			Attack: nc?.Attack ?? 1500,
			Defense: nc?.Defense ?? 1200,
			IsExtra: forceExtra || (nc?.IsExtraCard() ?? false));
	}

	private static void AppendRunLog(RoguelikeDungeonRun run, string entry)
	{
		run.RunLog.Insert(0, entry);
		if (run.RunLog.Count > 20)
			run.RunLog.RemoveAt(run.RunLog.Count - 1);
	}

	private DungeonRunSnapshot BuildSnapshotInternal()
	{
		(int walletCoins, _, _) = _cardShop.GetEconomySummary();
		RoguelikeDungeonRun? run = _save.ActiveRun;
		if (run is null)
		{
			return new DungeonRunSnapshot(
				HasActiveRun: false,
				IsCompleted: false,
				IsFailed: false,
				TotalRunsStarted: _save.TotalRunsStarted,
				TotalClears: _save.TotalClears,
				BestFloorReached: _save.BestFloorReached,
				CurrentFloor: 0,
				TotalFloors: TotalFloors,
				CurrentLp: 8000,
				MaxLp: 8000,
				StartHand: 5,
				EarnedDp: 0,
				BattlesWon: 0,
				SourceDeckName: "未出发",
				MainDeckCount: 0,
				ExtraDeckCount: 0,
				OwnedRelics: [],
				Nodes: [],
				PendingEventKind: "",
				PendingEventNodeId: "",
				PendingRelicChoices: [],
				PendingMystery: null,
				PurgeableDeckCards: [],
				RunLog: [],
				LastStatusMessage: _lastStatusMessage,
				WalletCoins: walletCoins,
				SeedCode: "",
				ElapsedSeconds: 0,
				AllRunDeckCards: [],
				PendingMerchantCards: [],
				PendingMerchantRelics: [],
				MerchantPurgeCost: 75,
				MerchantPurgeUsed: false);
		}

		EnsureNodeCoordinatesHydrated(run);
		int actualMaxFloor = run.Nodes.Count > 0
			? Math.Max(2, run.Nodes.Max(static n => n.Floor) + 1)
			: TotalFloors;

		var ownedRelics = run.RelicIds
			.Select(FindRelicById)
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		var pendingRelics = run.PendingRelicOptions
			.Select(FindRelicById)
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		DungeonMysteryDef? pendingMys = !string.IsNullOrEmpty(run.PendingMysteryId)
			? (_mysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal))
			   ?? s_fallbackMysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal)))
			: null;

		var nodeSnaps = run.Nodes.Select(n => new DungeonNodeSnapshot(
			NodeId: n.NodeId,
			Floor: n.Floor,
			Column: n.Column,
			Kind: n.Kind,
			KindGlyph: FormatNodeGlyph(n.Kind),
			Title: n.Title,
			OpponentName: n.OpponentName,
			AccentHex: FormatNodeAccent(n.Kind),
			Cleared: n.Cleared,
			IsCurrent: string.Equals(n.NodeId, run.CurrentNodeId, StringComparison.Ordinal),
			IsReachable: IsNodeReachableInternal(run, n),
			NextNodeIds: [.. n.NextNodeIds],
			NormalizedX: n.NormalizedX,
			JitterY: n.JitterY)).ToList();

		var purgeCards = run.RunMainDeck
			.GroupBy(static c => c)
			.Select(g => BuildCardSummary(g.Key, g.Count(), forceExtra: false))
			.OrderByDescending(static c => c.Attack)
			.ThenBy(static c => c.CardCode)
			.ToList();

		var allDeckCards = new List<DungeonDeckCardSummary>(purgeCards.Count + 8);
		allDeckCards.AddRange(purgeCards);
		allDeckCards.AddRange(run.RunExtraDeck
			.GroupBy(static c => c)
			.Select(g => BuildCardSummary(g.Key, g.Count(), forceExtra: true))
			.OrderByDescending(static c => c.Attack)
			.ThenBy(static c => c.CardCode));

		var merchantCards = run.PendingMerchantCards.Select(item =>
		{
			_namedCards.TryGetCard(item.CardCode, out NamedCard? nc);
			return new DungeonMerchantCardOffer(
				OfferIndex: item.OfferIndex,
				CardCode: item.CardCode,
				CardName: ResolveCardName(item.CardCode),
				CardType: nc?.Type ?? 0x21,
				Attribute: nc?.Attribute ?? 0x10,
				Level: nc?.Level ?? 4,
				Attack: nc?.Attack ?? 1600,
				Defense: nc?.Defense ?? 1200,
				IsExtra: nc?.IsExtraCard() ?? false,
				PriceDp: item.PriceDp,
				IsOnSale: item.IsOnSale,
				Sold: item.Sold);
		}).ToList();

		var merchantRelics = run.PendingMerchantRelics
			.Select(item => FindRelicById(item.RelicId) is { } rel
				? new DungeonMerchantRelicOffer(item.RelicId, rel, item.PriceDp, item.Sold)
				: null)
			.Where(static x => x is not null)
			.Cast<DungeonMerchantRelicOffer>()
			.ToList();

		int elapsed = run.StartedAtUnixSeconds > 0
			? (int)Math.Clamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - run.StartedAtUnixSeconds, 0, 359999)
			: 0;

		return new DungeonRunSnapshot(
			HasActiveRun: run.IsActive,
			IsCompleted: run.IsCompleted,
			IsFailed: run.IsFailed,
			TotalRunsStarted: _save.TotalRunsStarted,
			TotalClears: _save.TotalClears,
			BestFloorReached: _save.BestFloorReached,
			CurrentFloor: Math.Max(0, run.CurrentFloor + 1),
			TotalFloors: actualMaxFloor,
			CurrentLp: run.CurrentLp,
			MaxLp: run.MaxLp,
			StartHand: Math.Clamp(5 + run.StartHandBonus, 5, 8),
			EarnedDp: run.EarnedDp,
			BattlesWon: run.BattlesWon,
			SourceDeckName: run.SourceDeckName,
			MainDeckCount: run.RunMainDeck.Count,
			ExtraDeckCount: run.RunExtraDeck.Count,
			OwnedRelics: ownedRelics,
			Nodes: nodeSnaps,
			PendingEventKind: run.PendingEventKind,
			PendingEventNodeId: run.PendingEventNodeId,
			PendingRelicChoices: pendingRelics,
			PendingMystery: pendingMys,
			PurgeableDeckCards: purgeCards,
			RunLog: [.. run.RunLog],
			LastStatusMessage: _lastStatusMessage,
			WalletCoins: walletCoins,
			SeedCode: FormatSeedCode(run.Seed),
			ElapsedSeconds: elapsed,
			AllRunDeckCards: allDeckCards,
			PendingMerchantCards: merchantCards,
			PendingMerchantRelics: merchantRelics,
			MerchantPurgeCost: ComputeMerchantPurgeCost(run),
			MerchantPurgeUsed: run.MerchantPurgeUsed);
	}

	private void LoadStateSafe()
	{
		try
		{
			if (!File.Exists(_saveFilePath))
				return;
			string json = File.ReadAllText(_saveFilePath);
			RoguelikeDungeonSaveData? loaded = JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions);
			if (loaded is not null)
			{
				_save = loaded;
				EnsureNodeCoordinatesHydrated(_save.ActiveRun);
			}
		}
		catch
		{
			_save = new RoguelikeDungeonSaveData();
		}
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			File.WriteAllText(_saveFilePath, JsonSerializer.Serialize(_save, s_jsonOptions));
		}
		catch
		{
		}
	}
}
