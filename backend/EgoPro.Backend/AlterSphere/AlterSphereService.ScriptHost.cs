using EgoPro.Backend.Scripting;

namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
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
			(paid, string milestoneNote) = ApplyDebtRepaymentLocked(amountDp, route, string.IsNullOrWhiteSpace(reason) ? _content.UiText("field.action.credit_debt_repayment_from_script.false") : reason, scaleWithRulesEngine: false);
			updated = RecalculateLocked(_content.FormatText("field.action.credit_debt_repayment_from_script", ("get_debt_route_label", AlterSphereFormatters.GetDebtRouteLabel(route)), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(paid)), ("milestone_note", milestoneNote)), previous: _snapshot);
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
			updated = RecalculateLocked(_content.FormatText("field.action.register_dynamic_reaction", ("name", name)), previous: _snapshot);
		}
		SnapshotChanged?.Invoke(updated);
		return true;
	}
}
