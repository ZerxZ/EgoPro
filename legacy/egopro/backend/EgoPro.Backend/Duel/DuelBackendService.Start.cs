using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public async Task StartDuelAsync(StartDuelRequest request, CancellationToken ct = default)
	{
		// 先登记等待，再允许销毁。避免检查 _disposed 后令牌源或门闩被释放。
		Task enter;
		CancellationTokenSource linkedCts;
		lock (_sessionLifetime)
		{
			if (_disposed) return;
			linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);
			enter = _sessionGate.WaitAsync(linkedCts.Token);
		}
		CancellationToken runCt = linkedCts.Token;
		bool gateAcquired = false;
		bool started = false;
		try
		{
			await enter.ConfigureAwait(false);
			gateAcquired = true;
			if (_disposed) return;
			runCt.ThrowIfCancellationRequested();
			bool worldDuel = !string.IsNullOrEmpty(request.WorldDuelTicket);
			if (worldDuel && !WorldDuels.IsPending(request.WorldDuelTicket)) return;
			if (worldDuel && (request.AiVsAiSpectate || request.SolitaireHandTest))
			{
				// 旁观和试手不能占用世界约战凭据，更不能在赛后结算 NPC 战绩。
				WorldDuels.Take(request.WorldDuelTicket);
				EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
				{
					["message"] = _eraContent.UiText("duel.launch.world_participant_required"),
					["world_duel_ticket"] = request.WorldDuelTicket,
				});
				return;
			}
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
			runCt.ThrowIfCancellationRequested();

			if (worldDuel && WorldDuels.PendingCircuit(request.WorldDuelTicket) is { } bout)
			{
				if (InspectCupDeck(bout) is not { } verifiedDeck)
				{
					WorldDuels.Take(request.WorldDuelTicket);
					EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
					{
						["message"] = _eraContent.UiText("circuit.changed"),
						["world_duel_ticket"] = request.WorldDuelTicket,
					});
					return;
				}
				_duelBridge.SetActiveAlterSphereModifiers(null);
				request = new StartDuelRequest(request.PlayerName, bout.PlayerDeckId, bout.BotDeckId,
					bout.Opponent, request.ChainMode, PlayerGender: request.PlayerGender,
					InlinePlayerDeck: verifiedDeck, WorldDuelTicket: request.WorldDuelTicket);
			}
			var plan = PrepareDuel(request, worldDuel);
			if (plan is null) return;
			runCt.ThrowIfCancellationRequested();

			var instance = await OpenDuelAsync(plan, runCt).ConfigureAwait(false);
			if (_disposed || runCt.IsCancellationRequested ||
				(worldDuel && !WorldDuels.Attach(request.WorldDuelTicket, instance.Session.SessionId)))
			{
				await instance.DisposeAsync().ConfigureAwait(false);
				runCt.ThrowIfCancellationRequested();
				return;
			}
			_activeDuel = instance;
			started = true;
			if (instance.DummySession is { } dummy)
				instance.DummyPumpTask = Task.Run(() => RunSolitaireDummyLoopAsync(dummy, instance.Cts.Token), CancellationToken.None);

			PublishDuelSession(plan);
			instance.PumpTask = Task.Run(() => RunDuelMonitorLoopAsync(instance, instance.Cts.Token), CancellationToken.None);
		}
		catch (OperationCanceledException) when (_disposed && runCt.IsCancellationRequested)
		{
			// 服务切换外部卡库时主动取消在途开局，静默退出绝不报错误弹窗
		}
		finally
		{
			linkedCts.Dispose();
			if (gateAcquired)
			{
				if (!started)
				{
					if (WorldDuels.PendingCircuit(request.WorldDuelTicket) is not null)
						WorldDuels.Take(request.WorldDuelTicket);
					_lobbyProgression.CancelPendingSoloNode();
				}
				_sessionGate.Release();
			}
		}
	}

	private void PublishDuelSession(DuelStartPlan plan)
	{
		var request = plan.Request;
		var lineup = plan.Lineup;
		DeckCustomAppearanceOverride deckCosm = _cosmetics.GetDeckOverride(request.PlayerDeckId);
		EnqueueSystem("duel_session_created", new Dictionary<string, object?>
		{
			["session_id"] = plan.SessionId,
			["world_duel_ticket"] = request.WorldDuelTicket,
			["player_deck_id"] = request.PlayerDeckId ?? "",
			["player_deck"] = plan.PlayerDeck.Name,
			["bot_deck"] = lineup.Opponent.Deck.Name,
			["partner_deck"] = plan.IsTag ? lineup.Partner.Deck.Name : "",
			["opp2_deck"] = plan.IsTag ? lineup.Opponent2.Deck.Name : "",
			["is_tag"] = plan.IsTag,
			["is_match"] = plan.IsMatch,
			["start_lp"] = plan.StartLp,
			["start_hand"] = plan.StartHand,
			["solitaire_hand_test"] = request.SolitaireHandTest,
			["no_shuffle_deck"] = request.NoShuffleDeck,
			["partner_name"] = lineup.Partner.Name,
			["opponent_name"] = lineup.Opponent.Name,
			["opponent2_name"] = lineup.Opponent2.Name,
			["spectate"] = request.AiVsAiSpectate,
			["mounted_root"] = _mount.MountedRoot ?? "",
			["ocg_engine"] = plan.Engine,
			["ocg_engine_label"] = FormatOcgEngineLabel(plan.Engine),
			["deck_card_back_path"] = deckCosm.CardBackPath,
			["deck_mat_path"] = deckCosm.MatPath,
			["deck_accent_hex"] = deckCosm.AccentHex,
		});
	}
}
