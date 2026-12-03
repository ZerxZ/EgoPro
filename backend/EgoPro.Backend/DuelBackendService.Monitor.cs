using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private async Task RunDuelMonitorLoopAsync(ActiveDuelInstance duel, CancellationToken ct)
	{
		bool firedStartCutin = false;
		bool firedAceCutin = false;
		bool firedLowLpVn = false;
		bool firedEndCutin = false;
		int prevSelfLp = 8000;
		long lastEmittedEventSeq = -1;
		string lastBoardDigest = string.Empty;
		List<AgentChainLinkView> prevChain = [];
		HashSet<int> prevRevealedOppHandCodes = [];

		try
		{
			while (!ct.IsCancellationRequested)
			{
				AgentObservation obs = duel.Session.GetObservation(AgentObservationDetail.Full);
				duel.LatestObservation = obs;

				// MDPro3 Chain Resolution flow: detect chain unwinding (C3 -> C2 -> C1) & clean end
				if (prevChain.Count > obs.CurrentChain.Count)
				{
					for (int ci = prevChain.Count - 1; ci >= obs.CurrentChain.Count; ci--)
					{
						AgentChainLinkView solved = prevChain[ci];
						EnqueuePresentation("duel_step", new Dictionary<string, object?>
						{
							["step_kind"] = "chain_solve",
							["chain_index"] = solved.ChainIndex,
							["side"] = solved.Side,
							["card"] = LookupCardStepDict(solved.CardCode),
							["duration_ms"] = 440,
						});
					}
					if (obs.CurrentChain.Count == 0)
					{
						Interlocked.Exchange(ref duel.ActiveChainCounter, 0);
						EnqueuePresentation("duel_step", new Dictionary<string, object?>
						{
							["step_kind"] = "chain_end",
							["side"] = "self",
							["duration_ms"] = 180,
						});
					}
				}
				prevChain = obs.CurrentChain.ToList();

				// MDPro3 ConfirmCards / Opponent Revealed Hand toast detection
				var revealedNow = new List<object?>();
				var curOppRevealed = new HashSet<int>();
				foreach (AgentCardView oc in obs.OpponentSide.Hand)
				{
					if (!oc.IsHidden && oc.Code > 0)
					{
						curOppRevealed.Add(oc.Code);
						if (!prevRevealedOppHandCodes.Contains(oc.Code))
							revealedNow.Add(LookupCardStepDict(oc.Code));
					}
				}
				prevRevealedOppHandCodes = curOppRevealed;
				if (revealedNow.Count > 0)
				{
					EnqueuePresentation("duel_step", new Dictionary<string, object?>
					{
						["step_kind"] = "confirm_cards",
						["side"] = "oppo",
						["title"] = "对手公开卡片",
						["cards"] = revealedNow,
						["duration_ms"] = 720,
					});
				}

				if (!firedStartCutin && obs.State == AgentSessionState.InDuel && obs.TurnCount >= 1)
				{
					firedStartCutin = true;
					prevSelfLp = obs.SelfSide.LifePoints;
					await EmitEraCutinsAsync("duel_start", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);
				}

				if (firedStartCutin && obs.State == AgentSessionState.InDuel)
				{
					int lpDrop = prevSelfLp - obs.SelfSide.LifePoints;
					prevSelfLp = obs.SelfSide.LifePoints;
					if (lpDrop >= 1500)
						await EmitEraCutinsAsync("duel_heavy_damage", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);

					if (_interactiveVnEnabled && !firedLowLpVn && obs.SelfSide.LifePoints > 0 && obs.SelfSide.LifePoints <= 3500)
					{
						firedLowLpVn = true;
						DuelEraContext lowCtx = CaptureDuelEraContext(obs);
						_ = Task.Run(() => _cutinEngine.RunInteractiveVnEventAsync("duel_low_lp", lowCtx, ct), CancellationToken.None);
					}

					if (!firedAceCutin && obs.SelfSide.MonsterZone.Any(m => !m.IsHidden && (m.Code == OriginalStarlightPack.AriaAceCode || (m.Attack ?? 0) >= 2400)))
					{
						firedAceCutin = true;
						await EmitEraCutinsAsync("duel_ace_summon", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);
					}
				}

				string digest = BuildQuickStateSignature(obs);
				if (obs.LastEventSeq != lastEmittedEventSeq || !string.Equals(digest, lastBoardDigest, StringComparison.Ordinal))
				{
					lastEmittedEventSeq = obs.LastEventSeq;
					lastBoardDigest = digest;
					EnqueuePresentation("board_updated", BuildBoardSnapshotPayload(obs, duel));
				}

				if (obs.HasPendingAction && obs.PendingPrompt is not null)
					EmitPromptEvent(duel, obs.PendingPrompt, forceReemit: false);

				if (obs.State is AgentSessionState.DuelEnded or AgentSessionState.Disconnected)
				{
					string rawRes = obs.DuelResult ?? "Duel Ended";
					bool isDraw = rawRes.Contains("Draw", StringComparison.OrdinalIgnoreCase) ||
								  rawRes.Contains("平", StringComparison.OrdinalIgnoreCase);
					bool won = !isDraw && (
						rawRes.Contains("Win", StringComparison.OrdinalIgnoreCase) ||
						rawRes.Contains("Victory", StringComparison.OrdinalIgnoreCase) ||
						rawRes.Contains("胜", StringComparison.OrdinalIgnoreCase));

					if (!firedEndCutin)
					{
						firedEndCutin = true;
						string endEvent = won ? "duel_victory" : "duel_defeat";
						DuelEraContext endCtx = CaptureDuelEraContext(obs);
						await EmitEraCutinsAsync(endEvent, endCtx, ct).ConfigureAwait(false);
						if (_interactiveVnEnabled)
							_ = Task.Run(() => _cutinEngine.RunInteractiveVnEventAsync(endEvent, endCtx, CancellationToken.None), CancellationToken.None);
					}

					EnqueuePresentation("duel_ended", new Dictionary<string, object?>
					{
						["result"] = rawRes,
						["won"] = won,
						["is_draw"] = isDraw,
						["turn_count"] = obs.TurnCount,
						["self_lp"] = obs.SelfSide.LifePoints,
						["oppo_lp"] = obs.OpponentSide.LifePoints,
						["aria_favor"] = _cutinEngine.CurrentAriaFavor,
						["total_summons"] = Volatile.Read(ref duel.TotalSummons),
						["total_chains"] = Volatile.Read(ref duel.TotalChains),
						["total_attacks"] = Volatile.Read(ref duel.TotalAttacks),
					});
					break;
				}

				await duel.WaitTickOrWakeAsync(35, ct).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		catch (Exception ex)
		{
			EnqueueSystem("duel_runtime_error", new Dictionary<string, object?> { ["message"] = ex.Message });
		}
	}

	private void EmitPromptEvent(ActiveDuelInstance duel, AgentPendingPrompt prompt, bool forceReemit)
	{
		if (!forceReemit && duel.LastEmittedPromptId == prompt.PromptId)
			return;

		duel.LastEmittedPromptId = prompt.PromptId;

		List<object?> choices = new(prompt.Choices.Count);
		foreach (AgentLegalActionChoice c in prompt.Choices)
		{
			string? artPath = null;
			NamedCard? nc = null;
			if (c.CardCode is > 0)
			{
				_namedCards.TryGetCard(c.CardCode.Value, out nc);
				artPath = _mount.ResolveCardArtPath(c.CardCode.Value, nc?.Alias ?? 0);
			}

			choices.Add(new Dictionary<string, object?>
			{
				["action_index"] = c.ActionIndex,
				["kind"] = c.Kind,
				["label"] = c.Label,
				["card_code"] = c.CardCode ?? 0,
				["card_name"] = !string.IsNullOrEmpty(c.CardName) ? c.CardName : (nc?.Name ?? ""),
				["zone"] = c.Zone ?? "",
				["effect_description"] = c.EffectDescription ?? 0,
				["attack"] = c.Attack ?? (nc is not null && (nc.Type & 0x1) != 0 ? nc.Attack : -1),
				["defense"] = c.Defense ?? (nc is not null && (nc.Type & 0x1) != 0 ? nc.Defense : -1),
				["level"] = nc is not null ? (nc.Level & 0xFF) : 0,
				["type"] = nc?.Type ?? 0,
				["attribute"] = nc?.Attribute ?? 0,
				["short_effect"] = c.ShortEffect ?? "",
				["effect_text"] = c.EffectText ?? "",
				["art_path"] = artPath ?? "",
			});
		}

		var payload = new Dictionary<string, object?>
		{
			["prompt_id"] = (int)prompt.PromptId,
			["prompt_type"] = prompt.PromptType,
			["hint_text"] = prompt.HintText,
			["can_cancel"] = prompt.CanCancel,
			["min_select"] = prompt.MinSelect,
			["max_select"] = prompt.MaxSelect,
			["supports_multi_select"] = prompt.SupportsMultiSelect,
			["submit_field"] = prompt.SubmitField,
			["after_seq_id"] = Volatile.Read(ref _presentationSeq),
			["choices"] = choices,
		};

		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPrompt, (int)prompt.PromptId, prompt.PromptType, payload));
	}

	private async Task EmitEraCutinsAsync(string eventName, DuelEraContext ctx, CancellationToken ct)
	{
		IReadOnlyList<EraCutinMessage> cutins = await _cutinEngine.TriggerEventAsync(eventName, ctx, ct).ConfigureAwait(false);
		foreach (EraCutinMessage msg in cutins)
		{
			EnqueuePresentation("era_duel_cutin", new Dictionary<string, object?>
			{
				["speaker_key"] = msg.SpeakerKey,
				["speaker_name"] = msg.SpeakerName,
				["expression"] = msg.Expression,
				["text"] = msg.Text,
				["aria_favor"] = msg.AriaFavor,
				["favor_delta"] = msg.FavorDelta,
			});
		}
	}

	private void EnqueueEraView(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		int id = Interlocked.Increment(ref _eraViewSeq);
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.EraView, id, eventType, payload));
	}

	private void HandleServerPublicDuelEvent(DuelPublicActionEventArgs e)
	{
		string side = e.LobbyTeamId == 0 ? "self" : "oppo";
		string actor = string.IsNullOrWhiteSpace(e.ActorName) ? (side == "self" ? "我方" : "对手") : e.ActorName!;

		switch (e.Kind)
		{
			case "duel.turn":
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "turn_start",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["actor_name"] = actor,
					["duration_ms"] = 850,
				});
				break;

			case "duel.phase":
			{
				string phaseLabel = DecodePhaseMask(e.Value);
				if (phaseLabel is "BattleStep" or "Damage" or "DamageCal") return;
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "phase_change",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["phase"] = phaseLabel,
					["duration_ms"] = phaseLabel is "Main1" or "Battle" or "Main2" or "End" ? 340 : 150,
				});
				break;
			}

			case "duel.summon":
			case "duel.spsummon":
			case "duel.flipsummon":
			{
				ActiveDuelInstance? activeS = _activeDuel;
				if (activeS is not null) Interlocked.Increment(ref activeS.TotalSummons);

				string sumType = e.Kind switch { "duel.spsummon" => "special", "duel.flipsummon" => "flip", _ => "normal" };
				_namedCards.TryGetCard(e.CardCode, out NamedCard? sc);
				int st = sc?.Type ?? 0;
				int lvl = sc is not null ? (sc.Level & 0xFF) : 0;
				int atk = sc?.Attack ?? 0;
				string sumCategory = ClassifySummonCategory(sumType, st, lvl);
				bool isAce = sumCategory is "fusion" or "synchro" or "xyz" or "link" or "ritual" or "tribute_high"
					|| lvl >= 7 || atk >= 2500;
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "summon",
					["summon_type"] = sumType,
					["summon_category"] = sumCategory,
					["is_ace_summon"] = isAce,
					["side"] = side,
					["actor_name"] = actor,
					["zone_key"] = ResolveMonsterZoneKey(side, e.Sequence),
					["sequence"] = e.Sequence,
					["card"] = LookupCardStepDict(e.CardCode),
					["duration_ms"] = isAce ? 1050 : (sumType == "special" ? 780 : 620),
				});
				break;
			}

			case "duel.chain":
			{
				ActiveDuelInstance? activeC = _activeDuel;
				int chainIdx = activeC is not null ? Interlocked.Increment(ref activeC.ActiveChainCounter) : 1;
				if (activeC is not null) Interlocked.Increment(ref activeC.TotalChains);

				string effHint = "";
				if (e.CardCode > 0 && e.Value >= 10000 && (e.Value >> 4) == e.CardCode && _namedCards.TryGetCard(e.CardCode, out NamedCard? nc))
					effHint = nc.GetEffectString(e.Value & 0xF) ?? "";

				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "chain_activate",
					["chain_index"] = chainIdx,
					["side"] = side,
					["actor_name"] = actor,
					["location"] = e.Location,
					["zone_key"] = ResolveLocationZoneKey(side, e.Location, e.Sequence),
					["effect_hint"] = effHint,
					["card"] = LookupCardStepDict(e.CardCode),
					["duration_ms"] = 700,
				});
				break;
			}

			case "duel.attack":
			{
				ActiveDuelInstance? activeA = _activeDuel;
				if (activeA is not null) Interlocked.Increment(ref activeA.TotalAttacks);

				bool isDirect = e.Location == 0;
				string atkZone = ResolveMonsterZoneKey(side, e.Sequence);
				string targetZone = "";
				int attackerCode = e.CardCode;
				int attackerAtk = 0;
				int defLp = side == "self" ? e.Team1Lp : e.Team0Lp;

				AgentObservation? snap = activeA?.LatestObservation;
				if (snap is not null)
				{
					AgentFieldSideView atkSide = side == "self" ? snap.SelfSide : snap.OpponentSide;
					AgentFieldSideView defSide = side == "self" ? snap.OpponentSide : snap.SelfSide;
					defLp = defSide.LifePoints;
					AgentCardView? attackerCard = atkSide.MonsterZone.FirstOrDefault(m => m.Index == e.Sequence || m.Sequence == e.Sequence);
					if (attackerCard is not null)
					{
						if (attackerCode <= 0) attackerCode = attackerCard.Code;
						attackerAtk = attackerCard.Attack ?? 0;
					}
					if (!isDirect && defSide.MonsterZone.Count > 0)
					{
						// When targeting a defender monster, resolve the best matching slot (exact target if single monster)
						AgentCardView defTarget = defSide.MonsterZone[0];
						int dSeq = defTarget.Index;
						targetZone = ResolveMonsterZoneKey(side == "self" ? "oppo" : "self", dSeq);
					}
				}
				if (attackerAtk <= 0 && attackerCode > 0 && _namedCards.TryGetCard(attackerCode, out NamedCard? ac))
					attackerAtk = ac.Attack;

				bool isFinalBlow = isDirect && attackerAtk > 0 && defLp > 0 && attackerAtk >= defLp;
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "attack",
					["side"] = side,
					["actor_name"] = actor,
					["attacker_zone"] = atkZone,
					["target_zone"] = targetZone,
					["attacker_atk"] = attackerAtk,
					["is_direct"] = isDirect,
					["is_final_blow"] = isFinalBlow,
					["card"] = attackerCode > 0 ? LookupCardStepDict(attackerCode) : new Dictionary<string, object?>(),
					["duration_ms"] = isFinalBlow ? 920 : (isDirect ? 680 : 580),
				});
				break;
			}

			case "duel.damage":
			case "duel.pay_lp":
			case "duel.recover":
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "lp_change",
					["lp_kind"] = e.Kind switch { "duel.recover" => "recover", "duel.pay_lp" => "cost", _ => "damage" },
					["side"] = side,
					["amount"] = e.Value,
					["self_lp"] = e.Team0Lp,
					["oppo_lp"] = e.Team1Lp,
					["duration_ms"] = 480,
				});
				break;
		}
	}

	private static string ClassifySummonCategory(string sumType, int cardType, int level)
	{
		if (sumType == "flip") return "flip";
		if (sumType == "normal")
		{
			if (level >= 7) return "tribute_high";
			if (level >= 5) return "tribute_mid";
			return "normal";
		}
		if ((cardType & 0x4000000) != 0) return "link";
		if ((cardType & 0x800000) != 0) return "xyz";
		if ((cardType & 0x2000) != 0) return "synchro";
		if ((cardType & 0x40) != 0) return "fusion";
		if ((cardType & 0x80) != 0) return "ritual";
		if ((cardType & 0x1000000) != 0) return "pendulum";
		return level >= 7 ? "special_high" : "special";
	}

	private void EnqueuePresentation(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		int seq = Interlocked.Increment(ref _presentationSeq);
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPresentation, seq, eventType, payload));
	}

	private void EnqueueSystem(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.System, 0, eventType, payload));
	}
}
