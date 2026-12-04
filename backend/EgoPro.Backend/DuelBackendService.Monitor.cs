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
		bool firedLowLpVn = false;
		bool firedEndCutin = false;
		int prevSelfLp = duel.StartLp;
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
				{
					AgentPendingPrompt pending = obs.PendingPrompt;
					if (string.Equals(pending.PromptType, "select_chain", StringComparison.OrdinalIgnoreCase))
					{
						int speCount = Volatile.Read(ref duel.ChainTimingState.LastSpeCount);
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
								await duel.Session.SubmitActionAsync(
									actionIndex: passChoice.ActionIndex,
									indices: null,
									expectedPromptId: pending.PromptId,
									detail: AgentObservationDetail.Minimal,
									waitSettleMs: 12,
									cancellationToken: ct).ConfigureAwait(false);
								if (wasEmittedToUi)
								{
									EnqueueSystem("prompt_dismissed", new Dictionary<string, object?>
									{
										["prompt_id"] = pending.PromptId,
										["reason"] = "chain_mode_auto_pass",
									});
								}
								continue;
							}
						}
					}

					EmitPromptEvent(duel, pending, forceReemit: false);
				}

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

					int winReasonCode = Volatile.Read(ref duel.ChainTimingState.LastWinReason);
					string detailedReason = FormatDuelEndReason(rawRes, won, isDraw, winReasonCode, duel.IsTag);
					EnqueuePresentation("duel_ended", new Dictionary<string, object?>
					{
						["result"] = detailedReason,
						["raw_result"] = rawRes,
						["win_reason_code"] = winReasonCode,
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

		string rpsRecap = "";
		if (prompt.PromptType.Equals("rock_paper_scissors", StringComparison.OrdinalIgnoreCase) &&
			string.Equals(duel.RpsState.LastOutcome, "draw", StringComparison.Ordinal))
		{
			rpsRecap = $"第 {Volatile.Read(ref duel.RpsState.Round)} 轮平局：{duel.RpsState.LastReason} — 请再次出招！";
		}
		else if (prompt.PromptType.Equals("select_turn_order", StringComparison.OrdinalIgnoreCase) &&
			string.Equals(duel.RpsState.LastOutcome, "win", StringComparison.Ordinal))
		{
			rpsRecap = $"猜拳获胜：{duel.RpsState.LastReason}";
		}

		var payload = new Dictionary<string, object?>
		{
			["prompt_id"] = (int)prompt.PromptId,
			["prompt_type"] = prompt.PromptType,
			["hint_text"] = SanitizePlayerHint(prompt.PromptType, prompt.HintText),
			["rps_recap"] = rpsRecap,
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

	private static string SanitizePlayerHint(string promptType, string? rawHint)
	{
		if (string.IsNullOrWhiteSpace(rawHint))
			return "请选择操作";

		string s = rawHint.Trim();

		// 1. 剥离面向 AI Agent 的协议提示尾巴（如 "（可传 actionIndex ...）" / "（每次提交 1 个 actionIndex...）"）
		string[] cutMarkers = ["（可传", "(可传", "（每次提交", "(每次提交"];
		foreach (string m in cutMarkers)
		{
			int idx = s.IndexOf(m, StringComparison.Ordinal);
			if (idx >= 0)
				s = s[..idx].Trim();
		}

		// 2. 清理 select_unselect 裸标题
		if (promptType.Equals("select_unselect", StringComparison.OrdinalIgnoreCase) && s == "逐步选卡")
			return "请选择素材 / 目标卡片（点击增减，满足条件后点击完成）";

		// 3. 将原始英文区域与阶段标识翻译为玩家自然中文
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?MonsterZone\[(\d+)\]", m =>
		{
			int slot = int.TryParse(m.Groups[1].Value, out int n) ? n + 1 : 1;
			string prefix = m.Value.StartsWith("我方.", StringComparison.Ordinal) ? "我方" : (m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方" : "");
			return slot > 5 ? $"{prefix}额外怪兽区" : $"{prefix}怪兽区#{slot}";
		});
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?SpellZone\[(\d+)\]", m =>
		{
			int slot = int.TryParse(m.Groups[1].Value, out int n) ? n + 1 : 1;
			string prefix = m.Value.StartsWith("我方.", StringComparison.Ordinal) ? "我方" : (m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方" : "");
			return slot == 6 ? $"{prefix}场地区" : $"{prefix}魔陷区#{slot}";
		});
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Hand\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方手牌" : "手牌");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Grave\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方墓地" : "墓地");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Removed\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方除外区" : "除外区");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Extra\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方额外卡组" : "额外卡组");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:我方\.|对方\.)?Deck\[\d+\]", m =>
			m.Value.StartsWith("对方.", StringComparison.Ordinal) ? "对方卡组" : "卡组");

		s = s.Replace("进入阶段：Draw", "进入抽卡阶段")
			.Replace("进入阶段：Standby", "进入准备阶段")
			.Replace("进入阶段：Main1", "进入主要阶段1")
			.Replace("进入阶段：BattleStart", "进入战斗阶段")
			.Replace("进入阶段：Battle", "进入战斗阶段")
			.Replace("进入阶段：Main2", "进入主要阶段2")
			.Replace("进入阶段：End", "进入结束阶段");

		// 4. 精简 select_chain 冗余括号说明，仅保留事件摘要
		if (promptType.Equals("select_chain", StringComparison.OrdinalIgnoreCase))
		{
			int evIdx = s.IndexOf("最近场面事件：", StringComparison.Ordinal);
			if (evIdx >= 0)
			{
				string evBody = s[(evIdx + "最近场面事件：".Length)..].TrimEnd('）', ')', '。', ' ');
				return string.IsNullOrWhiteSpace(evBody) ? "可发动连锁效果" : $"可发动连锁效果 · {evBody}";
			}
			if (s.StartsWith("自由时点", StringComparison.Ordinal))
				return "可发动连锁效果";
		}

		// 5. 修复重复问号与冗余后缀
		s = s.Replace("：是否在该时点发动诱发效果？？", "？")
			.Replace("：是否在该时点发动诱发效果？", "？")
			.Replace("？？", "？")
			.Replace("??", "？");

		return string.IsNullOrWhiteSpace(s) ? "请选择操作" : s;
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

	private void HandleClientTransportPacket(byte[] packet, RpsStateBox rpsState, ChainTimingStateBox chainTimingState)
	{
		if (packet.Length >= 2 && packet[0] == (byte)StocMessage.GameMsg)
		{
			GameMessage gm = (GameMessage)packet[1];
			if (gm == GameMessage.SelectChain && packet.Length >= 5)
			{
				// MSG_SELECT_CHAIN wire layout: [StocMessage.GameMsg][GameMessage.SelectChain][player][count][spcount][hint0:4][hint1:4]...
				Volatile.Write(ref chainTimingState.LastCount, packet[3]);
				Volatile.Write(ref chainTimingState.LastSpeCount, packet[4]);
				return;
			}
			if (gm == GameMessage.Win && packet.Length >= 4)
			{
				Volatile.Write(ref chainTimingState.LastWinReason, packet[3]);
				return;
			}
			if (gm == GameMessage.Retry)
			{
				Interlocked.Increment(ref chainTimingState.RetryCount);
				return;
			}
			if (gm == GameMessage.ChainEnd)
			{
				ActiveDuelInstance? activeCe = _activeDuel;
				if (activeCe is not null)
					Interlocked.Exchange(ref activeCe.ActiveChainCounter, 0);
				return;
			}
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

		EnqueuePresentation("duel_step", new Dictionary<string, object?>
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

	private static string FormatRpsHandLabel(int hand) => hand switch
	{
		1 => "剪刀",
		2 => "石头",
		3 => "布",
		_ => "未知",
	};

	private void HandleServerPublicDuelEvent(DuelPublicActionEventArgs e)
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
				bool isTeammateTurn = activeT?.IsTag == true && side == "self"
					&& !string.Equals(actor, _playerProfile.Name, StringComparison.Ordinal);
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "turn_start",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["actor_name"] = actor,
					["is_tag"] = activeT?.IsTag ?? false,
					["is_teammate"] = isTeammateTurn,
					["turn_order_note"] = turnOrderNote,
					["duration_ms"] = 850,
				});
				break;
			}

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
