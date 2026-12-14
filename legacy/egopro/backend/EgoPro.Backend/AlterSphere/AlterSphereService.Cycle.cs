namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
	/// <summary>同步世界时钟（如在探索大厅推进时间/入睡进入次日时自动触发周期演化和同日防刷重置）。</summary>
	public AlterSphereActionOutcome SyncWorldClock(int day, AlterSphereTimeSlot slot) =>
		AdvanceCycle(newDay: Math.Max(1, day), newTimeSlot: slot);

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

			if (newDay.HasValue || newTimeSlot.HasValue)
			{
				resolvedDay = newDay ?? _state.Day;
				nextSlot = newTimeSlot ?? _state.TimeSlot;
				if (!Enum.IsDefined(nextSlot))
					return FailLocked(_content.UiText("field.guard.invalid_time"));

				// 同一时段重复通知、读档后的旧时钟和手动推进后的回调都不能再次结算。
				if (resolvedDay < prevDay || (resolvedDay == prevDay && nextSlot <= _state.TimeSlot))
					return new AlterSphereActionOutcome(true, _content.UiText("field.action.sync_world_clock"), _snapshot, AlterSphereRecalcDiff.Empty);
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
			int tycoonPercent = FieldValue("field_cycle", 35, 1000, "bonus_percent");
			bool boosted = _state.ManagementMode == AlterSphereManagementMode.ActiveTycoon;
			double modeYieldMult = boosted ? 1 + tycoonPercent / 100.0 : 1.0;
			double yieldRate = FieldValue("field_cycle", 50, 1000, "yield_percent") / 100.0;
			int minDp = FieldValue("field_cycle", 5, 1000, "min_dp");
			int minRep = FieldValue("field_cycle", 1, 1000, "min_rep");

			foreach (AlterSpherePlacedTile placed in _state.PlacedTiles)
			{
				if (cellLookup.TryGetValue((placed.X, placed.Y), out AlterSphereCellSnapshot? cs) && cs.HasTile)
				{
					int cycleDp = Math.Max(minDp, (int)Math.Round(cs.ProjectedDpYield * yieldRate * modeYieldMult));
					int cycleRep = Math.Max(minRep, (int)Math.Round(cs.ProjectedRepYield * yieldRate * modeYieldMult));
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
				int passiveDp = FieldValue("field_cycle", 30, 1_000_000, "empty_dp");
				int passiveRep = FieldValue("field_cycle", 2, 1000, "empty_rep");
				autoSettledDp += passiveDp;
				autoSettledRep += passiveRep;
			}

			if (autoSettledDp > 0 || autoSettledRep > 0)
			{
				GrantEconomyToWorldLocked(autoSettledDp, autoSettledRep,
					_state.ManagementMode == AlterSphereManagementMode.HandsOffAuto ? _content.UiText("field.action.advance_cycle") : _content.UiText("field.action.advance_cycle.2"));
				(autoDebtPaid, milestoneNote) = ApplyDebtRepaymentLocked(
					autoSettledDp, AlterSphereDebtRoute.Management, _content.UiText("field.action.advance_cycle.true"), scaleWithRulesEngine: true);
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
				? _content.FormatText("field.action.advance_cycle.yield_summary", ("auto_settled_dp", autoSettledDp), ("auto_settled_rep", autoSettledRep), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(autoDebtPaid)))
				: (_state.PlacedTiles.Count == 0
					? _content.FormatText("field.action.advance_cycle.yield_summary.2", ("auto_settled_dp", autoSettledDp), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(autoDebtPaid)))
					: _content.FormatText("field.action.advance_cycle.yield_summary.3", ("added_pending_dp", addedPendingDp), ("added_pending_rep", addedPendingRep), ("value", boosted ? _content.FormatText("field.guard.bonus", ("percent", tycoonPercent)) : "")));

			string msg = enteredNewDay
				? _content.FormatText("field.action.advance_cycle.msg", ("day", _state.Day), ("get_time_slot_label", TimeSlotText(_state.TimeSlot)), ("yield_summary", yieldSummary), ("milestone_note", milestoneNote), ("monthly_alert", monthlyAlert))
				: _content.FormatText("field.action.advance_cycle.msg.2", ("day", _state.Day), ("get_time_slot_label", TimeSlotText(_state.TimeSlot)), ("cycle_index", _state.CycleIndex), ("yield_summary", yieldSummary), ("milestone_note", milestoneNote), ("monthly_alert", monthlyAlert));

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
					GrantEconomyToWorldLocked(autoDp, autoRep, _content.UiText("field.action.management_mode"));
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(autoDp, AlterSphereDebtRoute.Management, _content.UiText("field.action.management_mode.true"), scaleWithRulesEngine: true);
				}
			}

			string modeDesc = mode switch
			{
				AlterSphereManagementMode.HandsOffAuto => _content.UiText("field.action.management_mode.mode_desc"),
				AlterSphereManagementMode.ActiveTycoon => _content.UiText("field.action.management_mode.mode_desc.2"),
				_ => _content.UiText("field.action.management_mode.mode_desc.3"),
			};
			if (autoDp > 0)
				modeDesc += _content.FormatText("field.action.management_mode.2", ("auto_dp", autoDp), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)));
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
				return FailLocked(_content.FormatText("field.action.collect_pending_yield", ("x", x), ("y", y)));
			if (tile.PendingYieldDp <= 0 && tile.PendingYieldRep <= 0)
				return FailLocked(_content.FormatText("field.action.collect_pending_yield.2", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))));

			int dp = tile.PendingYieldDp;
			int rep = tile.PendingYieldRep;
			tile.PendingYieldDp = 0;
			tile.PendingYieldRep = 0;
			GrantEconomyToWorldLocked(dp, rep, _content.FormatText("field.action.collect_pending_yield.3", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))));
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(dp, AlterSphereDebtRoute.Management, _content.FormatText("field.action.collect_pending_yield.true", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId))), scaleWithRulesEngine: true);

			string msg = _content.FormatText("field.action.collect_pending_yield.msg", ("get_tile_name_locked", GetTileNameLocked(tile.TileDefId)), ("dp", dp), ("rep", rep), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("milestone_note", milestoneNote));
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
				return FailLocked(_content.UiText("field.action.collect_all_pending_yields"));

			GrantEconomyToWorldLocked(totalDp, totalRep, _content.UiText("field.action.collect_all_pending_yields.2"));
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(totalDp, AlterSphereDebtRoute.Management, _content.UiText("field.action.collect_all_pending_yields.true"), scaleWithRulesEngine: true);

			string msg = _content.FormatText("field.action.collect_all_pending_yields.msg", ("total_dp", totalDp), ("total_rep", totalRep), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("milestone_note", milestoneNote));
			AlterSphereSnapshot updated = RecalculateLocked(msg, previous: _snapshot);
			outcome = new AlterSphereActionOutcome(true, msg, updated, updated.LastDiff, GrantedDp: totalDp, GrantedRep: totalRep, DebtPaidDp: debtPaid, DebtRoute: AlterSphereDebtRoute.Management);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}
}
