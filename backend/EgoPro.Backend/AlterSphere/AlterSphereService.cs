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
public sealed class AlterSphereService : IEraAlterSphereScriptHost, IDisposable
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
		_catalog = new AlterSphereCatalog(initialContent);
		_rulesEngine = new EraGameplayRulesEngine(alterSphereHost: this, initialScriptPaths: initialScripts);
		_rng = new Random(rngSeed);
		_state = CreateFreshState(width, height, rngSeed, seedDefaultBoard);
		_snapshot = RecalculateLocked("✦ EgoAlterSphere 虚空星域已展开，可随时自由拖拽改图与触发场地连锁。", previous: null);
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
			_catalog.ResetAndMergeContent(content);
			EnsureDrawPoolPopulatedLocked();
			updated = RecalculateLocked("✦ 已热重载 EgoAlterSphere 场地地块与反应定义（.erc）。", previous: _snapshot);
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
				updated = RecalculateLocked("✦ 已热重载 EgoAlterSphere EraScript 规则脚本（.ers）。", previous: _snapshot);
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
			updated = RecalculateLocked("✦ 已恢复 EgoAlterSphere 星域版图存档。", previous: null);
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
			updated = RecalculateLocked("✦ 全新 EgoAlterSphere 虚空网格已初始化。", previous: null);
		}
		SnapshotChanged?.Invoke(updated);
	}

	/// <summary>同步世界时钟（如在探索大厅推进时间/入睡进入次日时自动触发周期演化和同日防刷重置）。</summary>
	public AlterSphereActionOutcome SyncWorldClock(int day, AlterSphereTimeSlot slot)
	{
		lock (_sync)
		{
			if (day == _state.Day && slot == _state.TimeSlot)
				return new AlterSphereActionOutcome(true, "星域时间段已同步。", _snapshot, AlterSphereRecalcDiff.Empty);
		}
		return AdvanceCycle(newDay: Math.Max(1, day), newTimeSlot: slot);
	}

	// =========================================================================
	// 1. Free Map Editing (Place / Move / Swap / Retrieve / Overwrite / Lock)
	// =========================================================================

	/// <summary>向构筑箱/手牌直接注入一张指定类型的地块卡（供 EraScript 钩子、奖励与测试使用）。</summary>
	public AlterSphereTileCardInstance GrantTileCardToHand(string tileDefId, int level = 1, int progress = 0, bool isPinned = false)
	{
		AlterSphereTileCardInstance card;
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			if (!_catalog.TryGetTile(tileDefId, out _))
				throw new ArgumentException($"Unknown AlterSphere tile definition '{tileDefId}'.", nameof(tileDefId));

			card = new AlterSphereTileCardInstance
			{
				InstanceId = AllocateInstanceIdLocked(tileDefId),
				TileDefId = tileDefId,
				Level = Math.Max(1, level),
				Progress = Math.Clamp(progress, 0, 99),
				IsPinned = isPinned,
			};
			_state.HandCards.Add(card);
			updated = RecalculateLocked($"✦ 获得场地地块卡「{_catalog.Tiles[tileDefId].Name}」。", previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
		return card.Clone();
	}

	/// <summary>从手牌/构筑箱放置地块到空格；若目标格已有未锁定地块，可由调用方改用 <see cref="OverwriteWithCard"/>。</summary>
	public AlterSphereActionOutcome PlaceFromHand(string handInstanceId, int x, int y)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (!IsInBoundsLocked(x, y))
				return FailLocked($"坐标 ({x},{y}) 超出星域网格范围。");

			int handIdx = _state.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (handIdx < 0)
				return FailLocked("构筑箱中找不到指定的地块卡实例。");

			AlterSpherePlacedTile? occupant = FindPlacedAtLocked(x, y);
			if (occupant is not null)
				return FailLocked($"坐标 ({x},{y}) 已有地块，请使用「覆盖重铸」或选择空格。");

			AlterSphereTileCardInstance card = _state.HandCards[handIdx];
			if (!_catalog.TryGetTile(card.TileDefId, out AlterSphereTileDef? def) || def is null)
				return FailLocked($"无效的地块定义：{card.TileDefId}。");

			_state.HandCards.RemoveAt(handIdx);
			var placed = new AlterSpherePlacedTile
			{
				InstanceId = card.InstanceId,
				TileDefId = card.TileDefId,
				X = x,
				Y = y,
				Level = card.Level,
				Progress = card.Progress,
				IsDimensionalMerged = card.IsDimensionalMerged,
			};
			_state.PlacedTiles.Add(placed);

			// Same-day anti-farm guard: a card instance only grants daily first-placement bonus ONCE per calendar day
			(bool dailyReward, int dp, int rep) = TryClaimDailyPlacementBonusLocked(placed.InstanceId, def.Name);

			string msg = dailyReward
				? $"✦ 已放置「{def.Name}」至 ({x},{y})，获得今日首置共振奖励 +{dp} DP / +{rep} 口碑。"
				: $"✦ 已放置「{def.Name}」至 ({x},{y})（今日已领取该卡首置奖励，仅实时重算相邻连锁）。";

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(
				Success: true,
				Message: msg,
				Snapshot: updated,
				Diff: updated.LastDiff,
				DailyRewardGranted: dailyReward,
				GrantedDp: dp,
				GrantedRep: rep);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>自由拖拽平移（目标为空）或互换（目标有未锁定地块）；地块等级/进度/未结算产出与值班角色完整随格移动。</summary>
	public AlterSphereActionOutcome MoveOrSwap(int fromX, int fromY, int toX, int toY)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (!IsInBoundsLocked(fromX, fromY) || !IsInBoundsLocked(toX, toY))
				return FailLocked("目标坐标超出星域网格边界。");
			if (fromX == toX && fromY == toY)
				return new AlterSphereActionOutcome(true, "地块位置未变化。", _snapshot, AlterSphereRecalcDiff.Empty);

			AlterSpherePlacedTile? src = FindPlacedAtLocked(fromX, fromY);
			if (src is null)
				return FailLocked($"起始格 ({fromX},{fromY}) 为空，无法移动。");
			if (src.IsLocked)
				return FailLocked($"「{GetTileNameLocked(src.TileDefId)}」处于锁定保护中（{FormatLockReason(src.LockReason)}），禁止移动。");

			AlterSpherePlacedTile? dst = FindPlacedAtLocked(toX, toY);
			if (dst is not null && dst.IsLocked)
				return FailLocked($"目标格「{GetTileNameLocked(dst.TileDefId)}」处于锁定保护中（{FormatLockReason(dst.LockReason)}），禁止互换。");

			string msg;
			if (dst is null)
			{
				src.X = toX;
				src.Y = toY;
				msg = $"⇄ 已将「{GetTileNameLocked(src.TileDefId)}」(Lv.{src.Level}) 平移至 ({toX},{toY})，已幂等重算相邻关系。";
			}
			else
			{
				src.X = toX;
				src.Y = toY;
				dst.X = fromX;
				dst.Y = fromY;
				msg = $"⇄ 已互换「{GetTileNameLocked(src.TileDefId)}」(Lv.{src.Level}) 与「{GetTileNameLocked(dst.TileDefId)}」(Lv.{dst.Level})，等级进度完整保留。";
			}

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>收回地块至构筑箱/手牌，断开原有相邻连锁；若存在未结算周期产出且未确认，返回确认提示而不修改状态。</summary>
	public AlterSphereActionOutcome RetrieveToStash(int x, int y, bool confirmForfeitPendingYield = false)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (!IsInBoundsLocked(x, y))
				return FailLocked($"坐标 ({x},{y}) 超出网格范围。");

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 没有可收回的地块。");
			if (tile.IsLocked)
				return FailLocked($"「{GetTileNameLocked(tile.TileDefId)}」已锁定（{FormatLockReason(tile.LockReason)}），无法收回。");

			if ((tile.PendingYieldDp > 0 || tile.PendingYieldRep > 0) && !confirmForfeitPendingYield)
			{
				string prompt = $"「{GetTileNameLocked(tile.TileDefId)}」尚有未结算周期产出（{tile.PendingYieldDp} DP / {tile.PendingYieldRep} 口碑）。建议先领取产出，或确认放弃未结算产出并收回？";
				return new AlterSphereActionOutcome(
					Success: false,
					Message: prompt,
					Snapshot: _snapshot,
					Diff: AlterSphereRecalcDiff.Empty,
					RequiresConfirmation: true,
					ConfirmationPrompt: prompt);
			}

			_state.PlacedTiles.Remove(tile);
			_state.HandCards.Add(new AlterSphereTileCardInstance
			{
				InstanceId = tile.InstanceId,
				TileDefId = tile.TileDefId,
				Level = tile.Level,
				Progress = tile.Progress,
				IsDimensionalMerged = tile.IsDimensionalMerged,
			});

			string msg = $"↩ 已将「{GetTileNameLocked(tile.TileDefId)}」(Lv.{tile.Level}) 收回构筑箱，原有相邻连锁已清空。";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>覆盖重铸 / 替换：用构筑箱中的新地块覆盖指定格，原地块退回构筑箱并保留其等级进度，随即幂等重算。</summary>
	public AlterSphereActionOutcome OverwriteWithCard(string handInstanceId, int x, int y, bool confirmForfeitPendingYield = false)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (!IsInBoundsLocked(x, y))
				return FailLocked($"坐标 ({x},{y}) 超出网格范围。");

			int handIdx = _state.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (handIdx < 0)
				return FailLocked("构筑箱中找不到指定的地块卡实例。");

			AlterSpherePlacedTile? oldTile = FindPlacedAtLocked(x, y);
			if (oldTile is null)
			{
				// Empty cell — seamlessly delegate to standard placement logic
				Monitor.Exit(_sync);
				try { return PlaceFromHand(handInstanceId, x, y); }
				finally { Monitor.Enter(_sync); }
			}

			if (oldTile.IsLocked)
				return FailLocked($"「{GetTileNameLocked(oldTile.TileDefId)}」处于锁定保护中（{FormatLockReason(oldTile.LockReason)}），无法覆盖替换。");

			if ((oldTile.PendingYieldDp > 0 || oldTile.PendingYieldRep > 0) && !confirmForfeitPendingYield)
			{
				string prompt = $"被替换的「{GetTileNameLocked(oldTile.TileDefId)}」有未结算产出（{oldTile.PendingYieldDp} DP / {oldTile.PendingYieldRep} 口碑）。确认覆盖并退回构筑箱？";
				return new AlterSphereActionOutcome(
					Success: false,
					Message: prompt,
					Snapshot: _snapshot,
					Diff: AlterSphereRecalcDiff.Empty,
					RequiresConfirmation: true,
					ConfirmationPrompt: prompt);
			}

			AlterSphereTileCardInstance newCard = _state.HandCards[handIdx];
			if (!_catalog.TryGetTile(newCard.TileDefId, out AlterSphereTileDef? newDef) || newDef is null)
				return FailLocked($"无效的新地块定义：{newCard.TileDefId}。");

			_state.HandCards.RemoveAt(handIdx);
			_state.PlacedTiles.Remove(oldTile);

			// Old tile returns cleanly to hand/stash with its Level & Progress preserved
			_state.HandCards.Add(new AlterSphereTileCardInstance
			{
				InstanceId = oldTile.InstanceId,
				TileDefId = oldTile.TileDefId,
				Level = oldTile.Level,
				Progress = oldTile.Progress,
				IsDimensionalMerged = oldTile.IsDimensionalMerged,
			});

			var placedNew = new AlterSpherePlacedTile
			{
				InstanceId = newCard.InstanceId,
				TileDefId = newCard.TileDefId,
				X = x,
				Y = y,
				Level = newCard.Level,
				Progress = newCard.Progress,
				IsDimensionalMerged = newCard.IsDimensionalMerged,
			};
			_state.PlacedTiles.Add(placedNew);

			(bool dailyReward, int dp, int rep) = TryClaimDailyPlacementBonusLocked(placedNew.InstanceId, newDef.Name);
			string oldName = GetTileNameLocked(oldTile.TileDefId);
			string msg = dailyReward
				? $"♻ 已用「{newDef.Name}」覆盖「{oldName}」（已退回构筑箱），获得今日首置奖励 +{dp} DP / +{rep} 口碑。"
				: $"♻ 已用「{newDef.Name}」覆盖「{oldName}」（已退回构筑箱），相邻反应已重新推演。";

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(
				Success: true,
				Message: msg,
				Snapshot: updated,
				Diff: updated.LastDiff,
				DailyRewardGranted: dailyReward,
				GrantedDp: dp,
				GrantedRep: rep);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>锁定或解锁关键剧情 / 首领战 / 特殊事件地块。</summary>
	public AlterSphereActionOutcome SetTileLock(int x, int y, bool isLocked, string reason = "关键剧情/首领战进行中")
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 为空，无法设置锁定状态。");

			tile.IsLocked = isLocked;
			tile.LockReason = isLocked ? (string.IsNullOrWhiteSpace(reason) ? "特殊事件锁定" : reason.Trim()) : "";
			string name = GetTileNameLocked(tile.TileDefId);
			string msg = isLocked
				? $"🔒 已锁定「{name}」({x},{y})：{tile.LockReason}。"
				: $"🔓 已解除「{name}」({x},{y}) 的锁定保护。";

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	public AlterSphereActionOutcome SetHandCardPinned(string handInstanceId, bool isPinned)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSphereTileCardInstance? card = _state.HandCards.FirstOrDefault(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (card is null)
				return FailLocked("找不到指定的手牌地块卡。");

			card.IsPinned = isPinned;
			string msg = isPinned
				? $"📌 已固定保留「{GetTileNameLocked(card.TileDefId)}」（手牌抹杀/洗牌时不被弃置）。"
				: $"已取消「{GetTileNameLocked(card.TileDefId)}」的固定保留。";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	// =========================================================================
	// 2. Dry-Run Hover Chain Preview (Zero Side-Effects for 2D Grid UI)
	// =========================================================================

	public AlterSphereHoverPreview PreviewOperation(string? handInstanceId, int? fromX, int? fromY, int targetX, int targetY)
	{
		lock (_sync)
		{
			if (!IsInBoundsLocked(targetX, targetY))
				return InvalidPreview(targetX, targetY, "超出星域网格边界");

			AlterSphereSaveData clone = _state.Clone();
			AlterSpherePlacedTile? targetTile = clone.PlacedTiles.FirstOrDefault(t => t.X == targetX && t.Y == targetY);

			string opLabel;
			bool wouldSwap = false;
			bool wouldOverwrite = false;
			bool wouldWarnPending = false;
			bool dailyBonusAvailable = false;

			if (!string.IsNullOrWhiteSpace(handInstanceId))
			{
				int idx = clone.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
				if (idx < 0)
					return InvalidPreview(targetX, targetY, "未选中有效手牌");

				AlterSphereTileCardInstance card = clone.HandCards[idx];
				dailyBonusAvailable = !clone.SameDayClaimedInstanceIds.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase);

				if (targetTile is not null)
				{
					if (targetTile.IsLocked)
						return InvalidPreview(targetX, targetY, $"目标格已锁定（{FormatLockReason(targetTile.LockReason)}）");
					wouldOverwrite = true;
					wouldWarnPending = targetTile.PendingYieldDp > 0 || targetTile.PendingYieldRep > 0;
					clone.PlacedTiles.Remove(targetTile);
					clone.HandCards.Add(new AlterSphereTileCardInstance
					{
						InstanceId = targetTile.InstanceId,
						TileDefId = targetTile.TileDefId,
						Level = targetTile.Level,
						Progress = targetTile.Progress,
						IsDimensionalMerged = targetTile.IsDimensionalMerged,
					});
					opLabel = $"覆盖「{GetTileNameLocked(targetTile.TileDefId)}」";
				}
				else
				{
					opLabel = $"放置「{GetTileNameLocked(card.TileDefId)}」";
				}

				clone.HandCards.RemoveAt(idx);
				clone.PlacedTiles.Add(new AlterSpherePlacedTile
				{
					InstanceId = card.InstanceId,
					TileDefId = card.TileDefId,
					X = targetX,
					Y = targetY,
					Level = card.Level,
					Progress = card.Progress,
					IsDimensionalMerged = card.IsDimensionalMerged,
				});
			}
			else if (fromX.HasValue && fromY.HasValue)
			{
				if (fromX.Value == targetX && fromY.Value == targetY)
					return InvalidPreview(targetX, targetY, "当前地块所在格");

				AlterSpherePlacedTile? src = clone.PlacedTiles.FirstOrDefault(t => t.X == fromX.Value && t.Y == fromY.Value);
				if (src is null)
					return InvalidPreview(targetX, targetY, "起始格为空");
				if (src.IsLocked)
					return InvalidPreview(targetX, targetY, $"起始格已锁定（{FormatLockReason(src.LockReason)}）");
				if (targetTile is not null && targetTile.IsLocked)
					return InvalidPreview(targetX, targetY, $"目标格已锁定（{FormatLockReason(targetTile.LockReason)}）");

				if (targetTile is null)
				{
					src.X = targetX;
					src.Y = targetY;
					opLabel = $"平移「{GetTileNameLocked(src.TileDefId)}」";
				}
				else
				{
					wouldSwap = true;
					src.X = targetX;
					src.Y = targetY;
					targetTile.X = fromX.Value;
					targetTile.Y = fromY.Value;
					opLabel = $"互换「{GetTileNameLocked(src.TileDefId)}」⇄「{GetTileNameLocked(targetTile.TileDefId)}」";
				}
			}
			else
			{
				return InvalidPreview(targetX, targetY, "未选择操作源");
			}

			AlterSphereSnapshot previewSnap = AlterSphereRecalcEngine.Recalculate(
				clone,
				_catalog,
				_revision,
				"",
				previousSnapshot: _snapshot);

			AlterSphereCellSnapshot? predCell = previewSnap.Cells.FirstOrDefault(c => c.X == targetX && c.Y == targetY);
			var gainedNames = previewSnap.LastDiff.GainedReactionIds
				.Select(id => previewSnap.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
				.ToList();
			var lostNames = previewSnap.LastDiff.LostReactionIds
				.Select(id => _snapshot.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
				.ToList();
			var attractedNames = predCell?.AttractedCharacters.Select(static c => c.DisplayName).ToList() ?? [];

			var lines = new List<string>(previewSnap.LastDiff.SummaryLines);
			if (wouldWarnPending)
				lines.Add("⚠ 目标格含未结算产出，确认覆盖将清空该格待领产出");
			if (dailyBonusAvailable)
				lines.Add($"✦ 可领今日首置共振 +{DailyFirstPlaceDpBonus} DP");

			return new AlterSphereHoverPreview(
				IsValid: true,
				OperationLabel: opLabel,
				BlockedReason: "",
				TargetX: targetX,
				TargetY: targetY,
				WouldSwap: wouldSwap,
				WouldOverwrite: wouldOverwrite,
				WouldWarnPendingYield: wouldWarnPending,
				DailyPlacementBonusAvailable: dailyBonusAvailable,
				PredictedTargetResonance: predCell?.ResonanceTier ?? AlterSphereResonanceTier.None,
				GainedReactionNames: gainedNames,
				LostReactionNames: lostNames,
				PredictedAttractedNames: attractedNames,
				ProsperityDelta: previewSnap.LastDiff.TotalProsperityDelta,
				ProjectedDpDelta: previewSnap.LastDiff.TotalProjectedDpDelta,
				ProjectedRepDelta: previewSnap.LastDiff.TotalProjectedRepDelta,
				PreviewLines: lines);
		}
	}

	// =========================================================================
	// 3. Dynamic Cycle Evolution & Anti-Softlock Safety Nets
	// =========================================================================

	/// <summary>推进周期/时间段：累积已摆放地块的周期产出、跨日清零同日防刷记录、刷新未锁定抽牌池并触发脚本钩子。</summary>
	public AlterSphereActionOutcome AdvanceCycle(int? newDay = null, AlterSphereTimeSlot? newTimeSlot = null)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			int prevDay = _state.Day;
			AlterSphereTimeSlot nextSlot;
			int resolvedDay;

			if (newDay.HasValue && newTimeSlot.HasValue)
			{
				resolvedDay = Math.Max(_state.Day, newDay.Value);
				nextSlot = newTimeSlot.Value;
			}
			else if (newTimeSlot.HasValue)
			{
				resolvedDay = _state.Day;
				nextSlot = newTimeSlot.Value;
			}
			else
			{
				int slotInt = ((int)_state.TimeSlot + 1) % 4;
				nextSlot = (AlterSphereTimeSlot)slotInt;
				resolvedDay = slotInt == 0 ? _state.Day + 1 : _state.Day;
			}

			bool enteredNewDay = resolvedDay > prevDay;
			_state.Day = resolvedDay;
			_state.TimeSlot = nextSlot;
			_state.CycleIndex++;

			// Accumulate periodic cycle yields according to optional ManagementMode:
			// - HandsOffAuto: auto-settle directly to wallet & debt ledger with ZERO pending-yield friction (pure tactical/sandbox play!)
			// - ActiveTycoon: +35% SLG commercial synergy boost on manual/periodic yield accumulation
			// - OptionalStandard: standard pending-yield accumulation; even an empty board keeps passive hub upkeep so skipping management NEVER softlocks!
			int addedPendingDp = 0;
			int addedPendingRep = 0;
			int autoSettledDp = 0;
			int autoSettledRep = 0;
			long autoDebtPaid = 0;
			string milestoneNote = "";

			var cellLookup = _snapshot.Cells.ToDictionary(static c => (c.X, c.Y));
			double modeYieldMult = _state.ManagementMode == AlterSphereManagementMode.ActiveTycoon ? 1.35 : 1.0;

			foreach (AlterSpherePlacedTile placed in _state.PlacedTiles)
			{
				if (cellLookup.TryGetValue((placed.X, placed.Y), out AlterSphereCellSnapshot? cs) && cs.HasTile)
				{
					int cycleDp = Math.Max(5, (int)Math.Round(cs.ProjectedDpYield * 0.5 * modeYieldMult));
					int cycleRep = Math.Max(1, (int)Math.Round(cs.ProjectedRepYield * 0.5 * modeYieldMult));
					if (_state.ManagementMode == AlterSphereManagementMode.HandsOffAuto)
					{
						autoSettledDp += cycleDp + placed.PendingYieldDp;
						autoSettledRep += cycleRep + placed.PendingYieldRep;
						placed.PendingYieldDp = 0;
						placed.PendingYieldRep = 0;
					}
					else
					{
						placed.PendingYieldDp += cycleDp;
						placed.PendingYieldRep += cycleRep;
						addedPendingDp += cycleDp;
						addedPendingRep += cycleRep;
					}
				}
			}

			// Optional-Management Safety Baseline: even if the player leaves the board completely empty
			// or ignores management entirely, the central AlterSphere nexus keeps basic passive operation (zero bankruptcy / zero softlock!)
			if (_state.PlacedTiles.Count == 0)
			{
				int passiveDp = 30;
				int passiveRep = 2;
				autoSettledDp += passiveDp;
				autoSettledRep += passiveRep;
			}

			if (autoSettledDp > 0 || autoSettledRep > 0)
			{
				GrantEconomyToWorldLocked(autoSettledDp, autoSettledRep,
					_state.ManagementMode == AlterSphereManagementMode.HandsOffAuto ? "星域轻松托管自动结算" : "星域中枢基础运转保底");
				(autoDebtPaid, milestoneNote) = ApplyDebtRepaymentLocked(
					autoSettledDp, AlterSphereDebtRoute.Management, "周期自动运转还债", scaleWithRulesEngine: true);
			}

			if (enteredNewDay)
			{
				// Reset same-day anti-farm registries cleanly on calendar rollover
				_state.SameDayClaimedInstanceIds.Clear();
				_state.SameDayBondCommissionNpcIds.Clear();
				// Periodic draw-pool refresh + draw 1 fresh tile card if hand has room
				ShuffleDrawPoolLocked();
				if (_state.HandCards.Count < 7)
					DrawOneFromPoolLocked();
			}

			string monthlyAlert = CheckMonthlyCollectionDueLocked();

			string yieldSummary = _state.ManagementMode == AlterSphereManagementMode.HandsOffAuto
				? $"轻松托管已自动入账 +{autoSettledDp} DP / +{autoSettledRep} 口碑（自动冲抵债务 {AlterSphereFormatters.FormatCompactDp(autoDebtPaid)} DP）"
				: (_state.PlacedTiles.Count == 0
					? $"空场中枢自动运转保底 +{autoSettledDp} DP（冲抵债务 {AlterSphereFormatters.FormatCompactDp(autoDebtPaid)} DP，绝不因不经营卡死）"
					: $"已累积产出 +{addedPendingDp} DP / +{addedPendingRep} 口碑{(_state.ManagementMode == AlterSphereManagementMode.ActiveTycoon ? "（深度经营 +35%）" : "")}");

			string msg = enteredNewDay
				? $"🌅 进入第 {_state.Day} 日（{AlterSphereFormatters.GetTimeSlotLabel(_state.TimeSlot)}）：周期洗牌完成，{yieldSummary}，今日首置与委托记录已刷新。{milestoneNote}{monthlyAlert}"
				: $"🕒 星域周期推进至第 {_state.Day} 日 · {AlterSphereFormatters.GetTimeSlotLabel(_state.TimeSlot)}（周期 #{_state.CycleIndex}），{yieldSummary}。{milestoneNote}{monthlyAlert}";

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			_rulesEngine.TryInvokeBoolRule("on_altersphere_cycle", _state.Day, _state.TimeSlot.ToString().ToLowerInvariant(), _state.CycleIndex);
			outcome = new AlterSphereActionOutcome(
				true, msg, updated, updated.LastDiff,
				GrantedDp: autoSettledDp,
				GrantedRep: autoSettledRep,
				DebtPaidDp: autoDebtPaid,
				DebtRoute: autoDebtPaid > 0 ? AlterSphereDebtRoute.Management : null);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>切换可选经营姿态（经营可选 / 轻松托管 / 深度经营）；切至轻松托管时自动结清当前未领产出以消除改图弹窗干扰。</summary>
	public AlterSphereActionOutcome SetManagementMode(AlterSphereManagementMode mode)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			_state.ManagementMode = mode;
			int autoDp = 0;
			int autoRep = 0;
			long debtPaid = 0;
			string milestoneNote = "";

			if (mode == AlterSphereManagementMode.HandsOffAuto)
			{
				foreach (AlterSpherePlacedTile tile in _state.PlacedTiles)
				{
					autoDp += tile.PendingYieldDp;
					autoRep += tile.PendingYieldRep;
					tile.PendingYieldDp = 0;
					tile.PendingYieldRep = 0;
				}
				if (autoDp > 0 || autoRep > 0)
				{
					GrantEconomyToWorldLocked(autoDp, autoRep, "切换轻松托管 · 自动结清未领产出");
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(autoDp, AlterSphereDebtRoute.Management, "轻松托管结清还债", scaleWithRulesEngine: true);
				}
			}

			string modeDesc = mode switch
			{
				AlterSphereManagementMode.HandsOffAuto => "已切换为【轻松托管（经营可选）】：周期产出自动入账并冲抵债务，自由改图零弹窗干扰，可专心打牌、探索与推剧情！",
				AlterSphereManagementMode.ActiveTycoon => "已切换为【深度经营（SLG 主力）】：手动收菜与周期结算享 +35% 商业连携倍率及都市繁荣度额外分红，加速偿还 2 亿 DP 债务！",
				_ => "已切换为【经营可选（自由沙盒）】：可随性改图调环境、找角色或顺手收菜，即便不管经营也有保底运转绝不卡死。",
			};
			if (autoDp > 0)
				modeDesc += $"（已自动结清 +{autoDp} DP，冲抵债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP）";
			modeDesc += milestoneNote;

			AlterSphereSnapshot updated = RecalculateLocked(modeDesc, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				true, modeDesc, updated, updated.LastDiff,
				GrantedDp: autoDp, GrantedRep: autoRep,
				DebtPaidDp: debtPaid,
				DebtRoute: debtPaid > 0 ? AlterSphereDebtRoute.Management : null);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>领取单格未结算周期产出（领取后再收回该格无需放弃产出确认），并同步按可选经营路线冲抵债务。</summary>
	public AlterSphereActionOutcome CollectPendingYield(int x, int y)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 没有地块。");
			if (tile.PendingYieldDp <= 0 && tile.PendingYieldRep <= 0)
				return FailLocked($"「{GetTileNameLocked(tile.TileDefId)}」当前暂无未结算产出。");

			int dp = tile.PendingYieldDp;
			int rep = tile.PendingYieldRep;
			tile.PendingYieldDp = 0;
			tile.PendingYieldRep = 0;
			GrantEconomyToWorldLocked(dp, rep, $"星域周期结算：{GetTileNameLocked(tile.TileDefId)}");
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(dp, AlterSphereDebtRoute.Management, $"经营结算：{GetTileNameLocked(tile.TileDefId)}", scaleWithRulesEngine: true);

			string msg = $"💰 已结算「{GetTileNameLocked(tile.TileDefId)}」周期产出：+{dp} DP / +{rep} 口碑，经营路线冲抵债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP。{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: dp, GrantedRep: rep, DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.Management);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>一键领取星域全部未结算周期产出，并同步按可选经营路线冲抵债务。</summary>
	public AlterSphereActionOutcome CollectAllPendingYields()
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			int totalDp = 0;
			int totalRep = 0;
			foreach (AlterSpherePlacedTile tile in _state.PlacedTiles)
			{
				totalDp += tile.PendingYieldDp;
				totalRep += tile.PendingYieldRep;
				tile.PendingYieldDp = 0;
				tile.PendingYieldRep = 0;
			}
			if (totalDp == 0 && totalRep == 0)
				return FailLocked("当前星域没有可领取的未结算周期产出。");

			GrantEconomyToWorldLocked(totalDp, totalRep, "星域一键周期结算");
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(totalDp, AlterSphereDebtRoute.Management, "星域一键经营还债", scaleWithRulesEngine: true);

			string msg = $"💰 已一键领取全星域周期产出：+{totalDp} DP / +{totalRep} 口碑，经营路线冲抵债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP。{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: totalDp, GrantedRep: totalRep, DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.Management);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>手牌抹杀（Mulligan）：弃置当前未固定手牌并换抽新地块卡，彻底摆脱卡手。</summary>
	public AlterSphereActionOutcome HandDestructionMulligan(IReadOnlyList<string>? specificInstanceIds = null)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			List<AlterSphereTileCardInstance> toDiscard;
			if (specificInstanceIds is { Count: > 0 })
			{
				var idSet = new HashSet<string>(specificInstanceIds, StringComparer.OrdinalIgnoreCase);
				toDiscard = _state.HandCards.Where(c => !c.IsPinned && idSet.Contains(c.InstanceId)).ToList();
			}
			else
			{
				toDiscard = _state.HandCards.Where(static c => !c.IsPinned).ToList();
			}

			int discardCount = toDiscard.Count;
			var discardedDefIds = new HashSet<string>(toDiscard.Select(static c => c.TileDefId), StringComparer.OrdinalIgnoreCase);
			foreach (AlterSphereTileCardInstance c in toDiscard)
			{
				_state.HandCards.Remove(c);
				_state.DrawPoolTileIds.Add(c.TileDefId);
			}

			ShuffleDrawPoolLocked();
			int drawTarget = Math.Max(3, discardCount);
			int drawn = 0;
			for (int i = 0; i < drawTarget; i++)
			{
				// Prefer drawing tiles different from the discarded ones on first pass so mulligan feels meaningfully fresh
				if (DrawOneFromPoolLocked(avoidDefIds: i < 2 ? discardedDefIds : null) is not null)
					drawn++;
			}

			string msg = $"🌀 发动「手牌抹杀」：弃置 {discardCount} 张未固定地块卡并重新抽取 {drawn} 张新场地卡！";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>次元融合 / 领域合并：将指定格与相邻 1 张同类型（或同属性领域共鸣）未锁定地块合并，升阶留空以腾挪版图。</summary>
	public AlterSphereActionOutcome TryDimensionalMerge(int x, int y)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? anchor = FindPlacedAtLocked(x, y);
			if (anchor is null)
				return FailLocked($"坐标 ({x},{y}) 为空，无法执行次元融合。");
			if (anchor.IsLocked)
				return FailLocked($"「{GetTileNameLocked(anchor.TileDefId)}」已锁定，无法作为合并目标。");
			if (!_catalog.TryGetTile(anchor.TileDefId, out AlterSphereTileDef? anchorDef) || anchorDef is null)
				return FailLocked("无效的地块定义。");

			// Priority 1: adjacent unlocked same-TileDefId tile
			AlterSpherePlacedTile? partner = FindAdjacentUnlockedMergePartnerLocked(anchor, anchorDef);
			if (partner is null)
				return FailLocked($"「{anchorDef.Name}」正交相邻格中没有可合并的同类型（或同属性领域共鸣）未锁定地块。");

			string partnerName = GetTileNameLocked(partner.TileDefId);
			anchor.Level += Math.Max(1, partner.Level);
			anchor.Progress = Math.Min(99, anchor.Progress + partner.Progress / 2);
			anchor.PendingYieldDp += partner.PendingYieldDp;
			anchor.PendingYieldRep += partner.PendingYieldRep;
			anchor.IsDimensionalMerged = true;
			_state.PlacedTiles.Remove(partner);
			_state.DrawPoolTileIds.Add(partner.TileDefId);

			int xpGain = 35;
			ApplyReconstructionXpLocked(xpGain);

			string msg = $"✨ 次元融合完成：「{anchorDef.Name}」吸收相邻「{partnerName}」，升阶为 Lv.{anchor.Level} 融合领域并腾出 ({partner.X},{partner.Y})！";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedXp: xpGain);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>低成本重铸：将构筑箱中的任意地块卡重铸为指定属性或全新场地卡（DP 不足 50 时自动免除费用防止卡死）。</summary>
	public AlterSphereActionOutcome LowCostReforgeTile(string handInstanceId, AlterSphereAttribute? desiredAttribute = null)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			int idx = _state.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (idx < 0)
				return FailLocked("找不到需要重铸的地块卡。");

			AlterSphereTileCardInstance oldCard = _state.HandCards[idx];
			int cost = ResolveReforgeCostLocked();
			if (cost > 0 && _trySpendWorldDp is not null && !_trySpendWorldDp(cost, "星域低成本重铸"))
				cost = 0; // Softlock protection: never hard-block reforge when economy is tight

			IReadOnlyList<AlterSphereTileDef> candidates = _catalog.GetOrderedTiles()
				.Where(t => !string.Equals(t.Id, oldCard.TileDefId, StringComparison.OrdinalIgnoreCase) &&
				            (!desiredAttribute.HasValue || t.Attribute == desiredAttribute.Value))
				.ToList();
			if (candidates.Count == 0)
				candidates = _catalog.GetOrderedTiles().Where(t => !string.Equals(t.Id, oldCard.TileDefId, StringComparison.OrdinalIgnoreCase)).ToList();
			if (candidates.Count == 0)
				return FailLocked("当前图鉴没有其他可重铸的地块类型。");

			AlterSphereTileDef chosen = candidates[_rng.Next(candidates.Count)];
			string oldName = GetTileNameLocked(oldCard.TileDefId);
			oldCard.TileDefId = chosen.Id;
			oldCard.InstanceId = AllocateInstanceIdLocked(chosen.Id);

			string costNote = cost == 0 ? "（防卡死减免免费）" : $"（消耗 {cost} DP）";
			string msg = $"🔨 低成本重铸完成：「{oldName}」→「{chosen.Name}」({AlterSphereFormatters.GetAttributeLabel(chosen.Attribute)}){costNote}。";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>放逐 / 回收拆除：低成本移除未锁定地块并腾出网格空间，返还 50% 拆解残值 DP。</summary>
	public AlterSphereActionOutcome BanishRecycleTile(int x, int y)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 为空。");
			if (tile.IsLocked)
				return FailLocked($"「{GetTileNameLocked(tile.TileDefId)}」已锁定，无法放逐回收。");

			string name = GetTileNameLocked(tile.TileDefId);
			int baseDp = _catalog.TryGetTile(tile.TileDefId, out AlterSphereTileDef? def) && def is not null ? def.BaseDpYield : 40;
			int salvageDp = Math.Max(20, baseDp / 2) + tile.PendingYieldDp;
			int salvageRep = tile.PendingYieldRep;

			_state.PlacedTiles.Remove(tile);
			_state.DrawPoolTileIds.Add(tile.TileDefId);
			GrantEconomyToWorldLocked(salvageDp, salvageRep, $"放逐回收地块：{name}");

			string msg = $"♻ 已放逐回收「{name}」并腾出 ({x},{y})，回收残值 +{salvageDp} DP{(salvageRep > 0 ? $" / +{salvageRep} 口碑" : "")}。";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			InvokePostRecalcScriptHookLocked(updated);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: salvageDp, GrantedRep: salvageRep);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>保底补给 / 应急委托：防止手牌枯竭或资金见底导致软锁，每日至少可领 1 次（手牌空或场空时随时可领）。</summary>
	public AlterSphereActionOutcome ClaimEmergencySupplyRescue()
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			bool criticallyStalled = _state.HandCards.Count == 0 || _state.PlacedTiles.Count <= 1;
			if (!criticallyStalled && _state.SoftlockRescueDayClaimed >= _state.Day)
				return FailLocked("今日已领取星域保底补给委托，请推进至次日或通过手牌抹杀调整构筑。");

			_state.SoftlockRescueDayClaimed = _state.Day;
			EnsureDrawPoolPopulatedLocked();
			ShuffleDrawPoolLocked();

			var drawnNames = new List<string>(2);
			for (int i = 0; i < 2; i++)
			{
				AlterSphereTileCardInstance? c = DrawOneFromPoolLocked();
				if (c is not null)
					drawnNames.Add(GetTileNameLocked(c.TileDefId));
			}

			int supplyDp = 120;
			int supplyRep = 5;
			GrantEconomyToWorldLocked(supplyDp, supplyRep, "星域防卡死保底补给委托");

			string msg = $"📦 星域应急补给已送达：获得 +{supplyDp} DP、+{supplyRep} 口碑及地块卡【{string.Join("】【", drawnNames)}】！";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			_rulesEngine.TryInvokeBoolRule("on_altersphere_rescue", _state.Day, supplyDp, drawnNames.Count);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: supplyDp, GrantedRep: supplyRep);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	// =========================================================================
	// 4. SLG + Gal + Light RPG + Core Duel Linkage
	// =========================================================================

	/// <summary>在地块上与驻留/指定角色进行 Gal 互动（交谈/送礼/联合值班/组队），提升共情好感并激活经营加成。</summary>
	public AlterSphereActionOutcome InteractWithCharacterOnTile(int x, int y, string npcId, AlterSphereGalActionKind action)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (string.IsNullOrWhiteSpace(npcId))
				return FailLocked("请先选择要互动的角色。");

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 为空，无法在此展开角色互动。");

			AlterSphereCellSnapshot? cellSnap = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			bool isAttractedHere = cellSnap?.AttractedCharacters.Any(c => string.Equals(c.CharacterId, npcId, StringComparison.OrdinalIgnoreCase)) == true;
			bool preferredSlot = _catalog.TryGetTile(tile.TileDefId, out AlterSphereTileDef? def) &&
			                     def is not null &&
			                     def.PreferredTimeSlots.Contains(_state.TimeSlot);

			int favorGain = action switch
			{
				AlterSphereGalActionKind.Talk => 10,
				AlterSphereGalActionKind.Gift => 22,
				AlterSphereGalActionKind.JointDuty => 14,
				AlterSphereGalActionKind.TeamUp => 16,
				_ => 10,
			};
			if (isAttractedHere) favorGain += 6;
			if (preferredSlot) favorGain += 4;

			int giftCost = action == AlterSphereGalActionKind.Gift ? 60 : 0;
			if (giftCost > 0 && _trySpendWorldDp is not null && !_trySpendWorldDp(giftCost, $"星域送礼给 {npcId}"))
				return FailLocked($"DP 不足（送礼需 {giftCost} DP）。");

			if (action == AlterSphereGalActionKind.JointDuty)
			{
				if (!tile.AssignedNpcIds.Contains(npcId, StringComparer.OrdinalIgnoreCase))
				{
					if (tile.AssignedNpcIds.Count >= 2)
						tile.AssignedNpcIds.RemoveAt(0);
					tile.AssignedNpcIds.Add(npcId);
				}
			}

			_state.NpcEmpathyBonus.TryGetValue(npcId, out int curBonus);
			_state.NpcEmpathyBonus[npcId] = curBonus + favorGain;
			_addNpcFavor?.Invoke(npcId, favorGain);

			int xpGain = 20;
			ApplyReconstructionXpLocked(xpGain);
			AdvanceTileProgressLocked(tile, 25);

			string charaName = _catalog.Attractions.TryGetValue(npcId, out var aDef) ? aDef.DisplayName : npcId;
			string actionLabel = action switch
			{
				AlterSphereGalActionKind.Gift => "赠礼共情",
				AlterSphereGalActionKind.JointDuty => "联合值班（可选经营产出 +20%）",
				AlterSphereGalActionKind.TeamUp => "组队同步",
				_ => "深度交谈",
			};

			// Gal / 羁绊流顺带提供共情信用减免，让纯剧情/角色党日常互动也能推进还债
			int empathyBase = favorGain * 4;
			(long debtRelief, string milestoneNote) = ApplyDebtRepaymentLocked(empathyBase, AlterSphereDebtRoute.BondCommission, $"共情互动信用减免：{charaName}", scaleWithRulesEngine: true);

			string msg = $"💗 在「{GetTileNameLocked(tile.TileDefId)}」与「{charaName}」进行{actionLabel}：共情好感 +{favorGain}，重构经验 +{xpGain}，羁绊减免债务 {AlterSphereFormatters.FormatCompactDp(debtRelief)} DP！{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				true, msg, updated, updated.LastDiff,
				GrantedXp: xpGain, GrantedFavor: favorGain,
				DebtPaidDp: debtRelief, DebtRoute: AlterSphereDebtRoute.BondCommission);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>Gal / 羁绊流核心还债动作：在地块上完成角色委托或触发搭档债务减免担保（每位角色每日限 1 次防刷）。</summary>
	public AlterSphereActionOutcome CompleteBondCommission(int x, int y, string npcId)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (string.IsNullOrWhiteSpace(npcId))
				return FailLocked("请先选择要执行委托的角色。");

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 为空，请先放置或选择角色所在地块。");

			if (_state.SameDayBondCommissionNpcIds.Contains(npcId, StringComparer.OrdinalIgnoreCase))
				return FailLocked("今日已完成该角色的羁绊委托/信用减免，请推进至次日或与其他角色互动。");

			_state.SameDayBondCommissionNpcIds.Add(npcId);
			_state.NpcEmpathyBonus.TryGetValue(npcId, out int curEmpathy);
			bool isAttractedHere = _snapshot.Cells
				.FirstOrDefault(c => c.X == x && c.Y == y)?
				.AttractedCharacters.Any(c => string.Equals(c.CharacterId, npcId, StringComparison.OrdinalIgnoreCase)) == true;

			int favorGain = isAttractedHere ? 20 : 12;
			_state.NpcEmpathyBonus[npcId] = curEmpathy + favorGain;
			_addNpcFavor?.Invoke(npcId, favorGain);

			int rewardDp = 160 + Math.Min(600, (curEmpathy + favorGain) * 3) + _state.ReconstructionLevel * 35;
			int rewardRep = 8 + (isAttractedHere ? 4 : 0);
			int xpGain = 45;
			GrantEconomyToWorldLocked(rewardDp, rewardRep, $"星域角色羁绊委托：{npcId}");
			ApplyReconstructionXpLocked(xpGain);
			AdvanceTileProgressLocked(tile, 35);

			int debtCreditBase = rewardDp * 3 + (isAttractedHere ? 200 : 0);
			string charaName = _catalog.Attractions.TryGetValue(npcId, out var aDef) ? aDef.DisplayName : npcId;
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(debtCreditBase, AlterSphereDebtRoute.BondCommission, $"角色委托与搭档担保减免：{charaName}", scaleWithRulesEngine: true);

			string msg = $"💌 完成「{charaName}」的羁绊委托并触发搭档债务减免：+{rewardDp} DP、共情 +{favorGain}，羁绊路线削减债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP！{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				true, msg, updated, updated.LastDiff,
				GrantedDp: rewardDp, GrantedRep: rewardRep, GrantedXp: xpGain, GrantedFavor: favorGain,
				DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.BondCommission);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>打牌/赏金流还债入口：将决斗赛、踢馆对决或悬赏委托赢得的赏金直接折算偿还 2 亿 DP 债务（无需任何经营操作）。</summary>
	public AlterSphereActionOutcome SubmitDuelBountyForDebt(long bountyDp, string sourceLabel = "决斗悬赏委托")
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (bountyDp <= 0)
				return FailLocked("决斗赏金金额必须大于 0。");

			string safeLabel = string.IsNullOrWhiteSpace(sourceLabel) ? "决斗悬赏委托" : sourceLabel.Trim();
			int cappedBase = (int)Math.Min(int.MaxValue / 4, bountyDp);
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(cappedBase, AlterSphereDebtRoute.DuelBounty, safeLabel, scaleWithRulesEngine: true);

			string msg = $"⚔ 【打牌赏金流】{safeLabel}已入账，冲抵 2 亿债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP（剩余 {AlterSphereFormatters.FormatCompactDp(_state.RemainingDebtDp)} DP）！{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.DuelBounty);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>手动钱包还债：随时动用玩家手中可用 DP 主动偿还债务（amountDp &lt;= 0 时自动偿还当前全部可用余额）。</summary>
	public AlterSphereActionOutcome RepayDebtFromWallet(long amountDp = 0)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (_state.RemainingDebtDp <= 0)
				return FailLocked("🎉 2 亿 DP 箱庭债务已全部清偿，无需继续还款！");

			long desired = amountDp;
			if (desired <= 0)
				desired = _getWorldDp?.Invoke() ?? 0;

			if (desired <= 0)
				return FailLocked("当前钱包可用 DP 不足，可通过打牌赏金、探索淘金、角色委托或可选经营获取 DP。");

			long payable = Math.Min(desired, _state.RemainingDebtDp);
			int spendInt = (int)Math.Min(int.MaxValue, payable);
			if (_trySpendWorldDp is not null && !_trySpendWorldDp(spendInt, "主动偿还箱庭 2 亿 DP 债务"))
				return FailLocked($"钱包余额不足，无法支付 {AlterSphereFormatters.FormatCompactDp(spendInt)} DP。");

			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(spendInt, AlterSphereDebtRoute.DirectWallet, "钱包主动还款", scaleWithRulesEngine: false);
			string msg = $"💳 已从钱包主动偿还 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP（剩余债务 {AlterSphereFormatters.FormatCompactDp(_state.RemainingDebtDp)} DP）！{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.DirectWallet);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>
	/// 应对涂山三姐妹「每月上门催债」：支持钱包直付、利息滚动延期（绝不破产死局），
	/// 以及涂山清芷（利息重组/杂务抵扣）、涂山绯樱（决斗胜场抵息）、涂山若桃（委托/日常折算利息）三条专属刀子嘴豆腐心活路。
	/// </summary>
	public AlterSphereActionOutcome ResolveMonthlyCollection(AlterSphereDebtReliefKind reliefKind)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (_state.RemainingDebtDp <= 0)
			{
				_state.MonthlyBillDuePending = false;
				return FailLocked("2 亿 DP 债务已全部清偿，涂山三姐妹已注销你的催收账单！");
			}

			long due = _state.MonthlyMinimumDueDp > 0
				? _state.MonthlyMinimumDueDp
				: ComputeMonthlyBillDueLocked();
			long debtPaid = 0L;
			int grantedDp = 0;
			int grantedFavor = 0;
			string milestoneNote = "";
			string msg;
			AlterSphereDebtRoute? appliedRoute = null;

			switch (reliefKind)
			{
				case AlterSphereDebtReliefKind.PayFromWallet:
				{
					int walletAvail = Math.Max(0, _getWorldDp?.Invoke() ?? 0);
					int payNow = (int)Math.Min(walletAvail, Math.Min(int.MaxValue, due));
					if (payNow > 0 && (_trySpendWorldDp is null || _trySpendWorldDp(payNow, "涂山月度催债账单直付")))
					{
						(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(payNow, AlterSphereDebtRoute.DirectWallet, "涂山月度账单钱包直付", scaleWithRulesEngine: false);
						appliedRoute = AlterSphereDebtRoute.DirectWallet;
					}
					long unpaid = Math.Max(0L, due - debtPaid);
					if (unpaid > 0)
					{
						long rolloverInterest = ComputeCappedRolloverInterestLocked(unpaid);
						_state.AccruedInterestDp += rolloverInterest;
						_state.InterestRolloverCount++;
						msg = $"涂山月度催收已结清钱包可付部分 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP，未足额部分转入利息滚动（+{AlterSphereFormatters.FormatCompactDp(rolloverInterest)} DP 滚存息，下月继续）。{milestoneNote}";
					}
					else
					{
						_addNpcFavor?.Invoke("tushan_qingzhi", 8);
						grantedFavor = 8;
						msg = $"涂山清芷核对账本后盖下结清红章：当月账单 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP 已按期付清！{milestoneNote}";
					}
					break;
				}
				case AlterSphereDebtReliefKind.QingzhiInterestRestructure:
				{
					long interestWaived = Math.Max(150_000L, _state.AccruedInterestDp * 45L / 100L);
					long actualWaived = Math.Min(_state.AccruedInterestDp, interestWaived);
					_state.AccruedInterestDp = Math.Max(0L, _state.AccruedInterestDp - actualWaived);
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(450, AlterSphereDebtRoute.BondCommission, "涂山清芷·利息重组与账房杂务抵扣", scaleWithRulesEngine: true);
					appliedRoute = AlterSphereDebtRoute.BondCommission;
					grantedFavor = 10;
					_addNpcFavor?.Invoke("tushan_qingzhi", grantedFavor);
					msg = $"【涂山清芷 · 利息重组】清芷嘴上训了一顿「下不为例」，却批下利息重组并让你帮理旧账抵扣：减免滚存息 {AlterSphereFormatters.FormatCompactDp(actualWaived)} DP，杂务核销债务 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP（清芷好感 +{grantedFavor}；她一认真又把红章盖歪了半寸）。{milestoneNote}";
					break;
				}
				case AlterSphereDebtReliefKind.FeiyingDuelOffset:
				{
					long interestWaived = Math.Max(200_000L, _state.AccruedInterestDp * 55L / 100L);
					long actualWaived = Math.Min(_state.AccruedInterestDp, interestWaived);
					_state.AccruedInterestDp = Math.Max(0L, _state.AccruedInterestDp - actualWaived);
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(520, AlterSphereDebtRoute.DuelBounty, "涂山绯樱·决斗胜场实战抵息", scaleWithRulesEngine: true);
					appliedRoute = AlterSphereDebtRoute.DuelBounty;
					grantedFavor = 10;
					_addNpcFavor?.Invoke("tushan_feiying", grantedFavor);
					msg = $"【涂山绯樱 · 实战抵息】绯樱抱着手臂冷哼一声准你用牌桌战绩抵息：核销滚存息 {AlterSphereFormatters.FormatCompactDp(actualWaived)} DP，战绩赏金冲抵本金 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP（绯樱好感 +{grantedFavor}；顺口夸她一句飒爽她当场炸毛红了脸）。{milestoneNote}";
					break;
				}
				case AlterSphereDebtReliefKind.RuotaoCommissionOffset:
				{
					long interestWaived = Math.Max(180_000L, _state.AccruedInterestDp * 50L / 100L);
					long actualWaived = Math.Min(_state.AccruedInterestDp, interestWaived);
					_state.AccruedInterestDp = Math.Max(0L, _state.AccruedInterestDp - actualWaived);
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(480, AlterSphereDebtRoute.BondCommission, "涂山若桃·委托情报与公寓日常折息", scaleWithRulesEngine: true);
					appliedRoute = AlterSphereDebtRoute.BondCommission;
					grantedDp = 120;
					GrantEconomyToWorldLocked(grantedDp, 4, "涂山若桃暗中塞来的高薪委托回扣");
					grantedFavor = 10;
					_addNpcFavor?.Invoke("tushan_ruotao", grantedFavor);
					msg = $"【涂山若桃 · 委托折息】若桃把账算得噼啪作响却悄悄往你手里塞了生活补贴：折免利息 {AlterSphereFormatters.FormatCompactDp(actualWaived)} DP、委托抵债 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP、附赠 +{grantedDp} DP（若桃好感 +{grantedFavor}）。{milestoneNote}";
					break;
				}
				default:
				{
					long rolloverInterest = ComputeCappedRolloverInterestLocked(due);
					_state.AccruedInterestDp += rolloverInterest;
					_state.InterestRolloverCount++;
					msg = $"【利息滚动延期】当月账单转入利息滚动（新增滚存息 +{AlterSphereFormatters.FormatCompactDp(rolloverInterest)} DP，累计滚存 {_state.InterestRolloverCount} 次），催收日顺延 30 日——可继续自由通过打牌、探索、委托或三姐妹互动偿还，绝不触发破产死局！";
					break;
				}
			}

			_state.MonthlyBillDuePending = false;
			_state.MonthlyMinimumDueDp = 0;
			_state.NextCollectionDay = Math.Max(_state.Day + AlterSphereSaveData.DebtCycleDays, _state.NextCollectionDay + AlterSphereSaveData.DebtCycleDays);
			_state.LastCollectionSummary = msg;

			_rulesEngine.TryInvokeBoolRule(
				"on_monthly_debt_collection",
				_state.MonthlyCollectionCount,
				(int)Math.Min(int.MaxValue, _state.RemainingDebtDp),
				reliefKind.ToString().ToLowerInvariant());

			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				true, msg, updated, updated.LastDiff,
				GrantedDp: grantedDp,
				GrantedFavor: grantedFavor,
				DebtPaidDp: debtPaid,
				DebtRoute: appliedRoute);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>轻度 RPG 探索 / 淘金流：携搭档探索功能/险域地块节点，推进重构等级并将回收碎片与遗物直接折价还债。</summary>
	public AlterSphereActionOutcome ExploreTileNode(int x, int y, string? partnerNpcId = null)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked($"坐标 ({x},{y}) 为空，无法探索。");

			AlterSphereCellSnapshot? cs = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			int hazard = cs?.EffectiveHazardLevel ?? 1;
			bool hasPartner = !string.IsNullOrWhiteSpace(partnerNpcId);
			int baseDp = Math.Max(35, (cs?.ProjectedDpYield ?? 50) / 2 + hazard * 18);
			int baseRep = Math.Max(4, (cs?.ProjectedRepYield ?? 6) / 2 + hazard * 2);
			int xpGain = 35 + hazard * 15 + (hasPartner ? 15 : 0);
			int favorGain = hasPartner ? 12 + hazard * 2 : 0;

			GrantEconomyToWorldLocked(baseDp, baseRep, $"探索星域节点：{GetTileNameLocked(tile.TileDefId)}");
			if (hasPartner)
				_addNpcFavor?.Invoke(partnerNpcId!, favorGain);

			int prevReconLv = _state.ReconstructionLevel;
			ApplyReconstructionXpLocked(xpGain);
			bool tileLeveledUp = AdvanceTileProgressLocked(tile, 40 + hazard * 10);

			// Exploration / Treasure Route: liquidate recovered reconstruction shards & relics directly toward 200M debt
			int relicLiquidationBase = baseDp + hazard * 45 + (hasPartner ? 35 : 0);
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(relicLiquidationBase, AlterSphereDebtRoute.Exploration, $"探索淘金变现：{GetTileNameLocked(tile.TileDefId)}", scaleWithRulesEngine: true);

			string lvNote = _state.ReconstructionLevel > prevReconLv
				? $" 🎉 主角重构等级提升至 Lv.{_state.ReconstructionLevel}！"
				: "";
			string tileLvNote = tileLeveledUp ? $" 地块升至 Lv.{tile.Level}！" : "";
			string partnerNote = hasPartner ? $"（搭档共情 +{favorGain}）" : "";

			string msg = $"🧭 探索「{GetTileNameLocked(tile.TileDefId)}」(险域★{hazard}) 回收重构碎片：+{baseDp} DP、+{baseRep} 口碑、遗物折价还债 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP{partnerNote}。{tileLvNote}{lvNote}{milestoneNote}";
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				Success: true,
				Message: msg,
				Snapshot: updated,
				Diff: updated.LastDiff,
				GrantedDp: baseDp,
				GrantedRep: baseRep,
				GrantedXp: xpGain,
				GrantedFavor: favorGain,
				DebtPaidDp: debtPaid,
				DebtRoute: AlterSphereDebtRoute.Exploration);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	/// <summary>生成传递给决斗层（YGOProSharp / EraDuelBridgeService / EraScript）的完整场地与相邻连锁修正包。</summary>
	public AlterSphereDuelModifierBundle BuildDuelModifierBundle(int x, int y, string partnerNpcId = "")
	{
		lock (_sync)
		{
			AlterSphereCellSnapshot? cs = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			if (cs is null || !cs.HasTile || !_catalog.TryGetTile(cs.TileDefId, out AlterSphereTileDef? def) || def is null)
			{
				return new AlterSphereDuelModifierBundle(
					X: x,
					Y: y,
					TileDefId: "",
					TileName: "星域虚空",
					PrimaryAttribute: AlterSphereAttribute.Light,
					ResonanceTier: AlterSphereResonanceTier.None,
					ResonanceClusterSize: 0,
					AttributeAtkBonus: 0,
					FieldHookId: "field_void",
					FieldSummary: "标准星域规则",
					ActiveReactions: [],
					RuleHookIds: ["field_void"],
					RestrictsGraveyard: false,
					AcceleratesFusion: false,
					AppliesWaterPressure: false,
					FlipsPolarityCost: false,
					RotatesStormState: false,
					EnablesMutantFusion: false,
					SupportGraceStacks: _state.SupportGraceStacks,
					BonusStartLp: _state.SupportGraceStacks * 1000,
					BonusStartHand: _state.SupportGraceStacks >= 2 ? 1 : 0,
					ReconstructionLevel: _state.ReconstructionLevel,
					PartnerNpcId: partnerNpcId);
			}

			AlterSphereResonanceGroup? group = _snapshot.ResonanceGroups.FirstOrDefault(g => string.Equals(g.GroupId, cs.ResonanceGroupId, StringComparison.OrdinalIgnoreCase));
			bool restrictsGy = false, accelFusion = false, waterPressure = false, flipsPolarity = false, rotatesStorm = false, mutantFusion = false;
			foreach (AlterSphereActiveReaction rx in cs.ActiveReactions)
			{
				if (_catalog.Reactions.TryGetValue(rx.ReactionId, out AlterSphereReactionDef? rxDef))
				{
					restrictsGy |= rxDef.RestrictsGraveyard;
					accelFusion |= rxDef.AcceleratesFusion;
					waterPressure |= rxDef.AppliesWaterPressure;
					flipsPolarity |= rxDef.FlipsPolarityCost;
					rotatesStorm |= rxDef.RotatesStormState;
					mutantFusion |= rxDef.EnablesMutantFusion;
				}
			}

			int bonusLp = _state.SupportGraceStacks * 1000 + Math.Max(0, _state.ReconstructionLevel - 1) * 200;
			int bonusHand = _state.SupportGraceStacks >= 2 ? 1 : 0;

			string scriptNote = "";
			if (_rulesEngine.TryInvokeString(
				    "on_altersphere_duel_modifiers",
				    out string note,
				    def.Id,
				    cs.ResonanceTier.ToString().ToLowerInvariant(),
				    cs.ActiveReactions.Count > 0 ? cs.ActiveReactions[0].ReactionId : "",
				    _state.SupportGraceStacks) &&
			    !string.IsNullOrWhiteSpace(note))
			{
				scriptNote = note.Trim();
			}

			return new AlterSphereDuelModifierBundle(
				X: x,
				Y: y,
				TileDefId: def.Id,
				TileName: def.Name,
				PrimaryAttribute: def.Attribute,
				ResonanceTier: cs.ResonanceTier,
				ResonanceClusterSize: cs.ResonanceClusterSize,
				AttributeAtkBonus: group?.AttributeAtkBonus ?? 0,
				FieldHookId: def.DuelFieldHookId,
				FieldSummary: def.DuelFieldSummary,
				ActiveReactions: cs.ActiveReactions,
				RuleHookIds: cs.DuelRuleHookIds,
				RestrictsGraveyard: restrictsGy,
				AcceleratesFusion: accelFusion,
				AppliesWaterPressure: waterPressure,
				FlipsPolarityCost: flipsPolarity,
				RotatesStormState: rotatesStorm,
				EnablesMutantFusion: mutantFusion,
				SupportGraceStacks: _state.SupportGraceStacks,
				BonusStartLp: bonusLp,
				BonusStartHand: bonusHand,
				ReconstructionLevel: _state.ReconstructionLevel,
				PartnerNpcId: partnerNpcId,
				ScriptOverrideNote: scriptNote);
		}
	}

	/// <summary>记录地块决斗胜负：胜场推进重构等级/地块成长与赏金；败场自动叠加「防卡关支援缓和」供下次决斗增益。</summary>
	public AlterSphereActionOutcome RecordTileDuelOutcome(int x, int y, bool playerWon, string? partnerNpcId = null)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			string tileName = tile is not null ? GetTileNameLocked(tile.TileDefId) : "星域虚空";

			if (playerWon)
			{
				_state.ConsecutiveDefeats = 0;
				_state.SupportGraceStacks = 0;

				AlterSphereCellSnapshot? cs = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
				int dp = Math.Max(100, (cs?.ProjectedDpYield ?? 80) + (cs?.ActiveReactions.Count ?? 0) * 45);
				int rep = Math.Max(10, (cs?.ProjectedRepYield ?? 8) + (cs?.ActiveReactions.Count ?? 0) * 5);
				int xp = 60 + (cs?.EffectiveHazardLevel ?? 1) * 20;
				int favor = string.IsNullOrWhiteSpace(partnerNpcId) ? 0 : 18;

				GrantEconomyToWorldLocked(dp, rep, $"星域决斗胜场：{tileName}");
				if (!string.IsNullOrWhiteSpace(partnerNpcId))
					_addNpcFavor?.Invoke(partnerNpcId, favor);
				ApplyReconstructionXpLocked(xp);
				if (tile is not null)
					AdvanceTileProgressLocked(tile, 55);

				// Victory rewards a fresh tile card if hand isn't overflowing
				if (_state.HandCards.Count < 8)
					DrawOneFromPoolLocked();

				// Duel Bounty Route: duel wins pay down 200M debt directly even if player ignores management!
				int bountyCreditBase = dp + (cs?.EffectiveHazardLevel ?? 1) * 40 + (cs?.ActiveReactions.Count ?? 0) * 60;
				(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(bountyCreditBase, AlterSphereDebtRoute.DuelBounty, $"星域决斗胜场赏金：{tileName}", scaleWithRulesEngine: true);

				string msg = $"🏆 「{tileName}」场地决斗获胜！+{dp} DP、+{rep} 口碑、赏金还债 {AlterSphereFormatters.FormatCompactDp(debtPaid)} DP，并补给 1 张地块卡。{milestoneNote}";
				AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
				outcome = new AlterSphereActionOutcome(
					true, msg, updated, updated.LastDiff,
					GrantedDp: dp, GrantedRep: rep, GrantedXp: xp, GrantedFavor: favor,
					DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.DuelBounty);
			}
			else
			{
				_state.ConsecutiveDefeats++;
				_state.SupportGraceStacks = Math.Min(MaxSupportGraceStacks, _state.SupportGraceStacks + 1);
				int consolationDp = 40;
				int xp = 20;
				GrantEconomyToWorldLocked(consolationDp, 2, $"星域决斗复盘补给：{tileName}");
				ApplyReconstructionXpLocked(xp);

				int bonusLp = _state.SupportGraceStacks * 1000;
				string handHint = _state.SupportGraceStacks >= 2 ? "、起手手牌 +1" : "";
				string msg = $"🛡 虽败犹荣：已激活「星域支援缓和 ×{_state.SupportGraceStacks}」（下次决斗 LP +{bonusLp}{handHint}），并获得复盘补给 +{consolationDp} DP。";
				AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
				outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: consolationDp, GrantedRep: 2, GrantedXp: xp);
			}
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	// =========================================================================
	// 5. IEraAlterSphereScriptHost Implementation (Roslyn [EraModule("AlterSphere")])
	// =========================================================================

	int IEraAlterSphereScriptHost.GridWidth { get { lock (_sync) return _state.Width; } }
	int IEraAlterSphereScriptHost.GridHeight { get { lock (_sync) return _state.Height; } }
	int IEraAlterSphereScriptHost.CurrentDay { get { lock (_sync) return _state.Day; } }
	string IEraAlterSphereScriptHost.CurrentTimeSlot { get { lock (_sync) return _state.TimeSlot.ToString().ToLowerInvariant(); } }
	int IEraAlterSphereScriptHost.CycleIndex { get { lock (_sync) return _state.CycleIndex; } }
	int IEraAlterSphereScriptHost.TotalProsperity { get { lock (_sync) return _snapshot.TotalProsperity; } }
	int IEraAlterSphereScriptHost.PlacedTileCount { get { lock (_sync) return _snapshot.PlacedTileCount; } }
	int IEraAlterSphereScriptHost.ActiveReactionCount { get { lock (_sync) return _snapshot.ActiveReactions.Count; } }
	int IEraAlterSphereScriptHost.ReconstructionLevel { get { lock (_sync) return _state.ReconstructionLevel; } }
	int IEraAlterSphereScriptHost.SupportGraceStacks { get { lock (_sync) return _state.SupportGraceStacks; } }
	long IEraAlterSphereScriptHost.RemainingDebtDp { get { lock (_sync) return _state.RemainingDebtDp; } }
	double IEraAlterSphereScriptHost.DebtProgressPercent
	{
		get
		{
			lock (_sync)
			{
				long init = Math.Max(1L, _state.InitialDebtDp);
				return Math.Clamp(_state.TotalPaidDebtDp * 100.0 / init, 0.0, 100.0);
			}
		}
	}
	string IEraAlterSphereScriptHost.ManagementModeKey
	{
		get
		{
			lock (_sync)
			{
				return _state.ManagementMode switch
				{
					AlterSphereManagementMode.HandsOffAuto => "hands_off_auto",
					AlterSphereManagementMode.ActiveTycoon => "active_tycoon",
					_ => "optional_standard",
				};
			}
		}
	}

	long IEraAlterSphereScriptHost.CreditDebtRepaymentFromScript(long amountDp, string routeKey, string reason)
	{
		if (amountDp <= 0)
			return 0;
		long paid;
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			AlterSphereDebtRoute route = AlterSphereFormatters.ParseDebtRoute(routeKey, AlterSphereDebtRoute.BondCommission);
			(paid, string milestoneNote) = ApplyDebtRepaymentLocked(amountDp, route, string.IsNullOrWhiteSpace(reason) ? "脚本事件还债" : reason, scaleWithRulesEngine: false);
			updated = RecalculateLocked($"✦ 脚本结算【{AlterSphereFormatters.GetDebtRouteLabel(route)}】减免债务 {AlterSphereFormatters.FormatCompactDp(paid)} DP。{milestoneNote}", previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
		return paid;
	}

	bool IEraAlterSphereScriptHost.IsMonthlyBillDue { get { lock (_sync) return _state.MonthlyBillDuePending && _state.RemainingDebtDp > 0; } }
	int IEraAlterSphereScriptHost.NextCollectionDay { get { lock (_sync) return _state.NextCollectionDay > 0 ? _state.NextCollectionDay : AlterSphereSaveData.DebtCycleDays; } }
	long IEraAlterSphereScriptHost.AccruedInterestDp { get { lock (_sync) return Math.Max(0L, _state.AccruedInterestDp); } }
	int IEraAlterSphereScriptHost.InterestRolloverCount { get { lock (_sync) return Math.Max(0, _state.InterestRolloverCount); } }

	string IEraAlterSphereScriptHost.ResolveMonthlyBillFromScript(string reliefKey)
	{
		AlterSphereDebtReliefKind kind = AlterSphereFormatters.ParseDebtRelief(reliefKey, AlterSphereDebtReliefKind.InterestRolloverExtend);
		AlterSphereActionOutcome res = ResolveMonthlyCollection(kind);
		return res.Message;
	}

	string IEraAlterSphereScriptHost.GetTileIdAt(int x, int y)
	{
		lock (_sync)
			return FindPlacedAtLocked(x, y)?.TileDefId ?? "";
	}

	bool IEraAlterSphereScriptHost.HasReactionActive(string reactionId)
	{
		lock (_sync)
			return _snapshot.ActiveReactions.Any(r => string.Equals(r.ReactionId, reactionId, StringComparison.OrdinalIgnoreCase));
	}

	string IEraAlterSphereScriptHost.GetResonanceTierAt(int x, int y)
	{
		lock (_sync)
			return (_snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y)?.ResonanceTier ?? AlterSphereResonanceTier.None).ToString().ToLowerInvariant();
	}

	int IEraAlterSphereScriptHost.GetAttractedCountAt(int x, int y)
	{
		lock (_sync)
			return _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y)?.AttractedCharacters.Count ?? 0;
	}

	bool IEraAlterSphereScriptHost.GrantTileCard(string tileDefId)
	{
		if (!_catalog.TryGetTile(tileDefId, out _))
			return false;
		GrantTileCardToHand(tileDefId);
		return true;
	}

	bool IEraAlterSphereScriptHost.SetTileLocked(int x, int y, bool locked, string reason) =>
		SetTileLock(x, y, locked, reason).Success;

	bool IEraAlterSphereScriptHost.RegisterDynamicReaction(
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
		int prosperityBonus)
	{
		if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(tagA) || string.IsNullOrWhiteSpace(tagB))
			return false;
		AlterSphereSnapshot updated;
		lock (_sync)
		{
			_catalog.RegisterReaction(new AlterSphereReactionDef(
				Id: id.Trim(),
				Name: string.IsNullOrWhiteSpace(name) ? id.Trim() : name.Trim(),
				Kind: AlterSphereFormatters.ParseReactionKind(kindKey),
				Priority: priority,
				RequiredTagA: tagA.Trim().ToLowerInvariant(),
				RequiredTagB: tagB.Trim().ToLowerInvariant(),
				AccentHex: "#38E1FF",
				Description: duelSummary,
				DuelRuleId: string.IsNullOrWhiteSpace(duelRuleId) ? $"rule_{id.Trim()}" : duelRuleId.Trim(),
				DuelRuleSummary: duelSummary,
				ExplorationEffectSummary: duelSummary,
				DpBonusDelta: dpBonus,
				RepBonusDelta: repBonus,
				ProsperityBonusDelta: prosperityBonus,
				HazardDelta: 0,
				AttractedCharacterTags: [tagA.Trim().ToLowerInvariant(), tagB.Trim().ToLowerInvariant()],
				SourceFile: "<script>"));
			updated = RecalculateLocked($"✦ 脚本注册了动态跨场地反应「{name}」。", previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
		return true;
	}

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
			// Seed an immediately playable starter cluster so players can experience free editing & reactions right away!
			data.PlacedTiles.Add(new AlterSpherePlacedTile
			{
				InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{AlterSphereCatalog.TileLightSanctum}",
				TileDefId = AlterSphereCatalog.TileLightSanctum,
				X = 1,
				Y = 1,
				Level = 1,
			});
			data.PlacedTiles.Add(new AlterSpherePlacedTile
			{
				InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{AlterSphereCatalog.TileAzureOcean}",
				TileDefId = AlterSphereCatalog.TileAzureOcean,
				X = 2,
				Y = 1,
				Level = 1,
			});
			data.PlacedTiles.Add(new AlterSpherePlacedTile
			{
				InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{AlterSphereCatalog.TileStarlightPlaza}",
				TileDefId = AlterSphereCatalog.TileStarlightPlaza,
				X = 1,
				Y = 2,
				Level = 1,
			});

			// Starter hand covers multiple reaction triggers (SunkenMetropolis, DarkCorridor, FusionGate, UndeadDomain, GraveSealValley)
			string[] starterHand =
			[
				AlterSphereCatalog.TileSunkenMetropolis,
				AlterSphereCatalog.TileDarkCorridor,
				AlterSphereCatalog.TileFusionGate,
				AlterSphereCatalog.TileUndeadDomain,
				AlterSphereCatalog.TileGraveSealValley,
				AlterSphereCatalog.TileSkySanctuary,
			];
			foreach (string tileId in starterHand)
			{
				if (_catalog.TryGetTile(tileId, out _))
				{
					data.HandCards.Add(new AlterSphereTileCardInstance
					{
						InstanceId = $"tile_{data.NextInstanceSequence++:D4}_{tileId}",
						TileDefId = tileId,
						Level = 1,
					});
				}
			}
		}

		return data;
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

	private (bool Granted, int Dp, int Rep) TryClaimDailyPlacementBonusLocked(string instanceId, string tileName)
	{
		if (_state.SameDayClaimedInstanceIds.Contains(instanceId, StringComparer.OrdinalIgnoreCase))
			return (false, 0, 0);

		_state.SameDayClaimedInstanceIds.Add(instanceId);
		GrantEconomyToWorldLocked(DailyFirstPlaceDpBonus, DailyFirstPlaceRepBonus, $"星域今日首置：{tileName}");
		return (true, DailyFirstPlaceDpBonus, DailyFirstPlaceRepBonus);
	}

	private void GrantEconomyToWorldLocked(int dp, int rep, string reason)
	{
		if (dp > 0) _addWorldDp?.Invoke(dp, reason);
		if (rep > 0) _addWorldRep?.Invoke(rep, reason);
		_emitWorldLog?.Invoke("EgoAlterSphere", reason, "#38E1FF");
	}

	private int ResolveReforgeCostLocked()
	{
		if (_getWorldDp is not null && _getWorldDp() < 50)
			return 0;
		return LowCostReforgeDpCost;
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

	private AlterSpherePlacedTile? FindAdjacentUnlockedMergePartnerLocked(AlterSpherePlacedTile anchor, AlterSphereTileDef anchorDef)
	{
		AlterSpherePlacedTile? sameAttrCandidate = null;
		AlterSphereCellSnapshot? anchorSnap = _snapshot.Cells.FirstOrDefault(c => c.X == anchor.X && c.Y == anchor.Y);
		bool anchorInDomain = anchorSnap?.ResonanceTier == AlterSphereResonanceTier.Domain;

		(int Dx, int Dy)[] dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
		foreach (var (dx, dy) in dirs)
		{
			AlterSpherePlacedTile? nb = FindPlacedAtLocked(anchor.X + dx, anchor.Y + dy);
			if (nb is null || nb.IsLocked)
				continue;

			// Exact same tile type always merges cleanly!
			if (string.Equals(nb.TileDefId, anchor.TileDefId, StringComparison.OrdinalIgnoreCase))
				return nb;

			// Or same-attribute Domain Resonance (3+ cluster) dimensional merge!
			if (anchorInDomain && sameAttrCandidate is null &&
			    _catalog.TryGetTile(nb.TileDefId, out AlterSphereTileDef? nbDef) &&
			    nbDef is not null && nbDef.Attribute == anchorDef.Attribute)
			{
				sameAttrCandidate = nb;
			}
		}

		return sameAttrCandidate;
	}

	private void EnsureDrawPoolPopulatedLocked()
	{
		if (_state.DrawPoolTileIds.Count >= 4)
			return;
		foreach (AlterSphereTileDef def in _catalog.GetOrderedTiles())
			_state.DrawPoolTileIds.Add(def.Id);
	}

	private void ShuffleDrawPoolLocked()
	{
		EnsureDrawPoolPopulatedLocked();
		for (int i = _state.DrawPoolTileIds.Count - 1; i > 0; i--)
		{
			int j = _rng.Next(i + 1);
			(_state.DrawPoolTileIds[i], _state.DrawPoolTileIds[j]) = (_state.DrawPoolTileIds[j], _state.DrawPoolTileIds[i]);
		}
	}

	private AlterSphereTileCardInstance? DrawOneFromPoolLocked(HashSet<string>? avoidDefIds = null)
	{
		EnsureDrawPoolPopulatedLocked();
		if (_state.DrawPoolTileIds.Count == 0)
			return null;

		int pickIdx = -1;
		if (avoidDefIds is { Count: > 0 })
		{
			for (int i = 0; i < _state.DrawPoolTileIds.Count; i++)
			{
				if (!avoidDefIds.Contains(_state.DrawPoolTileIds[i]) && _catalog.TryGetTile(_state.DrawPoolTileIds[i], out _))
				{
					pickIdx = i;
					break;
				}
			}
		}

		if (pickIdx < 0)
		{
			for (int i = 0; i < _state.DrawPoolTileIds.Count; i++)
			{
				if (_catalog.TryGetTile(_state.DrawPoolTileIds[i], out _))
				{
					pickIdx = i;
					break;
				}
			}
		}

		if (pickIdx < 0)
			return null;

		string tileDefId = _state.DrawPoolTileIds[pickIdx];
		_state.DrawPoolTileIds.RemoveAt(pickIdx);

		var card = new AlterSphereTileCardInstance
		{
			InstanceId = AllocateInstanceIdLocked(tileDefId),
			TileDefId = tileDefId,
			Level = 1,
		};
		_state.HandCards.Add(card);
		return card;
	}

	private string AllocateInstanceIdLocked(string tileDefId) =>
		$"tile_{_state.NextInstanceSequence++:D4}_{tileDefId}";

	private bool IsInBoundsLocked(int x, int y) =>
		x >= 0 && x < _state.Width && y >= 0 && y < _state.Height;

	private AlterSpherePlacedTile? FindPlacedAtLocked(int x, int y) =>
		_state.PlacedTiles.FirstOrDefault(t => t.X == x && t.Y == y);

	private string GetTileNameLocked(string tileDefId) =>
		_catalog.TryGetTile(tileDefId, out AlterSphereTileDef? def) && def is not null ? def.Name : tileDefId;

	private static string FormatLockReason(string? reason) =>
		string.IsNullOrWhiteSpace(reason) ? "关键事件锁定" : reason;

	private string CheckMonthlyCollectionDueLocked()
	{
		if (_state.RemainingDebtDp <= 0)
		{
			_state.MonthlyBillDuePending = false;
			return "";
		}
		if (_state.NextCollectionDay <= 0)
			_state.NextCollectionDay = AlterSphereSaveData.DebtCycleDays;
		if (_state.Day < _state.NextCollectionDay || _state.MonthlyBillDuePending)
			return "";

		_state.MonthlyCollectionCount++;
		_state.MonthlyMinimumDueDp = ComputeMonthlyBillDueLocked();
		_state.MonthlyBillDuePending = true;
		string dueText = AlterSphereFormatters.FormatCompactDp(_state.MonthlyMinimumDueDp);
		_state.LastCollectionSummary = $"第 {_state.Day} 日（第 {_state.MonthlyCollectionCount} 期月度催债）：涂山清芷、涂山绯樱、涂山若桃上门核对 2 亿 DP 账单（本期基准应还 {dueText} DP），支持钱包直付、三姐妹特色抵息或利息滚动延期！";
		_emitWorldLog?.Invoke("涂山三姐妹 · 月度催债上门", _state.LastCollectionSummary, "#FB7185");
		return $" 【月度催债上门：本期基准 {dueText} DP，可找涂山三姐妹抵息或利息滚动延期】";
	}

	private long ComputeMonthlyBillDueLocked()
	{
		long rem = _state.RemainingDebtDp;
		if (rem <= 0)
			return 0L;

		int remWan = (int)Math.Clamp(rem / 10_000L, 1L, int.MaxValue / 4);
		if (_rulesEngine.LoadedScriptCount > 0 &&
		    _rulesEngine.TryInvokeInt(
			    "calc_monthly_debt_bill",
			    out int scriptedBillDp,
			    remWan,
			    _state.InterestRolloverCount,
			    Math.Max(1, _state.MonthlyCollectionCount)) &&
		    scriptedBillDp > 0)
		{
			return Math.Min(rem, scriptedBillDp);
		}

		// Pure C# fallback: 1.5% monthly interest baseline, softly capped at 3M DP per month so rollover stays approachable
		long raw = rem * AlterSphereSaveData.MonthlyInterestRateBasisPoints / 10_000L;
		return Math.Clamp(raw, 50_000L, Math.Min(rem, 3_000_000L));
	}

	private long ComputeCappedRolloverInterestLocked(long unpaidDueDp)
	{
		long interest = Math.Max(25_000L, unpaidDueDp * 25L / 100L);
		// Hard cap total accrued interest at 20% of initial debt so player can never spiral into an unpayable debt trap
		long maxAccruedCap = Math.Max(1L, _state.InitialDebtDp) / 5L;
		long room = Math.Max(0L, maxAccruedCap - _state.AccruedInterestDp);
		return Math.Min(interest, room);
	}

	private (long AppliedDp, string MilestoneNote) ApplyDebtRepaymentLocked(
		long baseAmountDp,
		AlterSphereDebtRoute route,
		string reason,
		bool scaleWithRulesEngine)
	{
		if (baseAmountDp <= 0 || _state.RemainingDebtDp <= 0)
			return (0L, "");

		string routeKey = route switch
		{
			AlterSphereDebtRoute.Management => "management",
			AlterSphereDebtRoute.DuelBounty => "duel_bounty",
			AlterSphereDebtRoute.Exploration => "exploration",
			AlterSphereDebtRoute.BondCommission => "bond_commission",
			_ => "direct_wallet",
		};
		string modeKey = _state.ManagementMode switch
		{
			AlterSphereManagementMode.HandsOffAuto => "hands_off_auto",
			AlterSphereManagementMode.ActiveTycoon => "active_tycoon",
			_ => "optional_standard",
		};

		long creditAmount = baseAmountDp;
		if (scaleWithRulesEngine)
		{
			int baseInt = (int)Math.Min(int.MaxValue / 40, baseAmountDp);
			if (_rulesEngine.LoadedScriptCount > 0 &&
			    _rulesEngine.TryInvokeInt(
				    "calc_altersphere_debt_repayment",
				    out int scriptedCredit,
				    routeKey,
				    baseInt,
				    _snapshot.TotalProsperity,
				    _state.ReconstructionLevel,
				    modeKey) &&
			    scriptedCredit > 0)
			{
				creditAmount = scriptedCredit;
			}
			else
			{
				// Pure C# strong-typed fallback balancing (zero JSON config, works even headless with no scripts)
				creditAmount = route switch
				{
					AlterSphereDebtRoute.DuelBounty => baseAmountDp * 25L + _state.ReconstructionLevel * 1500L,
					AlterSphereDebtRoute.Exploration => baseAmountDp * 20L + _state.ReconstructionLevel * 1200L,
					AlterSphereDebtRoute.BondCommission => baseAmountDp * 18L + _state.ReconstructionLevel * 1800L,
					AlterSphereDebtRoute.Management =>
						(_state.ManagementMode == AlterSphereManagementMode.ActiveTycoon
							? (baseAmountDp * 15L * 135L) / 100L + _snapshot.TotalProsperity * 120L
							: baseAmountDp * 15L + _snapshot.TotalProsperity * 45L),
					_ => baseAmountDp,
				};
			}
		}

		long remainingBefore = _state.RemainingDebtDp;
		long applied = Math.Min(Math.Max(0L, creditAmount), remainingBefore);
		if (applied <= 0)
			return (0L, "");

		switch (route)
		{
			case AlterSphereDebtRoute.Management:
				_state.PaidViaManagementDp += applied;
				break;
			case AlterSphereDebtRoute.DuelBounty:
				_state.PaidViaDuelBountyDp += applied;
				break;
			case AlterSphereDebtRoute.Exploration:
				_state.PaidViaExplorationDp += applied;
				break;
			case AlterSphereDebtRoute.BondCommission:
				_state.PaidViaBondCommissionDp += applied;
				break;
			default:
				_state.PaidViaDirectWalletDp += applied;
				break;
		}

		long initDebt = Math.Max(1L, _state.InitialDebtDp);
		long remainingAfter = _state.RemainingDebtDp;
		double ratioAfter = Math.Clamp(_state.TotalPaidDebtDp / (double)initDebt, 0.0, 1.0);
		int newStage = AlterSphereRecalcEngine.ComputeDebtMilestoneStage(ratioAfter, remainingAfter == 0);
		string milestoneNote = "";
		if (newStage > _state.DebtMilestoneStage)
		{
			_state.DebtMilestoneStage = newStage;
			ApplyReconstructionXpLocked(newStage * 40);
			_rulesEngine.TryInvokeBoolRule(
				"on_altersphere_debt_milestone",
				newStage,
				(int)Math.Min(int.MaxValue, remainingAfter),
				routeKey);
			milestoneNote = $" ★ 达成债务里程碑【{AlterSphereFormatters.GetDebtMilestoneLabel(newStage)}】！";
			_emitWorldLog?.Invoke("EgoAlterSphere 债务清算", $"{reason} 推动 2 亿 DP 债务迈入新阶段：{AlterSphereFormatters.GetDebtMilestoneLabel(newStage)}。", "#FFD166");
		}

		return (applied, milestoneNote);
	}

	private AlterSphereActionOutcome FailLocked(string message) =>
		new(false, message, _snapshot, AlterSphereRecalcDiff.Empty);

	private static AlterSphereHoverPreview InvalidPreview(int x, int y, string reason) => new(
		IsValid: false,
		OperationLabel: "",
		BlockedReason: reason,
		TargetX: x,
		TargetY: y,
		WouldSwap: false,
		WouldOverwrite: false,
		WouldWarnPendingYield: false,
		DailyPlacementBonusAvailable: false,
		PredictedTargetResonance: AlterSphereResonanceTier.None,
		GainedReactionNames: [],
		LostReactionNames: [],
		PredictedAttractedNames: [],
		ProsperityDelta: 0,
		ProjectedDpDelta: 0,
		ProjectedRepDelta: 0,
		PreviewLines: []);

	public void Dispose()
	{
		_rulesEngine.Dispose();
	}
}
