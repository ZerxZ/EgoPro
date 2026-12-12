using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public event Action<AlterSphereSnapshot>? AlterSphereSnapshotChanged;

	[Signal]
	public delegate void AlterSphereUpdatedEventHandler(int revision, string statusMessage);

	public AlterSphereSnapshot GetAlterSphereSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.AlterSphere.GetSnapshot();
	}

	public AlterSphereHoverPreview AlterSpherePreviewOperation(string? handInstanceId, int? fromX, int? fromY, int targetX, int targetY)
	{
		EnsureBackendInitialized();
		return _service!.AlterSphere.PreviewOperation(handInstanceId, fromX, fromY, targetX, targetY);
	}

	public AlterSphereActionOutcome AlterSpherePlaceFromHand(string handInstanceId, int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.PlaceFromHand(handInstanceId, x, y));
	}

	public AlterSphereActionOutcome AlterSphereMoveOrSwap(int fromX, int fromY, int toX, int toY)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.MoveOrSwap(fromX, fromY, toX, toY));
	}

	public AlterSphereActionOutcome AlterSphereRetrieveToStash(int x, int y, bool confirmForfeitPendingYield = false)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.RetrieveToStash(x, y, confirmForfeitPendingYield));
	}

	public AlterSphereActionOutcome AlterSphereOverwriteWithCard(string handInstanceId, int x, int y, bool confirmForfeitPendingYield = false)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.OverwriteWithCard(handInstanceId, x, y, confirmForfeitPendingYield));
	}

	public AlterSphereActionOutcome AlterSphereSetTileLock(int x, int y, bool isLocked, string reason = "关键剧情/首领战进行中")
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetTileLock(x, y, isLocked, reason));
	}

	public AlterSphereActionOutcome AlterSphereSetHandCardPinned(string handInstanceId, bool isPinned)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetHandCardPinned(handInstanceId, isPinned));
	}

	public AlterSphereActionOutcome AlterSphereAdvanceCycle()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.AdvanceCycle());
	}

	public AlterSphereActionOutcome AlterSphereCollectPendingYield(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CollectPendingYield(x, y));
	}

	public AlterSphereActionOutcome AlterSphereCollectAllPendingYields()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CollectAllPendingYields());
	}

	public AlterSphereActionOutcome AlterSphereHandDestructionMulligan()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.HandDestructionMulligan());
	}

	public AlterSphereActionOutcome AlterSphereTryDimensionalMerge(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.TryDimensionalMerge(x, y));
	}

	public AlterSphereActionOutcome AlterSphereLowCostReforgeTile(string handInstanceId, AlterSphereAttribute? desiredAttribute = null)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.LowCostReforgeTile(handInstanceId, desiredAttribute));
	}

	public AlterSphereActionOutcome AlterSphereBanishRecycleTile(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.BanishRecycleTile(x, y));
	}

	public AlterSphereActionOutcome AlterSphereClaimEmergencySupplyRescue()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ClaimEmergencySupplyRescue());
	}

	public AlterSphereActionOutcome AlterSphereInteractWithCharacter(int x, int y, string npcId, AlterSphereGalActionKind action)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.InteractWithCharacterOnTile(x, y, npcId, action));
	}

	public AlterSphereActionOutcome AlterSphereExploreTileNode(int x, int y, string? partnerNpcId = null)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ExploreTileNode(x, y, partnerNpcId));
	}

	public AlterSphereActionOutcome AlterSphereSetManagementMode(AlterSphereManagementMode mode)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetManagementMode(mode));
	}

	public AlterSphereActionOutcome AlterSphereCompleteBondCommission(int x, int y, string npcId)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CompleteBondCommission(x, y, npcId));
	}

	public AlterSphereActionOutcome AlterSphereSubmitDuelBounty(long bountyDp, string sourceLabel = "决斗悬赏委托")
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SubmitDuelBountyForDebt(bountyDp, sourceLabel));
	}

	public AlterSphereActionOutcome AlterSphereRepayDebtFromWallet(long amountDp = 0)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.RepayDebtFromWallet(amountDp));
	}

	public AlterSphereActionOutcome AlterSphereResolveMonthlyCollection(AlterSphereDebtReliefKind reliefKind)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ResolveMonthlyCollection(reliefKind));
	}

	public string GetTushanOnboardingStage()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.GetTushanOnboardingStage();
	}

	public string AdoptCrisisStarterDeck(string deckId)
	{
		EnsureBackendInitialized();
		string adopted = _service!.RpgWorld.AdoptCrisisStarterDeck(deckId);
		ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
		return adopted;
	}

	public AlterSphereDuelModifierBundle AlterSpherePrepareDuelModifiers(int x, int y, string partnerNpcId = "")
	{
		EnsureBackendInitialized();
		AlterSphereDuelModifierBundle bundle = _service!.AlterSphere.BuildDuelModifierBundle(x, y, partnerNpcId);
		_service.DuelBridge.SetActiveAlterSphereModifiers(bundle);
		return bundle;
	}

	public AlterSphereActionOutcome AlterSphereRecordDuelOutcome(int x, int y, bool playerWon, string? partnerNpcId = null)
	{
		EnsureBackendInitialized();
		_service!.DuelBridge.SetActiveAlterSphereModifiers(null);
		return DispatchAlterSphereOutcome(_service.AlterSphere.RecordTileDuelOutcome(x, y, playerWon, partnerNpcId));
	}

	private AlterSphereActionOutcome DispatchAlterSphereOutcome(AlterSphereActionOutcome outcome)
	{
		AlterSphereSnapshotChanged?.Invoke(outcome.Snapshot);
		EmitSignal(SignalName.AlterSphereUpdated, outcome.Snapshot.Revision, outcome.Message);
		if (outcome.GrantedDp != 0 || outcome.GrantedRep != 0 || outcome.GrantedFavor != 0)
			ExplorationSnapshotChanged?.Invoke(_service!.RpgWorld.GetExplorationSnapshot());
		return outcome;
	}
}
