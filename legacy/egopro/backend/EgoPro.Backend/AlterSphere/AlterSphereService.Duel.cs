namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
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
					TileName: _content.UiText("field.action.duel_modifier_bundle"),
					PrimaryAttribute: AlterSphereAttribute.Light,
					ResonanceTier: AlterSphereResonanceTier.None,
					ResonanceClusterSize: 0,
					AttributeAtkBonus: 0,
					FieldHookId: "field_void",
					FieldSummary: _content.UiText("field.action.duel_modifier_bundle.2"),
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
			string tileName = tile is not null ? GetTileNameLocked(tile.TileDefId) : _content.UiText("field.action.record_tile_duel_outcome.tile_name");

			if (playerWon)
			{
				_state.ConsecutiveDefeats = 0;
				_state.SupportGraceStacks = 0;

				AlterSphereCellSnapshot? cs = _snapshot.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
				int dp = Math.Max(100, (cs?.ProjectedDpYield ?? 80) + (cs?.ActiveReactions.Count ?? 0) * 45);
				int rep = Math.Max(10, (cs?.ProjectedRepYield ?? 8) + (cs?.ActiveReactions.Count ?? 0) * 5);
				int xp = 60 + (cs?.EffectiveHazardLevel ?? 1) * 20;
				int favor = string.IsNullOrWhiteSpace(partnerNpcId) ? 0 : 18;

				GrantEconomyToWorldLocked(dp, rep, _content.FormatText("field.action.record_tile_duel_outcome", ("tile_name", tileName)));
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
				(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(bountyCreditBase, AlterSphereDebtRoute.DuelBounty, _content.FormatText("field.action.record_tile_duel_outcome.true", ("tile_name", tileName)), scaleWithRulesEngine: true);

				string msg = _content.FormatText("field.action.record_tile_duel_outcome.msg", ("tile_name", tileName), ("dp", dp), ("rep", rep), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("milestone_note", milestoneNote));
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
				GrantEconomyToWorldLocked(consolationDp, 2, _content.FormatText("field.action.record_tile_duel_outcome.2", ("tile_name", tileName)));
				ApplyReconstructionXpLocked(xp);

				int bonusLp = _state.SupportGraceStacks * 1000;
				string handHint = _state.SupportGraceStacks >= 2 ? _content.UiText("field.action.record_tile_duel_outcome.hand_hint") : "";
				string msg = _content.FormatText("field.action.record_tile_duel_outcome.msg.2", ("support_grace_stacks", _state.SupportGraceStacks), ("bonus_lp", bonusLp), ("hand_hint", handHint), ("consolation_dp", consolationDp));
				AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
				outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: consolationDp, GrantedRep: 2, GrantedXp: xp);
			}
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}
}
