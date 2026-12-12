namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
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

			string msg = _content.FormatText("field.action.hand_destruction_mulligan.msg", ("discard_count", discardCount), ("drawn", drawn));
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
				return FailLocked(_content.FormatText("field.action.try_dimensional_merge", ("x", x), ("y", y)));
			if (anchor.IsLocked)
				return FailLocked(_content.FormatText("field.action.try_dimensional_merge.2", ("get_tile_name_locked", GetTileNameLocked(anchor.TileDefId))));
			if (!_catalog.TryGetTile(anchor.TileDefId, out AlterSphereTileDef? anchorDef) || anchorDef is null)
				return FailLocked(_content.UiText("field.action.try_dimensional_merge.3"));

			// Priority 1: adjacent unlocked same-TileDefId tile
			AlterSpherePlacedTile? partner = FindAdjacentUnlockedMergePartnerLocked(anchor, anchorDef);
			if (partner is null)
				return FailLocked(_content.FormatText("field.action.try_dimensional_merge.4", ("name", anchorDef.Name)));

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

			string msg = _content.FormatText("field.action.try_dimensional_merge.msg", ("name", anchorDef.Name), ("partner_name", partnerName), ("level", anchor.Level), ("x", partner.X), ("y", partner.Y));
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
				return FailLocked(_content.UiText("field.action.low_cost_reforge_tile"));

			AlterSphereTileCardInstance oldCard = _state.HandCards[idx];
			IReadOnlyList<AlterSphereTileDef> candidates = _catalog.GetOrderedTiles()
				.Where(t => !string.Equals(t.Id, oldCard.TileDefId, StringComparison.OrdinalIgnoreCase) &&
				            (!desiredAttribute.HasValue || t.Attribute == desiredAttribute.Value))
				.ToList();
			if (candidates.Count == 0)
				candidates = _catalog.GetOrderedTiles().Where(t => !string.Equals(t.Id, oldCard.TileDefId, StringComparison.OrdinalIgnoreCase)).ToList();
			if (candidates.Count == 0)
				return FailLocked(_content.UiText("field.action.low_cost_reforge_tile.3"));

			int cost = ResolveReforgeCostLocked();
			if (cost > 0 && _trySpendWorldDp?.Invoke(cost, _content.UiText("field.action.low_cost_reforge_tile.2")) != true)
				return FailLocked(_content.UiText("field.guard.payment_failed"));

			AlterSphereTileDef chosen = candidates[_rng.Next(candidates.Count)];
			string oldName = GetTileNameLocked(oldCard.TileDefId);
			oldCard.TileDefId = chosen.Id;
			// 保留实例 ID，已领取过同日建造奖励的卡不能通过重铸再领。

			string costNote = cost == 0 ? _content.UiText("field.action.low_cost_reforge_tile.cost_note") : _content.FormatText("field.action.low_cost_reforge_tile.cost_note.2", ("cost", cost));
			string msg = _content.FormatText("field.action.low_cost_reforge_tile.msg", ("old_name", oldName), ("name", chosen.Name), ("get_attribute_label", AlterSphereFormatters.GetAttributeLabel(chosen.Attribute)), ("cost_note", costNote));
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
				return FailLocked(_content.FormatText("field.action.banish_recycle_tile", ("x", x), ("y", y)));
			if (tile.IsLocked)
				return FailLocked(_content.FormatText("field.action.banish_recycle_tile.2", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))));

			string name = GetTileNameLocked(tile.TileDefId);
			int baseDp = _catalog.TryGetTile(tile.TileDefId, out AlterSphereTileDef? def) && def is not null ? def.BaseDpYield : 40;
			int salvageDp = Math.Max(20, baseDp / 2) + tile.PendingYieldDp;
			int salvageRep = tile.PendingYieldRep;

			_state.PlacedTiles.Remove(tile);
			_state.DrawPoolTileIds.Add(tile.TileDefId);
			GrantEconomyToWorldLocked(salvageDp, salvageRep, _content.FormatText("field.action.banish_recycle_tile.3", ("name", name)));

			string repNote = salvageRep > 0 ? _content.FormatText("field.action.salvage_rep", ("amount", salvageRep)) : "";
			string msg = _content.FormatText("field.action.banish_recycle_tile.msg", ("name", name), ("x", x), ("y", y), ("salvage_dp", salvageDp), ("value", repNote));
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
				return FailLocked(_content.UiText("field.action.claim_emergency_supply_rescue"));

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
			GrantEconomyToWorldLocked(supplyDp, supplyRep, _content.UiText("field.action.claim_emergency_supply_rescue.2"));

			string msg = _content.FormatText("field.action.claim_emergency_supply_rescue.msg", ("supply_dp", supplyDp), ("supply_rep", supplyRep), ("join", string.Join("】【", drawnNames)));
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			_rulesEngine.TryInvokeBoolRule("on_altersphere_rescue", _state.Day, supplyDp, drawnNames.Count);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: supplyDp, GrantedRep: supplyRep);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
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
		_state.DrawPoolTileIds.RemoveAll(id => !_catalog.TryGetTile(id, out _));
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
}
