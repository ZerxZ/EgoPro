namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
	// =========================================================================
	// 4. SLG + Gal + Light RPG + Core Duel Linkage
	// =========================================================================

	/// <summary>在地块上与驻留/指定角色进行 Gal 互动（交谈/送礼/联合值班/组队），提升共情好感并激活经营加成。</summary>
	public AlterSphereActionOutcome InteractWithCharacterOnTile(int x, int y, string npcId, AlterSphereGalActionKind action)
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (string.IsNullOrWhiteSpace(npcId) || !_catalog.Attractions.TryGetValue(npcId, out var visitor) || !Enum.IsDefined(action))
				return FailLocked(_content.UiText("field.action.interact_with_character_on_tile"));
			npcId = visitor.CharacterId;

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked(_content.FormatText("field.action.interact_with_character_on_tile.2", ("x", x), ("y", y)));
			if (!IsSiteReachableLocked(x, y))
				return FailLocked(_content.UiText("field.guard.unreachable"));

			AlterSphereCellSnapshot? cellSnap = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			bool isAttractedHere = cellSnap?.AttractedCharacters.Any(c => string.Equals(c.CharacterId, npcId, StringComparison.OrdinalIgnoreCase)) == true;
			bool preferredSlot = _catalog.TryGetTile(tile.TileDefId, out AlterSphereTileDef? def) &&
			                     def is not null &&
			                     def.PreferredTimeSlots.Contains(_state.TimeSlot);

			int favorGain = action switch
			{
				AlterSphereGalActionKind.Talk => Economy.TalkFavor,
				AlterSphereGalActionKind.Gift => Economy.GiftFavor,
				AlterSphereGalActionKind.JointDuty => Economy.DutyFavor,
				AlterSphereGalActionKind.TeamUp => Economy.TeamFavor,
				_ => Economy.TalkFavor,
			};
			if (isAttractedHere) favorGain += Economy.AttractionBonus;
			if (preferredSlot) favorGain += Economy.TimeBonus;

			int giftCost = action == AlterSphereGalActionKind.Gift ? Economy.GiftCost : 0;
			if (giftCost > 0 && _trySpendWorldDp?.Invoke(giftCost, _content.FormatText("field.action.interact_with_character_on_tile.3", ("npc_id", npcId))) != true)
				return FailLocked(_content.FormatText("field.action.interact_with_character_on_tile.4", ("gift_cost", giftCost)));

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

			string charaName = visitor.DisplayName;
			string actionLabel = action switch
			{
				AlterSphereGalActionKind.Gift => _content.UiText("field.action.interact_with_character_on_tile.action_label"),
				AlterSphereGalActionKind.JointDuty => _content.UiText("field.action.interact_with_character_on_tile.action_label.2"),
				AlterSphereGalActionKind.TeamUp => _content.UiText("field.action.interact_with_character_on_tile.action_label.3"),
				_ => _content.UiText("field.action.interact_with_character_on_tile.action_label.4"),
			};

			// Gal / 羁绊流顺带提供共情信用减免，让纯剧情/角色党日常互动也能推进还债
			int empathyBase = favorGain * 4;
			(long debtRelief, string milestoneNote) = ApplyDebtRepaymentLocked(empathyBase, AlterSphereDebtRoute.BondCommission, _content.FormatText("field.action.interact_with_character_on_tile.true", ("chara_name", charaName)), scaleWithRulesEngine: true);

			string msg = _content.FormatText("field.action.interact_with_character_on_tile.msg", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("chara_name", charaName), ("action_label", actionLabel), ("favor_gain", favorGain), ("xp_gain", xpGain), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtRelief)), ("milestone_note", milestoneNote));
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
			if (string.IsNullOrWhiteSpace(npcId) || !_catalog.Attractions.TryGetValue(npcId, out var visitor))
				return FailLocked(_content.UiText("field.action.complete_bond_commission"));
			npcId = visitor.CharacterId;

			AlterSpherePlacedTile? tile = FindPlacedAtLocked(x, y);
			if (tile is null)
				return FailLocked(_content.FormatText("field.action.complete_bond_commission.2", ("x", x), ("y", y)));
			if (!IsSiteReachableLocked(x, y))
				return FailLocked(_content.UiText("field.guard.unreachable"));

			if (_state.SameDayBondCommissionNpcIds.Contains(npcId, StringComparer.OrdinalIgnoreCase))
				return FailLocked(_content.UiText("field.action.complete_bond_commission.3"));

			_state.SameDayBondCommissionNpcIds.Add(npcId);
			_state.NpcEmpathyBonus.TryGetValue(npcId, out int curEmpathy);
			bool isAttractedHere = _snapshot.Cells
				.FirstOrDefault(c => c.X == x && c.Y == y)?
				.AttractedCharacters.Any(c => string.Equals(c.CharacterId, npcId, StringComparison.OrdinalIgnoreCase)) == true;

			int favorGain = FieldValue("field_commission", isAttractedHere ? 20 : 12, 1000, "favor", isAttractedHere, curEmpathy, _state.ReconstructionLevel);
			_state.NpcEmpathyBonus[npcId] = curEmpathy + favorGain;
			_addNpcFavor?.Invoke(npcId, favorGain);

			int rewardDp = FieldValue("field_commission", 160, 1_000_000, "dp", isAttractedHere, curEmpathy + favorGain, _state.ReconstructionLevel);
			int rewardRep = FieldValue("field_commission", 8, 1000, "rep", isAttractedHere, curEmpathy + favorGain, _state.ReconstructionLevel);
			int xpGain = FieldValue("field_commission", 45, 1000, "xp", isAttractedHere, curEmpathy + favorGain, _state.ReconstructionLevel);
			GrantEconomyToWorldLocked(rewardDp, rewardRep, _content.FormatText("field.action.complete_bond_commission.4", ("npc_id", npcId)));
			ApplyReconstructionXpLocked(xpGain);
			AdvanceTileProgressLocked(tile, 35);

			int debtCreditBase = rewardDp * 3 + (isAttractedHere ? 200 : 0);
			string charaName = visitor.DisplayName;
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(debtCreditBase, AlterSphereDebtRoute.BondCommission, _content.FormatText("field.action.complete_bond_commission.true", ("chara_name", charaName)), scaleWithRulesEngine: true);

			string msg = _content.FormatText("field.action.complete_bond_commission.msg", ("chara_name", charaName), ("reward_dp", rewardDp), ("favor_gain", favorGain), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("milestone_note", milestoneNote));
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(
				true, msg, updated, updated.LastDiff,
				GrantedDp: rewardDp, GrantedRep: rewardRep, GrantedXp: xpGain, GrantedFavor: favorGain,
				DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.BondCommission);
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
				return FailLocked(_content.FormatText("field.action.explore_tile_node", ("x", x), ("y", y)));
			if (!IsSiteReachableLocked(x, y))
				return FailLocked(_content.UiText("field.guard.unreachable"));
			if (!string.IsNullOrWhiteSpace(partnerNpcId))
			{
				if (!_catalog.Attractions.TryGetValue(partnerNpcId, out var partner))
					return FailLocked(_content.UiText("field.action.interact_with_character_on_tile"));
				partnerNpcId = partner.CharacterId;
			}

			AlterSphereCellSnapshot? cs = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			int hazard = cs?.EffectiveHazardLevel ?? 1;
			bool hasPartner = !string.IsNullOrWhiteSpace(partnerNpcId);
			int baseDp = Math.Max(35, (cs?.ProjectedDpYield ?? 50) / 2 + hazard * 18);
			int baseRep = Math.Max(4, (cs?.ProjectedRepYield ?? 6) / 2 + hazard * 2);
			int xpGain = 35 + hazard * 15 + (hasPartner ? 15 : 0);
			int favorGain = hasPartner ? 12 + hazard * 2 : 0;

			GrantEconomyToWorldLocked(baseDp, baseRep, _content.FormatText("field.action.explore_tile_node.2", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))));
			if (hasPartner)
				_addNpcFavor?.Invoke(partnerNpcId!, favorGain);

			int prevReconLv = _state.ReconstructionLevel;
			ApplyReconstructionXpLocked(xpGain);
			bool tileLeveledUp = AdvanceTileProgressLocked(tile, 40 + hazard * 10);

			// Exploration / Treasure Route: liquidate recovered reconstruction shards & relics directly toward 200M debt
			int relicLiquidationBase = baseDp + hazard * 45 + (hasPartner ? 35 : 0);
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(relicLiquidationBase, AlterSphereDebtRoute.Exploration, _content.FormatText("field.action.explore_tile_node.true", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))), scaleWithRulesEngine: true);

			string lvNote = _state.ReconstructionLevel > prevReconLv
				? _content.FormatText("field.action.explore_tile_node.lv_note", ("reconstruction_level", _state.ReconstructionLevel))
				: "";
			string tileLvNote = tileLeveledUp ? _content.FormatText("field.action.explore_tile_node.tile_lv_note", ("level", tile.Level)) : "";
			string partnerNote = hasPartner ? _content.FormatText("field.action.explore_tile_node.partner_note", ("favor_gain", favorGain)) : "";

			string msg = _content.FormatText("field.action.explore_tile_node.msg", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("hazard", hazard), ("base_dp", baseDp), ("base_rep", baseRep), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("partner_note", partnerNote), ("tile_lv_note", tileLvNote), ("lv_note", lvNote), ("milestone_note", milestoneNote));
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
}
