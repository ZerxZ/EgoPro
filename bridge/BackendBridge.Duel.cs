using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public Godot.Collections.Dictionary get_card_detail(int code)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.GetCardDetail(code));
	}

	public void start_duel(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;

		string playerName = ReadString(options, "player_name", EraGenderRules.DefaultPlayerName);
		string playerGenderRaw = ReadString(options, "player_gender", EraGenderRules.DefaultPlayerGender.ToKey());
		EraGender playerGender = EraGenderRules.Parse(playerGenderRaw, EraGenderRules.DefaultPlayerGender);
		string playerDeckId = ReadString(options, "player_deck_id", "");
		string botDeckId = ReadString(options, "bot_deck_id", "");
		string opponentName = ReadString(options, "opponent_name", "");
		string chainMode = ReadString(options, "chain_mode", "auto");
		bool spectate = ReadBool(options, "spectate", false) || ReadBool(options, "ai_vs_ai_spectate", false);
		bool enableInteractiveVn = ReadBool(options, "enable_interactive_vn", true);
		int turnTimerSeconds = ReadInt(options, "turn_timer_seconds", svc.TurnTimerSeconds);
		bool isTag = options.ContainsKey("is_tag") ? ReadBool(options, "is_tag", svc.IsTagMode) : svc.IsTagMode;
		bool isMatch = !isTag && (options.ContainsKey("is_match") ? ReadBool(options, "is_match", svc.IsMatchMode) : svc.IsMatchMode);
		string partnerDeckId = ReadString(options, "partner_deck_id", "");
		string partnerName = ReadString(options, "partner_name", "");
		string opponent2DeckId = ReadString(options, "opponent2_deck_id", "");
		string opponent2Name = ReadString(options, "opponent2_name", "");

		var req = new StartDuelRequest(
			PlayerName: playerName,
			PlayerDeckId: string.IsNullOrWhiteSpace(playerDeckId) ? null : playerDeckId,
			BotDeckId: string.IsNullOrWhiteSpace(botDeckId) ? null : botDeckId,
			OpponentName: opponentName,
			ChainMode: chainMode,
			AiVsAiSpectate: spectate,
			EnableInteractiveVn: enableInteractiveVn,
			PlayerGender: playerGender,
			TurnTimerSeconds: Math.Clamp(turnTimerSeconds, 0, 3600),
			IsTag: isTag,
			PartnerDeckId: string.IsNullOrWhiteSpace(partnerDeckId) ? null : partnerDeckId,
			PartnerName: partnerName,
			Opponent2DeckId: string.IsNullOrWhiteSpace(opponent2DeckId) ? null : opponent2DeckId,
			Opponent2Name: opponent2Name,
			OcgEngine: ReadDuelEngine(options, svc),
			StartLp: ReadInt(options, "start_lp", 0),
			StartHand: ReadInt(options, "start_hand", 0),
			IsMatch: isMatch,
			WorldDuelTicket: ReadString(options, "world_duel_ticket", ""));

		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDuelAsync(req).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] Failed to start duel: {ex}");
				Callable.From(() =>
				{
					var errDict = new Godot.Collections.Dictionary
					{
						["message"] = ex.GetBaseException().Message,
						["detail"] = ex.ToString(),
						["world_duel_ticket"] = req.WorldDuelTicket,
					};
					EmitSignal(SignalName.SystemEventEmitted, "duel_start_failed", errDict);
				}).CallDeferred();
			}
		});
	}

	public void StageSolitaireDeck(YGOProSharp.Core.YdkDeckData? deck)
	{
		_stagedSolitaireDeck = deck;
	}

	public void clear_staged_solitaire_deck()
	{
		_stagedSolitaireDeck = null;
	}

	public void start_solitaire_hand_test(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;

		string playerName = ReadString(options, "player_name", EraGenderRules.DefaultPlayerName);
		string playerGenderRaw = ReadString(options, "player_gender", EraGenderRules.DefaultPlayerGender.ToKey());
		EraGender playerGender = EraGenderRules.Parse(playerGenderRaw, EraGenderRules.DefaultPlayerGender);
		string playerDeckId = ReadString(options, "player_deck_id", "");
		bool noShuffle = ReadBool(options, "no_shuffle_deck", false);
		int startHand = ReadInt(options, "start_hand", 0);
		int startLp = ReadInt(options, "start_lp", 0);
		bool goFirst = ReadBool(options, "solitaire_go_first", true);

		var req = new StartDuelRequest(
			PlayerName: playerName,
			PlayerDeckId: string.IsNullOrWhiteSpace(playerDeckId) ? null : playerDeckId,
			ChainMode: ReadString(options, "chain_mode", "auto"),
			AiVsAiSpectate: false,
			EnableInteractiveVn: false,
			PlayerGender: playerGender,
			TurnTimerSeconds: 0,
			IsTag: false,
			OcgEngine: ReadDuelEngine(options, svc),
			SolitaireHandTest: true,
			NoShuffleDeck: noShuffle,
			StartHand: startHand,
			StartLp: startLp,
			SolitaireGoFirst: goFirst,
			InlinePlayerDeck: _stagedSolitaireDeck);

		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDuelAsync(req).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] Failed to start solitaire hand test: {ex}");
				Callable.From(() =>
				{
					var errDict = new Godot.Collections.Dictionary
					{
						["message"] = ex.GetBaseException().Message,
						["detail"] = ex.ToString(),
					};
					EmitSignal(SignalName.SystemEventEmitted, "duel_start_failed", errDict);
				}).CallDeferred();
			}
		});
	}

	private string ReadDuelEngine(Godot.Collections.Dictionary options, DuelBackendService service)
	{
		string requested = ReadString(options, "ocg_engine", "");
		return DuelBackendService.ResolveOcgEngine(
			string.IsNullOrWhiteSpace(requested) ? service.OcgEngine : requested,
			_userSettings.DeveloperMode);
	}

	public Godot.Collections.Dictionary get_duel_stage_colors() =>
		EgoPro.GodotBridge.UI.ExplorationEgoUiHost.StageColors();

	public void submit_duel_response(int promptId, Godot.Collections.Dictionary response)
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		string sessionId = ReadString(response, "session_id", "");
		int? actionIndex = null;
		if (response.ContainsKey("action_index"))
		{
			Variant v = response["action_index"];
			if (v.VariantType != Variant.Type.Nil)
				actionIndex = v.AsInt32();
		}

		List<int>? multiIndices = null;
		if (response.ContainsKey("indices") && response["indices"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = response["indices"].AsGodotArray();
			multiIndices = new List<int>(arr.Count);
			foreach (Variant item in arr)
				multiIndices.Add(item.AsInt32());
		}

		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, actionIndex, multiIndices, expectedSessionId: sessionId.Length == 0 ? null : sessionId).ConfigureAwait(false);
		});
	}

	public void submit_duel_action(int promptId, int actionIndex, string sessionId = "")
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, actionIndex, expectedSessionId: sessionId.Length == 0 ? null : sessionId).ConfigureAwait(false);
		});
	}

	public void submit_duel_multi_action(int promptId, Godot.Collections.Array indices, string sessionId = "")
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		var list = new List<int>(indices.Count);
		foreach (Variant item in indices)
			list.Add(item.AsInt32());

		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, null, list, expectedSessionId: sessionId.Length == 0 ? null : sessionId).ConfigureAwait(false);
		});
	}

	public void auto_step_duel(int promptId = 0, string sessionId = "")
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.AutoStepCurrentPromptAsync(
			expectedPromptId: promptId > 0 ? promptId : null,
			expectedSessionId: sessionId.Length == 0 ? null : sessionId).ConfigureAwait(false));
	}

	public void set_chain_mode(string mode)
	{
		_service?.SetChainMode(mode);
	}

	public void surrender_duel()
	{
		_service?.Surrender();
	}

	public void stop_duel(string sessionId = "")
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.StopDuelAsync(sessionId).ConfigureAwait(false));
	}

	public void ack_duel_presentation(int seqId)
	{
		if (seqId > _lastAckSeqId)
			_lastAckSeqId = seqId;
		_service?.AckPresentationSeq(seqId);
	}

	public Godot.Collections.Array search_announce_cards(string query, int limit = 48)
	{
		EnsureBackendInitialized();
		var arr = new Godot.Collections.Array();
		List<object?> results = _service!.SearchAnnounceableCards(query, limit);
		foreach (object? item in results)
		{
			if (item is IReadOnlyDictionary<string, object?> dict)
				arr.Add(ToGodotDict(dict));
		}
		return arr;
	}
}
