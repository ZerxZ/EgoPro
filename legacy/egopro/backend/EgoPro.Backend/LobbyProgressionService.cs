using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed record LobbySoloNodeView(
	string Id,
	string GateId,
	string KindLabel,
	string NodeKind,
	string Glyph,
	int DifficultyStars,
	string Title,
	string Summary,
	string RewardLabel,
	int RewardDp,
	string RewardPackId,
	int RewardCardCode,
	bool Completed);

public sealed record LobbySoloGateView(
	string Id,
	string Title,
	string CategoryTag,
	string ShortSubtitle,
	string Overview,
	string AccentTopHex,
	string AccentBotHex,
	int CoverCardCode,
	string PlayerDeckId,
	string BotDeckId,
	IReadOnlyList<int> FeaturedCardCodes,
	bool IsExternalEraScript,
	bool HasNewAlert,
	string ModeKey,
	IReadOnlyList<LobbySoloNodeView> Nodes);

public sealed record LobbyMissionView(
	string Id,
	string Category,
	string Title,
	int Current,
	int Target,
	string RewardGlyph,
	string RewardText,
	string RightMeta,
	int RewardDp,
	string RewardPackId,
	int RewardCardCode,
	bool Claimed);

public sealed record LobbyRewardClaimResult(
	bool Success,
	int ClaimedCount,
	int TotalCoinsGained,
	int TotalPacksGranted,
	int TotalCardsPulled,
	string Message);

public sealed class LobbyProgressionSaveData
{
	public int SchemaVersion { get; set; } = 1;
	public HashSet<string> CompletedSoloNodeIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, int> MissionProgress { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public HashSet<string> ClaimedMissionIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public string LastPlayedSoloGateId { get; set; } = "";
	[JsonIgnore] public string PendingActiveSoloNodeId { get; set; } = "";
	[JsonIgnore] public bool PracticeCountedOnLaunch { get; set; }
	[JsonIgnore] public List<string> PendingRewardToasts { get; set; } = [];
}

/// <summary>
/// 纯 C# 14 / .NET 10 大厅单人试炼篇章（<c>data/solo/</c>）与任务墙（<c>data/missions/</c>）权威进度与奖励持久化服务（零 Godot 依赖）：
/// <list type="bullet">
///   <item>随当前角色的存档保存通关节点、任务和领奖标记。独立工具可显式指定单文件路径。</item>
///   <item>首通单人节点或领取任务奖励时，真实发放 <c>.erc</c> 配置的 DP 星辉币、免费开启奖励补充包并注入王牌单卡至 <see cref="PlayerCardShopService"/> 个人卡池；</item>
///   <item>与故事模式「已持有卡池构筑限制」形成完整的「收集 → 构筑 → 决斗 → 奖励」游戏闭环。</item>
/// </list>
/// </summary>
public sealed partial class LobbyProgressionService
{
	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private readonly object _sync = new();
	private readonly string? _saveFilePath;
	private readonly PlayerCardShopService _cardShop;

	private List<EraSoloGateDef> _gateDefs = [];
	private List<EraSoloNodeDef> _nodeDefs = [];
	private List<EraMissionDef> _missionDefs = [];
	private LobbyProgressionSaveData _state = new();

	public LobbyProgressionService(
		string saveFilePath,
		PlayerCardShopService cardShop,
		EraGameContentSnapshot? initialContent = null)
		: this(cardShop, initialContent ?? EraGameContentRegistry.GetOrLoadDefault())
	{
		_saveFilePath = saveFilePath ?? throw new ArgumentNullException(nameof(saveFilePath));
		RestoreProgress(ReadProgressionFile(saveFilePath));
	}

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		EraGameContentSnapshot effective = content ?? EraGameContentRegistry.GetOrLoadDefault();
		lock (_sync)
		{
			_resumeRequired = effective.UiText("world.save.resume_required");
			_gateDefs = effective.SoloGates
				.OrderBy(static g => g.SortOrder)
				.ThenBy(static g => g.Id, StringComparer.Ordinal)
				.ToList();
			_nodeDefs = effective.SoloNodes
				.OrderBy(static n => n.SortOrder)
				.ThenBy(static n => n.Id, StringComparer.Ordinal)
				.ToList();
			_missionDefs = effective.Missions
				.OrderBy(static m => m.SortOrder)
				.ThenBy(static m => m.Id, StringComparer.Ordinal)
				.ToList();
			SeedInitialMissionProgressLocked();
		}
	}

	public IReadOnlyList<LobbySoloGateView> GetSoloGates(bool hasExternalEraScript, int loadedScriptsCount = 0)
	{
		lock (_sync)
		{
			var nodesByGate = _nodeDefs
				.GroupBy(static n => n.GateId, StringComparer.OrdinalIgnoreCase)
				.ToDictionary(static g => g.Key, static g => g.ToList(), StringComparer.OrdinalIgnoreCase);

			var result = new List<LobbySoloGateView>(_gateDefs.Count);
			foreach (EraSoloGateDef g in _gateDefs)
			{
				if (g.IsExternalEraScript && !hasExternalEraScript)
					continue;

				List<EraSoloNodeDef> rawNodes = nodesByGate.TryGetValue(g.Id, out var found) ? found : [];
				var nodeViews = new List<LobbySoloNodeView>(rawNodes.Count);
				foreach (EraSoloNodeDef n in rawNodes)
				{
					bool completed = _state.CompletedSoloNodeIds.Contains(n.Id);
					nodeViews.Add(new LobbySoloNodeView(
						Id: n.Id,
						GateId: n.GateId,
						KindLabel: n.KindLabel,
						NodeKind: n.NodeKind,
						Glyph: n.Glyph,
						DifficultyStars: Math.Clamp(n.DifficultyStars, 1, 5),
						Title: n.Title,
						Summary: n.Summary,
						RewardLabel: n.RewardLabel,
						RewardDp: n.RewardDp,
						RewardPackId: n.RewardPackId,
						RewardCardCode: n.RewardCardCode,
						Completed: completed));
				}

				string subtitle = g.IsExternalEraScript && loadedScriptsCount > 0
					? $"已载入 {loadedScriptsCount} 个外置 .ers/.erk 剧本 · 支持 F5 热重载"
					: g.ShortSubtitle;

				bool anyPending = nodeViews.Any(static nv => !nv.Completed);
				result.Add(new LobbySoloGateView(
					Id: g.Id,
					Title: g.Title,
					CategoryTag: g.CategoryTag,
					ShortSubtitle: subtitle,
					Overview: g.Overview,
					AccentTopHex: g.AccentTopHex,
					AccentBotHex: g.AccentBotHex,
					CoverCardCode: g.CoverCardCode,
					PlayerDeckId: g.PlayerDeckId,
					BotDeckId: g.BotDeckId,
					FeaturedCardCodes: g.ResolvedFeaturedCards,
					IsExternalEraScript: g.IsExternalEraScript,
					HasNewAlert: g.HasNewAlert && anyPending,
					ModeKey: string.IsNullOrWhiteSpace(g.ModeKey) ? "single_1v1" : g.ModeKey,
					Nodes: nodeViews));
			}

			return result;
		}
	}

	public IReadOnlyList<LobbyMissionView> GetMissions()
	{
		lock (_sync)
		{
			var views = new List<LobbyMissionView>(_missionDefs.Count);
			foreach (EraMissionDef m in _missionDefs)
			{
				int current = Math.Max(m.InitialProgress, _state.MissionProgress.GetValueOrDefault(m.Id, m.InitialProgress));
				bool claimed = _state.ClaimedMissionIds.Contains(m.Id);
				views.Add(new LobbyMissionView(
					Id: m.Id,
					Category: m.Category,
					Title: m.Title,
					Current: current,
					Target: Math.Max(1, m.Target),
					RewardGlyph: m.RewardGlyph,
					RewardText: m.RewardText,
					RightMeta: m.RightMeta,
					RewardDp: m.RewardDp,
					RewardPackId: m.RewardPackId,
					RewardCardCode: m.RewardCardCode,
					Claimed: claimed));
			}
			return views;
		}
	}

	public string LastPlayedSoloGateId
	{
		get { lock (_sync) return _state.LastPlayedSoloGateId; }
	}

	public void RecordMissionProgress(string missionId, int valueOrDelta = 1, bool additive = false)
	{
		if (string.IsNullOrWhiteSpace(missionId) || valueOrDelta <= 0)
			return;

		lock (_sync)
		{
			if (!_hasActiveSave) return;
			string key = missionId.Trim();
			int prev = _state.MissionProgress.GetValueOrDefault(key, 0);
			int next = additive ? prev + valueOrDelta : Math.Max(prev, valueOrDelta);
			if (next != prev)
			{
				_state.MissionProgress[key] = next;
				SaveStateSafe();
			}
		}
	}

	/// <summary>
	/// Called when launching a Solo Mode chapter node:
	/// <list type="bullet">
	///   <item>Practice nodes (<c>practice</c>) complete immediately on launch and grant first-time rewards;</item>
	///   <item>Duel / Story nodes (<c>duel</c> / <c>story</c>) record <see cref="LobbyProgressionSaveData.PendingActiveSoloNodeId"/> and grant rewards upon duel victory in <see cref="NotifyDuelFinished"/>.</item>
	/// </list>
	/// </summary>
	public LobbyRewardClaimResult? RecordSoloNodeLaunched(string nodeId) =>
		WithRewards(() => LaunchNode(nodeId));

	private LobbyRewardClaimResult? LaunchNode(string nodeId)
	{
		EraSoloNodeDef? node;
		bool firstPracticeClear = false;
		lock (_sync)
		{
			_state.PendingActiveSoloNodeId = "";
			_state.PracticeCountedOnLaunch = false;
			if (string.IsNullOrWhiteSpace(nodeId))
				return null;
			node = _nodeDefs.FirstOrDefault(n => string.Equals(n.Id, nodeId.Trim(), StringComparison.OrdinalIgnoreCase));
			if (node is null)
				return null;

			_state.LastPlayedSoloGateId = node.GateId;
			if (string.Equals(node.NodeKind, "practice", StringComparison.OrdinalIgnoreCase))
			{
				_state.PracticeCountedOnLaunch = true;
				int prevPractice = _state.MissionProgress.GetValueOrDefault("solo_practice", 0);
				_state.MissionProgress["solo_practice"] = prevPractice + 1;
				firstPracticeClear = _state.CompletedSoloNodeIds.Add(node.Id);
				SaveStateSafe();
			}
			else
			{
				_state.PendingActiveSoloNodeId = node.Id;
				SaveStateSafe();
				return null;
			}
		}

		if (!firstPracticeClear || node is null)
			return null;

		return GrantNodeRewardOutsideLock(node, queueToastForLobbyReturn: true);
	}

	/// <summary>
	/// Automatically invoked by <see cref="DuelBackendService"/> when any duel reaches <c>duel_ended</c>.
	/// </summary>
	public LobbyRewardClaimResult? NotifyDuelFinished(bool playerWon, bool isDraw, bool isSolitaire) =>
		WithRewards(() => FinishDuel(playerWon, isDraw, isSolitaire));

	private LobbyRewardClaimResult? FinishDuel(bool playerWon, bool isDraw, bool isSolitaire)
	{
		EraSoloNodeDef? clearedSoloNode = null;
		bool isFirstClear = false;
		lock (_sync)
		{
			bool alreadyCounted = _state.PracticeCountedOnLaunch;
			_state.PracticeCountedOnLaunch = false;
			if (isSolitaire)
			{
				_state.PendingActiveSoloNodeId = "";
				if (!alreadyCounted) RecordMissionProgress("solo_practice", 1, additive: true);
				return null;
			}
			int prevDuels = _state.MissionProgress.GetValueOrDefault("play_duel", 0);
			_state.MissionProgress["play_duel"] = prevDuels + 1;

			if (!string.IsNullOrWhiteSpace(_state.PendingActiveSoloNodeId))
			{
				string activeId = _state.PendingActiveSoloNodeId;
				if (playerWon && !isDraw)
				{
					_state.PendingActiveSoloNodeId = "";
					int prevSoloClears = _state.MissionProgress.GetValueOrDefault("clear_solo_duel", 0);
					_state.MissionProgress["clear_solo_duel"] = prevSoloClears + 1;
					int prevPractice = _state.MissionProgress.GetValueOrDefault("solo_practice", 0);
					_state.MissionProgress["solo_practice"] = Math.Max(1, prevPractice);

					clearedSoloNode = _nodeDefs.FirstOrDefault(n => string.Equals(n.Id, activeId, StringComparison.OrdinalIgnoreCase));
					isFirstClear = _state.CompletedSoloNodeIds.Add(activeId);
				}
				else
				{
					// Clear pending marker after defeat/draw so normal lobby duels don't accidentally claim it later
					_state.PendingActiveSoloNodeId = "";
				}
			}

			SaveStateSafe();
		}

		if (isFirstClear && clearedSoloNode is not null)
			return GrantNodeRewardOutsideLock(clearedSoloNode, queueToastForLobbyReturn: true);

		return null;
	}

	public LobbyRewardClaimResult ClaimMission(string missionId) =>
		WithRewards(() => ClaimOne(missionId)) ?? NoSave;

	private LobbyRewardClaimResult ClaimOne(string missionId)
	{
		if (string.IsNullOrWhiteSpace(missionId))
			return new LobbyRewardClaimResult(false, 0, 0, 0, 0, "无效的任务 ID。");

		EraMissionDef? def;
		lock (_sync)
		{
			def = _missionDefs.FirstOrDefault(m => string.Equals(m.Id, missionId.Trim(), StringComparison.OrdinalIgnoreCase));
			if (def is null)
				return new LobbyRewardClaimResult(false, 0, 0, 0, 0, $"未找到任务：{missionId}");

			if (_state.ClaimedMissionIds.Contains(def.Id))
				return new LobbyRewardClaimResult(false, 0, 0, 0, 0, $"任务「{def.Title}」奖励已领取。");

			int cur = Math.Max(def.InitialProgress, _state.MissionProgress.GetValueOrDefault(def.Id, def.InitialProgress));
			if (cur < Math.Max(1, def.Target))
				return new LobbyRewardClaimResult(false, 0, 0, 0, 0, $"任务「{def.Title}」尚未达成目标（{cur}/{def.Target}）。");

			_state.ClaimedMissionIds.Add(def.Id);
			SaveStateSafe();
		}

		return GrantMissionRewardsOutsideLock([def]);
	}

	public LobbyRewardClaimResult ClaimAllMissions() =>
		WithRewards(ClaimAll) ?? NoSave;

	private LobbyRewardClaimResult ClaimAll()
	{
		var claimable = new List<EraMissionDef>();
		lock (_sync)
		{
			foreach (EraMissionDef def in _missionDefs)
			{
				if (_state.ClaimedMissionIds.Contains(def.Id))
					continue;
				int cur = Math.Max(def.InitialProgress, _state.MissionProgress.GetValueOrDefault(def.Id, def.InitialProgress));
				if (cur >= Math.Max(1, def.Target))
				{
					_state.ClaimedMissionIds.Add(def.Id);
					claimable.Add(def);
				}
			}

			if (claimable.Count > 0)
				SaveStateSafe();
		}

		if (claimable.Count == 0)
			return new LobbyRewardClaimResult(false, 0, 0, 0, 0, "当前没有可领取的任务奖励。");

		return GrantMissionRewardsOutsideLock(claimable);
	}

	public IReadOnlyList<string> ConsumePendingRewardToasts()
	{
		lock (_sync)
		{
			if (_state.PendingRewardToasts.Count == 0)
				return [];
			List<string> copy = [.. _state.PendingRewardToasts];
			_state.PendingRewardToasts.Clear();
			SaveStateSafe();
			return copy;
		}
	}

	private LobbyRewardClaimResult GrantNodeRewardOutsideLock(EraSoloNodeDef node, bool queueToastForLobbyReturn)
	{
		IReadOnlyDictionary<string, object?> shopRes = _cardShop.GrantProgressionReward(
			bonusCoins: node.RewardDp,
			rewardPackId: node.RewardPackId,
			rewardPackCount: string.IsNullOrWhiteSpace(node.RewardPackId) ? 0 : 1,
			bonusCardCode: node.RewardCardCode,
			bonusCardRarity: CardShopRarity.UR,
			reason: $"单人试炼首通「{node.Title}」");

		int coins = shopRes.TryGetValue("coins_gained", out object? c) ? Convert.ToInt32(c) : node.RewardDp;
		int packs = shopRes.TryGetValue("packs_granted", out object? p) ? Convert.ToInt32(p) : 0;
		int pulled = shopRes.TryGetValue("pulled_cards", out object? pl) && pl is ICollection<object?> list ? list.Count : 0;
		string msg = shopRes.TryGetValue("message", out object? m) && m is string s && !string.IsNullOrWhiteSpace(s)
			? s
			: $"🎁 单人试炼首通「{node.Title}」：{node.RewardLabel}！";

		if (queueToastForLobbyReturn)
		{
			lock (_sync)
			{
				_state.PendingRewardToasts.Add(msg);
				SaveStateSafe();
			}
		}

		return new LobbyRewardClaimResult(true, 1, coins, packs, pulled, msg);
	}

	private LobbyRewardClaimResult GrantMissionRewardsOutsideLock(IReadOnlyList<EraMissionDef> missions)
	{
		int totalCoins = 0;
		int totalPacks = 0;
		int totalPulled = 0;
		string lastMessage = "";

		foreach (EraMissionDef m in missions)
		{
			IReadOnlyDictionary<string, object?> shopRes = _cardShop.GrantProgressionReward(
				bonusCoins: m.RewardDp,
				rewardPackId: m.RewardPackId,
				rewardPackCount: string.IsNullOrWhiteSpace(m.RewardPackId) ? 0 : 1,
				bonusCardCode: m.RewardCardCode,
				bonusCardRarity: CardShopRarity.UR,
				reason: $"任务达成「{m.Title}」");

			totalCoins += shopRes.TryGetValue("coins_gained", out object? c) ? Convert.ToInt32(c) : m.RewardDp;
			totalPacks += shopRes.TryGetValue("packs_granted", out object? p) ? Convert.ToInt32(p) : 0;
			if (shopRes.TryGetValue("pulled_cards", out object? pl) && pl is ICollection<object?> list)
				totalPulled += list.Count;
			if (shopRes.TryGetValue("message", out object? msgObj) && msgObj is string s)
				lastMessage = s;
		}

		string summary = missions.Count == 1
			? lastMessage
			: $"🎁 已一键领取 {missions.Count} 项任务奖励：合计 +{totalCoins} DP" +
			  (totalPacks > 0 ? $"、免费拆开 {totalPacks} 包卡包（新增 {totalPulled} 张收藏卡）！" : "！");

		return new LobbyRewardClaimResult(true, missions.Count, totalCoins, totalPacks, totalPulled, summary);
	}

	private void SeedInitialMissionProgressLocked()
	{
		foreach (EraMissionDef m in _missionDefs)
		{
			if (m.InitialProgress > 0 && _state.MissionProgress.GetValueOrDefault(m.Id, 0) < m.InitialProgress)
				_state.MissionProgress[m.Id] = m.InitialProgress;
		}
	}

	private void SaveStateSafe()
	{
		if (_saveFilePath is null || _onRewardCommitted is not null) return;
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrWhiteSpace(dir))
				Directory.CreateDirectory(dir);
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			File.WriteAllText(_saveFilePath, json);
		}
		catch
		{
		}
	}
}
