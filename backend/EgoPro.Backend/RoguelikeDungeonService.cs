using System.Text.Json;
using System.Text.Json.Serialization;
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
}

public sealed record DungeonRelicDef(
	string Id,
	string Name,
	string ShortTag,
	string Description,
	string AccentHex);

public sealed record DungeonMysteryDef(
	string Id,
	string Title,
	string Body,
	string OptionALabel,
	string OptionADesc,
	string OptionBLabel,
	string OptionBDesc);

public sealed class DungeonNodeState
{
	public string NodeId { get; set; } = "";
	public int Floor { get; set; }
	public int Column { get; set; }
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
	public string SourceDeckId { get; set; } = "builtin:ego_resonance";
	public string SourceDeckName { get; set; } = "Ego · 自我共鸣";
	public List<int> RunMainDeck { get; set; } = [];
	public List<int> RunExtraDeck { get; set; } = [];
	public List<int> RunSideDeck { get; set; } = [];
	public List<string> RelicIds { get; set; } = [];
	public List<DungeonNodeState> Nodes { get; set; } = [];
	public string PendingEventKind { get; set; } = ""; // "" | "rest" | "treasure" | "mystery"
	public string PendingEventNodeId { get; set; } = "";
	public List<string> PendingRelicOptions { get; set; } = [];
	public string PendingMysteryId { get; set; } = "";
	public List<string> RunLog { get; set; } = [];
}

public sealed class RoguelikeDungeonSaveData
{
	public int SchemaVersion { get; set; } = 1;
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
	IReadOnlyList<string> NextNodeIds);

public sealed record DungeonDeckCardSummary(
	int CardCode,
	string CardName,
	int Quantity);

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
	string LastStatusMessage);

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
/// Pure C# 14 / .NET 10 Roguelike Branching Dungeon Duel Tower (inspired by eraOCG2's <c>分岐ダンジョン.ERH</c>
/// + Slay-the-Spire DAG routing; zero Godot dependencies, zero copyrighted content):
/// <list type="bullet">
///   <item>10-floor × 3-column connected branching DAG (Entry → Battles/Elites/Rest/Treasure/Mystery → Citadel Boss);</item>
///   <item>Persistent cloned Run Deck with in-run card purging &amp; relic card injections;</item>
///   <item>Carry-over LP &amp; Relic modifiers passed straight into real <c>YGOProSharp</c> duels via <see cref="StartDuelRequest.InlinePlayerDeck"/>.</item>
/// </list>
/// </summary>
public sealed class RoguelikeDungeonService
{
	public const int TotalFloors = 10;
	public const int ColumnsPerFloor = 3;
	public const int MinRunMainDeckSize = 15;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly IReadOnlyList<DungeonRelicDef> s_relics =
	[
		new("starlight_chalice", "星辉圣杯", "+1500 LP", "最大 LP 与当前 LP 立即 +1500。", "#4ADEB8"),
		new("tactician_lens", "战术星镜", "起手+1", "迷宫每场决斗起手手牌数量 +1。", "#38E1FF"),
		new("aegis_core", "星盾核心", "胜后回血", "每赢下一场迷宫决斗后自动回复 +1200 LP。", "#60A5FA"),
		new("ego_prism", "Ego 共鸣棱镜", "增援王牌", "立即将「Ego·终焉箱庭龙」与「Ego·箱庭展开」编入本次远征卡组。", "#E6C682"),
		new("bounty_seal", "星轨赏金印", "DP +35%", "立即获得 +120 DP，且后续迷宫赏金提高 35%。", "#FBBF24"),
		new("revival_circuit", "苏生回路芯片", "回血+苏生", "立即回复 +2000 LP，并将「Ego·星辉苏生回路」编入远征卡组。", "#E68BB8"),
	];

	private static readonly IReadOnlyList<DungeonMysteryDef> s_mysteries =
	[
		new(
			"mys_prism_altar",
			"星辉棱镜祭坛",
			"一座悬浮在迷宫中层的棱镜祭坛正发出低沉共鸣。投入部分基本分，似乎能唤醒沉睡其中的星轨遗物。",
			"献祭 1000 LP · 换取遗物与 +120 DP", "失去 1000 LP，随机获得 1 件未持有遗物与 +120 DP",
			"静心调息 · 回复 +900 LP", "安全绕过祭坛，恢复 900 点基本分"),
		new(
			"mys_vagrant_smith",
			"巡游牌匠的秘密摊位",
			"一位神秘的星辉牌匠正在塔内打磨原画卡面，愿意为你强化远征卡组，或直接赠送一笔补给星币。",
			"编入 Ego 强化单卡 ×2", "将「Ego·次元仲裁官」与「Ego·规则仲裁」加入远征卡组",
			"领取 +150 DP 远征补给", "稳妥收入 150 星辉币，不改变卡组厚度"),
		new(
			"mys_echo_fountain",
			"星轨共鸣泉眼",
			"澄澈的光柱自塔底直贯穹顶。你可以立刻汲取泉水疗伤，或者拓宽自身的基本分上限。",
			"汲取泉水 · 回复 +2200 LP", "立即恢复 2200 点基本分",
			"拓宽容器 · 上限与当前 LP +1000", "最大 LP 永久 +1000 并同步回复 1000 LP"),
		new(
			"mys_high_roller",
			"雾镜高额对赌桌",
			"全息幻影在雾镜牌桌前递出一张高风险契约：承受一次星轨反噬，换取丰厚赏金与强力抽滤卡。",
			"签下契约 · -1400 LP 换 +240 DP 与「Ego·箱庭展开」", "高风险高回报，立刻强化经济与过牌",
			"谢绝赌约 · 回复 +500 LP", "平稳前行，微幅回复状态"),
	];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly INamedCardRepository _namedCards;
	private readonly PlayerCardShopService _cardShop;
	private RoguelikeDungeonSaveData _save = new();
	private string _lastStatusMessage = "欢迎来到「星轨分支迷宫塔」：携带卡组逐层挑战 10 层分支迷宫，基本分与遗物跨战继承！";

	public RoguelikeDungeonService(
		string saveFilePath,
		INamedCardRepository namedCards,
		PlayerCardShopService cardShop)
	{
		_saveFilePath = saveFilePath;
		_namedCards = namedCards;
		_cardShop = cardShop;
		LoadStateSafe();
	}

	public static IReadOnlyList<DungeonRelicDef> AllRelics => s_relics;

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
			_lastStatusMessage = _save.ActiveRun is { IsActive: true }
				? $"已恢复星轨迷宫塔远征进度（第 {Math.Max(1, _save.ActiveRun.CurrentFloor + 1)} 层 · LP {_save.ActiveRun.CurrentLp}）。"
				: "已同步迷宫塔档案，可随时开启新一轮爬塔。";
			SaveStateSafe();
		}
	}

	public void ResetForNewGame()
	{
		lock (_sync)
		{
			_save = new RoguelikeDungeonSaveData();
			_lastStatusMessage = "欢迎来到「星轨分支迷宫塔」：携带卡组逐层挑战 10 层分支迷宫，基本分与遗物跨战继承！";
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
			int seed = explicitSeed ?? Random.Shared.Next(10000, 999999);
			var rng = new Random(seed);
			List<DungeonNodeState> nodes = GenerateBranchingMap(rng);

			List<int> mainCopy = sourceDeck.Main.Count > 0 ? [.. sourceDeck.Main] : BuildFallbackRunDeck();
			List<int> extraCopy = [.. sourceDeck.Extra];
			List<int> sideCopy = [.. sourceDeck.Side];

			var run = new RoguelikeDungeonRun
			{
				RunId = $"tower_{seed}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
				Seed = seed,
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
				SourceDeckId = string.IsNullOrWhiteSpace(sourceDeckId) ? "builtin:ego_resonance" : sourceDeckId,
				SourceDeckName = string.IsNullOrWhiteSpace(sourceDeck.Name) ? "远征卡组" : sourceDeck.Name,
				RunMainDeck = mainCopy,
				RunExtraDeck = extraCopy,
				RunSideDeck = sideCopy,
				RelicIds = [],
				Nodes = nodes,
				RunLog = [$"✦ 开启第 {_save.TotalRunsStarted + 1} 次星轨迷宫远征（种子 #{seed}，卡组「{(string.IsNullOrWhiteSpace(sourceDeck.Name) ? "远征卡组" : sourceDeck.Name)}」共 {mainCopy.Count} 张）。"],
			};

			_save.TotalRunsStarted++;
			_save.ActiveRun = run;
			_lastStatusMessage = "迷宫塔远征已开启！请选择第 1 层任意入口节点出发。";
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
				return new DungeonActionOutcome(false, "请先开启一次新的迷宫远征。", BuildSnapshotInternal());

			if (!string.IsNullOrEmpty(run.PendingEventKind))
				return new DungeonActionOutcome(false, "请先完成当前节点的休整/遗物/奇遇抉择！", BuildSnapshotInternal());

			DungeonNodeState? target = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, nodeId, StringComparison.Ordinal));
			if (target is null)
				return new DungeonActionOutcome(false, $"未找到迷宫节点：{nodeId}", BuildSnapshotInternal());

			if (!IsNodeReachableInternal(run, target))
				return new DungeonActionOutcome(false, "该节点尚未连通，请选择当前发光的可达下一层节点。", BuildSnapshotInternal());

			switch (target.Kind)
			{
				case DungeonNodeKind.NormalDuel:
				case DungeonNodeKind.EliteDuel:
				case DungeonNodeKind.BossDuel:
				{
					run.ActiveDuelNodeId = target.NodeId;
					DungeonLaunchDuelDescriptor launch = BuildLaunchDescriptorInternal(run, target);
					_lastStatusMessage = $"踏入第 {target.Floor + 1} 层【{target.Title}】，迎战「{target.OpponentName}」（当前远征 LP {run.CurrentLp}）！";
					AppendRunLog(run, $"⚔ 第 {target.Floor + 1} 层：迎战「{target.OpponentName}」。");
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), DuelLaunch: launch);
				}

				case DungeonNodeKind.RestSite:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "rest";
					run.PendingEventNodeId = target.NodeId;
					_lastStatusMessage = $"抵达第 {target.Floor + 1} 层【星轨休整营地】：选择回复 +2200 LP 或精简移除 1 张远征卡组卡片。";
					AppendRunLog(run, $"🏕 抵达第 {target.Floor + 1} 层休整营地。");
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
						// Player owns all relics already -> instant rich DP cache!
						target.Cleared = true;
						run.PendingEventKind = "";
						run.PendingEventNodeId = "";
						int bonus = 220;
						run.EarnedDp += bonus;
						_cardShop.GrantStorytellerReward(bonus, 6, 0, CardShopRarity.SR, "迷宫塔星辉宝库");
						_lastStatusMessage = $"已集齐全部遗物！星辉宝库转化为 +{bonus} DP 赏金！";
						AppendRunLog(run, $"🎁 宝库转化赏金 +{bonus} DP。");
					}
					else
					{
						_lastStatusMessage = $"开启第 {target.Floor + 1} 层【星辉遗物密匣】：请从 3 件星轨遗物中任选 1 件！";
						AppendRunLog(run, $"🎁 开启第 {target.Floor + 1} 层遗物密匣。");
					}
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
					DungeonMysteryDef mys = s_mysteries[rng.Next(s_mysteries.Count)];
					run.PendingMysteryId = mys.Id;
					_lastStatusMessage = $"第 {target.Floor + 1} 层奇遇：【{mys.Title}】";
					AppendRunLog(run, $"❓ 触发奇遇「{mys.Title}」。");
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
				return new DungeonActionOutcome(false, "当前没有待处理的休整营地。", BuildSnapshotInternal());

			int before = run.CurrentLp;
			run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 2200);
			int gained = run.CurrentLp - before;
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"🏕 休整完毕：恢复 +{gained} LP（当前 {run.CurrentLp}/{run.MaxLp}）。";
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
				return new DungeonActionOutcome(false, "当前没有待处理的休整营地。", BuildSnapshotInternal());

			if (run.RunMainDeck.Count <= MinRunMainDeckSize)
				return new DungeonActionOutcome(false, $"远征主卡组最少需保留 {MinRunMainDeckSize} 张卡片，无法继续精简。", BuildSnapshotInternal());

			int idx = run.RunMainDeck.IndexOf(cardCode);
			if (idx < 0)
				return new DungeonActionOutcome(false, "远征卡组中未找到该卡片。", BuildSnapshotInternal());

			run.RunMainDeck.RemoveAt(idx);
			string cname = ResolveCardName(cardCode);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"✂ 牌组精简完成：已从本次远征卡组移除「{cname}」×1（当前主卡组 {run.RunMainDeck.Count} 张）。";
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
				return new DungeonActionOutcome(false, "当前没有待领取的遗物密匣。", BuildSnapshotInternal());

			DungeonRelicDef? relic = s_relics.FirstOrDefault(r => string.Equals(r.Id, relicId, StringComparison.Ordinal));
			if (relic is null || !run.PendingRelicOptions.Contains(relic.Id, StringComparer.Ordinal))
				return new DungeonActionOutcome(false, "无效的遗物选项。", BuildSnapshotInternal());

			ApplyRelicInternal(run, relic);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = $"🎁 获得遗物【{relic.Name}】：{relic.Description}";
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
				return new DungeonActionOutcome(false, "当前没有待抉择的迷宫奇遇。", BuildSnapshotInternal());

			DungeonMysteryDef mys = s_mysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal))
				?? s_mysteries[0];
			bool isOptionA = string.Equals(choiceKey, "option_a", StringComparison.OrdinalIgnoreCase);

			string msg;
			switch (mys.Id)
			{
				case "mys_prism_altar":
					if (isOptionA)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1000);
						int dp = 120;
						run.EarnedDp += dp;
						_cardShop.GrantStorytellerReward(dp, 4, 0, CardShopRarity.R, "星辉棱镜祭坛");
						List<string> avail = RollRelicChoicesInternal(run, 1);
						if (avail.Count > 0)
						{
							DungeonRelicDef r = s_relics.First(x => x.Id == avail[0]);
							ApplyRelicInternal(run, r);
							msg = $"✦ 祭坛回应了你的献祭（-1000 LP）：获得遗物【{r.Name}】与 +{dp} DP！";
						}
						else
						{
							msg = $"✦ 祭坛回赠了 +{dp} DP 星辉能量！";
						}
					}
					else
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 900);
						msg = $"✦ 静心调息后恢复了 +900 LP（当前 {run.CurrentLp}/{run.MaxLp}）。";
					}
					break;

				case "mys_vagrant_smith":
					if (isOptionA)
					{
						run.RunMainDeck.Add(90000206); // Ego·次元仲裁官
						run.RunMainDeck.Add(90000210); // Ego·规则仲裁
						msg = "✦ 牌匠将「Ego·次元仲裁官」与「Ego·规则仲裁」编入了本次远征卡组！";
					}
					else
					{
						run.EarnedDp += 150;
						_cardShop.GrantStorytellerReward(150, 3, 0, CardShopRarity.R, "巡游牌匠补给");
						msg = "✦ 领取了巡游牌匠赠予的 +150 DP 远征补给！";
					}
					break;

				case "mys_echo_fountain":
					if (isOptionA)
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 2200);
						msg = $"✦ 汲取星轨泉水，基本分回复至 {run.CurrentLp}/{run.MaxLp}！";
					}
					else
					{
						run.MaxLp += 1000;
						run.CurrentLp += 1000;
						msg = $"✦ 基本分上限拓展至 {run.MaxLp}（当前 LP {run.CurrentLp}）！";
					}
					break;

				default: // mys_high_roller
					if (isOptionA)
					{
						run.CurrentLp = Math.Max(500, run.CurrentLp - 1400);
						run.EarnedDp += 240;
						run.RunMainDeck.Add(90000209); // Ego·箱庭展开
						_cardShop.GrantStorytellerReward(240, 8, 0, CardShopRarity.SR, "雾镜高额对赌");
						msg = "✦ 赌约达成（-1400 LP）：赢得 +240 DP 并将「Ego·箱庭展开」编入远征卡组！";
					}
					else
					{
						run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 500);
						msg = $"✦ 稳妥绕过赌桌，恢复 +500 LP（当前 {run.CurrentLp}/{run.MaxLp}）。";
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

	/// <summary>
	/// Builds the exact <see cref="StartDuelRequest"/> for launching an active dungeon combat node inside YGOProSharp.
	/// </summary>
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

	/// <summary>
	/// Settles a completed real YGOProSharp dungeon duel, carrying over the player's remaining LP,
	/// granting DP/Rep/Relic/Boss rewards, and advancing or concluding the tower run.
	/// </summary>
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
				AppendRunLog(run, $"✖ {_lastStatusMessage}");
				SaveStateSafe();
				return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
			}

			// Victory!
			node.Cleared = true;
			run.CurrentNodeId = node.NodeId;
			run.CurrentFloor = node.Floor;
			run.BattlesWon++;
			int floorNum = node.Floor + 1;
			if (floorNum > _save.BestFloorReached)
				_save.BestFloorReached = floorNum;

			// Carry over remaining LP cleanly (+ Aegis Core relic healing!)
			int carryLp = remainingPlayerLp > 0 ? Math.Clamp(remainingPlayerLp, 500, run.MaxLp) : Math.Max(500, run.CurrentLp);
			bool hasAegis = run.RelicIds.Contains("aegis_core", StringComparer.Ordinal);
			if (hasAegis)
				carryLp = Math.Min(run.MaxLp, carryLp + 1200);
			run.CurrentLp = carryLp;

			float dpMult = run.RelicIds.Contains("bounty_seal", StringComparer.Ordinal) ? 1.35f : 1.0f;
			int baseDp = node.Kind switch
			{
				DungeonNodeKind.BossDuel => 600,
				DungeonNodeKind.EliteDuel => 220,
				_ => 110 + node.Floor * 15,
			};
			int dpGain = (int)MathF.Round(baseDp * dpMult);
			int repGain = node.Kind switch
			{
				DungeonNodeKind.BossDuel => 40,
				DungeonNodeKind.EliteDuel => 16,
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
				_lastStatusMessage = $"🏆 登顶星轨迷宫塔！击败塔主「{node.OpponentName}」，斩获 +{dpGain} DP、口碑 +{repGain} 与 [★SER]「Ego·终焉箱庭龙」×1！";
				AppendRunLog(run, _lastStatusMessage);
			}
			else
			{
				string healNote = hasAegis ? "（星盾核心 +1200 LP）" : "";
				// Elite clears also offer a Relic pick if unowned relics remain!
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
				_lastStatusMessage = $"✦ 突破第 {floorNum} 层【{node.Title}】！获得 +{dpGain} DP，剩余 LP {run.CurrentLp}{healNote}。";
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
			_lastStatusMessage = "已撤离当前星轨迷宫远征，可随时开启新一轮爬塔。";
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	private void ApplyRelicInternal(RoguelikeDungeonRun run, DungeonRelicDef relic)
	{
		if (!run.RelicIds.Contains(relic.Id, StringComparer.Ordinal))
			run.RelicIds.Add(relic.Id);

		switch (relic.Id)
		{
			case "starlight_chalice":
				run.MaxLp += 1500;
				run.CurrentLp += 1500;
				break;
			case "tactician_lens":
				run.StartHandBonus++;
				break;
			case "ego_prism":
				run.RunMainDeck.Add(OriginalEgoArchetypePack.EgoAceDragonCode);
				run.RunMainDeck.Add(90000209);
				break;
			case "bounty_seal":
				run.EarnedDp += 120;
				_cardShop.GrantStorytellerReward(120, 4, 0, CardShopRarity.R, "星轨赏金印启动资金");
				break;
			case "revival_circuit":
				run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + 2000);
				run.RunMainDeck.Add(90000212);
				break;
		}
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
	}

	private List<string> RollRelicChoicesInternal(RoguelikeDungeonRun run, int count)
	{
		var unowned = s_relics
			.Where(r => !run.RelicIds.Contains(r.Id, StringComparer.Ordinal))
			.Select(static r => r.Id)
			.ToList();
		if (unowned.Count <= count)
			return unowned;

		var rng = new Random(run.Seed ^ (run.CurrentFloor * 31337 + run.RelicIds.Count * 97));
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

	private static List<DungeonNodeState> GenerateBranchingMap(Random rng)
	{
		var nodes = new List<DungeonNodeState>(28);
		string[] normalOpps = ["星轨守卫 · 阿尔法", "街区巡游牌手 · 贝塔", "蓝宿战术试作机", "黑曜先锋斥候", "棱镜塔守备员"];
		string[] eliteOpps = ["塔层精锐 · 星陨骑士", "高阶仲裁构筑体 · 伽马", "黑曜精锐队长 · 影刃"];
		string[] botDecks = ["builtin:vanguard_leon", "builtin:starlight_aria", "builtin:ego_resonance"];

		// Floors 0..8: 3 columns each; Floor 9: 1 central Citadel Boss node
		var byFloor = new DungeonNodeState[TotalFloors][];
		for (int f = 0; f < TotalFloors - 1; f++)
		{
			byFloor[f] = new DungeonNodeState[ColumnsPerFloor];
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				DungeonNodeKind kind = PickNodeKindForFloor(f, c, rng);
				string opp = kind switch
				{
					DungeonNodeKind.EliteDuel => eliteOpps[rng.Next(eliteOpps.Length)],
					DungeonNodeKind.NormalDuel => normalOpps[rng.Next(normalOpps.Length)],
					_ => "",
				};
				string deck = kind switch
				{
					DungeonNodeKind.EliteDuel => "builtin:ego_resonance",
					DungeonNodeKind.NormalDuel => botDecks[(f + c) % botDecks.Length],
					_ => "",
				};
				var node = new DungeonNodeState
				{
					NodeId = $"f{f}_c{c}",
					Floor = f,
					Column = c,
					Kind = kind,
					Title = FormatNodeTitle(kind),
					OpponentName = opp,
					BotDeckId = deck,
				};
				byFloor[f][c] = node;
				nodes.Add(node);
			}
		}

		// Floor 9 Apex Boss
		var boss = new DungeonNodeState
		{
			NodeId = $"f{TotalFloors - 1}_c1",
			Floor = TotalFloors - 1,
			Column = 1,
			Kind = DungeonNodeKind.BossDuel,
			Title = "星轨塔主殿",
			OpponentName = "星轨塔主 · 终焉观测者",
			BotDeckId = "builtin:ego_resonance",
		};
		byFloor[TotalFloors - 1] = [boss];
		nodes.Add(boss);

		// Connect Floors 0..7 -> 1..8 cleanly (adjacent columns only, guaranteed zero dead ends & zero orphan nodes!)
		for (int f = 0; f < TotalFloors - 2; f++)
		{
			bool[] hasParent = new bool[ColumnsPerFloor];
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				// Always connect straight ahead or to an adjacent column, plus 55% chance of a second branch edge
				int primary = c;
				byFloor[f][c].NextNodeIds.Add(byFloor[f + 1][primary].NodeId);
				hasParent[primary] = true;

				if (rng.Next(100) < 60)
				{
					int delta = c == 0 ? 1 : (c == ColumnsPerFloor - 1 ? -1 : (rng.Next(2) == 0 ? -1 : 1));
					int alt = Math.Clamp(c + delta, 0, ColumnsPerFloor - 1);
					string altId = byFloor[f + 1][alt].NodeId;
					if (!byFloor[f][c].NextNodeIds.Contains(altId, StringComparer.Ordinal))
					{
						byFloor[f][c].NextNodeIds.Add(altId);
						hasParent[alt] = true;
					}
				}
			}

			// Guarantee every node on f+1 has at least one parent
			for (int nextC = 0; nextC < ColumnsPerFloor; nextC++)
			{
				if (!hasParent[nextC])
					byFloor[f][nextC].NextNodeIds.Add(byFloor[f + 1][nextC].NodeId);
			}
		}

		// Connect all Floor 8 nodes directly to Floor 9 Apex Boss
		for (int c = 0; c < ColumnsPerFloor; c++)
			byFloor[TotalFloors - 2][c].NextNodeIds.Add(boss.NodeId);

		return nodes;
	}

	private static DungeonNodeKind PickNodeKindForFloor(int floor, int col, Random rng)
	{
		if (floor == 0)
			return col == 2 ? DungeonNodeKind.MysteryEvent : DungeonNodeKind.NormalDuel;
		if (floor == 4)
			return col switch { 0 => DungeonNodeKind.RestSite, 1 => DungeonNodeKind.EliteDuel, _ => DungeonNodeKind.Treasure };
		if (floor == 8)
			return col switch { 0 => DungeonNodeKind.RestSite, 1 => DungeonNodeKind.Treasure, _ => DungeonNodeKind.RestSite };

		int roll = rng.Next(100);
		if (floor >= 2 && roll < 22) return DungeonNodeKind.EliteDuel;
		if (roll < 46) return DungeonNodeKind.NormalDuel;
		if (roll < 64) return DungeonNodeKind.MysteryEvent;
		if (roll < 82) return DungeonNodeKind.RestSite;
		return DungeonNodeKind.Treasure;
	}

	private static string FormatNodeTitle(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "常规决斗室",
		DungeonNodeKind.EliteDuel => "精锐强敌室",
		DungeonNodeKind.RestSite => "星轨休整营地",
		DungeonNodeKind.Treasure => "星辉遗物密匣",
		DungeonNodeKind.MysteryEvent => "未知星轨奇遇",
		DungeonNodeKind.BossDuel => "星轨塔主殿",
		_ => "迷宫节点",
	};

	private static string FormatNodeGlyph(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "⚔",
		DungeonNodeKind.EliteDuel => "★",
		DungeonNodeKind.RestSite => "⛺",
		DungeonNodeKind.Treasure => "🎁",
		DungeonNodeKind.MysteryEvent => "?",
		DungeonNodeKind.BossDuel => "👑",
		_ => "·",
	};

	private static string FormatNodeAccent(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "#38E1FF",
		DungeonNodeKind.EliteDuel => "#F26D7D",
		DungeonNodeKind.RestSite => "#4ADEB8",
		DungeonNodeKind.Treasure => "#E6C682",
		DungeonNodeKind.MysteryEvent => "#C4B5FD",
		DungeonNodeKind.BossDuel => "#F59E0B",
		_ => "#94A3B8",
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

	private static void AppendRunLog(RoguelikeDungeonRun run, string entry)
	{
		run.RunLog.Insert(0, entry);
		if (run.RunLog.Count > 16)
			run.RunLog.RemoveAt(run.RunLog.Count - 1);
	}

	private DungeonRunSnapshot BuildSnapshotInternal()
	{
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
				LastStatusMessage: _lastStatusMessage);
		}

		var ownedRelics = run.RelicIds
			.Select(id => s_relics.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal)))
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		var pendingRelics = run.PendingRelicOptions
			.Select(id => s_relics.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal)))
			.Where(static r => r is not null)
			.Cast<DungeonRelicDef>()
			.ToList();

		DungeonMysteryDef? pendingMys = !string.IsNullOrEmpty(run.PendingMysteryId)
			? s_mysteries.FirstOrDefault(m => string.Equals(m.Id, run.PendingMysteryId, StringComparison.Ordinal))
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
			NextNodeIds: [.. n.NextNodeIds])).ToList();

		var purgeCards = run.RunMainDeck
			.GroupBy(static c => c)
			.Select(g => new DungeonDeckCardSummary(g.Key, ResolveCardName(g.Key), g.Count()))
			.OrderBy(static c => c.CardCode)
			.ToList();

		return new DungeonRunSnapshot(
			HasActiveRun: run.IsActive,
			IsCompleted: run.IsCompleted,
			IsFailed: run.IsFailed,
			TotalRunsStarted: _save.TotalRunsStarted,
			TotalClears: _save.TotalClears,
			BestFloorReached: _save.BestFloorReached,
			CurrentFloor: Math.Max(0, run.CurrentFloor + 1),
			TotalFloors: TotalFloors,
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
			LastStatusMessage: _lastStatusMessage);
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
				_save = loaded;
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
