using System.Collections.Concurrent;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public async Task<bool> SubmitPromptResponseAsync(
		long promptId,
		int? actionIndex,
		IReadOnlyList<int>? multiIndices = null,
		CancellationToken ct = default,
		string? expectedSessionId = null)
	{
		ActiveDuelInstance? duel = Volatile.Read(ref _activeDuel);
		if (duel is null || promptId <= 0) return false;
		if (expectedSessionId is not null && expectedSessionId != duel.Session.SessionId)
		{
			duel.Progress.StaleAction();
			return false;
		}

		AgentPendingPrompt? pending = duel.Session.GetPendingPrompt();
		if (pending is null || pending.PromptId != promptId)
		{
			duel.Progress.StaleAction();
			return false;
		}
		ct.ThrowIfCancellationRequested();
		if (pending.PromptType is "sort_card" or "sort_chain")
		{
			if (multiIndices is not null)
			{
				multiIndices = DuelSortResponse.ToRanks(multiIndices, pending.MaxSelect);
				if (multiIndices is null)
					return RejectCurrentPrompt(duel, promptId, _eraContent.UiText("duel.prompt.invalid_order"));
			}
			else if (actionIndex != 0)
				return RejectCurrentPrompt(duel, promptId, _eraContent.UiText("duel.prompt.invalid_order"));
		}

		Task<AgentActionResult>? submission = pending.PromptType == "select_counter"
			? duel.LocalPlayer?.TrySubmitCounters(duel.Session, pending, duel.PacketTracker.GetLatestSelectCounter(),
				actionIndex, multiIndices, ct)
			: duel.Session.SubmitActionAsync(actionIndex, multiIndices, expectedPromptId: promptId,
				detail: AgentObservationDetail.Standard, waitSettleMs: 60, cancellationToken: ct);
		if (submission is null)
			return RejectCurrentPrompt(duel, promptId, _eraContent.UiText("duel.prompt.invalid_counters"));
		AgentActionResult res = await submission.ConfigureAwait(false);

		if (duel != Volatile.Read(ref _activeDuel)) return false;
		if (!res.Success)
			return RejectCurrentPrompt(duel, promptId, res.Message, res.StopReason ?? "");

		duel.WakeMonitor();
		return true;
	}

	private bool RejectCurrentPrompt(ActiveDuelInstance duel, long promptId, string message, string reason = "")
	{
		// 过期操作不能重置下一次询问。只由 monitor 线程重发，且重试必须交回玩家。
		if (duel != Volatile.Read(ref _activeDuel) || duel.Session.GetPendingPrompt()?.PromptId != promptId)
			return false;
		if (reason == "engine_retry")
		{
			// 协议重试由 monitor 按收包计数处理，避免和异步提交的返回值重复派发。
			duel.WakeMonitor();
			return false;
		}
		EnqueueSystem("duel_action_rejected", new Dictionary<string, object?>
		{
			["session_id"] = duel.Session.SessionId,
			["prompt_id"] = promptId,
			["message"] = message,
			["stop_reason"] = reason,
		});
		Interlocked.Exchange(ref duel.RetryPromptId, promptId);
		duel.WakeMonitor();
		return false;
	}

	public async Task<bool> AutoStepCurrentPromptAsync(CancellationToken ct = default,
		long? expectedPromptId = null, string? expectedSessionId = null)
	{
		ActiveDuelInstance? duel = Volatile.Read(ref _activeDuel);
		if (duel is null) return false;
		if (expectedSessionId is not null && expectedSessionId != duel.Session.SessionId)
		{
			duel.Progress.StaleAction();
			return false;
		}

		AgentPendingPrompt? prompt = duel.Session.GetPendingPrompt();
		if (prompt is null || (expectedPromptId.HasValue && expectedPromptId != prompt.PromptId))
		{
			if (expectedPromptId.HasValue) duel.Progress.StaleAction();
			return false;
		}
		string session = duel.Session.SessionId;
		if ((prompt.SupportsMultiSelect && prompt.PromptType is not ("sort_card" or "sort_chain")) ||
			prompt.PromptType == "select_tribute")
		{
			int[]? picks = DuelAutoSelection.Pick(prompt, duel.PacketTracker.GetTributeWeights(), duel.PacketTracker.GetLatestSelectSum());
			if (picks is null)
				return RejectCurrentPrompt(duel, prompt.PromptId, _eraContent.UiText("duel.prompt.choose_manually"));
			return await SubmitPromptResponseAsync(prompt.PromptId, null, picks, ct, session).ConfigureAwait(false);
		}
		if (prompt.Choices.Count == 0)
			return RejectCurrentPrompt(duel, prompt.PromptId, _eraContent.UiText("duel.prompt.choose_manually"));

		// 单选启发式：优先召唤/特殊召唤/发动/攻击，其次进战阶/进结束阶段
		AgentLegalActionChoice chosen = prompt.Choices
			.OrderBy(static c => c.Kind switch
			{
				"spsummon" or "finish" => 0,
				"summon" => 1,
				"activate" or "chain_activate" or "yes" => 2,
				"attack" => 3,
				"set_monster" => 4,
				"set_spell" => 5,
				"to_battle_phase" => 6,
				"to_m2" => 7,
				"to_end_phase" => 8,
				"pass_chain" or "no" or "cancel" => 9,
				_ => 5,
			})
			.First();

		return await SubmitPromptResponseAsync(prompt.PromptId, chosen.ActionIndex, null, ct, session).ConfigureAwait(false);
	}

	public void SetChainMode(string mode)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return;

		string norm = (mode ?? "auto").Trim().ToLowerInvariant() switch
		{
			"off" => "off",
			"on" => "on",
			_ => "auto",
		};
		duel.ChainMode = norm;
		ApplyChainModeToSession(duel.Session, norm);
		duel.WakeMonitor();
		EnqueueSystem("chain_mode_changed", new Dictionary<string, object?> { ["mode"] = norm });
	}

	public void AckPresentationSeq(int seqId) => Volatile.Read(ref _activeDuel)?.Progress.Acknowledge(seqId);

	public int LastAckPresentationSeq => Volatile.Read(ref _activeDuel)?.Progress.LastAck ?? 0;

	public DuelProgress? GetDuelProgress() => Volatile.Read(ref _activeDuel)?.Progress.Snapshot();

	/// <summary>
	/// 供 <c>MSG_ANNOUNCE_CARD</c> 全卡库搜索框实时检索符合本次 OCG opcode 过滤条件的合法卡。
	/// 选中后前端可直接把 <c>card_code (&gt; 1000)</c> 提交至 <c>SubmitPromptResponseAsync</c>，精准对接上游 <c>AgentDuelSession</c>。
	/// </summary>
	public List<object?> SearchAnnounceableCards(string? query, int limit = 48)
	{
		IReadOnlyList<int> opcodes = _activeDuel?.PacketTracker.GetLatestAnnounceCard()?.Opcodes ?? [];
		string q = (query ?? "").Trim();
		bool hasQuery = !string.IsNullOrEmpty(q);
		int queryId = 0;
		bool isExactId = hasQuery && int.TryParse(q, out queryId) && queryId > 0;
		int cap = Math.Clamp(limit, 1, 100);

		var results = new List<object?>(Math.Min(cap, 48));
		foreach (NamedCard card in _namedCards.GetAllCards())
		{
			if (card.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Token) || NamedCard.IsAltartAlias(card.Id, card.Alias))
				continue;
			if (!DuelClientPacketTracker.MatchesAnnounceOpcodes(card, opcodes))
				continue;
			if (hasQuery)
			{
				bool match = (isExactId && card.Id == queryId)
					|| card.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
					|| card.Id.ToString().Contains(q, StringComparison.Ordinal);
				if (!match)
					continue;
			}

			string? artPath = _mount.ResolveCardArtPath(card.Id, card.Alias);
			results.Add(new Dictionary<string, object?>
			{
				["action_index"] = card.Id, // > 1000: AgentDuelSession.ParseAnnounceCardLocked 直接按卡密提交！
				["kind"] = "announce_card",
				["label"] = card.Name,
				["card_code"] = card.Id,
				["card_name"] = card.Name,
				["zone"] = "",
				["attack"] = (card.Type & 0x1) != 0 ? card.Attack : -1,
				["defense"] = (card.Type & 0x1) != 0 ? card.Defense : -1,
				["level"] = card.Level & 0xFF,
				["type"] = card.Type,
				["attribute"] = card.Attribute,
				["art_path"] = artPath ?? "",
				["effect_text"] = card.Description,
				["short_effect"] = $"#{card.Id}",
			});

			if (results.Count >= cap)
				break;
		}
		return results;
	}

	public void Surrender()
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return;

		_cutinEngine.SkipVn();
		duel.Session.Surrender();
		duel.WakeMonitor();
	}
}
