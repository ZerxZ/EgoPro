using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private async Task RunDuelMonitorLoopAsync(ActiveDuelInstance duel, CancellationToken ct)
	{
		bool firedStartCutin = false;
		bool firedAceCutin = false;
		string sessionId = duel.Session.SessionId;
		int handledRetries = 0;
		bool firedLowLpVn = false;
		bool firedEndCutin = false;
		int prevSelfLp = duel.StartLp;
		long lastEmittedEventSeq = -1;
		string lastBoardDigest = string.Empty;

		try
		{
			while (!ct.IsCancellationRequested)
			{
				int retryCount = Volatile.Read(ref duel.PacketTracker.RetryCount);
				AgentObservation obs = duel.Session.GetObservation(AgentObservationDetail.Full);
				duel.LatestObservation = obs;
				duel.Progress.Observe(obs.State, obs.TurnCount, obs.PendingPrompt?.PromptId ?? 0);

				if (!duel.IsSpectator && !firedStartCutin && obs.State == AgentSessionState.InDuel && obs.TurnCount >= 1)
				{
					firedStartCutin = true;
					prevSelfLp = obs.SelfSide.LifePoints;
					await EmitEraCutinsAsync(sessionId, "duel_start", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);
				}

				if (firedStartCutin && obs.State == AgentSessionState.InDuel)
				{
					int lpDrop = prevSelfLp - obs.SelfSide.LifePoints;
					prevSelfLp = obs.SelfSide.LifePoints;
					if (lpDrop >= 1500)
						await EmitEraCutinsAsync(sessionId, "duel_heavy_damage", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);

					if (_interactiveVnEnabled && !firedLowLpVn && obs.SelfSide.LifePoints > 0 && obs.SelfSide.LifePoints <= 3500)
					{
						firedLowLpVn = true;
						DuelEraContext lowCtx = CaptureDuelEraContext(obs);
						_ = Task.Run(() => _cutinEngine.RunInteractiveVnEventAsync("duel_low_lp", lowCtx, ct), CancellationToken.None);
					}

					if (!firedAceCutin && obs.SelfSide.MonsterZone.Any(m => !m.IsHidden && (m.Code == OriginalStarlightPack.AriaAceCode || (m.Attack ?? 0) >= 2400)))
					{
						firedAceCutin = true;
						await EmitEraCutinsAsync(sessionId, "duel_ace_summon", CaptureDuelEraContext(obs), ct).ConfigureAwait(false);
					}
				}

				string digest = BuildQuickStateSignature(obs, duel);
				if (obs.LastEventSeq != lastEmittedEventSeq || !string.Equals(digest, lastBoardDigest, StringComparison.Ordinal))
				{
					lastEmittedEventSeq = obs.LastEventSeq;
					lastBoardDigest = digest;
					EnqueuePresentation(sessionId, "board_updated", BuildBoardSnapshotPayload(obs, duel));
				}

				if (obs.State == AgentSessionState.SideDecking)
				{
					if (!duel.SideDeckingEmitted)
					{
						duel.SideDeckingEmitted = true;
						duel.MatchDuelNumber++;
						firedStartCutin = false;
						if (obs.PendingPrompt is not null)
							duel.LastEmittedPromptId = obs.PendingPrompt.PromptId;

						EnqueueSystem("side_decking_started", new Dictionary<string, object?>
						{
							["session_id"] = sessionId,
							["duel_number"] = duel.MatchDuelNumber,
							["timeout_seconds"] = 120,
							["deck_name"] = duel.CurrentPlayerDeck.Name,
							["opponent_exposed_count"] = duel.PacketTracker.GetOpponentExposedSnapshot().Count,
						});
					}
					await duel.WaitTickOrWakeAsync(35, ct).ConfigureAwait(false);
					continue;
				}

				if (obs.HasPendingAction && obs.PendingPrompt is not null)
				{
					AgentPendingPrompt pending = obs.PendingPrompt;
					if (string.Equals(pending.PromptType, "change_side", StringComparison.OrdinalIgnoreCase))
					{
						await duel.WaitTickOrWakeAsync(35, ct).ConfigureAwait(false);
						continue;
					}
					if (duel.IsSolitaire)
					{
						string pt = (pending.PromptType ?? "").Trim().ToLowerInvariant();
						if (pt == "rock_paper_scissors")
						{
							duel.LastEmittedPromptId = pending.PromptId;
							await duel.Session.SubmitActionAsync(actionIndex: 0, indices: null, expectedPromptId: pending.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 12, cancellationToken: ct).ConfigureAwait(false);
							continue;
						}
						if (pt == "select_turn_order")
						{
							duel.LastEmittedPromptId = pending.PromptId;
							int orderPick = duel.SolitaireGoFirst ? 0 : 1;
							await duel.Session.SubmitActionAsync(actionIndex: orderPick, indices: null, expectedPromptId: pending.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 12, cancellationToken: ct).ConfigureAwait(false);
							continue;
						}
					}

					bool retry = Interlocked.CompareExchange(ref duel.RetryPromptId, -1, pending.PromptId) == pending.PromptId;
					// MSG_RETRY 可迟于 SubmitActionAsync 的短等待窗口，恢复的仍是同一个询问编号。
					if (retryCount != handledRetries && obs.LastError is not null)
					{
						handledRetries = retryCount;
						retry = true;
						EnqueueSystem("duel_action_rejected", new Dictionary<string, object?>
						{
							["session_id"] = sessionId, ["prompt_id"] = pending.PromptId,
							["message"] = _eraContent.UiText("duel.prompt.choose_manually"), ["stop_reason"] = "engine_retry",
						});
					}
					if (retry) duel.ManualPromptId = pending.PromptId;
					if (duel.ManualPromptId != pending.PromptId && string.Equals(pending.PromptType, "select_chain", StringComparison.OrdinalIgnoreCase))
					{
						int speCount = Volatile.Read(ref duel.PacketTracker.LastChainSpeCount);
						bool hasForced = !pending.CanCancel;
						int activatableCount = pending.Choices.Count(static c => !string.Equals(c.Kind, "pass_chain", StringComparison.OrdinalIgnoreCase));
						if (!ShouldPromptSelectChain(duel.ChainMode, speCount, hasForced, activatableCount))
						{
							AgentLegalActionChoice? passChoice = pending.Choices.FirstOrDefault(static c =>
								string.Equals(c.Kind, "pass_chain", StringComparison.OrdinalIgnoreCase));
							if (passChoice is not null)
							{
								bool wasEmittedToUi = duel.LastEmittedPromptId == pending.PromptId;
								duel.LastEmittedPromptId = pending.PromptId;
								var pass = await duel.Session.SubmitActionAsync(
									actionIndex: passChoice.ActionIndex,
									indices: null,
									expectedPromptId: pending.PromptId,
									detail: AgentObservationDetail.Minimal,
									waitSettleMs: 12,
									cancellationToken: ct).ConfigureAwait(false);
								if (!pass.Success)
								{
									RejectCurrentPrompt(duel, pending.PromptId, pass.Message, pass.StopReason ?? "");
									continue;
								}
								if (wasEmittedToUi)
								{
									EnqueueSystem("prompt_dismissed", new Dictionary<string, object?>
									{
										["prompt_id"] = pending.PromptId,
										["session_id"] = duel.Session.SessionId,
										["reason"] = "chain_mode_auto_pass",
									});
								}
								continue;
							}
						}
					}

					EmitPromptEvent(duel, pending, forceReemit: retry);
				}

				if (obs.State is AgentSessionState.DuelEnded or AgentSessionState.Disconnected)
				{
					string? rawRes = obs.DuelResult;
					if (rawRes is not ("Victory" or "Defeat" or "Draw"))
					{
						if (ct.IsCancellationRequested) return;
						WorldDuels.Abort(sessionId);
						EnqueueSystem("duel_runtime_error", new Dictionary<string, object?>
						{
							["session_id"] = sessionId, ["message"] = _eraContent.UiText("duel.launch.interrupted"),
						});
						break;
					}
					bool isDraw = rawRes == "Draw";
					bool won = rawRes == "Victory";
					if (!duel.IsSpectator)
						WorldDuels.Complete(sessionId, won, isDraw, obs.TurnCount, obs.SelfSide.LifePoints);

					if (!duel.IsSpectator && !firedEndCutin)
					{
						firedEndCutin = true;
						string endEvent = isDraw ? "duel_draw" : won ? "duel_victory" : "duel_defeat";
						DuelEraContext endCtx = CaptureDuelEraContext(obs);
						await EmitEraCutinsAsync(sessionId, endEvent, endCtx, ct).ConfigureAwait(false);
						if (_interactiveVnEnabled)
							_ = Task.Run(() => _cutinEngine.RunInteractiveVnEventAsync(endEvent, endCtx, CancellationToken.None), CancellationToken.None);
					}

					int winReasonCode = Volatile.Read(ref duel.PacketTracker.LastWinReason);
					if (winReasonCode < 0) winReasonCode = Volatile.Read(ref duel.ChainTimingState.LastWinReason);
					string detailedReason = duel.IsSpectator
						? SpectatorResult.Reason(_eraContent, won, isDraw, winReasonCode)
						: FormatDuelEndReason(rawRes, won, isDraw, winReasonCode, duel.IsTag);
					LobbyRewardClaimResult? soloReward = duel.IsSpectator ? null : _lobbyProgression.NotifyDuelFinished(won, isDraw, duel.IsSolitaire);
					EnqueuePresentation(sessionId, "duel_ended", new Dictionary<string, object?>
					{
						["result"] = detailedReason,
						["raw_result"] = rawRes,
						["spectate"] = duel.IsSpectator,
						["win_reason_code"] = winReasonCode,
						["won"] = won,
						["is_draw"] = isDraw,
						["turn_count"] = obs.TurnCount,
						["self_lp"] = obs.SelfSide.LifePoints,
						["oppo_lp"] = obs.OpponentSide.LifePoints,
						["aria_favor"] = _cutinEngine.CurrentAriaFavor,
						["total_summons"] = Volatile.Read(ref duel.TotalSummons),
						["total_chains"] = Volatile.Read(ref duel.PacketTracker.TotalChains),
						["total_attacks"] = Volatile.Read(ref duel.PacketTracker.TotalAttacks),
						["solo_reward_message"] = soloReward?.Message ?? "",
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
			WorldDuels.Abort(sessionId);
			EnqueueSystem("duel_runtime_error", new Dictionary<string, object?> { ["session_id"] = sessionId, ["message"] = ex.Message });
		}
	}

	private async Task EmitEraCutinsAsync(string sessionId, string eventName, DuelEraContext ctx, CancellationToken ct)
	{
		IReadOnlyList<EraCutinMessage> cutins = await _cutinEngine.TriggerEventAsync(eventName, ctx, ct).ConfigureAwait(false);
		foreach (EraCutinMessage msg in cutins)
		{
			EnqueuePresentation(sessionId, "era_duel_cutin", new Dictionary<string, object?>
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

	/// <summary>
	/// 100% 遵循 MDPro3 / Master Duel <c>DuelMessage.GameMessage_SelectChain</c> 真值表：
	/// <list type="bullet">
	///   <item>有必发效果 (<paramref name="hasForced"/>) → 无论 OFF/AUTO/ON 均必须询问；</item>
	///   <item><c>off</c> (<c>ChainCondition.No</c>) → 非必发时点一律自动跳过；</item>
	///   <item><c>auto</c> (<c>ChainCondition.Smart</c>) → 仅当 <c>spcount &gt; 0</c>（存在匹配关键时点/连锁/诱发卡）时询问，对手抽卡阶段等 <c>spcount == 0</c> 自由时点自动跳过；</item>
	///   <item><c>on</c> (<c>ChainCondition.All</c>) → 只要有可发动卡片，哪怕 <c>spcount == 0</c>（如对手抽卡阶段自由时点）也会完整询问。</item>
	/// </list>
	/// </summary>
	public static bool ShouldPromptSelectChain(string? chainMode, int spCount, bool hasForced, int activatableCardCount)
	{
		if (activatableCardCount <= 0)
			return false;
		if (hasForced)
			return true;

		return (chainMode ?? "auto").Trim().ToLowerInvariant() switch
		{
			"off" => false,
			"on" => true,
			_ => spCount > 0,
		};
	}

	private static string FormatDuelEndReason(string rawRes, bool won, bool isDraw, int reasonCode, bool isTag)
	{
		if (isDraw)
			return "双方平局";

		string reasonText = reasonCode switch
		{
			0x00 => won ? "对手投降认输" : (isTag ? "我方或搭档投降" : "我方投降认输"),
			0x01 => won ? "对手基本分归零 (LP = 0)" : "我方基本分归零 (LP = 0)",
			0x02 => won ? "对手无法抽卡（卡组耗尽）" : "我方无法抽卡（卡组耗尽）",
			0x03 => won ? "对手思考超时" : "我方思考超时",
			0x04 => won ? "对手连接断开" : (isTag ? "搭档 AI 意外断线或重试超限" : "决斗连接断开"),
			>= 0x10 => won ? "通过特殊胜利条件获胜" : "对手达成特殊胜利条件",
			_ => rawRes,
		};
		return string.IsNullOrWhiteSpace(reasonText) ? rawRes : reasonText;
	}

	private void HandleClientTransportPacket(
		string sessionId,
		byte[] packet,
		RpsStateBox rpsState,
		ChainTimingStateBox chainTimingState,
		DuelClientPacketTracker packetTracker)
	{
		if (packet.Length >= 2 && packet[0] == (byte)StocMessage.GameMsg)
		{
			GameMessage gm = (GameMessage)packet[1];
			if (gm == GameMessage.SelectChain && packet.Length >= 5)
			{
				Volatile.Write(ref chainTimingState.LastCount, packet[3]);
				Volatile.Write(ref chainTimingState.LastSpeCount, packet[4]);
			}
			else if (gm == GameMessage.Win && packet.Length >= 4)
			{
				Volatile.Write(ref chainTimingState.LastWinReason, packet[3]);
			}
			else if (gm == GameMessage.Retry)
			{
				Interlocked.Increment(ref chainTimingState.RetryCount);
			}
			else if (gm == GameMessage.ChainEnd)
			{
				ActiveDuelInstance? activeCe = _activeDuel;
				if (activeCe is not null)
					Interlocked.Exchange(ref activeCe.ActiveChainCounter, 0);
			}

			// 有序消费客户端全量 GameMsg 协议流（Move / PosChange / Attack / Chaining / Solving / Negated / Target / Equip / Confirm / Coin / Dice / 复杂 Prompt）
			IReadOnlyList<DuelClientPacketTracker.EmittedAtomicEvent> atomicEvents = packetTracker.ProcessPacket(
				packet,
				LookupCardStepDict,
				ResolveEffectHintText,
				LookupLatestFieldMonster,
				LookupLatestSideLp);

			for (int i = 0; i < atomicEvents.Count; i++)
			{
				IReadOnlyDictionary<string, object?> evPayload = atomicEvents[i].Payload;
				EnqueuePresentation(sessionId, "duel_step", evPayload);

				// Feed GY/Banished card moves into EraDuelBridgeService for Specific-Material Summon Combos
				if (evPayload.TryGetValue("step_kind", out var sk) &&
					string.Equals(sk?.ToString(), "move", StringComparison.Ordinal) &&
					evPayload.TryGetValue("to_loc", out var toLocObj))
				{
					string toLoc = toLocObj?.ToString() ?? "";
					if (toLoc is "grave" or "banished" or "GY" or "BAN")
					{
						int movedCode = 0;
						if (evPayload.TryGetValue("card", out var cardObj) &&
							cardObj is IReadOnlyDictionary<string, object?> cardDict &&
							cardDict.TryGetValue("code", out var codeObj) && codeObj is int cc)
						{
							movedCode = cc;
						}
						string moveSide = evPayload.TryGetValue("side", out var sObj) ? sObj?.ToString() ?? "self" : "self";
						int curTurn = Math.Max(1, _activeDuel?.LatestObservation?.TurnCount ?? 1);
						if (movedCode > 0)
							_duelBridge.RecordMaterialCandidate(moveSide, movedCode, curTurn);
					}
				}
			}

			if (gm == GameMessage.Chaining || gm == GameMessage.ChainSolving || gm == GameMessage.ChainNegated ||
				gm == GameMessage.ChainDisabled || gm == GameMessage.ChainEnd || gm == GameMessage.Equip ||
				gm == GameMessage.Unequip || gm == GameMessage.CardTarget || gm == GameMessage.CancelTarget ||
				gm == GameMessage.UpdateData || gm == GameMessage.UpdateCard || gm == GameMessage.AddCounter || gm == GameMessage.RemoveCounter)
			{
				_activeDuel?.WakeMonitor();
			}
			return;
		}

		if (packet.Length < 3 || packet[0] != (byte)StocMessage.HandResult)
			return;

		int selfHand = packet[1];
		int oppHand = packet[2];
		if (selfHand is < 1 or > 3 || oppHand is < 1 or > 3)
			return;

		int round = Interlocked.Increment(ref rpsState.Round);
		string selfLabel = FormatRpsHandLabel(selfHand);
		string oppLabel = FormatRpsHandLabel(oppHand);
		string outcome;
		string verdict;
		string reason;
		string nextHint;

		if (selfHand == oppHand)
		{
			outcome = "draw";
			verdict = "猜拳平局！";
			reason = $"双方同出「{selfLabel}」— 平局，请再次出招";
			nextHint = "即将重新猜拳";
		}
		else if ((selfHand == 1 && oppHand == 3) || (selfHand == 2 && oppHand == 1) || (selfHand == 3 && oppHand == 2))
		{
			outcome = "win";
			verdict = "猜拳胜利！";
			reason = $"{selfLabel}克{oppLabel} · 我方「{selfLabel}」胜 对手「{oppLabel}」";
			nextHint = "你获得了先后攻选择权";
		}
		else
		{
			outcome = "lose";
			verdict = "猜拳落败";
			reason = $"{oppLabel}克{selfLabel} · 我方「{selfLabel}」负于 对手「{oppLabel}」";
			nextHint = "对手将选择先攻或后攻";
		}

		rpsState.LastSelfHand = selfHand;
		rpsState.LastOppHand = oppHand;
		rpsState.LastOutcome = outcome;
		rpsState.LastReason = reason;
		rpsState.LastSelfLabel = selfLabel;
		rpsState.LastOppLabel = oppLabel;

		EnqueuePresentation(sessionId, "duel_step", new Dictionary<string, object?>
		{
			["step_kind"] = "rps_result",
			["side"] = outcome == "lose" ? "oppo" : "self",
			["round"] = round,
			["self_hand"] = selfHand,
			["oppo_hand"] = oppHand,
			["self_label"] = selfLabel,
			["oppo_label"] = oppLabel,
			["outcome"] = outcome,
			["verdict"] = verdict,
			["reason"] = reason,
			["next_hint"] = nextHint,
			["duration_ms"] = 1450,
		});
	}

	private string ResolveEffectHintText(int cardCode, int desc)
	{
		if (cardCode > 0 && desc >= 10000 && (desc >> 4) == cardCode && _namedCards.TryGetCard(cardCode, out NamedCard? nc))
			return nc.GetEffectString(desc & 0xF) ?? "";
		return "";
	}

	private (int Code, int Atk) LookupLatestFieldMonster(string side, int seq)
	{
		AgentObservation? snap = _activeDuel?.LatestObservation;
		if (snap is null) return (0, 0);
		AgentFieldSideView sideView = side == "self" ? snap.SelfSide : snap.OpponentSide;
		AgentCardView? card = sideView.MonsterZone.FirstOrDefault(m => m.Index == seq || m.Sequence == seq);
		if (card is null) return (0, 0);
		int atk = card.Attack ?? 0;
		if (card.Attack is null && card.Code > 0 && _namedCards.TryGetCard(card.Code, out NamedCard? nc))
			atk = Math.Max(0, nc.Attack);
		return (card.Code, Math.Max(0, atk));
	}

	private int LookupLatestSideLp(string side)
	{
		AgentObservation? snap = _activeDuel?.LatestObservation;
		if (snap is null) return 0;
		return side == "self" ? snap.SelfSide.LifePoints : snap.OpponentSide.LifePoints;
	}

	private static string FormatRpsHandLabel(int hand) => hand switch
	{
		1 => "剪刀",
		2 => "石头",
		3 => "布",
		_ => "未知",
	};

	private void HandleServerPublicDuelEvent(string sessionId, DuelPublicActionEventArgs e, bool isTag)
	{
		string side = e.LobbyTeamId == 0 ? "self" : "oppo";
		string actor = string.IsNullOrWhiteSpace(e.ActorName) ? (side == "self" ? "我方" : "对手") : e.ActorName!;

		switch (e.Kind)
		{
			case "duel.turn":
			{
				string turnOrderNote = "";
				ActiveDuelInstance? activeT = _activeDuel;
				if (activeT is not null)
					Interlocked.Exchange(ref activeT.ActiveChainCounter, 0);
				if (e.TurnCount == 1 && activeT is not null && !string.IsNullOrEmpty(activeT.RpsState.LastOutcome))
				{
					turnOrderNote = activeT.RpsState.LastOutcome == "lose"
						? (side == "oppo"
							? $"对手猜拳获胜（{activeT.RpsState.LastReason}），并选择了先攻"
							: $"对手猜拳获胜（{activeT.RpsState.LastReason}），并选择了后攻（我方先攻）")
						: (side == "self"
							? "我方猜拳获胜并选择先攻"
							: "我方猜拳获胜并选择后攻");
				}
				// AI 观战首回合可能早于本地观察会话创建，首发席位仍可从公开队伍确定。
				int seat = side == "self" ? 0 : (isTag ? 2 : 1);
				if (isTag && activeT?.Session.SessionId == sessionId)
				{
					seat = activeT.PacketTracker.GetTagSeat(e.TurnCount, side == "self");
					actor = seat switch
					{
						0 => activeT.SeatZeroName,
						1 => activeT.PartnerName,
						2 => activeT.OpponentName,
						_ => activeT.Opponent2Name,
					};
				}
				bool isTeammateTurn = isTag && seat == 1;
				EnqueuePresentation(sessionId, "duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "turn_start",
					["turn_count"] = e.TurnCount,
					["current_active_seat"] = seat,
					["side"] = side,
					["actor_name"] = actor,
					["is_tag"] = isTag,
					["is_teammate"] = isTeammateTurn,
					["turn_order_note"] = turnOrderNote,
					["duration_ms"] = 850,
				});
				break;
			}

			case "duel.phase":
			{
				string phaseLabel = DecodePhaseMask(e.Value);
				bool isDamageSub = phaseLabel is "BattleStep" or "Damage" or "DamageCal";
				EnqueuePresentation(sessionId, "duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "phase_change",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["phase"] = phaseLabel,
					["is_sub_phase"] = isDamageSub,
					["duration_ms"] = isDamageSub ? 0 : (phaseLabel is "Main1" or "Battle" or "Main2" or "End" ? 300 : 120),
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
				EnqueuePresentation(sessionId, "duel_step", new Dictionary<string, object?>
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

				// Live Era ↔ Duel Spirit / Specific-Material Combo Callout (strictly non-blocking!)
				DuelSpiritCallout? summonCallout = _duelBridge.EvaluateSummon(
					side: side,
					cardCode: e.CardCode,
					cardName: sc?.Name ?? $"#{e.CardCode}",
					atk: Math.Max(0, atk),
					level: lvl,
					isAce: isAce,
					turn: Math.Max(1, e.TurnCount),
					playerName: _playerProfile.Name);
				if (summonCallout is not null)
					EmitSpiritCallout(summonCallout);
				break;
			}

			case "duel.chain":
			case "duel.attack":
				// 已全面由客户端有序协议流 DuelClientPacketTracker (MSG_CHAINING / MSG_ATTACK) 精确解析下发，
				// 彻底消除守方格位硬编码 MonsterZone[0] 及连锁缺失 [seq] 导致的错位与重复发包。
				break;

			case "duel.damage":
			case "duel.pay_lp":
			case "duel.recover":
				EnqueuePresentation(sessionId, "duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "lp_change",
					["lp_kind"] = e.Kind switch { "duel.recover" => "recover", "duel.pay_lp" => "cost", _ => "damage" },
					["side"] = side,
					["amount"] = e.Value,
					["self_lp"] = e.Team0Lp,
					["oppo_lp"] = e.Team1Lp,
					["duration_ms"] = 480,
				});
				if (e.Kind == "duel.damage" && e.Value >= 1500)
				{
					int remLp = side == "self" ? e.Team0Lp : e.Team1Lp;
					DuelSpiritCallout? dmgCallout = _duelBridge.EvaluateHeavyDamage(side, e.Value, remLp, _playerProfile.Name);
					if (dmgCallout is not null)
						EmitSpiritCallout(dmgCallout);
				}
				break;
		}
	}

	private void EmitSpiritCallout(DuelSpiritCallout callout)
	{
		EnqueueEraView("era_spirit_callout", new Dictionary<string, object?>
		{
			["event_kind"] = callout.EventKind,
			["spirit_id"] = callout.SpiritId,
			["speaker_name"] = callout.SpeakerName,
			["badge_text"] = callout.BadgeText,
			["accent_hex"] = callout.AccentHex,
			["card_code"] = callout.CardCode,
			["text"] = callout.Text,
			["is_material_combo"] = callout.IsMaterialCombo,
			["duration"] = callout.DurationSeconds,
		});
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

	private void EnqueuePresentation(string sessionId, string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		var packet = payload as Dictionary<string, object?> ?? new Dictionary<string, object?>(payload);
		packet["session_id"] = sessionId;
		// 监控与收包线程均能投递事件。序号分配和入队必须同序，避免后发的 ACK 越过较早的演出。
		lock (_presentationGate)
		{
			int seq = ++_presentationSeq;
			var duel = Volatile.Read(ref _activeDuel);
			if (duel?.Session.SessionId == sessionId) duel.Progress.Present(seq);
			_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPresentation, seq, eventType, packet));
		}
	}

	private void EnqueueSystem(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.System, 0, eventType, payload));
	}
}
