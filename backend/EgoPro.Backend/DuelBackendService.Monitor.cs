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

		try
		{
			while (!ct.IsCancellationRequested)
			{
				AgentObservation obs = duel.Session.GetObservation(AgentObservationDetail.Full);
				duel.LatestObservation = obs;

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

				string digest = BuildQuickStateSignature(obs, duel);
				if (obs.LastEventSeq != lastEmittedEventSeq || !string.Equals(digest, lastBoardDigest, StringComparison.Ordinal))
				{
					lastEmittedEventSeq = obs.LastEventSeq;
					lastBoardDigest = digest;
					EnqueuePresentation("board_updated", BuildBoardSnapshotPayload(obs, duel));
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

					if (string.Equals(pending.PromptType, "select_chain", StringComparison.OrdinalIgnoreCase))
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

					int winReasonCode = Volatile.Read(ref duel.PacketTracker.LastWinReason);
					if (winReasonCode < 0) winReasonCode = Volatile.Read(ref duel.ChainTimingState.LastWinReason);
					string detailedReason = FormatDuelEndReason(rawRes, won, isDraw, winReasonCode, duel.IsTag);
					LobbyRewardClaimResult? soloReward = _lobbyProgression.NotifyDuelFinished(won, isDraw, duel.IsSolitaire);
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
			EnqueueSystem("duel_runtime_error", new Dictionary<string, object?> { ["message"] = ex.Message });
		}
	}

	private void EmitPromptEvent(ActiveDuelInstance duel, AgentPendingPrompt prompt, bool forceReemit)
	{
		if (!forceReemit && duel.LastEmittedPromptId == prompt.PromptId)
			return;

		duel.LastEmittedPromptId = prompt.PromptId;

		string ptypeLower = (prompt.PromptType ?? "").Trim().ToLowerInvariant();
		DuelClientPacketTracker.SelectSumMeta? sumMeta = ptypeLower == "select_sum" ? duel.PacketTracker.GetLatestSelectSum() : null;
		DuelClientPacketTracker.SortCardMeta? sortMeta = ptypeLower is "sort_card" or "sort_chain" ? duel.PacketTracker.GetLatestSortCard() : null;
		DuelClientPacketTracker.SelectCounterMeta? counterMeta = ptypeLower == "select_counter" ? duel.PacketTracker.GetLatestSelectCounter() : null;

		List<object?> choices = new(Math.Max(prompt.Choices.Count, sortMeta?.Cards.Count ?? 0));
		if (sortMeta is not null && sortMeta.Cards.Count > 0)
		{
			// 还原真实的待排序卡片列表（0..N-1），提交 multiIndices 即可直接驱动上游自定义排序！
			foreach (DuelClientPacketTracker.SortCardEntry sc in sortMeta.Cards)
			{
				NamedCard? snc = null;
				string? sArt = null;
				if (sc.Code > 0)
				{
					_namedCards.TryGetCard(sc.Code, out snc);
					sArt = _mount.ResolveCardArtPath(sc.Code, snc?.Alias ?? 0);
				}
				choices.Add(new Dictionary<string, object?>
				{
					["action_index"] = sc.Index,
					["kind"] = "sort_item",
					["label"] = snc?.Name ?? $"#{sc.Code}",
					["card_code"] = sc.Code,
					["card_name"] = snc?.Name ?? $"#{sc.Code}",
					["zone"] = sc.ZoneText,
					["effect_description"] = 0,
					["attack"] = snc is not null && (snc.Type & 0x1) != 0 ? snc.Attack : -1,
					["defense"] = snc is not null && (snc.Type & 0x1) != 0 ? snc.Defense : -1,
					["level"] = snc is not null ? (snc.Level & 0xFF) : 0,
					["type"] = snc?.Type ?? 0,
					["attribute"] = snc?.Attribute ?? 0,
					["short_effect"] = $"原位 #{sc.Index + 1}",
					["effect_text"] = snc?.Description ?? "",
					["art_path"] = sArt ?? "",
				});
			}
			// 附带默认保序快捷按钮（单选 actionIndex=0 -> 上游发送 -1 保持原序）
			choices.Add(new Dictionary<string, object?>
			{
				["action_index"] = 0,
				["kind"] = "sort_keep_default",
				["label"] = "保持默认顺序",
				["card_code"] = 0,
				["card_name"] = "",
				["zone"] = "",
				["effect_description"] = 0,
				["attack"] = -1,
				["defense"] = -1,
				["level"] = 0,
				["type"] = 0,
				["attribute"] = 0,
				["short_effect"] = "",
				["effect_text"] = "",
				["art_path"] = "",
			});
		}
		else
		{
			Dictionary<int, int>? chainCodeCounts = null;
			if (ptypeLower == "select_chain")
			{
				chainCodeCounts = new Dictionary<int, int>();
				foreach (AgentLegalActionChoice item in prompt.Choices)
				{
					if (item.CardCode is > 0 and int cc)
						chainCodeCounts[cc] = chainCodeCounts.TryGetValue(cc, out int prev) ? prev + 1 : 1;
				}
			}

			for (int ci = 0; ci < prompt.Choices.Count; ci++)
			{
				AgentLegalActionChoice c = prompt.Choices[ci];
				string? artPath = null;
				NamedCard? nc = null;
				if (c.CardCode is > 0)
				{
					_namedCards.TryGetCard(c.CardCode.Value, out nc);
					artPath = _mount.ResolveCardArtPath(c.CardCode.Value, nc?.Alias ?? 0);
				}

				string localizedLabel = ptypeLower switch
				{
					"announce_attrib" => DuelClientPacketTracker.LocalizeAttributeLabel(c.Label),
					"announce_race" => DuelClientPacketTracker.LocalizeRaceLabel(c.Label),
					_ => c.Label,
				};

				string resolvedZone = c.Zone ?? "";
				int sumVal1 = 0;
				int sumVal2 = 0;
				int maxCounters = 0;
				if (sumMeta is not null && c.ActionIndex >= 0 && c.ActionIndex < sumMeta.SelectableCards.Count)
				{
					DuelClientPacketTracker.SumCardMeta sm = sumMeta.SelectableCards[c.ActionIndex];
					sumVal1 = sm.Val1;
					sumVal2 = sm.Val2;
					if (string.IsNullOrEmpty(resolvedZone)) resolvedZone = sm.ZoneText;
				}
				if (counterMeta is not null && c.ActionIndex >= 0 && c.ActionIndex < counterMeta.Cards.Count)
				{
					DuelClientPacketTracker.CounterCardMeta cm = counterMeta.Cards[c.ActionIndex];
					maxCounters = cm.MaxCounters;
					if (string.IsNullOrEmpty(resolvedZone)) resolvedZone = cm.ZoneText;
				}

				string resolvedName = !string.IsNullOrEmpty(c.CardName) ? c.CardName : (nc?.Name ?? "");
				int effDesc = c.EffectDescription ?? 0;
				bool multiEffectSameCard = chainCodeCounts is not null
					&& c.CardCode is > 0 and int codeVal
					&& chainCodeCounts.TryGetValue(codeVal, out int cnt)
					&& cnt > 1;
				string cleanShortEffect = SanitizeChoiceEffectTag(ptypeLower, effDesc, c.EffectText, resolvedName, nc?.Description, multiEffectSameCard);
				string cleanEffectText = SanitizeEffectDetailText(effDesc, c.EffectText, resolvedName, nc?.Description);

				choices.Add(new Dictionary<string, object?>
				{
					["action_index"] = c.ActionIndex,
					["kind"] = c.Kind,
					["label"] = localizedLabel,
					["card_code"] = c.CardCode ?? 0,
					["card_name"] = resolvedName,
					["zone"] = resolvedZone,
					["effect_description"] = effDesc,
					["attack"] = c.Attack ?? (nc is not null && (nc.Type & 0x1) != 0 ? nc.Attack : -1),
					["defense"] = c.Defense ?? (nc is not null && (nc.Type & 0x1) != 0 ? nc.Defense : -1),
					["level"] = nc is not null ? (nc.Level & 0xFF) : 0,
					["type"] = nc?.Type ?? 0,
					["attribute"] = nc?.Attribute ?? 0,
					["short_effect"] = cleanShortEffect,
					["effect_text"] = cleanEffectText,
					["art_path"] = artPath ?? "",
					["sum_val1"] = sumVal1,
					["sum_val2"] = sumVal2,
					["max_counters"] = maxCounters,
				});
			}
		}

		string rpsRecap = "";
		if (ptypeLower == "rock_paper_scissors" &&
			string.Equals(duel.RpsState.LastOutcome, "draw", StringComparison.Ordinal))
		{
			rpsRecap = $"第 {Volatile.Read(ref duel.RpsState.Round)} 轮平局：{duel.RpsState.LastReason} — 请再次出招！";
		}
		else if (ptypeLower == "select_turn_order" &&
			string.Equals(duel.RpsState.LastOutcome, "win", StringComparison.Ordinal))
		{
			rpsRecap = $"猜拳获胜：{duel.RpsState.LastReason}";
		}

		int effectiveMin = sortMeta is not null && sortMeta.Cards.Count > 0 ? sortMeta.Cards.Count : prompt.MinSelect;
		int effectiveMax = sortMeta is not null && sortMeta.Cards.Count > 0 ? sortMeta.Cards.Count : prompt.MaxSelect;

		var payload = new Dictionary<string, object?>
		{
			["prompt_id"] = (int)prompt.PromptId,
			["prompt_type"] = prompt.PromptType ?? "",
			["hint_text"] = SanitizePlayerHint(prompt.PromptType ?? "", prompt.HintText),
			["rps_recap"] = rpsRecap,
			["can_cancel"] = prompt.CanCancel,
			["min_select"] = effectiveMin,
			["max_select"] = effectiveMax,
			["supports_multi_select"] = prompt.SupportsMultiSelect || (sortMeta is not null && sortMeta.Cards.Count > 0),
			["supports_card_search"] = ptypeLower is "announce_card" or "announce_card_filter",
			["submit_field"] = prompt.SubmitField,
			["after_seq_id"] = Volatile.Read(ref _presentationSeq),
			["choices"] = choices,
		};

		if (sumMeta is not null)
		{
			var mustList = new List<object?>(sumMeta.MustCards.Count);
			foreach (DuelClientPacketTracker.SumCardMeta mc in sumMeta.MustCards)
			{
				NamedCard? mnc = null;
				if (mc.Code > 0) _namedCards.TryGetCard(mc.Code, out mnc);
				mustList.Add(new Dictionary<string, object?>
				{
					["code"] = mc.Code,
					["name"] = mnc?.Name ?? $"#{mc.Code}",
					["zone"] = mc.ZoneText,
					["val1"] = mc.Val1,
					["val2"] = mc.Val2,
					["art_path"] = mc.Code > 0 ? (_mount.ResolveCardArtPath(mc.Code, mnc?.Alias ?? 0) ?? "") : "",
				});
			}
			payload["sum_meta"] = new Dictionary<string, object?>
			{
				["exact"] = sumMeta.Exact,
				["target_sum"] = sumMeta.TargetSum,
				["min_select"] = prompt.MinSelect,
				["max_select"] = prompt.MaxSelect,
				["must_cards"] = mustList,
			};
		}

		if (counterMeta is not null)
		{
			payload["counter_meta"] = new Dictionary<string, object?>
			{
				["counter_type"] = counterMeta.CounterType,
				["required_quantity"] = counterMeta.RequiredQuantity,
			};
		}

		if (sortMeta is not null)
		{
			payload["sort_meta"] = new Dictionary<string, object?>
			{
				["is_chain_sort"] = sortMeta.IsChainSort,
				["card_count"] = sortMeta.Cards.Count,
			};
		}

		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPrompt, (int)prompt.PromptId, prompt.PromptType ?? "", payload));
	}

	public static string SanitizePlayerHint(string promptType, string? rawHint)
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

		// 3. 参照 Master Duel / YGOPro2：精简 select_chain 冗余连锁上下文，严禁把上一环卡片全文和 @MonsterZone 塞进提示栏
		if (promptType.Equals("select_chain", StringComparison.OrdinalIgnoreCase))
		{
			var chainMatch = System.Text.RegularExpressions.Regex.Match(
				s,
				@"上一环\s*Chain\s*(\d+)\s*为\s*(我方|对方)\s*发动\s*「([^」]+)」");
			if (chainMatch.Success)
			{
				string prevChain = chainMatch.Groups[1].Value;
				string side = chainMatch.Groups[2].Value;
				string cardName = chainMatch.Groups[3].Value.Trim();
				return $"响应 Chain {prevChain} {side}「{cardName}」发动 · 是否连锁？";
			}

			int evIdx = s.IndexOf("最近场面事件：", StringComparison.Ordinal);
			if (evIdx >= 0)
			{
				string evBody = s[(evIdx + "最近场面事件：".Length)..].TrimEnd('）', ')', '。', ' ');
				evBody = System.Text.RegularExpressions.Regex.Replace(evBody, @"\s*\[[^\]]*\]", "").Trim();
				evBody = LocalizeRawZoneTokens(evBody);
				evBody = LocalizePhaseTokens(evBody);
				return string.IsNullOrWhiteSpace(evBody) ? "可发动连锁效果 · 是否连锁？" : $"可发动连锁效果 · {evBody}";
			}
			if (s.StartsWith("自由时点", StringComparison.Ordinal) || s.StartsWith("连锁响应询问", StringComparison.Ordinal))
				return "可发动连锁效果 · 是否连锁？";
		}

		// 4. 将原始英文区域与阶段标识翻译为玩家自然中文
		s = LocalizeRawZoneTokens(s);
		s = LocalizePhaseTokens(s);

		// 5. 修复重复问号与冗余后缀
		s = s.Replace("：是否在该时点发动诱发效果？？", "？")
			.Replace("：是否在该时点发动诱发效果？", "？")
			.Replace("？？", "？")
			.Replace("??", "？");

		return string.IsNullOrWhiteSpace(s) ? "请选择操作" : s;
	}

	private static string LocalizeRawZoneTokens(string s)
	{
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

		// 清理裸 @MonsterZone / @SpellZone 等无索引区域标记
		s = s.Replace("@MonsterZone", "（怪兽区）")
			.Replace("@SpellZone", "（魔陷区）")
			.Replace("@Hand", "（手牌）")
			.Replace("@Grave", "（墓地）")
			.Replace("@Removed", "（除外区）")
			.Replace("@Extra", "（额外卡组）")
			.Replace("@Deck", "（卡组）");
		return s;
	}

	private static string LocalizePhaseTokens(string s) =>
		s.Replace("进入阶段：Draw", "进入抽卡阶段")
			.Replace("进入阶段：Standby", "进入准备阶段")
			.Replace("进入阶段：Main1", "进入主要阶段1")
			.Replace("进入阶段：BattleStart", "进入战斗阶段")
			.Replace("进入阶段：Battle", "进入战斗阶段")
			.Replace("进入阶段：Main2", "进入主要阶段2")
			.Replace("进入阶段：End", "进入结束阶段");

	/// <summary>
	/// 参照 Master Duel / YGOPro2：仅在存在明确的卡片脚本效果标签（<c>str1..str16</c> 或同卡多效果区分）时返回短标签，
	/// 绝不把卡面全文截断后重复贴在候选卡格或弹窗里（完整卡文统一在左侧卡详面板浏览）。
	/// </summary>
	public static string SanitizeChoiceEffectTag(
		string promptType,
		int effectDescription,
		string? rawEffectText,
		string? cardName,
		string? cardDesc,
		bool multiEffectSameCard = false)
	{
		if (!promptType.Equals("select_chain", StringComparison.OrdinalIgnoreCase) &&
			!promptType.Equals("select_effect_yn", StringComparison.OrdinalIgnoreCase) &&
			!promptType.Equals("select_effectyn", StringComparison.OrdinalIgnoreCase))
			return "";

		if (effectDescription <= 0 || string.IsNullOrWhiteSpace(rawEffectText))
			return "";

		string cleaned = ExtractDistinctEffectLabel(rawEffectText, cardName, cardDesc, out string? fallbackIndexTag);
		if (!string.IsNullOrEmpty(cleaned))
		{
			cleaned = cleaned.Replace("\r", "").Replace("\n", " ").Trim();
			return cleaned.Length > 26 ? cleaned[..26] + "…" : cleaned;
		}

		// 若 cards.cdb 无自定义 str1..str16 文本，仅在同一张卡有多个可发动效果时展示「效果 #1 / #2」以供区分
		return multiEffectSameCard && !string.IsNullOrEmpty(fallbackIndexTag) ? fallbackIndexTag : "";
	}

	/// <summary>
	/// 为 <c>select_effect_yn</c> 清洗明确脚本效果文本；若仅为卡文全文回退，返回空串由面板直接展示干净卡文，避免重复。
	/// </summary>
	public static string SanitizeEffectDetailText(int effectDescription, string? rawEffectText, string? cardName, string? cardDesc)
	{
		if (effectDescription <= 0 || string.IsNullOrWhiteSpace(rawEffectText))
			return "";

		string cleaned = ExtractDistinctEffectLabel(rawEffectText, cardName, cardDesc, out _);
		return cleaned;
	}

	private static string ExtractDistinctEffectLabel(string rawEffectText, string? cardName, string? cardDesc, out string? fallbackIndexTag)
	{
		fallbackIndexTag = null;
		string txt = rawEffectText.Trim();
		if (string.IsNullOrEmpty(txt))
			return "";

		// 1. 识别 AgentDuelSession 的无 str 文本回退格式：「卡名」效果#1（卡文前80字...）
		var fallbackMatch = System.Text.RegularExpressions.Regex.Match(txt, @"^「[^」]+」\s*效果\s*#\s*(\d+)\s*[（(]");
		if (fallbackMatch.Success)
		{
			fallbackIndexTag = $"效果 #{fallbackMatch.Groups[1].Value}";
			return "";
		}

		// 2. 剥离与卡名重复的「卡名」：前缀
		if (!string.IsNullOrWhiteSpace(cardName))
		{
			string fullPrefix = $"「{cardName}」：";
			string halfPrefix = $"「{cardName}」:";
			if (txt.StartsWith(fullPrefix, StringComparison.Ordinal))
				txt = txt[fullPrefix.Length..].Trim();
			else if (txt.StartsWith(halfPrefix, StringComparison.Ordinal))
				txt = txt[halfPrefix.Length..].Trim();
		}

		// 3. 若本身就是卡面全文（或其截断前缀），视为重复内容返回空串
		if (!string.IsNullOrWhiteSpace(cardDesc))
		{
			string normDesc = cardDesc.Replace("\r", "").Replace("\n", "").Trim();
			string normTxt = txt.Replace("\r", "").Replace("\n", "").Trim().TrimEnd('.', '…');
			if (normTxt.Length >= 12 && normDesc.StartsWith(normTxt, StringComparison.Ordinal))
				return "";
		}

		return txt;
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

	private void HandleClientTransportPacket(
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
				EnqueuePresentation("duel_step", evPayload);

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
				bool isDamageSub = phaseLabel is "BattleStep" or "Damage" or "DamageCal";
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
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
