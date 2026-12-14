using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend.AlterSphere;

/// <summary>
/// EgoAlterSphere 核心玩法后端服务（纯 C# 14 / .NET 10，零 Godot 依赖）：
/// <list type="bullet">
///   <item>随时自由改图：放置 / 平移 / 互换 / 收回暂存 / 覆盖重铸（携带等级与进度、锁定保护、同日拆装防刷）；</item>
///   <item>无状态幂等重算与前后 Diff 推送 + 无副作用悬停连锁预览；</item>
///   <item>周期演化与防卡死：周期洗牌、手牌抹杀、次元融合、低耗重铸、放逐腾挪、保底补给与战败支援缓和；</item>
///   <item>SLG 经营 + Gal 共情互动 + 轻度 RPG 重构养成 + 决斗规则修正包（YGOProSharp / EraScript 钩子）。</item>
/// </list>
/// </summary>
public sealed partial class AlterSphereService : IEraAlterSphereScriptHost, IDisposable
{
	public const int DefaultGridWidth = 4;
	public const int DefaultGridHeight = 4;
	public const int DailyFirstPlaceDpBonus = 30;
	public const int DailyFirstPlaceRepBonus = 3;
	public const int LowCostReforgeDpCost = 40;
	public const int MaxSupportGraceStacks = 3;
	public const int DefaultHandDrawCount = 5;

	private readonly object _sync = new();
	private readonly AlterSphereCatalog _catalog;
	private EraGameContentSnapshot _content;
	private FieldEconomy Economy => _content.FieldEconomy;

	public (int ReforgeCost, int GiftCost, int Repayment) GetMapPrices()
	{
		lock (_sync) return (ResolveReforgeCostLocked(), Economy.GiftCost, Economy.Repayment);
	}
	private readonly EraGameplayRulesEngine _rulesEngine;
	private AlterSphereSaveData _state;
	private AlterSphereSnapshot _snapshot;
	private int _revision;
	private Random _rng;

	// Optional world / economy / Gal callbacks injected cleanly by DuelBackendService (zero tight coupling)
	private Func<int, string, int>? _addWorldDp;
	private Func<int, string, bool>? _trySpendWorldDp;
	private Func<int, string, int>? _addWorldRep;
	private Func<string, int, int>? _addNpcFavor;
	private Func<int>? _getWorldDp;
	private Action<string, string, string>? _emitWorldLog;

	public event Action<AlterSphereSnapshot>? SnapshotChanged;

	public AlterSphereCatalog Catalog => _catalog;
	public EraGameplayRulesEngine RulesEngine => _rulesEngine;

	public AlterSphereService(
		EraGameContentSnapshot? initialContent = null,
		IReadOnlyList<string>? initialScripts = null,
		int width = DefaultGridWidth,
		int height = DefaultGridHeight,
		int rngSeed = 20260410,
		bool seedDefaultBoard = true)
	{
		_content = initialContent ?? EraGameContentRegistry.GetOrLoadDefault();
		_catalog = new AlterSphereCatalog(_content);
		_rulesEngine = new EraGameplayRulesEngine(alterSphereHost: this, initialScriptPaths: initialScripts);
		_rng = new Random(rngSeed);
		_state = CreateFreshState(width, height, rngSeed, seedDefaultBoard);
		_snapshot = RecalculateLocked(_content.UiText("field.action.label.null"), previous: null);
	}

	public void BindWorldCallbacks(
		Func<int, string, int>? addWorldDp = null,
		Func<int, string, bool>? trySpendWorldDp = null,
		Func<int, string, int>? addWorldRep = null,
		Func<string, int, int>? addNpcFavor = null,
		Func<int>? getWorldDp = null,
		Action<string, string, string>? emitWorldLog = null)
	{
		lock (_sync)
		{
			_addWorldDp = addWorldDp;
			_trySpendWorldDp = trySpendWorldDp;
			_addWorldRep = addWorldRep;
			_addNpcFavor = addNpcFavor;
			_getWorldDp = getWorldDp;
			_emitWorldLog = emitWorldLog;
		}
	}

	public void ReloadFromContent(EraGameContentSnapshot content)
	{
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			_content = content;
			_catalog.ResetAndMergeContent(content);
			EnsureDrawPoolPopulatedLocked();
			updated = RecalculateLocked(_content.UiText("field.action.reload_from_content"), previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
	}

	internal void RefreshLanguage(EraGameContentSnapshot content)
	{
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			// 保留运行时脚本额外注册的地块，不重抽手牌或改变建造状态。
			_content = content;
			_catalog.MergeFromContent(content);
			updated = RecalculateLocked("", previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
	}

	public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths)
	{
		var res = _rulesEngine.ReloadScripts(scriptPaths);
		if (res.Success)
		{
			AlterSphereSnapshot updated;
			lock (_sync)
			{
				updated = RecalculateLocked(_content.UiText("field.action.reload_scripts"), previous: _snapshot);
			}
			SnapshotChanged?.Invoke(updated);
		}
		return res;
	}

	public AlterSphereSnapshot GetSnapshot()
	{
		lock (_sync)
			return _snapshot;
	}

	public AlterSphereSaveData ExportSaveData()
	{
		lock (_sync)
			return _state.Clone();
	}

	public void ImportSaveData(AlterSphereSaveData? data)
	{
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			if (data is null || data.Width < 2 || data.Height < 2)
			{
				_state = CreateFreshState(DefaultGridWidth, DefaultGridHeight, 20260410, seedDefaultBoard: true);
			}
			else
			{
				_state = data.Clone();
				_rng = new Random(_state.RngSeed == 0 ? 20260410 : _state.RngSeed);
				EnsureDrawPoolPopulatedLocked();
			}
			updated = RecalculateLocked(_content.UiText("field.action.import_save_data.null"), previous: null);
		}
		SnapshotChanged?.Invoke(updated);
	}

	public void ResetForNewGame(int day = 1, AlterSphereTimeSlot slot = AlterSphereTimeSlot.Morning, bool seedDefaultBoard = true)
	{
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			_rng = new Random(20260410 + day * 31);
			_state = CreateFreshState(DefaultGridWidth, DefaultGridHeight, 20260410 + day * 31, seedDefaultBoard);
			_state.Day = Math.Max(1, day);
			_state.TimeSlot = slot;
			updated = RecalculateLocked(_content.UiText("field.action.reset_for_new_game.null"), previous: null);
		}
		SnapshotChanged?.Invoke(updated);
	}

	private bool IsSiteReachableLocked(int x, int y) =>
		Neighborhood.Build(_snapshot).Any(n => n.Reachable && n.Site is { HasTile: true } site && site.X == x && site.Y == y);

	private int FieldValue(string name, int fallback, int maximum, params object?[] args) =>
		_rulesEngine.LoadedScriptCount > 0 && _rulesEngine.TryInvokeInt(name, out int result, args)
			&& result >= 0 && result <= maximum ? result : fallback;

	private string TimeSlotText(AlterSphereTimeSlot slot) =>
		_content.UiText($"field.time.{slot.ToString().ToLowerInvariant()}", AlterSphereFormatters.GetTimeSlotLabel(slot));

	// =========================================================================
	// Internal Helpers (always invoked under _sync)
	// =========================================================================

	private AlterSphereSaveData CreateFreshState(int width, int height, int seed, bool seedDefaultBoard)
	{
		var data = new AlterSphereSaveData
		{
			Width = Math.Clamp(width, 2, 8),
			Height = Math.Clamp(height, 2, 8),
			Day = 1,
			TimeSlot = AlterSphereTimeSlot.Morning,
			CycleIndex = 1,
			ReconstructionLevel = 1,
			ReconstructionXp = 0,
			RngSeed = seed,
			NextInstanceSequence = 1,
		};

		// Populate balanced initial draw pool across all built-in tile definitions
		foreach (AlterSphereTileDef def in _catalog.GetOrderedTiles())
		{
			data.DrawPoolTileIds.Add(def.Id);
			data.DrawPoolTileIds.Add(def.Id);
		}

		if (seedDefaultBoard)
		{
			// 从住家周围四格开始，即使 Mod 项目使用最小地图也不会出现越界建筑。
			int cx = data.Width / 2 - 1, cy = data.Height / 2 - 1;
			for (int index = 0; index < 4; index++)
			{
				string tileId = InitialTile("board", index);
				if (!_catalog.TryGetTile(tileId, out _)) continue;
				data.PlacedTiles.Add(new AlterSpherePlacedTile
				{
					InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{tileId}",
					TileDefId = tileId, X = cx + index % 2, Y = cy + index / 2, Level = 1,
				});
			}

			for (int index = 0; index < 32; index++)
			{
				string tileId = InitialTile("hand", index);
				if (string.IsNullOrEmpty(tileId)) break;
				if (!_catalog.TryGetTile(tileId, out _)) continue;
				data.HandCards.Add(new AlterSphereTileCardInstance
				{
					InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{tileId}",
					TileDefId = tileId, Level = 1,
				});
			}
		}

		return data;
	}

	private string InitialTile(string destination, int index)
	{
		if (_rulesEngine.LoadedScriptCount > 0 && _rulesEngine.TryInvokeString("field_initial_tile", out string id, destination, index))
			return id;
		// 无外部脚本的独立宿主仅从项目中可用的定义构造初始地块。
		var templates = _catalog.GetOrderedTiles();
		int offset = destination == "board" ? 0 : 3;
		int limit = destination == "board" ? 3 : DefaultHandDrawCount;
		return index < limit && offset + index < templates.Count ? templates[offset + index].Id : "";
	}

	private AlterSphereSnapshot RecalculateLocked(string statusMessage, AlterSphereSnapshot? previous)
	{
		_revision++;
		Func<AlterSpherePlacedTile, AlterSphereTileDef, AlterSphereResonanceTier, IReadOnlyList<AlterSphereActiveReaction>, (int, int, int)>? scriptAdjuster = null;
		if (_rulesEngine.LoadedScriptCount > 0)
		{
			scriptAdjuster = (placed, def, tier, rxList) =>
			{
				if (_rulesEngine.TryInvokeInt(
					    "calc_altersphere_tile_dp_bonus",
					    out int dpBonus,
					    def.Id,
					    placed.Level,
					    tier.ToString().ToLowerInvariant(),
					    rxList.Count))
				{
					return (dpBonus, 0, 0);
				}
				return (0, 0, 0);
			};
		}

		_snapshot = AlterSphereRecalcEngine.Recalculate(
			_state,
			_catalog,
			_revision,
			statusMessage,
			previousSnapshot: previous,
			scriptYieldAdjuster: scriptAdjuster);
		_snapshot = _snapshot with { TimeSlotLabel = TimeSlotText(_state.TimeSlot) };
		return _snapshot;
	}

	private void InvokePostRecalcScriptHookLocked(AlterSphereSnapshot snapshot)
	{
		if (_rulesEngine.LoadedScriptCount <= 0)
			return;
		_rulesEngine.TryInvokeBoolRule(
			"on_altersphere_recalc",
			snapshot.PlacedTileCount,
			snapshot.ResonanceGroups.Count,
			snapshot.ActiveReactions.Count,
			snapshot.TotalProsperity);
	}

	private void GrantEconomyToWorldLocked(int dp, int rep, string reason)
	{
		if (dp > 0) _addWorldDp?.Invoke(dp, reason);
		if (rep > 0) _addWorldRep?.Invoke(rep, reason);
		_emitWorldLog?.Invoke("EgoAlterSphere", reason, "#38E1FF");
	}

	private int ResolveReforgeCostLocked()
	{
		if (_getWorldDp is not null && _getWorldDp() < Economy.FreeBelow)
			return 0;
		return Economy.ReforgeCost;
	}

	private void ApplyReconstructionXpLocked(int xp)
	{
		if (xp <= 0) return;
		_state.ReconstructionXp += xp;
		while (_state.ReconstructionXp >= AlterSphereRecalcEngine.CalcXpToNextLevel(_state.ReconstructionLevel))
		{
			_state.ReconstructionXp -= AlterSphereRecalcEngine.CalcXpToNextLevel(_state.ReconstructionLevel);
			_state.ReconstructionLevel++;
		}
	}

	private static bool AdvanceTileProgressLocked(AlterSpherePlacedTile tile, int amount)
	{
		tile.Progress += Math.Max(0, amount);
		bool leveled = false;
		while (tile.Progress >= 100)
		{
			tile.Progress -= 100;
			tile.Level++;
			leveled = true;
		}
		return leveled;
	}

	private string AllocateInstanceIdLocked(string tileDefId) =>
		$"tile_{_state.NextInstanceSequence++:D4}_{tileDefId}";

	private bool IsInBoundsLocked(int x, int y) =>
		x >= 0 && x < _state.Width && y >= 0 && y < _state.Height;

	private AlterSpherePlacedTile? FindPlacedAtLocked(int x, int y) =>
		_state.PlacedTiles.FirstOrDefault(t => t.X == x && t.Y == y);

	private string GetTileNameLocked(string tileDefId) =>
		_catalog.TryGetTile(tileDefId, out AlterSphereTileDef? def) && def is not null ? def.Name : tileDefId;

	private string FormatLockReason(string? reason) =>
		string.IsNullOrWhiteSpace(reason) ? _content.UiText("field.action.tile_lock.2") : reason;

	private AlterSphereActionOutcome FailLocked(string message) =>
		new(false, message, _snapshot, AlterSphereRecalcDiff.Empty);

	public void Dispose()
	{
		_rulesEngine.Dispose();
	}
}
