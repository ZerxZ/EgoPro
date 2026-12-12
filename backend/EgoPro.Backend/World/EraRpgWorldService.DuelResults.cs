using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	public ExplorationActionOutcome RecordDuelOutcomeTyped(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? partnerNpcId = null,
		bool isTagDuel = false,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly")
	{
		var res = RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId, wagerKind);
		return WrapLegacyOutcome(res);
	}

	/// <summary>
	/// Records the true outcome of a 1v1 or 2v2 duel launched from the exploration world, updates stats/favorability/storyteller,
	/// and appends a rich post-duel narrative scene into the feed.
	/// </summary>
	public IReadOnlyDictionary<string, object?> RecordDuelOutcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly") =>
		RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId: null, isTagDuel: false, incidentId, shopCustomerId, wagerKind);

	private Dictionary<string, object?> RecordDuelOutcomeInternal(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId,
		string? partnerNpcId,
		bool isTagDuel,
		string? incidentId,
		string? shopCustomerId,
		string wagerKind = "friendly")
	{
		lock (_sync)
		{
			playerWon &= !isDraw;
			bool forfeited = !playerWon && !isDraw && turns <= 0;
			int stamCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_stamina_cost", out int sc)) ? sc : 14;
			int spirCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_spirit_cost", out int spc)) ? spc : 10;
			int moodDelta = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_mood_delta", out int md, playerWon)) ? md : (playerWon ? 10 : -4);

			if (isDraw) moodDelta = 0;
			_state.TotalDuelsPlayed++;
			if (playerWon) _state.TotalDuelsWon++;
			_state.Stamina = Math.Max(0, _state.Stamina - stamCost);
			_state.Spirit = Math.Max(0, _state.Spirit - spirCost);
			_state.Mood = Math.Clamp(_state.Mood + moodDelta, 0, 100);

			IReadOnlyDictionary<string, object?>? shopSnap = null;
			IReadOnlyDictionary<string, object?>? stSnap = null;
			string headline;
			string modeTag = isTagDuel ? _worldContent.UiText("world.duel.tag") : _worldContent.UiText("world.duel.solo");
			DuelWagerDefinition wager = EraDuelBridgeService.GetWagerDefinition(wagerKind);

			if (incidentId?.StartsWith("altersphere:", StringComparison.OrdinalIgnoreCase) == true)
			{
				// 建筑挑战的收益已由建筑系统发放，不再将坐标作为随机事件 ID 二次提交。
				headline = _worldContent.UiText(isDraw ? "world.duel.incident_draw" :
					playerWon ? "world.duel.incident_win" : "world.duel.incident_loss");
				AppendSystemEntry(headline);
			}
			else if (!string.IsNullOrWhiteSpace(incidentId))
			{
				var res = _storyteller.ResolveIncident(incidentId, playerWon || isDraw);
				headline = res.TryGetValue("message", out var m) && m is string s ? s : (playerWon ? _worldContent.UiText("world.duel.incident_win") : _worldContent.UiText("world.duel.incident_loss"));
				if (res.TryGetValue("card_shop_snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
					shopSnap = sdict;
				if (res.TryGetValue("snapshot", out var sts) && sts is IReadOnlyDictionary<string, object?> stdict)
					stSnap = stdict;

				AppendIncidentEntry(
					_worldContent.FormatText(isDraw ? "world.duel.draw_title" :
						playerWon ? "world.duel.win_title" : "world.duel.loss_title", ("modeTag", modeTag)),
					_worldContent.FormatText("world.duel.result", ("turns", Math.Max(0, turns)), ("headline", headline)),
					isDraw ? "#8497B8" : playerWon ? "#4ADEB8" : "#F26D7D");
				AppendThoughtEntry(isDraw ? _worldContent.UiText("world.duel.incident_draw") : playerWon
					? _worldContent.UiText("world.duel.win_thought")
					: _worldContent.UiText("world.duel.loss_thought"));
			}
			else if (!string.IsNullOrWhiteSpace(shopCustomerId))
			{
				if (playerWon)
				{
					var res = _cardShop.ClaimDuelReward(shopCustomerId);
					headline = res.TryGetValue("message", out var m) && m is string s ? s : _worldContent.UiText("world.duel.sale_win");
					if (res.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
						shopSnap = sdict;
					AppendIncidentEntry(_worldContent.UiText("world.duel.sale_title"), headline, "#E6C682");
				}
				else
				{
					headline = _worldContent.UiText(isDraw ? "world.duel.sale_draw" : "world.duel.sale_loss");
					AppendSystemEntry(headline);
				}
			}
			else
			{
				RpgNpcState? npc = !string.IsNullOrWhiteSpace(npcId)
					? _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal))
					: null;

				int baseCoins = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_base_coins", out int bc, playerWon, isTagDuel))
					? bc
					: (playerWon ? (isTagDuel ? 160 : 120) : 45);
				int baseRep = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_base_rep", out int br, playerWon, isTagDuel))
					? br
					: (playerWon ? (isTagDuel ? 12 : 8) : 2);
				int bonusCoins = playerWon ? wager.WinDpBonus : 0;
				int bonusRep = playerWon ? wager.WinRepBonus : 0;
				int bonusCard = (playerWon && wager.GrantsBonusCardOnWin) ? OriginalEgoArchetypePack.EgoAceDragonCode : 0;
				int totalCoins = baseCoins + bonusCoins;
				int totalRep = baseRep + bonusRep;

				string wagerNote = "";
				if (!playerWon && !isDraw && wager.Kind != DuelWagerKind.Friendly)
				{
					if (wager.LoseDpPenalty > 0)
					{
						(int curCoins, _, _) = _cardShop.GetEconomySummary();
						int deduct = Math.Min(curCoins, wager.LoseDpPenalty);
						if (deduct > 0)
							_cardShop.TrySpendCoins(deduct, _worldContent.FormatText("world.duel.settlement", ("label", wager.Label)));
					}
					if (wager.LoseStaminaPenalty > 0)
						_state.Stamina = Math.Max(0, _state.Stamina - wager.LoseStaminaPenalty);
					if (wager.LoseSpiritPenalty > 0)
						_state.Spirit = Math.Max(0, _state.Spirit - wager.LoseSpiritPenalty);
					wagerNote = _worldContent.FormatText("world.duel.risk", ("riskSummary", wager.RiskSummary));
				}
				else if (playerWon && wager.Kind != DuelWagerKind.Friendly)
				{
					wagerNote = _worldContent.FormatText("world.duel.won", ("label", wager.Label), ("rewardSummary", wager.RewardSummary));
				}

				if (forfeited)
				{
					headline = _worldContent.FormatText("world.duel.forfeited", ("modeTag", modeTag), ("wagerNote", wagerNote));
					shopSnap = _cardShop.GetSnapshot();
				}
				else
				{
					var reward = _cardShop.GrantStorytellerReward(totalCoins, totalRep, bonusCard, wager.WinCardRarity,
						playerWon ? _worldContent.FormatText("world.duel.participation", ("modeTag", modeTag), ("label", wager.Label)) : _worldContent.UiText("world.duel.consolation"));
					if (reward.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
						shopSnap = sdict;

					headline = _worldContent.FormatText(isDraw ? "world.duel.draw" : playerWon ? "world.duel.win" : "world.duel.loss",
						("modeTag", modeTag), ("turns", Math.Max(0, turns)), ("totalCoins", totalCoins), ("totalRep", totalRep), ("wagerNote", wagerNote));
				}

				AppendIncidentEntry(
					playerWon ? _worldContent.FormatText("world.duel.victory", ("modeTag", modeTag), ("shortBadge", wager.ShortBadge)) : _worldContent.FormatText("world.duel.review", ("modeTag", modeTag), ("shortBadge", wager.ShortBadge)),
					headline,
					playerWon ? wager.AccentHex : "#8497B8");
				if (npc is not null && !forfeited)
				{
					npc.DuelsFought++;
					if (turns > 0 && npc.Id == npcId)
					{
						RecordRivalResultLocked(npc, playerWon, isDraw);
						AdvanceCommissions("duel", [npc.Id]);
					}
					int favDelta = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_npc_favor_delta", out int fd, playerWon, wager.WinFavorBonus))
						? fd
						: (playerWon ? 24 + wager.WinFavorBonus : 14);
					npc.Favorability = Math.Clamp(npc.Favorability + favDelta, 0, 999);
					npc.DuelDrive = MathF.Max(12f, npc.DuelDrive - 35f);
					npc.Mood = MathF.Min(100f, npc.Mood + 12f);

					int safeTurns = Math.Max(1, turns);
					_worldScriptEngine?.TryInvokeKojoEvent(
						[$"world_duel_aftermath_{npc.Id}", "world_duel_aftermath_default"],
						npc.Id,
						rt =>
						{
							rt.SetGlobal("duel_won", playerWon);
							rt.SetGlobal("duel_draw", isDraw);
							rt.SetGlobal("duel_turns", safeTurns);
						});
				}

				// Spirit Resonance Wager / Shadow Trial win awakens a locked Card Spirit!
				if (playerWon && wager.BoostsSpiritUnlock)
				{
					RpgNpcState? lockedSpirit = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
					if (lockedSpirit is not null)
						UnlockSpiritInternal(lockedSpirit, _worldContent.FormatText("world.duel.awaken", ("label", wager.Label)));
				}
			}

			// Award 2v2 Tag Duel bond bonus & celebratory dialogue to participating companion!
			if (isTagDuel && !forfeited && !string.IsNullOrWhiteSpace(partnerNpcId) && partnerNpcId != npcId)
			{
				RpgNpcState? partner = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, partnerNpcId, StringComparison.Ordinal));
				if (partner is not null)
				{
					int bondGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_tag_partner_bond_gain", out int bg, playerWon))
						? bg
						: (playerWon ? 32 : 18);
					partner.DuelsFought++;
					partner.Favorability = Math.Clamp(partner.Favorability + bondGain, 0, 999);
					partner.Mood = MathF.Min(100f, partner.Mood + 15f);
					_worldScriptEngine?.TryInvokeKojoEvent(
						[$"world_tag_partner_{partner.Id}", "world_tag_partner_aftermath"],
						partner.Id,
						rt =>
						{
							rt.SetGlobal("duel_won", playerWon);
							rt.SetGlobal("duel_draw", isDraw);
							rt.SetGlobal("duel_bond_gain", bondGain);
						});
				}
			}

			int duration = _worldScriptEngine is not null &&
				_worldScriptEngine.TryInvokeInt("calc_world_duel_minutes", out int minutes, Math.Max(0, turns), isTagDuel)
				? Math.Clamp(minutes, 1, 1440) : 25;
			AnchorRoomNpcsLocked(_state.CurrentRoomId, Math.Max(180, duration + 1));
			AdvanceTimeInternal(duration);
			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = headline;
			_snapshotRevision++;
			SaveStateSafe();

			var outRes = BuildResult(true, headline);
			if (shopSnap is not null) outRes["card_shop_snapshot"] = shopSnap;
			if (stSnap is not null) outRes["storyteller_snapshot"] = stSnap;
			return outRes;
		}
	}
}
