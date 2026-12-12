using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private Dictionary<string, object?> BuildBoardSnapshotPayload(AgentObservation obs, ActiveDuelInstance duel)
	{
		bool isTag = obs.IsTag || duel.IsTag;
		int startLp = duel.StartLp;
		string partnerName = isTag
			? (obs.TagContext?.PartnerName
				?? obs.TeammateName
				?? (obs.LobbySlots.Count >= 2 && !string.IsNullOrWhiteSpace(obs.LobbySlots[1].PlayerName) ? obs.LobbySlots[1].PlayerName! : null)
				?? duel.PartnerName)
			: "";
		string opp1Name = isTag
			? (obs.TagContext?.EnemyNames is { Count: >= 1 } en1 && !string.IsNullOrWhiteSpace(en1[0])
				? en1[0]
				: (obs.LobbySlots.Count >= 3 && !string.IsNullOrWhiteSpace(obs.LobbySlots[2].PlayerName) ? obs.LobbySlots[2].PlayerName! : duel.OpponentName))
			: (obs.LobbySlots.Count >= 2 && !string.IsNullOrWhiteSpace(obs.LobbySlots[1].PlayerName) ? obs.LobbySlots[1].PlayerName! : duel.OpponentName);
		string opp2Name = isTag
			? (obs.TagContext?.EnemyNames is { Count: >= 2 } en2 && !string.IsNullOrWhiteSpace(en2[1])
				? en2[1]
				: (obs.LobbySlots.Count >= 4 && !string.IsNullOrWhiteSpace(obs.LobbySlots[3].PlayerName) ? obs.LobbySlots[3].PlayerName! : duel.Opponent2Name))
			: "";

		bool selfTurn = obs.CurrentTurnOwner == "self";
		int activeSeat = isTag ? duel.PacketTracker.GetTagSeat(obs.TurnCount, selfTurn) : (selfTurn ? 0 : 1);
		string turnRelation = activeSeat == 0 ? "self" : (isTag && activeSeat == 1 ? "teammate" : "enemy");
		string SeatName(int seat) =>
			seat >= 0 && seat < obs.LobbySlots.Count && !string.IsNullOrWhiteSpace(obs.LobbySlots[seat].PlayerName)
				? obs.LobbySlots[seat].PlayerName!
				: seat switch { 0 => duel.SeatZeroName, 1 when isTag => partnerName, 3 => opp2Name, _ => opp1Name };
		string activeActorName = SeatName(activeSeat);

		bool usePlayerDeckFallback = !isTag || obs.ActiveTagDeckIsMine;
		bool preDuelTagLpFix = isTag && obs.State is not (AgentSessionState.InDuel or AgentSessionState.DuelEnded);

		return new()
		{
			["state"] = obs.State.ToString(),
			["turn_count"] = obs.TurnCount,
			["phase"] = obs.CurrentPhase,
			["turn_owner"] = obs.CurrentTurnOwner,
			["is_tag"] = isTag,
			["start_lp"] = startLp,
			["seat_index"] = obs.SeatIndex,
			["partner_name"] = partnerName,
			["opponent_name"] = opp1Name,
			["opponent2_name"] = opp2Name,
			["active_tag_deck_is_mine"] = obs.ActiveTagDeckIsMine,
			["current_turn_relation"] = turnRelation,
			["current_active_seat"] = activeSeat,
			["active_actor_name"] = activeActorName,
			["next_turn_hint"] = obs.TagContext?.NextTurnHint ?? "",
			["next_turn_actor"] = isTag ? SeatName(duel.PacketTracker.GetTagSeat(obs.TurnCount + 1, !selfTurn)) : "",
			["remaining_time_seconds"] = obs.RemainingTimeSeconds ?? -1,
			["has_pending_action"] = obs.HasPendingAction,
			["duel_result"] = obs.DuelResult ?? "",
			["last_error"] = obs.LastError ?? "",
			["chain_mode"] = duel.ChainMode,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
			["player_name"] = duel.SeatZeroName,
			["player_gender"] = duel.SeatZeroGender.ToKey(),
			["player_gender_label"] = duel.SeatZeroGender.ToDisplayName(),
			["has_external_era_script"] = _cutinEngine.HasExternalScriptLoaded,
			["self"] = BuildFieldSideDict(obs.SelfSide, isSelf: true, usePlayerDeckFallback, preDuelTagLpFix, duel),
			["opponent"] = BuildFieldSideDict(obs.OpponentSide, isSelf: false, usePlayerDeckFallback: false, preDuelTagLpFix, duel),
			["chain"] = BuildChainSnapshotList(obs, duel),
			["links"] = duel.PacketTracker.GetLinksSnapshot().Select(static l => (object?)new Dictionary<string, object?>
			{
				["kind"] = l.Kind,
				["source_zone"] = l.SourceZone,
				["target_zone"] = l.TargetZone,
				["source_side"] = l.SourceSide,
				["target_side"] = l.TargetSide,
			}).ToList(),
			["new_events"] = (obs.NewEvents ?? []).Cast<object?>().ToList(),
			["recent_events"] = obs.RecentEvents.TakeLast(24).Cast<object?>().ToList(),
			["chats"] = (obs.RecentChats ?? []).TakeLast(8).Select(static ch => (object?)new Dictionary<string, object?>
			{
				["speaker"] = ch.SpeakerName,
				["relation"] = ch.SpeakerRelation,
				["text"] = ch.Text,
			}).ToList(),
		};
	}

	private Dictionary<string, object?> BuildFieldSideDict(AgentFieldSideView side, bool isSelf, bool usePlayerDeckFallback, bool preDuelTagLpFix, ActiveDuelInstance duel)
	{
		List<object?> knownExtra = (side.KnownExtraDeck ?? []).Select(cv => EnrichCardView(cv, isSelf, duel)).ToList();
		if (isSelf && usePlayerDeckFallback && knownExtra.Count == 0 && side.ExtraCount > 0 && duel.PlayerExtraDeckCodes.Count > 0)
		{
			knownExtra = BuildDeckCodesCardList(duel.PlayerExtraDeckCodes, "Extra");
		}

		List<object?> selfDeckRemaining = isSelf && usePlayerDeckFallback && duel.PlayerMainDeckCodes.Count > 0
			? BuildRemainingSelfMainDeckList(side, duel.PlayerMainDeckCodes, duel.PacketTracker.GetSelfOverlayCardCodes())
			: [];

		List<object?> oppExposed = [];
		if (!isSelf)
		{
			foreach (DuelClientPacketTracker.ExposedCardEntry exp in duel.PacketTracker.GetOpponentExposedSnapshot())
			{
				Dictionary<string, object?> cardDict = LookupCardStepDict(exp.Code);
				cardDict["source_note"] = exp.SourceNote;
				oppExposed.Add(cardDict);
			}
		}

		int effectiveLp = preDuelTagLpFix && side.LifePoints == 8000 ? duel.StartLp : side.LifePoints;

		return new()
		{
			["lp"] = effectiveLp,
			["deck_count"] = side.DeckCount,
			["hand_count"] = side.HandCount,
			["extra_count"] = side.ExtraCount,
			["faceup_extra_count"] = side.FaceUpExtraCount,
			["grave_count"] = side.GraveCount,
			["banished_count"] = side.BanishedCount,
			["hand"] = side.Hand.Select(cv => EnrichCardView(cv, isSelf, duel)).ToList(),
			["monsters"] = side.MonsterZone.Select(cv => EnrichCardView(cv, isSelf, duel)).ToList(),
			["spells"] = side.SpellZone.Select(cv => EnrichCardView(cv, isSelf, duel)).ToList(),
			["graveyard"] = (side.Graveyard ?? []).Select(cv => EnrichCardView(cv, isSelf, duel)).ToList(),
			["banished"] = (side.Banished ?? []).Select(cv => EnrichCardView(cv, isSelf, duel)).ToList(),
			["known_extra"] = knownExtra,
			["deck"] = selfDeckRemaining,
			["known_exposed"] = oppExposed,
		};
	}

	/// <summary>
	/// 计算我方主卡组剩余构成（按卡号排序，绝不暴露真实洗牌/抽卡顺序，严守战争迷雾公平规则；同时扣除场上超量素材卡）。
	/// </summary>
	private List<object?> BuildRemainingSelfMainDeckList(AgentFieldSideView selfSide, IReadOnlyList<int> submittedMain, IReadOnlyList<int> selfOverlayCodes)
	{
		var counts = new Dictionary<int, int>(64);
		foreach (int code in submittedMain)
		{
			if (code <= 0) continue;
			counts[code] = counts.TryGetValue(code, out int c) ? c + 1 : 1;
		}

		static void SubtractZone(Dictionary<int, int> map, IReadOnlyList<AgentCardView>? cards)
		{
			if (cards is null) return;
			foreach (AgentCardView cv in cards)
			{
				if (cv.Code > 0 && map.TryGetValue(cv.Code, out int c) && c > 0)
					map[cv.Code] = c - 1;
			}
		}

		SubtractZone(counts, selfSide.Hand);
		SubtractZone(counts, selfSide.MonsterZone);
		SubtractZone(counts, selfSide.SpellZone);
		SubtractZone(counts, selfSide.Graveyard);
		SubtractZone(counts, selfSide.Banished);
		foreach (int ovCode in selfOverlayCodes)
		{
			if (ovCode > 0 && counts.TryGetValue(ovCode, out int c) && c > 0)
				counts[ovCode] = c - 1;
		}

		var remaining = new List<int>(Math.Max(0, selfSide.DeckCount));
		foreach (KeyValuePair<int, int> kv in counts.OrderBy(static k => k.Key))
		{
			for (int i = 0; i < kv.Value; i++)
				remaining.Add(kv.Key);
		}

		return BuildDeckCodesCardList(remaining, "Deck");
	}

	private List<object?> BuildDeckCodesCardList(IReadOnlyList<int> codes, string location)
	{
		var result = new List<object?>(codes.Count);
		for (int i = 0; i < codes.Count; i++)
		{
			int code = codes[i];
			NamedCard? nc = null;
			if (code > 0)
				_namedCards.TryGetCard(code, out nc);

			int alias = nc?.Alias ?? 0;
			string? artPath = code > 0 ? _mount.ResolveCardArtPath(code, alias) : null;
			string? closeupPath = code > 0 ? _mount.ResolveCloseupPath(code, alias) : null;

			int ctype = nc?.Type ?? 0;
			bool isMonster = (ctype & 0x1) != 0;
			EraGender mGender = isMonster ? _monsterGenders.GetMonsterGender(code) : EraGender.Genderless;

			result.Add(new Dictionary<string, object?>
			{
				["index"] = i,
				["code"] = code,
				["name"] = nc?.Name ?? $"#{code}",
				["location"] = location,
				["sequence"] = i,
				["position"] = "FaceDown",
				["is_hidden"] = false,
				["attack"] = nc?.Attack ?? 0,
				["defense"] = nc?.Defense ?? 0,
				["base_attack"] = nc?.Attack ?? 0,
				["base_defense"] = nc?.Defense ?? 0,
				["level"] = nc is not null ? (nc.Level & 0xFF) : 0,
				["type"] = ctype,
				["attribute"] = nc?.Attribute ?? 0,
				["race"] = nc?.Race ?? 0,
				["link_marker"] = nc?.LinkMarker ?? 0,
				["l_scale"] = nc?.LScale ?? 0,
				["r_scale"] = nc?.RScale ?? 0,
				["overlay_count"] = 0,
				["gender"] = isMonster ? mGender.ToKey() : "",
				["gender_label"] = isMonster ? mGender.ToDisplayName() : "",
				["short_effect"] = "",
				["desc"] = nc?.Description ?? "",
				["art_path"] = artPath ?? "",
				["closeup_path"] = closeupPath ?? "",
			});
		}

		return result;
	}

	private object? EnrichCardView(AgentCardView cv, bool isSelf, ActiveDuelInstance duel)
	{
		NamedCard? nc = null;
		if (cv.Code > 0)
			_namedCards.TryGetCard(cv.Code, out nc);

		int effectiveSeq = cv.Location is "MonsterZone" or "SpellZone" ? cv.Index : cv.Sequence;
		string sidePrefix = isSelf ? "self" : "oppo";
		string fieldZoneKey = cv.Location switch
		{
			"MonsterZone" => ResolveMonsterZoneKey(sidePrefix, effectiveSeq),
			"SpellZone" => effectiveSeq == 5 ? $"{sidePrefix}:F" : $"{sidePrefix}:S{Math.Clamp(effectiveSeq + 1, 1, 5)}",
			_ => "",
		};
		DuelClientPacketTracker.ZoneRuntimeState? rt = !string.IsNullOrEmpty(fieldZoneKey)
			? duel.PacketTracker.GetZoneRuntimeState(fieldZoneKey)
			: null;

		int alias = nc?.Alias ?? 0;
		string? artPath = cv.Code > 0 ? _mount.ResolveCardArtPath(cv.Code, alias) : null;
		string? closeupPath = cv.Code > 0 ? _mount.ResolveCloseupPath(cv.Code, alias) : null;
		int baseType = nc?.Type ?? 0;
		int ctype = rt?.RuntimeType is > 0 ? rt.RuntimeType.Value : baseType;
		int attr = rt?.RuntimeAttribute is > 0 ? rt.RuntimeAttribute.Value : (nc?.Attribute ?? 0);
		int race = rt?.RuntimeRace is > 0 ? rt.RuntimeRace.Value : (nc?.Race ?? 0);
		int baseLevel = nc is not null ? (nc.Level & 0xFF) : 0;
		int curLevel = rt?.RuntimeLevel is > 0 ? rt.RuntimeLevel.Value : (cv.Level ?? baseLevel);
		int lScale = rt?.RuntimeLScale is > 0 ? rt.RuntimeLScale.Value : (nc?.LScale ?? 0);
		int rScale = rt?.RuntimeRScale is > 0 ? rt.RuntimeRScale.Value : (nc?.RScale ?? 0);
		int linkMarker = rt?.RuntimeLinkMarker is > 0 ? rt.RuntimeLinkMarker.Value : (nc?.LinkMarker ?? 0);
		bool isDisabled = rt?.IsDisabled ?? false;

		var countersList = new List<object?>();
		int counterTotal = 0;
		if (rt is not null && rt.Counters.Count > 0)
		{
			foreach (KeyValuePair<int, int> ckv in rt.Counters)
			{
				if (ckv.Value <= 0) continue;
				counterTotal += ckv.Value;
				countersList.Add(new Dictionary<string, object?>
				{
					["type"] = ckv.Key,
					["count"] = ckv.Value,
					["label"] = $"指示物(0x{ckv.Key:X}) ×{ckv.Value}",
				});
			}
		}

		var overlayCardsList = new List<object?>();
		if (rt is not null && rt.OverlayCodes.Count > 0)
		{
			foreach (int ovCode in rt.OverlayCodes)
			{
				if (ovCode <= 0) continue;
				overlayCardsList.Add(LookupCardStepDict(ovCode));
			}
		}

		bool isFieldSpell = (ctype & 0x80000) != 0;
		string? fieldArtPath = (cv.Code > 0 && isFieldSpell) ? _mount.ResolveFieldArtPath(cv.Code, alias) : null;
		bool isMonster = (ctype & 0x1) != 0;
		EraGender mGender = isMonster ? _monsterGenders.GetMonsterGender(cv.Code) : EraGender.Genderless;

		// 保留原卡卡号/卡图不变，同时提取场上与墓地/除外区经 EFFECT_CHANGE_CODE 变更后的「卡名视为」展示信息
		int runtimeAlias = rt?.RuntimeAlias ?? duel.PacketTracker.GetPileCardAlias(sidePrefix, cv.Location, effectiveSeq);
		int treatedAsCode = 0;
		string treatedAsName = "";
		if (!cv.IsHidden && cv.Code > 0 && runtimeAlias > 0 && runtimeAlias != cv.Code && !NamedCard.IsAltartAlias(cv.Code, runtimeAlias))
		{
			_namedCards.TryGetCard(runtimeAlias, out NamedCard? aliasNc);
			string resolvedAliasName = aliasNc?.Name ?? $"#{runtimeAlias}";
			string printedName = nc?.Name ?? cv.Name ?? "";
			if (!string.Equals(resolvedAliasName, printedName, StringComparison.Ordinal))
			{
				treatedAsCode = runtimeAlias;
				treatedAsName = resolvedAliasName;
			}
		}

		return new Dictionary<string, object?>
		{
			["index"] = cv.Index,
			["code"] = cv.Code,
			["name"] = nc?.Name ?? cv.Name ?? (cv.IsHidden ? "里侧表示" : $"#{cv.Code}"),
			["treated_as_code"] = treatedAsCode,
			["treated_as_name"] = treatedAsName,
			["location"] = cv.Location,
			["sequence"] = effectiveSeq,
			["position"] = cv.Position,
			["is_hidden"] = cv.IsHidden,
			["is_disabled"] = isDisabled,
			["attack"] = cv.Attack ?? nc?.Attack ?? 0,
			["defense"] = cv.Defense ?? nc?.Defense ?? 0,
			["base_attack"] = nc?.Attack ?? 0,
			["base_defense"] = nc?.Defense ?? 0,
			["level"] = curLevel,
			["base_level"] = baseLevel,
			["type"] = ctype,
			["attribute"] = attr,
			["race"] = race,
			["link_marker"] = linkMarker,
			["l_scale"] = lScale,
			["r_scale"] = rScale,
			["overlay_count"] = Math.Max(cv.OverlayCount, overlayCardsList.Count),
			["overlay_cards"] = overlayCardsList,
			["counter_total"] = counterTotal,
			["counters"] = countersList,
			["gender"] = isMonster ? mGender.ToKey() : "",
			["gender_label"] = isMonster ? mGender.ToDisplayName() : "",
			["short_effect"] = cv.ShortEffect ?? "",
			["desc"] = nc?.Description ?? cv.ShortEffect ?? "",
			["art_path"] = artPath ?? "",
			["closeup_path"] = closeupPath ?? "",
			["field_art_path"] = fieldArtPath ?? "",
		};
	}

	private Dictionary<string, object?> BuildCardMetadataDict(NamedCard card)
	{
		bool isMonster = (card.Type & 0x1) != 0;
		EraGender mGender = isMonster ? _monsterGenders.GetMonsterGender(card.Id) : EraGender.Genderless;
		IReadOnlyList<string> setNames = _setcodes.ResolveSetcodeNames(card.Setcode);
		return new()
		{
			["code"] = card.Id,
			["alias"] = card.Alias,
			["ot"] = card.Ot,
			["is_extra"] = card.IsExtraCard(),
			["found"] = true,
			["name"] = card.Name,
			["desc"] = card.Description,
			["type"] = card.Type,
			["attribute"] = card.Attribute,
			["race"] = card.Race,
			["level"] = card.Level & 0xFF,
			["l_scale"] = card.LScale,
			["r_scale"] = card.RScale,
			["link_marker"] = card.LinkMarker,
			["attack"] = card.Attack,
			["defense"] = card.Defense,
			["setcode_names"] = setNames.Cast<object?>().ToList(),
			["gender"] = isMonster ? mGender.ToKey() : "",
			["gender_label"] = isMonster ? mGender.ToDisplayName() : "",
			["art_path"] = _mount.ResolveCardArtPath(card.Id, card.Alias) ?? "",
			["closeup_path"] = _mount.ResolveCloseupPath(card.Id, card.Alias) ?? "",
		};
	}

	private Dictionary<string, object?> LookupCardStepDict(int code)
	{
		if (code > 0 && _namedCards.TryGetCard(code, out NamedCard? card))
			return BuildCardMetadataDict(card);

		return new Dictionary<string, object?>
		{
			["code"] = code,
			["found"] = false,
			["name"] = code > 0 ? $"Card #{code}" : "神秘卡片",
			["desc"] = "",
			["type"] = 0,
			["attribute"] = 0,
			["level"] = 0,
			["attack"] = 0,
			["defense"] = 0,
			["art_path"] = "",
			["closeup_path"] = "",
		};
	}

	private List<object?> BuildChainSnapshotList(AgentObservation obs, ActiveDuelInstance duel)
	{
		IReadOnlyList<DuelClientPacketTracker.TrackedChainLink> tracked = duel.PacketTracker.GetChainSnapshot();
		if (tracked.Count > 0)
		{
			var list = new List<object?>(tracked.Count);
			foreach (DuelClientPacketTracker.TrackedChainLink t in tracked)
			{
				if (t.Solved) continue;
				NamedCard? cnc = null;
				if (t.CardCode > 0) _namedCards.TryGetCard(t.CardCode, out cnc);
				string? cArt = t.CardCode > 0 ? _mount.ResolveCardArtPath(t.CardCode, cnc?.Alias ?? 0) : null;
				string effText = ResolveEffectHintText(t.CardCode, t.EffectDescription);
				list.Add(new Dictionary<string, object?>
				{
					["chain_index"] = t.ChainIndex,
					["side"] = t.Side,
					["card_code"] = t.CardCode,
					["card_name"] = cnc?.Name ?? $"#{t.CardCode}",
					["location"] = DuelClientPacketTracker.FormatZoneText(t.Side, t.Location, t.Sequence),
					["zone_key"] = t.ZoneKey,
					["sequence"] = t.Sequence,
					["negated"] = t.Negated,
					["effect_text"] = effText,
					["type"] = cnc?.Type ?? 0,
					["attribute"] = cnc?.Attribute ?? 0,
					["art_path"] = cArt ?? "",
				});
			}
			return list;
		}

		return obs.CurrentChain.Select(c =>
		{
			NamedCard? cnc = null;
			if (c.CardCode > 0) _namedCards.TryGetCard(c.CardCode, out cnc);
			string? cArt = c.CardCode > 0 ? _mount.ResolveCardArtPath(c.CardCode, cnc?.Alias ?? 0) : null;
			return (object?)new Dictionary<string, object?>
			{
				["chain_index"] = c.ChainIndex,
				["side"] = c.Side,
				["card_code"] = c.CardCode,
				["card_name"] = !string.IsNullOrEmpty(c.CardName) ? c.CardName : (cnc?.Name ?? ""),
				["location"] = c.Location,
				["zone_key"] = "",
				["sequence"] = -1,
				["negated"] = false,
				["effect_text"] = c.EffectText ?? "",
				["type"] = cnc?.Type ?? 0,
				["attribute"] = cnc?.Attribute ?? 0,
				["art_path"] = cArt ?? "",
			};
		}).ToList();
	}

	private static string BuildQuickStateSignature(AgentObservation obs, ActiveDuelInstance duel)
	{
		static string ZoneSig(IReadOnlyList<AgentCardView> cards) =>
			cards.Count == 0
				? "-"
				: string.Join(',', cards.Select(static c => $"{c.Index}:{c.Code}:{c.Position}:{c.Attack ?? -1}:{c.Defense ?? -1}:{c.OverlayCount}"));

		IReadOnlyList<DuelClientPacketTracker.TrackedChainLink> trackedChain = duel.PacketTracker.GetChainSnapshot();
		int activeChainCnt = trackedChain.Count > 0 ? trackedChain.Count(static x => !x.Solved) : obs.CurrentChain.Count;
		int linkCnt = duel.PacketTracker.GetLinksSnapshot().Count;
		int zoneVer = duel.PacketTracker.GetZoneStateVersion();

		return $"{obs.State}|{obs.TurnCount}|{obs.CurrentPhase}|{obs.CurrentTurnOwner}|" +
			   $"{obs.SelfSide.LifePoints}:{obs.SelfSide.HandCount}:M[{ZoneSig(obs.SelfSide.MonsterZone)}]:S[{ZoneSig(obs.SelfSide.SpellZone)}]:{obs.SelfSide.GraveCount}:{obs.SelfSide.BanishedCount}|" +
			   $"{obs.OpponentSide.LifePoints}:{obs.OpponentSide.HandCount}:M[{ZoneSig(obs.OpponentSide.MonsterZone)}]:S[{ZoneSig(obs.OpponentSide.SpellZone)}]:{obs.OpponentSide.GraveCount}:{obs.OpponentSide.BanishedCount}|" +
			   $"C{activeChainCnt}:L{linkCnt}:Z{zoneVer}|P{obs.PendingPrompt?.PromptId ?? -1}|T{obs.RemainingTimeSeconds ?? -1}|TAG{(obs.IsTag ? 1 : 0)}:{(obs.ActiveTagDeckIsMine ? 1 : 0)}:{obs.TagContext?.CurrentActiveSeatIndex ?? -1}";
	}

	private static void ApplyChainModeToSession(AgentDuelSession session, string? chainMode)
	{
		// 实际 OFF/AUTO(spcount)/ON 完整判定已在 Monitor 中按 MDPro3 规则执行；这里仅控制同阶段重复 echo 抑制：
		// ON 模式绝不吞掉同阶段任意时点，AUTO/OFF 模式也不受限于固定 silenceChainPrompts 次数上限。
		switch ((chainMode ?? "auto").Trim().ToLowerInvariant())
		{
			case "on":
				session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false, silenceChainPrompts: 0);
				break;
			default:
				session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false, silenceChainPrompts: 0);
				break;
		}
	}

	private static string GuessExecutorHint(string? deckId, string? ydkName)
	{
		if (!string.IsNullOrWhiteSpace(deckId))
		{
			int colon = deckId.IndexOf(':');
			string raw = colon >= 0 ? deckId[(colon + 1)..] : deckId;
			if (!string.IsNullOrWhiteSpace(raw) && !raw.StartsWith("starlight", StringComparison.OrdinalIgnoreCase) && !raw.StartsWith("vanguard", StringComparison.OrdinalIgnoreCase))
				return raw;
		}

		return !string.IsNullOrWhiteSpace(ydkName) && ydkName.StartsWith("AI_", StringComparison.OrdinalIgnoreCase)
			? ydkName
			: "Lucky";
	}

	private static string ResolveMonsterZoneKey(string side, int seq)
	{
		if (seq is >= 0 and <= 4) return $"{side}:M{seq + 1}";
		if (side == "self") return seq == 5 ? "shared:EMZ_L" : "shared:EMZ_R";
		return seq == 5 ? "shared:EMZ_R" : "shared:EMZ_L";
	}

	private static string ResolveLocationZoneKey(string side, int location, int seq)
	{
		int loc = location & 0x7F;
		return loc switch
		{
			0x04 => ResolveMonsterZoneKey(side, seq),
			0x08 => seq == 5 ? $"{side}:F" : $"{side}:S{Math.Clamp(seq + 1, 1, 5)}",
			0x10 => $"{side}:GY",
			0x20 => $"{side}:BAN",
			0x40 => $"{side}:EX",
			0x01 => $"{side}:DECK",
			_ => "",
		};
	}

	private static string DecodePhaseMask(int phase) => phase switch
	{
		0x01 => "Draw",
		0x02 => "Standby",
		0x04 => "Main1",
		0x08 => "Battle",
		0x10 => "BattleStep",
		0x20 => "Damage",
		0x40 => "DamageCal",
		0x80 => "Battle",
		0x100 => "Main2",
		0x200 => "End",
		_ => $"Phase({phase})",
	};
}
