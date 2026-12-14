using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// =========================================================================
	// Roguelike Branching Dungeon Duel Tower Thin Bridge
	// =========================================================================

	public DungeonRunSnapshot GetDungeonSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.GetSnapshot();
	}

	public DungeonActionOutcome DungeonStartRun(string playerDeckId = "")
	{
		EnsureBackendInitialized();
		string resolvedDeck = !string.IsNullOrWhiteSpace(playerDeckId)
			? playerDeckId
			: get_active_world_duel_deck_id();
		return _service!.StartDungeonRunWithDeck(resolvedDeck);
	}

	public DungeonActionOutcome DungeonEnterNode(string nodeId)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.EnterNode(nodeId);
	}

	public DungeonActionOutcome DungeonResolveRestHeal()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveRestHeal();
	}

	public DungeonActionOutcome DungeonResolveRestPurgeCard(int cardCode)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveRestPurgeCard(cardCode);
	}

	public DungeonActionOutcome DungeonPickRelic(string relicId)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveTreasurePickRelic(relicId);
	}

	public DungeonActionOutcome DungeonResolveMystery(string choiceKey)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMysteryChoice(choiceKey);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantBuyCard(int offerIndex)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantBuyCard(offerIndex);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantBuyRelic(string relicId)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantBuyRelic(relicId);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantPurgeCard(int cardCode)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantPurgeCard(cardCode);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantLeave()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveMerchantLeave();
	}

	public DungeonActionOutcome DungeonAbandonRun()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.AbandonActiveRun();
	}

	public DungeonActionOutcome DungeonRecordDuelResult(string nodeId, bool playerWon, int remainingPlayerLp, int turns)
	{
		EnsureBackendInitialized();
		DungeonActionOutcome outcome = _service!.Dungeon.RecordDuelResult(nodeId, playerWon, remainingPlayerLp, turns);
		if (playerWon && outcome.TriggeredSpiritResonance)
			_service.RpgWorld.UnlockNextSpiritForMilestone("在星轨分支迷宫塔突破强敌后与卡片产生了共鸣");
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return outcome;
	}

	public void start_dungeon_duel(string nodeId, string worldDuelTicket = "")
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDungeonNodeDuelAsync(nodeId, "auto", worldDuelTicket: worldDuelTicket).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				Callable.From(() =>
				{
					EmitSignal(SignalName.SystemEventEmitted, "duel_start_failed", new Godot.Collections.Dictionary
					{
						["message"] = ex.Message,
						["world_duel_ticket"] = worldDuelTicket,
					});
				}).CallDeferred();
			}
		});
	}
}
