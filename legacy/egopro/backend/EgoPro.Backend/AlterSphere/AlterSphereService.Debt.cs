namespace EgoPro.Backend.AlterSphere;

public sealed partial class AlterSphereService
{
	/// <summary>打牌/赏金流还债入口：将决斗赛、踢馆对决或悬赏委托赢得的赏金直接折算偿还 2 亿 DP 债务（无需任何经营操作）。</summary>
	public AlterSphereActionOutcome SubmitDuelBountyForDebt(long bountyDp, string sourceLabel = "")
	{
		AlterSphereActionOutcome outcome;
		lock (_sync)
		{
			if (bountyDp <= 0)
				return FailLocked(_content.UiText("field.action.submit_duel_bounty_for_debt"));

			string safeLabel = string.IsNullOrWhiteSpace(sourceLabel) ? _content.UiText("field.action.submit_duel_bounty_for_debt.safe_label") : sourceLabel.Trim();
			int cappedBase = (int)Math.Min(int.MaxValue / 4, bountyDp);
			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(cappedBase, AlterSphereDebtRoute.DuelBounty, safeLabel, scaleWithRulesEngine: true);

			string msg = _content.FormatText("field.action.submit_duel_bounty_for_debt.msg", ("safe_label", safeLabel), ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("format_compact_dp2", AlterSphereFormatters.FormatCompactDp(_state.RemainingDebtDp)), ("milestone_note", milestoneNote));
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
				return FailLocked(_content.UiText("field.action.repay_debt_from_wallet"));

			long desired = amountDp;
			if (desired <= 0)
				desired = _getWorldDp?.Invoke() ?? 0;

			if (desired <= 0)
				return FailLocked(_content.UiText("field.action.repay_debt_from_wallet.2"));

			long payable = Math.Min(desired, _state.RemainingDebtDp);
			int spendInt = (int)Math.Min(int.MaxValue, payable);
			if (_trySpendWorldDp?.Invoke(spendInt, _content.UiText("field.action.repay_debt_from_wallet.3")) != true)
				return FailLocked(_content.FormatText("field.action.repay_debt_from_wallet.4", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(spendInt))));

			(long debtPaid, string milestoneNote) = ApplyDebtRepaymentLocked(spendInt, AlterSphereDebtRoute.DirectWallet, _content.UiText("field.action.repay_debt_from_wallet.false"), scaleWithRulesEngine: false);
			string msg = _content.FormatText("field.action.repay_debt_from_wallet.msg", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("format_compact_dp2", AlterSphereFormatters.FormatCompactDp(_state.RemainingDebtDp)), ("milestone_note", milestoneNote));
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
				return FailLocked(_content.UiText("field.action.monthly_collection"));
			}

			if (!_state.MonthlyBillDuePending || !Enum.IsDefined(reliefKind))
				return FailLocked(_content.UiText("field.guard.no_pending_bill"));

			long due = _state.MonthlyMinimumDueDp > 0
				? _state.MonthlyMinimumDueDp
				: ComputeMonthlyBillDueLocked();
			due = Math.Min(due, _state.RemainingDebtDp);
			long debtPaid = 0L;
			int grantedDp = 0;
			int grantedRep = 0;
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
					if (payNow <= 0 || _trySpendWorldDp?.Invoke(payNow, _content.UiText("field.action.monthly_collection.2")) != true)
						return FailLocked(_content.UiText("field.guard.payment_failed"));
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(payNow, AlterSphereDebtRoute.DirectWallet, _content.UiText("field.action.monthly_collection.false"), scaleWithRulesEngine: false);
					appliedRoute = AlterSphereDebtRoute.DirectWallet;
					long unpaid = Math.Max(0L, due - debtPaid);
					if (unpaid > 0)
					{
						long rolloverInterest = ComputeCappedRolloverInterestLocked(unpaid);
						_state.AccruedInterestDp += rolloverInterest;
						_state.InterestRolloverCount++;
						msg = _content.FormatText("field.action.monthly_collection.3", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("format_compact_dp2", AlterSphereFormatters.FormatCompactDp(rolloverInterest)), ("milestone_note", milestoneNote));
					}
					else
					{
						grantedFavor = GrantBillFavor(reliefKind.ToString());
						msg = _content.FormatText("field.action.monthly_collection.4", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("milestone_note", milestoneNote));
					}
					break;
				}
				case AlterSphereDebtReliefKind.QingzhiInterestRestructure:
				case AlterSphereDebtReliefKind.FeiyingDuelOffset:
				case AlterSphereDebtReliefKind.RuotaoCommissionOffset:
				{
					var (route, reasonKey, summaryKey) = reliefKind switch
					{
						AlterSphereDebtReliefKind.QingzhiInterestRestructure =>
							(AlterSphereDebtRoute.BondCommission, "field.action.monthly_collection.true", "field.action.monthly_collection.5"),
						AlterSphereDebtReliefKind.FeiyingDuelOffset =>
							(AlterSphereDebtRoute.DuelBounty, "field.action.monthly_collection.true.2", "field.action.monthly_collection.6"),
						_ => (AlterSphereDebtRoute.BondCommission, "field.action.monthly_collection.true.3", "field.action.monthly_collection.8"),
					};
					string option = reliefKind.ToString();
					int Value(string key, int max) => FieldValue("field_bill_relief", 0, max, option, key);
					int waivePercent = Value("waive_percent", 100);
					long waiver = Math.Max(Value("minimum_waiver", int.MaxValue),
						(long)(_state.AccruedInterestDp * (decimal)waivePercent / 100));
					long actualWaived = Math.Min(_state.AccruedInterestDp, waiver);
					_state.AccruedInterestDp -= actualWaived;
					(debtPaid, milestoneNote) = ApplyDebtRepaymentLocked(Value("credit", 1_000_000), route,
						_content.UiText(reasonKey), scaleWithRulesEngine: true);
					appliedRoute = route;
					grantedDp = Value("allowance", 1_000_000);
					grantedRep = Value("reputation", 1000);
					if (grantedDp > 0 || grantedRep > 0)
						GrantEconomyToWorldLocked(grantedDp, grantedRep, _content.UiText("field.action.monthly_collection.7"));
					grantedFavor = GrantBillFavor(option);
					msg = _content.FormatText(summaryKey, ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(actualWaived)),
						("format_compact_dp2", AlterSphereFormatters.FormatCompactDp(debtPaid)), ("granted_dp", grantedDp),
						("granted_favor", grantedFavor), ("milestone_note", milestoneNote));
					break;
				}
				default:
				{
					long rolloverInterest = ComputeCappedRolloverInterestLocked(due);
					_state.AccruedInterestDp += rolloverInterest;
					_state.InterestRolloverCount++;
					msg = _content.FormatText("field.action.monthly_collection.9", ("format_compact_dp", AlterSphereFormatters.FormatCompactDp(rolloverInterest)), ("interest_rollover_count", _state.InterestRolloverCount));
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
				GrantedRep: grantedRep,
				GrantedFavor: grantedFavor,
				DebtPaidDp: debtPaid,
				DebtRoute: appliedRoute);
		}
		SnapshotChanged?.Invoke(outcome.Snapshot);
		return outcome;
	}

	private int GrantBillFavor(string option)
	{
		if (!_rulesEngine.TryInvokeString("field_bill_contact", out var id, option) || string.IsNullOrWhiteSpace(id))
			return 0;
		int favor = FieldValue("field_bill_relief", 0, 1000, option, "favor");
		if (favor > 0)
			_addNpcFavor?.Invoke(id, favor);
		return favor;
	}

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
		_state.LastCollectionSummary = _content.FormatText("field.action.check_monthly_collection_due_locked", ("day", _state.Day), ("monthly_collection_count", _state.MonthlyCollectionCount), ("due_text", dueText));
		_emitWorldLog?.Invoke(_content.UiText("field.action.check_monthly_collection_due_locked.2"), _state.LastCollectionSummary, "#FB7185");
		return _content.FormatText("field.action.check_monthly_collection_due_locked.3", ("due_text", dueText));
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
		if (remainingAfter == 0)
		{
			_state.MonthlyBillDuePending = false;
			_state.MonthlyMinimumDueDp = 0;
		}
		else if (_state.MonthlyBillDuePending)
		{
			_state.MonthlyMinimumDueDp = Math.Min(_state.MonthlyMinimumDueDp, remainingAfter);
		}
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
			milestoneNote = _content.FormatText("field.action.apply_debt_repayment_locked", ("get_debt_milestone_label", AlterSphereFormatters.GetDebtMilestoneLabel(newStage)));
			_emitWorldLog?.Invoke(_content.UiText("field.action.apply_debt_repayment_locked.2"), _content.FormatText("field.action.apply_debt_repayment_locked.3", ("reason", reason), ("get_debt_milestone_label", AlterSphereFormatters.GetDebtMilestoneLabel(newStage))), "#FFD166");
		}

		return (applied, milestoneNote);
	}
}
