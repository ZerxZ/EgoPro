using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private void EmitPromptEvent(ActiveDuelInstance duel, AgentPendingPrompt prompt, bool forceReemit)
	{
		if (!forceReemit && duel.LastEmittedPromptId == prompt.PromptId)
			return;

		duel.LastEmittedPromptId = prompt.PromptId;

		string ptypeLower = (prompt.PromptType ?? "").Trim().ToLowerInvariant();
		DuelClientPacketTracker.SelectSumMeta? sumMeta = ptypeLower == "select_sum" ? duel.PacketTracker.GetLatestSelectSum() : null;
		DuelClientPacketTracker.SortCardMeta? sortMeta = ptypeLower is "sort_card" or "sort_chain" ? duel.PacketTracker.GetLatestSortCard() : null;
		DuelClientPacketTracker.SelectCounterMeta? counterMeta = ptypeLower == "select_counter" ? duel.PacketTracker.GetLatestSelectCounter() : null;
		if (sortMeta?.IsChainSort == true) ptypeLower = "sort_chain";

		IReadOnlyList<int> weights = ptypeLower == "select_tribute" ? duel.PacketTracker.GetTributeWeights() : [];
		List<object?> choices = new(Math.Max(prompt.Choices.Count, sortMeta?.Cards.Count ?? 0));
		if (sortMeta is not null && sortMeta.Cards.Count > 0)
		{
			// 候选使用原下标。确认操作时再转成协议要求的名次数组。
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
					["is_opponent"] = sc.Side == "oppo",
					["effect_description"] = 0,
					["attack"] = snc is not null && (snc.Type & 0x1) != 0 ? snc.Attack : -1,
					["defense"] = snc is not null && (snc.Type & 0x1) != 0 ? snc.Defense : -1,
					["level"] = snc is not null ? (snc.Level & 0xFF) : 0,
					["type"] = snc?.Type ?? 0,
					["attribute"] = snc?.Attribute ?? 0,
					["short_effect"] = _eraContent.FormatText("duel.prompt.sort_position", ("position", sc.Index + 1)),
					["effect_text"] = snc?.Description ?? "",
					["art_path"] = sArt ?? "",
				});
			}
			// 附带默认保序快捷按钮（单选 actionIndex=0 -> 上游发送 -1 保持原序）
			choices.Add(new Dictionary<string, object?>
			{
				["action_index"] = 0,
				["kind"] = "sort_keep_default",
				["label"] = _eraContent.UiText("duel.sort.default"),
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

				var display = Presentation.DuelChoicePresentation.Parse(c.Kind, localizedLabel, resolvedZone, ptypeLower == "select_option");
				choices.Add(new Dictionary<string, object?>
				{
					["action_index"] = c.ActionIndex,
					["kind"] = c.Kind,
					["label"] = counterMeta is not null && resolvedName.Length != 0 ? resolvedName : display.Label,
					["finish"] = display.Finish,
					["position"] = display.Position,
					["is_opponent"] = counterMeta is not null && (uint)ci < counterMeta.Cards.Count
						? counterMeta.Cards[ci].Side == "oppo" : display.IsOpponent,
					["tribute_weight"] = (uint)c.ActionIndex < (uint)weights.Count ? weights[c.ActionIndex] : 1,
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
			rpsRecap = _eraContent.FormatText("duel.prompt.rps_draw",
				("round", Volatile.Read(ref duel.RpsState.Round)), ("reason", duel.RpsState.LastReason));
		}
		else if (ptypeLower == "select_turn_order" &&
			string.Equals(duel.RpsState.LastOutcome, "win", StringComparison.Ordinal))
		{
			rpsRecap = _eraContent.FormatText("duel.prompt.rps_win", ("reason", duel.RpsState.LastReason));
		}

		int? exactCount = sortMeta is { Cards.Count: > 0 } ? sortMeta.Cards.Count : counterMeta?.RequiredQuantity;
		string hint = ptypeLower switch
		{
			"sort_chain" => _eraContent.UiText("duel.decision.sort_chain"),
			"sort_card" => _eraContent.UiText("duel.decision.sort_card"),
			"select_counter" when counterMeta is not null =>
				_eraContent.FormatText("duel.prompt.allocate_counters", ("quantity", counterMeta.RequiredQuantity)),
			_ => SanitizePlayerHint(ptypeLower, prompt.HintText),
		};

		var payload = new Dictionary<string, object?>
		{
			["prompt_id"] = (int)prompt.PromptId,
			["session_id"] = duel.Session.SessionId,
			["manual_retry"] = duel.ManualPromptId == prompt.PromptId,
			["prompt_type"] = ptypeLower,
			["hint_text"] = hint,
			["rps_recap"] = rpsRecap,
			["can_cancel"] = prompt.CanCancel,
			["min_select"] = exactCount ?? prompt.MinSelect,
			["max_select"] = exactCount ?? prompt.MaxSelect,
			["supports_multi_select"] = prompt.SupportsMultiSelect || weights.Any(static w => w > 1) || exactCount.HasValue,
			["supports_card_search"] = ptypeLower is "announce_card" or "announce_card_filter",
			["submit_field"] = counterMeta is not null ? "cardIndices" : prompt.SubmitField,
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

		lock (_presentationGate)
		{
			payload["after_seq_id"] = duel.Progress.ExposePrompt(prompt.PromptId);
			_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPrompt, (int)prompt.PromptId, ptypeLower, payload));
		}
	}
}
