using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class AlterSphereGridTests
{
	private static AlterSphereService CreateEmptyService(IReadOnlyList<string>? scripts = null, EraGameContentSnapshot? content = null) =>
		new(initialContent: content, initialScripts: scripts ?? [], width: 4, height: 4, rngSeed: 42, seedDefaultBoard: false);

	[Fact]
	public void HomeRoutes_StopAtFirstVacantSite_AndReconnectExistingBuildings()
	{
		using var svc = CreateEmptyService();
		var initial = Neighborhood.Build(svc.GetSnapshot());
		Assert.Equal(5, initial.Count);
		Assert.Equal(4, initial.Single(n => n.Id == "home").Links.Length);
		void BuildAt(int x, int y)
		{
			var card = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean);
			Assert.True(svc.PlaceFromHand(card.InstanceId, x, y).Success);
		}
		BuildAt(0, 0);
		BuildAt(1, 1);
		var before = Neighborhood.Build(svc.GetSnapshot());
		Assert.True(before.Single(n => n.Id == "0,1").Reachable);
		Assert.False(before.Single(n => n.Id == "0,0").Reachable);
		BuildAt(0, 1);
		var after = Neighborhood.Build(svc.GetSnapshot());
		Assert.True(after.Single(n => n.Id == "0,0").Reachable);
		Assert.All(after, n => Assert.All(n.Links, link =>
			Assert.Contains(n.Id, after.Single(other => other.Id == link).Links)));
	}

	[Fact]
	public void MoveAndSwap_PreservesTileLevelProgressAndRecalculatesAdjacency()
	{
		using AlterSphereService svc = CreateEmptyService();
		var cardA = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 3, progress: 65);
		var cardB = svc.GrantTileCardToHand(AlterSphereCatalog.TileSunkenMetropolis, level: 2, progress: 40);

		Assert.True(svc.PlaceFromHand(cardA.InstanceId, 0, 0).Success);
		Assert.True(svc.PlaceFromHand(cardB.InstanceId, 3, 3).Success);
		Assert.Empty(svc.GetSnapshot().ActiveReactions);

		// Move cardB next to cardA -> preserves level/progress and activates Abyssal Trench + Water Initial Resonance
		AlterSphereActionOutcome moveRes = svc.MoveOrSwap(3, 3, 1, 0);
		Assert.True(moveRes.Success);
		AlterSphereCellSnapshot movedCell = moveRes.Snapshot.Cells.Single(c => c.X == 1 && c.Y == 0);
		Assert.Equal(AlterSphereCatalog.TileSunkenMetropolis, movedCell.TileDefId);
		Assert.Equal(2, movedCell.Level);
		Assert.Equal(40, movedCell.Progress);
		Assert.Equal(AlterSphereResonanceTier.Initial, movedCell.ResonanceTier);
		Assert.Contains(moveRes.Snapshot.ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionAbyssalTrench);

		// Swap (0,0) and (1,0) -> both tiles carry their exact Level & Progress across the swap
		AlterSphereActionOutcome swapRes = svc.MoveOrSwap(0, 0, 1, 0);
		Assert.True(swapRes.Success);
		AlterSphereCellSnapshot newLeft = swapRes.Snapshot.Cells.Single(c => c.X == 0 && c.Y == 0);
		AlterSphereCellSnapshot newRight = swapRes.Snapshot.Cells.Single(c => c.X == 1 && c.Y == 0);

		Assert.Equal(AlterSphereCatalog.TileSunkenMetropolis, newLeft.TileDefId);
		Assert.Equal(2, newLeft.Level);
		Assert.Equal(40, newLeft.Progress);

		Assert.Equal(AlterSphereCatalog.TileAzureOcean, newRight.TileDefId);
		Assert.Equal(3, newRight.Level);
		Assert.Equal(65, newRight.Progress);
		Assert.Contains(swapRes.Snapshot.ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionAbyssalTrench);
	}

	[Fact]
	public void RetrieveAndOverwrite_WarnsOnPendingYieldDisconnectsChainsAndReturnsOldTileToStash()
	{
		using AlterSphereService svc = CreateEmptyService();
		var ocean = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 2, progress: 50);
		var sunken = svc.GrantTileCardToHand(AlterSphereCatalog.TileSunkenMetropolis, level: 1, progress: 10);
		var sky = svc.GrantTileCardToHand(AlterSphereCatalog.TileSkySanctuary, level: 1, progress: 0);

		Assert.True(svc.PlaceFromHand(ocean.InstanceId, 1, 1).Success);
		Assert.True(svc.PlaceFromHand(sunken.InstanceId, 2, 1).Success);
		Assert.Contains(svc.GetSnapshot().ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionAbyssalTrench);

		// Advance cycle to accumulate unsettled pending yields on both tiles
		svc.AdvanceCycle();
		Assert.True(svc.GetSnapshot().Cells.Single(c => c.X == 2 && c.Y == 1).PendingYieldDp > 0);

		// Retrieving without confirmation must NOT mutate state and must return RequiresConfirmation = true
		AlterSphereActionOutcome blockedRetrieve = svc.RetrieveToStash(2, 1, confirmForfeitPendingYield: false);
		Assert.False(blockedRetrieve.Success);
		Assert.True(blockedRetrieve.RequiresConfirmation);
		Assert.True(svc.GetSnapshot().Cells.Single(c => c.X == 2 && c.Y == 1).HasTile);

		// Confirmed retrieve disconnects reaction and preserves tile level/progress back in hand
		AlterSphereActionOutcome confirmedRetrieve = svc.RetrieveToStash(2, 1, confirmForfeitPendingYield: true);
		Assert.True(confirmedRetrieve.Success);
		Assert.False(confirmedRetrieve.Snapshot.Cells.Single(c => c.X == 2 && c.Y == 1).HasTile);
		Assert.Empty(confirmedRetrieve.Snapshot.ActiveReactions);
		Assert.Contains(confirmedRetrieve.Snapshot.HandCards, c => c.InstanceId == sunken.InstanceId && c.Level == 1 && c.Progress == 10);

		// Re-place sunken at (2,1), then Overwrite (2,1) with SkySanctuary -> Sunken returns to stash & Storm Eye activates!
		Assert.True(svc.PlaceFromHand(sunken.InstanceId, 2, 1).Success);
		AlterSphereActionOutcome overwriteRes = svc.OverwriteWithCard(sky.InstanceId, 2, 1, confirmForfeitPendingYield: true);
		Assert.True(overwriteRes.Success);
		Assert.Equal(AlterSphereCatalog.TileSkySanctuary, overwriteRes.Snapshot.Cells.Single(c => c.X == 2 && c.Y == 1).TileDefId);
		Assert.Contains(overwriteRes.Snapshot.HandCards, c => c.InstanceId == sunken.InstanceId);
		Assert.DoesNotContain(overwriteRes.Snapshot.ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionAbyssalTrench);
		Assert.Contains(overwriteRes.Snapshot.ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionStormEye);
	}

	[Fact]
	public void LockedTile_BlocksMoveSwapRetrieveOverwriteMergeAndBanish()
	{
		using AlterSphereService svc = CreateEmptyService();
		var light1 = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);
		var light2 = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);
		var dark = svc.GrantTileCardToHand(AlterSphereCatalog.TileDarkCorridor);

		Assert.True(svc.PlaceFromHand(light1.InstanceId, 1, 1).Success);
		Assert.True(svc.PlaceFromHand(light2.InstanceId, 2, 1).Success);
		Assert.True(svc.SetTileLock(1, 1, true, "首领剧情战进行中").Success);

		Assert.False(svc.MoveOrSwap(1, 1, 0, 1).Success);
		Assert.False(svc.MoveOrSwap(2, 1, 1, 1).Success);
		Assert.False(svc.RetrieveToStash(1, 1, confirmForfeitPendingYield: true).Success);
		Assert.False(svc.OverwriteWithCard(dark.InstanceId, 1, 1, confirmForfeitPendingYield: true).Success);
		Assert.False(svc.TryDimensionalMerge(1, 1).Success);
		Assert.False(svc.BanishRecycleTile(1, 1).Success);

		// Unlocking restores normal editing
		Assert.True(svc.SetTileLock(1, 1, false).Success);
		Assert.True(svc.MoveOrSwap(1, 1, 0, 1).Success);
	}

	[Fact]
	public void SameDayAntiFarm_RepeatedPlaceRetrievePlaceNeverDoublesDailyReward_ResetsNextDay()
	{
		int totalWorldDpGranted = 0;
		using AlterSphereService svc = CreateEmptyService();
		svc.BindWorldCallbacks(addWorldDp: (dp, _) => { totalWorldDpGranted += dp; return totalWorldDpGranted; });

		var card = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);

		// 1st placement on Day 1 -> grants daily first-placement reward
		AlterSphereActionOutcome p1 = svc.PlaceFromHand(card.InstanceId, 1, 1);
		Assert.True(p1.Success);
		Assert.True(p1.DailyRewardGranted);
		Assert.Equal(AlterSphereService.DailyFirstPlaceDpBonus, p1.GrantedDp);
		Assert.Equal(AlterSphereService.DailyFirstPlaceDpBonus, totalWorldDpGranted);

		// Retrieve & re-place the SAME card instance multiple times on Day 1 -> NEVER re-grants daily reward
		Assert.True(svc.RetrieveToStash(1, 1).Success);
		AlterSphereActionOutcome p2 = svc.PlaceFromHand(card.InstanceId, 2, 1);
		Assert.True(p2.Success);
		Assert.False(p2.DailyRewardGranted);
		Assert.Equal(0, p2.GrantedDp);
		Assert.Equal(0, p2.GrantedRep);
		Assert.Equal(AlterSphereService.DailyFirstPlaceDpBonus, totalWorldDpGranted);

		// Advance to Day 2 -> same-day anti-farm registry resets cleanly, allowing 1 reward on Day 2
		svc.AdvanceCycle(newDay: 2, newTimeSlot: AlterSphereTimeSlot.Morning);
		Assert.True(svc.RetrieveToStash(2, 1, confirmForfeitPendingYield: true).Success);
		AlterSphereActionOutcome p3 = svc.PlaceFromHand(card.InstanceId, 0, 0);
		Assert.True(p3.Success);
		Assert.True(p3.DailyRewardGranted);
		Assert.Equal(AlterSphereService.DailyFirstPlaceDpBonus, p3.GrantedDp);
	}

	[Fact]
	public void OrthogonalSameAttributeResonance_TwoInitialThreeDomain_DiagonalNeverConnects()
	{
		using AlterSphereService svc = CreateEmptyService();
		var w1 = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean);
		var w2 = svc.GrantTileCardToHand(AlterSphereCatalog.TileSunkenMetropolis);
		var w3 = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean);

		// Place diagonally: (0,0) and (1,1) -> MUST NOT resonate
		Assert.True(svc.PlaceFromHand(w1.InstanceId, 0, 0).Success);
		Assert.True(svc.PlaceFromHand(w2.InstanceId, 1, 1).Success);
		Assert.Empty(svc.GetSnapshot().ResonanceGroups);
		Assert.Equal(AlterSphereResonanceTier.None, svc.GetSnapshot().Cells.Single(c => c.X == 0 && c.Y == 0).ResonanceTier);

		// Move w2 to (1,0) -> orthogonal 2-connected => Initial Resonance
		Assert.True(svc.MoveOrSwap(1, 1, 1, 0).Success);
		AlterSphereResonanceGroup grp2 = Assert.Single(svc.GetSnapshot().ResonanceGroups);
		Assert.Equal(AlterSphereAttribute.Water, grp2.Attribute);
		Assert.Equal(AlterSphereResonanceTier.Initial, grp2.Tier);
		Assert.Equal(2, grp2.Cells.Count);

		// Place w3 at (2,0) -> orthogonal 3-connected => Domain Resonance!
		Assert.True(svc.PlaceFromHand(w3.InstanceId, 2, 0).Success);
		AlterSphereResonanceGroup grp3 = Assert.Single(svc.GetSnapshot().ResonanceGroups);
		Assert.Equal(AlterSphereResonanceTier.Domain, grp3.Tier);
		Assert.Equal(3, grp3.Cells.Count);
		Assert.Equal(350, grp3.AttributeAtkBonus);
		Assert.Equal(45, grp3.YieldBonusPercent);
	}

	[Fact]
	public void AllSixCrossFieldReactions_ActivateAndCoexistingReactionsSortStrictlyByPriority()
	{
		using AlterSphereService svc = CreateEmptyService();

		// Arrange a rich 3x3 cross-reaction web triggering ALL 6 mandatory reactions simultaneously:
		// Row 0: (0,0) SkySanctuary       | (1,0) AzureOcean       | (2,0) SunkenMetropolis
		// Row 1: (0,1) VerdantGrove       | (1,1) FusionGate       | (2,1) UndeadDomain
		// Row 2: (0,2) LightSanctum       | (1,2) DarkCorridor     | (2,2) GraveSealValley
		var placements = new (string TileId, int X, int Y)[]
		{
			(AlterSphereCatalog.TileSkySanctuary, 0, 0),
			(AlterSphereCatalog.TileAzureOcean, 1, 0),
			(AlterSphereCatalog.TileSunkenMetropolis, 2, 0),
			(AlterSphereCatalog.TileVerdantGrove, 0, 1),
			(AlterSphereCatalog.TileFusionGate, 1, 1),
			(AlterSphereCatalog.TileUndeadDomain, 2, 1),
			(AlterSphereCatalog.TileLightSanctum, 0, 2),
			(AlterSphereCatalog.TileDarkCorridor, 1, 2),
			(AlterSphereCatalog.TileGraveSealValley, 2, 2),
		};

		foreach (var (tileId, x, y) in placements)
		{
			var card = svc.GrantTileCardToHand(tileId);
			Assert.True(svc.PlaceFromHand(card.InstanceId, x, y).Success);
		}

		AlterSphereSnapshot snap = svc.GetSnapshot();

		// Assert ALL 6 mandatory reaction pairs are active!
		string[] expectedSix =
		[
			AlterSphereCatalog.ReactionGraveyardCollapse, // P100: GraveSealValley + UndeadDomain
			AlterSphereCatalog.ReactionNetherCrucible,    // P92:  UndeadDomain + FusionGate
			AlterSphereCatalog.ReactionTwilightThreshold, // P88:  LightSanctum + DarkCorridor
			AlterSphereCatalog.ReactionAbyssalTrench,     // P84:  AzureOcean + SunkenMetropolis
			AlterSphereCatalog.ReactionStormEye,          // P80:  SkySanctuary + AzureOcean
			AlterSphereCatalog.ReactionFusionSanctum,     // P75:  FusionGate + VerdantGrove (NatureBio)
		];
		foreach (string rxId in expectedSix)
		{
			Assert.Contains(snap.ActiveReactions, r => r.ReactionId == rxId);
		}

		// Assert strict Priority DESC ordering globally
		for (int i = 1; i < snap.ActiveReactions.Count; i++)
		{
			Assert.True(snap.ActiveReactions[i - 1].Priority >= snap.ActiveReactions[i].Priority,
				$"Global reactions out of priority order: {snap.ActiveReactions[i - 1].ReactionId}(P{snap.ActiveReactions[i - 1].Priority}) before {snap.ActiveReactions[i].ReactionId}(P{snap.ActiveReactions[i].Priority})");
		}

		// Assert FusionGate at (1,1) has multiple coexisting reactions strictly sorted by Priority DESC:
		// NetherCrucible (92) > FusionSanctum (75) > FusionSanctum_Water (74)
		AlterSphereCellSnapshot fusionCell = snap.Cells.Single(c => c.X == 1 && c.Y == 1);
		Assert.True(fusionCell.ActiveReactions.Count >= 3);
		Assert.Equal(AlterSphereCatalog.ReactionNetherCrucible, fusionCell.ActiveReactions[0].ReactionId);
		Assert.Equal(AlterSphereCatalog.ReactionFusionSanctum, fusionCell.ActiveReactions[1].ReactionId);
		Assert.Equal($"{AlterSphereCatalog.ReactionFusionSanctum}_water", fusionCell.ActiveReactions[2].ReactionId);

		// Verify DuelModifierBundle inherits the exact priority-ordered rules & flags
		AlterSphereDuelModifierBundle bundle = svc.BuildDuelModifierBundle(2, 1); // UndeadDomain: P100 GraveyardCollapse + P92 NetherCrucible
		Assert.True(bundle.RestrictsGraveyard);
		Assert.True(bundle.EnablesMutantFusion);
		Assert.True(bundle.AcceleratesFusion);
		Assert.Equal(AlterSphereCatalog.ReactionGraveyardCollapse, bundle.ActiveReactions[0].ReactionId);
		Assert.Equal(AlterSphereCatalog.ReactionNetherCrucible, bundle.ActiveReactions[1].ReactionId);
	}

	[Fact]
	public void IdempotentRecalc_PlaceThenUndoLeavesZeroStaleDerivedState_AndDiffIsAccurate()
	{
		using AlterSphereService svc = CreateEmptyService();
		var light = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);
		var dark = svc.GrantTileCardToHand(AlterSphereCatalog.TileDarkCorridor);

		Assert.True(svc.PlaceFromHand(light.InstanceId, 1, 1).Success);
		AlterSphereSnapshot baseline = svc.GetSnapshot();

		// Place DarkCorridor beside LightSanctum -> triggers TwilightThreshold + attracts Serena
		AlterSphereActionOutcome placedDark = svc.PlaceFromHand(dark.InstanceId, 2, 1);
		Assert.True(placedDark.Success);
		Assert.Contains(AlterSphereCatalog.ReactionTwilightThreshold, placedDark.Diff.GainedReactionIds);
		Assert.NotEmpty(placedDark.Diff.ChangedCells);
		Assert.True(placedDark.Diff.TotalProsperityDelta > 0);

		// Undo by retrieving DarkCorridor -> state MUST match baseline identically with zero residual reactions/hooks/NPCs
		AlterSphereActionOutcome undone = svc.RetrieveToStash(2, 1);
		Assert.True(undone.Success);
		Assert.Contains(AlterSphereCatalog.ReactionTwilightThreshold, undone.Diff.LostReactionIds);

		AlterSphereSnapshot afterUndo = undone.Snapshot;
		Assert.Equal(baseline.TotalProsperity, afterUndo.TotalProsperity);
		Assert.Equal(baseline.TotalProjectedDpYield, afterUndo.TotalProjectedDpYield);
		Assert.Equal(baseline.TotalProjectedRepYield, afterUndo.TotalProjectedRepYield);
		Assert.Equal(baseline.ResonanceGroups.Count, afterUndo.ResonanceGroups.Count);
		Assert.Equal(baseline.ActiveReactions.Count, afterUndo.ActiveReactions.Count);
		Assert.Equal(
			baseline.AllAttractedCharacters.Select(static c => c.CharacterId).ToList(),
			afterUndo.AllAttractedCharacters.Select(static c => c.CharacterId).ToList());

		AlterSphereCellSnapshot baseLightCell = baseline.Cells.Single(c => c.X == 1 && c.Y == 1);
		AlterSphereCellSnapshot undoLightCell = afterUndo.Cells.Single(c => c.X == 1 && c.Y == 1);
		Assert.Equal(baseLightCell.DuelRuleHookIds, undoLightCell.DuelRuleHookIds);
		Assert.Empty(undoLightCell.ActiveReactions);
	}

	[Fact]
	public void HoverPreview_ComputesPredictedReactionsWithoutMutatingLiveState()
	{
		using AlterSphereService svc = CreateEmptyService();
		var grave = svc.GrantTileCardToHand(AlterSphereCatalog.TileGraveSealValley);
		var undead = svc.GrantTileCardToHand(AlterSphereCatalog.TileUndeadDomain);
		Assert.True(svc.PlaceFromHand(grave.InstanceId, 1, 1).Success);

		AlterSphereSnapshot beforePreview = svc.GetSnapshot();
		AlterSphereHoverPreview preview = svc.PreviewOperation(undead.InstanceId, null, null, 2, 1);

		Assert.True(preview.IsValid);
		Assert.Contains("墓地法则崩坏", preview.GainedReactionNames);
		Assert.Equal(AlterSphereResonanceTier.Initial, preview.PredictedTargetResonance);
		Assert.True(preview.DailyPlacementBonusAvailable);

		// Live state & revision MUST remain completely untouched after preview
		Assert.Equal(beforePreview.Revision, svc.GetSnapshot().Revision);
		Assert.False(svc.GetSnapshot().Cells.Single(c => c.X == 2 && c.Y == 1).HasTile);
		Assert.Empty(svc.GetSnapshot().ActiveReactions);
	}

	[Fact]
	public void DynamicEvolutionAndAntiSoftlock_MulliganMergeReforgeBanishRescueAndSupportGrace()
	{
		int dpBank = 20; // Low DP (< 50) to verify softlock-free reforge!
		using AlterSphereService svc = CreateEmptyService();
		svc.BindWorldCallbacks(
			addWorldDp: (dp, _) => { dpBank += dp; return dpBank; },
			trySpendWorldDp: (cost, _) => { if (dpBank < cost) return false; dpBank -= cost; return true; },
			getWorldDp: () => dpBank);

		// 1. Hand Destruction Mulligan preserves pinned cards & redraws unpinned cards
		var pinned = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum, isPinned: true);
		var trash1 = svc.GrantTileCardToHand(AlterSphereCatalog.TileSolarForge);
		var trash2 = svc.GrantTileCardToHand(AlterSphereCatalog.TileSolarForge);
		AlterSphereActionOutcome mulligan = svc.HandDestructionMulligan();
		Assert.True(mulligan.Success);
		Assert.Contains(mulligan.Snapshot.HandCards, c => c.InstanceId == pinned.InstanceId && c.IsPinned);
		Assert.DoesNotContain(mulligan.Snapshot.HandCards, c => c.InstanceId == trash1.InstanceId);
		Assert.DoesNotContain(mulligan.Snapshot.HandCards, c => c.InstanceId == trash2.InstanceId);
		Assert.True(mulligan.Snapshot.HandCards.Count >= 4);

		// 2. Low-cost Reforge works even when DP < 50 (free softlock bypass) and honors target attribute
		var toReforge = svc.GrantTileCardToHand(AlterSphereCatalog.TileSolarForge);
		AlterSphereActionOutcome reforge = svc.LowCostReforgeTile(toReforge.InstanceId, AlterSphereAttribute.Water);
		Assert.True(reforge.Success);
		Assert.Equal(20, dpBank); // Zero cost deducted because dpBank < 50
		Assert.Contains(reforge.Snapshot.HandCards, c => c.Attribute == AlterSphereAttribute.Water);

		// 3. Dimensional Merge combines adjacent same-def tiles, upgrades Level, marks merged, frees partner cell
		var o1 = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 1);
		var o2 = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 2);
		Assert.True(svc.PlaceFromHand(o1.InstanceId, 0, 0).Success);
		Assert.True(svc.PlaceFromHand(o2.InstanceId, 1, 0).Success);
		AlterSphereActionOutcome merged = svc.TryDimensionalMerge(0, 0);
		Assert.True(merged.Success);
		AlterSphereCellSnapshot mergedCell = merged.Snapshot.Cells.Single(c => c.X == 0 && c.Y == 0);
		Assert.Equal(3, mergedCell.Level);
		Assert.True(mergedCell.IsDimensionalMerged);
		Assert.False(merged.Snapshot.Cells.Single(c => c.X == 1 && c.Y == 0).HasTile);

		// 4. Banish / Recycle frees grid space and grants salvage DP
		int dpBeforeBanish = dpBank;
		AlterSphereActionOutcome banish = svc.BanishRecycleTile(0, 0);
		Assert.True(banish.Success);
		Assert.False(banish.Snapshot.Cells.Single(c => c.X == 0 && c.Y == 0).HasTile);
		Assert.True(dpBank > dpBeforeBanish);

		// 5. Emergency Supply Rescue guarantees fresh tiles + DP when grid is stalled
		int handBeforeRescue = svc.GetSnapshot().HandCards.Count;
		int dpBeforeRescue = dpBank;
		AlterSphereActionOutcome rescue = svc.ClaimEmergencySupplyRescue();
		Assert.True(rescue.Success);
		Assert.Equal(handBeforeRescue + 2, rescue.Snapshot.HandCards.Count);
		Assert.Equal(dpBeforeRescue + 120, dpBank);

		// 6. Combat Defeat Support Grace smoothing -> scales BonusStartLp & BonusStartHand, resets on victory!
		var arena = svc.GrantTileCardToHand(AlterSphereCatalog.TileStarlightPlaza);
		Assert.True(svc.PlaceFromHand(arena.InstanceId, 2, 2).Success);
		svc.RecordTileDuelOutcome(2, 2, playerWon: false);
		svc.RecordTileDuelOutcome(2, 2, playerWon: false);
		AlterSphereDuelModifierBundle graceBundle = svc.BuildDuelModifierBundle(2, 2);
		Assert.Equal(2, graceBundle.SupportGraceStacks);
		Assert.True(graceBundle.BonusStartLp >= 2000);
		Assert.Equal(1, graceBundle.BonusStartHand);

		svc.RecordTileDuelOutcome(2, 2, playerWon: true);
		Assert.Equal(0, svc.GetSnapshot().SupportGraceStacks);
	}

	[Fact]
	public void EraScriptErcAndErsHooks_ZeroJsonConfig_AndSlgGalRpgIntegration()
	{
		// 1. Verify external data/altersphere/field_tiles.erc parses with 0 errors and hydrates all 12 tiles + 7 reactions
		EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);
		Assert.True(content.FieldTiles.Count >= 12, $"Expected >=12 .erc field_tiles, got {content.FieldTiles.Count}");
		Assert.True(content.FieldReactions.Count >= 6, $"Expected >=6 .erc field_reactions, got {content.FieldReactions.Count}");

		// 2. Verify scripts/altersphere_rules.ers loads & runs cleanly alongside custom [EraModule("AlterSphere")] script
		IReadOnlyList<string> discoveredScripts = EraScriptFileLocator.DiscoverScriptFiles();
		Assert.Contains(discoveredScripts, p => p.EndsWith("altersphere_rules.ers", StringComparison.OrdinalIgnoreCase));

		int gainedFavor = 0;
		using var svc = new AlterSphereService(initialContent: content, initialScripts: discoveredScripts, seedDefaultBoard: false);
		svc.BindWorldCallbacks(addNpcFavor: (_, d) => { gainedFavor += d; return gainedFavor; });

		// Custom EraScript dynamically registers a 7th Mod cross-field reaction via AlterSphere.register_reaction(...)!
		(bool ok, string err) = svc.RulesEngine.ExecuteSource("""
			const added = AlterSphere.register_reaction(
				"rx_solar_sanctuary_mod",
				"烈阳圣域 · Mod共振",
				"fusion",
				95,
				"flame_forge",
				"light_sanctum",
				"rule_solar_sanctuary_mod",
				"Mod脚本动态规则：炎光双重爆发",
				55,
				15,
				20
			)
			export function check_altersphere_mod_active() {
				return AlterSphere.has_reaction("rx_solar_sanctuary_mod") ? 1 : 0
			}
			""", "mod_altersphere_test.ers");
		Assert.True(ok, $"EraScript AlterSphere module failed: {err}");

		var forge = svc.GrantTileCardToHand(AlterSphereCatalog.TileSolarForge);
		var sanctum = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);
		Assert.True(svc.PlaceFromHand(forge.InstanceId, 1, 1).Success);
		Assert.True(svc.PlaceFromHand(sanctum.InstanceId, 2, 1).Success);

		Assert.True(svc.RulesEngine.TryInvokeInt("check_altersphere_mod_active", out int activeFlag));
		Assert.Equal(1, activeFlag);

		// Verify scripts/altersphere_rules.ers duel modifier hook executes cleanly
		var grave = svc.GrantTileCardToHand(AlterSphereCatalog.TileGraveSealValley);
		var undead = svc.GrantTileCardToHand(AlterSphereCatalog.TileUndeadDomain);
		Assert.True(svc.PlaceFromHand(grave.InstanceId, 0, 0).Success);
		Assert.True(svc.PlaceFromHand(undead.InstanceId, 0, 1).Success);
		AlterSphereDuelModifierBundle bundle = svc.BuildDuelModifierBundle(0, 0);
		Assert.Contains("墓地苏生受限", bundle.ScriptOverrideNote);

		// 3. Verify Gal JointDuty (+20% yield & favor) and Light RPG ExploreTileNode (ReconstructionLevel growth)
		int dpBeforeDuty = svc.GetSnapshot().Cells.Single(c => c.X == 2 && c.Y == 1).ProjectedDpYield;
		AlterSphereActionOutcome galDuty = svc.InteractWithCharacterOnTile(2, 1, "aria", AlterSphereGalActionKind.JointDuty);
		Assert.True(galDuty.Success);
		Assert.True(galDuty.GrantedFavor > 0);
		Assert.Equal(galDuty.GrantedFavor, gainedFavor);
		Assert.True(galDuty.Snapshot.Cells.Single(c => c.X == 2 && c.Y == 1).ProjectedDpYield > dpBeforeDuty);

		// Repeated RPG exploration levels up protagonist ReconstructionLevel cleanly
		svc.ExploreTileNode(0, 1, partnerNpcId: "aria");
		svc.ExploreTileNode(0, 1, partnerNpcId: "aria");
		Assert.True(svc.GetSnapshot().ReconstructionLevel >= 2);
	}

	[Fact]
	public void DuelBackendAndSaveLoadRoundTrip_PreservesAlterSphereGridAndAppliesDuelModifiers()
	{
		using AlterSphereService svc = CreateEmptyService();
		var ocean = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 2, progress: 30);
		var sunken = svc.GrantTileCardToHand(AlterSphereCatalog.TileSunkenMetropolis, level: 3, progress: 80);
		Assert.True(svc.PlaceFromHand(ocean.InstanceId, 1, 1).Success);
		Assert.True(svc.PlaceFromHand(sunken.InstanceId, 1, 2).Success);
		Assert.True(svc.SetTileLock(1, 1, true, "剧情节点锁定").Success);

		AlterSphereSaveData exported = svc.ExportSaveData();

		// Import into fresh service instance and verify exact restoration + idempotent derived state
		using AlterSphereService restored = CreateEmptyService();
		restored.ImportSaveData(exported);

		AlterSphereSnapshot snap = restored.GetSnapshot();
		Assert.Equal(2, snap.PlacedTileCount);
		AlterSphereCellSnapshot c1 = snap.Cells.Single(c => c.X == 1 && c.Y == 1);
		AlterSphereCellSnapshot c2 = snap.Cells.Single(c => c.X == 1 && c.Y == 2);
		Assert.True(c1.IsLocked);
		Assert.Equal(2, c1.Level);
		Assert.Equal(30, c1.Progress);
		Assert.Equal(3, c2.Level);
		Assert.Equal(80, c2.Progress);
		Assert.Contains(snap.ActiveReactions, r => r.ReactionId == AlterSphereCatalog.ReactionAbyssalTrench);

		// Verify DuelBridge handoff receives exact AlterSphere modifier bundle
		var bridge = new EraDuelBridgeService(new EraMonsterGenderRegistry());
		AlterSphereDuelModifierBundle bundle = restored.BuildDuelModifierBundle(1, 1, partnerNpcId: "aria");
		bridge.SetActiveAlterSphereModifiers(bundle);
		Assert.NotNull(bridge.ActiveAlterSphereModifiers);
		Assert.True(bridge.ActiveAlterSphereModifiers!.AppliesWaterPressure);
		Assert.Equal(AlterSphereResonanceTier.Initial, bridge.ActiveAlterSphereModifiers.ResonanceTier);
		Assert.Equal("aria", bridge.ActiveAlterSphereModifiers.PartnerNpcId);
	}

	[Fact]
	public void OptionalManagement_HandsOffAutoSettlesCyclesWithoutConfirmAndEmptyBoardNeverSoftlocks()
	{
		int walletDp = 0;
		using AlterSphereService svc = CreateEmptyService();
		svc.BindWorldCallbacks(
			addWorldDp: (dp, _) => { walletDp += dp; return walletDp; },
			getWorldDp: () => walletDp);

		// 1. Completely empty board in default OptionalStandard mode still yields baseline passive upkeep & debt credit (never softlocks/bankrupts)
		long debtBeforeEmptyCycle = svc.GetSnapshot().DebtLedger!.RemainingDebtDp;
		AlterSphereActionOutcome emptyCycle = svc.AdvanceCycle();
		Assert.True(emptyCycle.Success);
		Assert.True(walletDp > 0, "Empty board must grant passive hub upkeep DP so players who skip management never softlock.");
		Assert.True(emptyCycle.Snapshot.DebtLedger!.RemainingDebtDp < debtBeforeEmptyCycle);
		Assert.True(emptyCycle.Snapshot.DebtLedger.PaidViaManagementDp > 0);

		// 2. Place a tile and switch to HandsOffAuto -> AdvanceCycle auto-settles directly to wallet & debt, leaving PendingYieldDp == 0
		var ocean = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 2);
		Assert.True(svc.PlaceFromHand(ocean.InstanceId, 1, 1).Success);
		Assert.True(svc.SetManagementMode(AlterSphereManagementMode.HandsOffAuto).Success);
		Assert.Equal(AlterSphereManagementMode.HandsOffAuto, svc.GetSnapshot().ManagementMode);

		int walletBeforeAuto = walletDp;
		long mgmtPaidBeforeAuto = svc.GetSnapshot().DebtLedger!.PaidViaManagementDp;
		AlterSphereActionOutcome autoCycle = svc.AdvanceCycle();
		Assert.True(autoCycle.Success);
		Assert.True(walletDp > walletBeforeAuto);
		Assert.Equal(0, autoCycle.Snapshot.TotalPendingDpYield);
		Assert.True(autoCycle.Snapshot.DebtLedger!.PaidViaManagementDp > mgmtPaidBeforeAuto);

		// Because HandsOffAuto leaves 0 pending yield, retrieving the tile succeeds immediately WITHOUT confirmation popup!
		AlterSphereActionOutcome frictionlessRetrieve = svc.RetrieveToStash(1, 1, confirmForfeitPendingYield: false);
		Assert.True(frictionlessRetrieve.Success);
		Assert.False(frictionlessRetrieve.RequiresConfirmation);
	}

	[Fact]
	public void MultiRoute200MDebt_DuelExplorationBondCommissionManagementAndWalletAllReduceDebtIndependently()
	{
		int walletDp = 10_000;
		using AlterSphereService svc = CreateEmptyService();
		svc.BindWorldCallbacks(
			addWorldDp: (dp, _) => { walletDp += dp; return walletDp; },
			trySpendWorldDp: (cost, _) => { if (walletDp < cost) return false; walletDp -= cost; return true; },
			getWorldDp: () => walletDp);

		AlterSphereDebtLedgerSnapshot initialLedger = svc.GetSnapshot().DebtLedger!;
		Assert.Equal(AlterSphereSaveData.DefaultInitialDebtDp, initialLedger.InitialDebtDp);
		Assert.Equal(200_000_000L, initialLedger.RemainingDebtDp);
		Assert.False(initialLedger.IsDebtCleared);

		var light = svc.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum, level: 2);
		var ocean = svc.GrantTileCardToHand(AlterSphereCatalog.TileAzureOcean, level: 2);
		Assert.True(svc.PlaceFromHand(light.InstanceId, 1, 1).Success);
		Assert.True(svc.PlaceFromHand(ocean.InstanceId, 2, 1).Success);

		// Route 1: Duel Bounty (no management needed!)
		AlterSphereActionOutcome duelWin = svc.RecordTileDuelOutcome(1, 1, playerWon: true);
		Assert.True(duelWin.Success);
		Assert.Equal(AlterSphereDebtRoute.DuelBounty, duelWin.DebtRoute);
		Assert.True(duelWin.DebtPaidDp > 0);

		AlterSphereActionOutcome bounty = svc.SubmitDuelBountyForDebt(100_000, "箱庭冠军杯悬赏");
		Assert.True(bounty.Success);
		Assert.True(bounty.DebtPaidDp >= 2_500_000L);
		Assert.True(bounty.Snapshot.DebtLedger!.PaidViaDuelBountyDp >= bounty.DebtPaidDp);
		Assert.True(bounty.Snapshot.DebtLedger.MilestoneStage >= 1, "Crossing 1% (2M DP) should trigger Stage 1 debt milestone.");

		// Route 2: RPG Exploration / Relic Liquidation
		AlterSphereActionOutcome explore = svc.ExploreTileNode(2, 1, partnerNpcId: "aria");
		Assert.True(explore.Success);
		Assert.Equal(AlterSphereDebtRoute.Exploration, explore.DebtRoute);
		Assert.True(explore.DebtPaidDp > 0);
		Assert.True(explore.Snapshot.DebtLedger!.PaidViaExplorationDp == explore.DebtPaidDp);

		// Route 3: Gal Bond & Character Commissions (with same-day per-NPC anti-farm guard!)
		AlterSphereActionOutcome talk = svc.InteractWithCharacterOnTile(1, 1, "aria", AlterSphereGalActionKind.Talk);
		Assert.True(talk.Success);
		Assert.Equal(AlterSphereDebtRoute.BondCommission, talk.DebtRoute);
		Assert.True(talk.DebtPaidDp > 0);

		AlterSphereActionOutcome comm1 = svc.CompleteBondCommission(1, 1, "aria");
		Assert.True(comm1.Success);
		Assert.Equal(AlterSphereDebtRoute.BondCommission, comm1.DebtRoute);
		Assert.True(comm1.DebtPaidDp > talk.DebtPaidDp);

		// Same NPC same day must be rejected by anti-farm guard
		AlterSphereActionOutcome commDuplicate = svc.CompleteBondCommission(1, 1, "aria");
		Assert.False(commDuplicate.Success);

		// Advancing to Day 2 resets the same-day commission guard
		svc.AdvanceCycle(newDay: 2, newTimeSlot: AlterSphereTimeSlot.Morning);
		AlterSphereActionOutcome commNextDay = svc.CompleteBondCommission(1, 1, "aria");
		Assert.True(commNextDay.Success);

		// Route 4: Optional SLG Management -> ActiveTycoon beats OptionalStandard yield & debt reduction
		Assert.True(svc.SetManagementMode(AlterSphereManagementMode.OptionalStandard).Success);
		svc.AdvanceCycle();
		AlterSphereActionOutcome stdCollect = svc.CollectAllPendingYields();
		Assert.True(stdCollect.Success);
		long stdDebtPaid = stdCollect.DebtPaidDp;

		Assert.True(svc.SetManagementMode(AlterSphereManagementMode.ActiveTycoon).Success);
		svc.AdvanceCycle();
		AlterSphereActionOutcome tycoonCollect = svc.CollectAllPendingYields();
		Assert.True(tycoonCollect.Success);
		Assert.True(tycoonCollect.DebtPaidDp > stdDebtPaid, $"ActiveTycoon debt credit ({tycoonCollect.DebtPaidDp}) should exceed OptionalStandard ({stdDebtPaid}).");

		// Route 5: Manual Direct Wallet Repayment
		int walletBeforeRepay = walletDp;
		AlterSphereActionOutcome walletRepay = svc.RepayDebtFromWallet(5_000);
		Assert.True(walletRepay.Success);
		Assert.Equal(5_000L, walletRepay.DebtPaidDp);
		Assert.Equal(AlterSphereDebtRoute.DirectWallet, walletRepay.DebtRoute);
		Assert.Equal(walletBeforeRepay - 5_000, walletDp);
		Assert.Equal(5_000L, walletRepay.Snapshot.DebtLedger!.PaidViaDirectWalletDp);

		// Save/Load round-trip must preserve ManagementMode and all 5 debt route counters losslessly
		AlterSphereSaveData saved = svc.ExportSaveData();
		using AlterSphereService restored = CreateEmptyService();
		restored.ImportSaveData(saved);
		AlterSphereSnapshot restoredSnap = restored.GetSnapshot();
		Assert.Equal(AlterSphereManagementMode.ActiveTycoon, restoredSnap.ManagementMode);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.PaidViaDuelBountyDp, restoredSnap.DebtLedger!.PaidViaDuelBountyDp);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.PaidViaExplorationDp, restoredSnap.DebtLedger.PaidViaExplorationDp);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.PaidViaBondCommissionDp, restoredSnap.DebtLedger.PaidViaBondCommissionDp);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.PaidViaManagementDp, restoredSnap.DebtLedger.PaidViaManagementDp);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.PaidViaDirectWalletDp, restoredSnap.DebtLedger.PaidViaDirectWalletDp);
		Assert.Equal(walletRepay.Snapshot.DebtLedger.RemainingDebtDp, restoredSnap.DebtLedger.RemainingDebtDp);

		// Full debt clearance reaches Milestone Stage 5 and marks IsDebtCleared = true
		AlterSphereActionOutcome finalBounty = restored.SubmitDuelBountyForDebt(10_000_000, "终极世界锦标赛大奖");
		Assert.True(finalBounty.Success);
		Assert.True(finalBounty.Snapshot.DebtLedger!.IsDebtCleared);
		Assert.Equal(0L, finalBounty.Snapshot.DebtLedger.RemainingDebtDp);
		Assert.Equal(5, finalBounty.Snapshot.DebtLedger.MilestoneStage);
	}

	[Fact]
	public void EraScriptDebtHook_CustomizesRepaymentScalingAndCreditApi()
	{
		EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);
		IReadOnlyList<string> discoveredScripts = EraScriptFileLocator.DiscoverScriptFiles();
		using var svc = new AlterSphereService(initialContent: content, initialScripts: discoveredScripts, seedDefaultBoard: false);

		// Verify scripts/altersphere_rules.ers calc_altersphere_debt_repayment scales duel bounty cleanly
		AlterSphereActionOutcome scriptedBounty = svc.SubmitDuelBountyForDebt(1_000, "EraScript 赏金钩子验证");
		Assert.True(scriptedBounty.Success);
		Assert.Equal(26_500L, scriptedBounty.DebtPaidDp); // 1000 * 25 + recon_level(1) * 1500

		// Verify [EraModule("AlterSphere")] exposes get_remaining_debt, get_management_mode, and credit_debt_repayment
		(bool ok, string err) = svc.RulesEngine.ExecuteSource("""
			export function run_mod_debt_relief() {
				const mode = AlterSphere.get_management_mode()
				if (mode != "optional_standard") {
					return -1
				}
				const credited = AlterSphere.credit_debt_repayment(50000, "bond_commission", "Mod 剧情角色担保减免")
				return credited
			}
			""", "mod_debt_relief_test.ers");
		Assert.True(ok, $"EraScript debt module failed: {err}");
		Assert.True(svc.RulesEngine.TryInvokeInt("run_mod_debt_relief", out int modCredited));
		Assert.Equal(50_000, modCredited);
		Assert.Equal(50_000L, svc.GetSnapshot().DebtLedger!.PaidViaBondCommissionDp);
		Assert.Equal(200_000_000L - 26_500L - 50_000L, svc.GetSnapshot().DebtLedger!.RemainingDebtDp);
	}
}
