namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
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
			updated = RecalculateLocked(_content.FormatText("field.action.grant_tile_card_to_hand", ("name", _catalog.Tiles[tileDefId].Name)), previous: _snapshot);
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
				return FailLocked(_content.FormatText("field.action.place_from_hand", ("x", x), ("y", y)));

			int handIdx = _state.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (handIdx < 0)
				return FailLocked(_content.UiText("field.action.place_from_hand.2"));

			AlterSpherePlacedTile? occupant = FindPlacedAtLocked(x, y);
			if (occupant is not null)
				return FailLocked(_content.FormatText("field.action.place_from_hand.3", ("x", x), ("y", y)));

			AlterSphereTileCardInstance card = _state.HandCards[handIdx];
			if (!_catalog.TryGetTile(card.TileDefId, out AlterSphereTileDef? def) || def is null)
				return FailLocked(_content.FormatText("field.action.place_from_hand.4", ("tile_def_id", card.TileDefId)));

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
				? _content.FormatText("field.action.place_from_hand.msg", ("name", def.Name), ("x", x), ("y", y), ("dp", dp), ("rep", rep))
				: _content.FormatText("field.action.place_from_hand.msg.2", ("name", def.Name), ("x", x), ("y", y));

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
				return FailLocked(_content.UiText("field.action.move_or_swap"));
			if (fromX == toX && fromY == toY)
				return new AlterSphereActionOutcome(true, _content.UiText("field.action.move_or_swap.2"), _snapshot, AlterSphereRecalcDiff.Empty);

			AlterSpherePlacedTile? src = FindPlacedAtLocked(fromX, fromY);
			if (src is null)
				return FailLocked(_content.FormatText("field.action.move_or_swap.3", ("from_x", fromX), ("from_y", fromY)));
			if (src.IsLocked)
				return FailLocked(_content.FormatText("field.action.move_or_swap.4", ("get_tile_name_locked", GetTileNameLocked(src.TileDefId)), ("format_lock_reason", FormatLockReason(src.LockReason))));

			AlterSpherePlacedTile? dst = FindPlacedAtLocked(toX, toY);
			if (dst is not null && dst.IsLocked)
				return FailLocked(_content.FormatText("field.action.move_or_swap.5", ("get_tile_name_locked", GetTileNameLocked(dst.TileDefId)), ("format_lock_reason", FormatLockReason(dst.LockReason))));

			string msg;
			if (dst is null)
			{
				src.X = toX;
				src.Y = toY;
				msg = _content.FormatText("field.action.move_or_swap.6", ("get_tile_name_locked", GetTileNameLocked(src.TileDefId)), ("level", src.Level), ("to_x", toX), ("to_y", toY));
			}
			else
			{
				src.X = toX;
				src.Y = toY;
				dst.X = fromX;
				dst.Y = fromY;
				msg = _content.FormatText("field.action.move_or_swap.7", ("get_tile_name_locked", GetTileNameLocked(src.TileDefId)), ("level", src.Level), ("get_tile_name_locked2", GetTileNameLocked(dst.TileDefId)), ("level2", dst.Level));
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
				return FailLocked(_content.FormatText("field.action.retrieve_to_stash", ("x", x), ("y", y)));

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked(_content.FormatText("field.action.retrieve_to_stash.2", ("x", x), ("y", y)));
			if (tile.IsLocked)
				return FailLocked(_content.FormatText("field.action.retrieve_to_stash.3", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("format_lock_reason", FormatLockReason(tile.LockReason))));

			if ((tile.PendingYieldDp > 0 || tile.PendingYieldRep > 0) && !confirmForfeitPendingYield)
			{
				string prompt = _content.FormatText("field.action.retrieve_to_stash.prompt", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("pending_yield_dp", tile.PendingYieldDp), ("pending_yield_rep", tile.PendingYieldRep));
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

			string msg = _content.FormatText("field.action.retrieve_to_stash.msg", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("level", tile.Level));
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
				return FailLocked(_content.FormatText("field.action.overwrite_with_card", ("x", x), ("y", y)));

			int handIdx = _state.HandCards.FindIndex(c => string.Equals(c.InstanceId, handInstanceId, StringComparison.OrdinalIgnoreCase));
			if (handIdx < 0)
				return FailLocked(_content.UiText("field.action.overwrite_with_card.2"));

			AlterSpherePlacedTile? oldTile = FindPlacedAtLocked(x, y);
			if (oldTile is null)
			{
				// Empty cell — seamlessly delegate to standard placement logic
				Monitor.Exit(_sync);
				try { return PlaceFromHand(handInstanceId, x, y); }
				finally { Monitor.Enter(_sync); }
			}

			if (oldTile.IsLocked)
				return FailLocked(_content.FormatText("field.action.overwrite_with_card.3", ("get_tile_name_locked", GetTileNameLocked(oldTile.TileDefId)), ("format_lock_reason", FormatLockReason(oldTile.LockReason))));

			if ((oldTile.PendingYieldDp > 0 || oldTile.PendingYieldRep > 0) && !confirmForfeitPendingYield)
			{
				string prompt = _content.FormatText("field.action.overwrite_with_card.prompt", ("get_tile_name_locked", GetTileNameLocked(oldTile.TileDefId)), ("pending_yield_dp", oldTile.PendingYieldDp), ("pending_yield_rep", oldTile.PendingYieldRep));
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
				return FailLocked(_content.FormatText("field.action.overwrite_with_card.4", ("tile_def_id", newCard.TileDefId)));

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
				? _content.FormatText("field.action.overwrite_with_card.msg", ("name", newDef.Name), ("old_name", oldName), ("dp", dp), ("rep", rep))
				: _content.FormatText("field.action.overwrite_with_card.msg.2", ("name", newDef.Name), ("old_name", oldName));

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
	public AlterSphereActionOutcome SetTileLock(int x, int y, bool isLocked, string reason = "")
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked(_content.FormatText("field.action.tile_lock", ("x", x), ("y", y)));

			tile.IsLocked = isLocked;
			tile.LockReason = isLocked ? (string.IsNullOrWhiteSpace(reason) ? _content.UiText("field.action.tile_lock.2") : reason.Trim()) : "";
			string name = GetTileNameLocked(tile.TileDefId);
			string msg = isLocked
				? _content.FormatText("field.action.tile_lock.msg", ("name", name), ("x", x), ("y", y), ("lock_reason", tile.LockReason))
				: _content.FormatText("field.action.tile_lock.msg.2", ("name", name), ("x", x), ("y", y));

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
				return FailLocked(_content.UiText("field.action.hand_card_pinned"));

			card.IsPinned = isPinned;
			string msg = isPinned
				? _content.FormatText("field.action.hand_card_pinned.msg", ("get_tile_name_locked", GetTileNameLocked(card.TileDefId)))
				: _content.FormatText("field.action.hand_card_pinned.msg.2", ("get_tile_name_locked", GetTileNameLocked(card.TileDefId)));
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	private (bool Granted, int Dp, int Rep) TryClaimDailyPlacementBonusLocked(string instanceId, string tileName)
	{
		if (_state.SameDayClaimedInstanceIds.Contains(instanceId, StringComparer.OrdinalIgnoreCase))
			return (false, 0, 0);

		_state.SameDayClaimedInstanceIds.Add(instanceId);
		GrantEconomyToWorldLocked(Economy.DailyDp, Economy.DailyReputation, _content.FormatText("field.action.try_claim_daily_placement_bonus_locked", ("tile_name", tileName)));
		return (true, Economy.DailyDp, Economy.DailyReputation);
	}
}
