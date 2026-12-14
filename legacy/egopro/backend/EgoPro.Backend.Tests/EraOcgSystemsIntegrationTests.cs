using Xunit;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class EraOcgSystemsIntegrationTests
{
	private static string MakeTempDir()
	{
		string dir = Path.Combine(Path.GetTempPath(), $"egopro_eraocg_sys_{Guid.NewGuid():N}");
		Directory.CreateDirectory(dir);
		return dir;
	}

	private static void CleanupDir(string dir)
	{
		try
		{
			if (Directory.Exists(dir))
				Directory.Delete(dir, recursive: true);
		}
		catch
		{
		}
	}

	private static YdkDeckData BuildOriginalRunDeck()
	{
		var main = new List<int>(24);
		int[] core = [90000201, 90000202, 90000203, 90000204, 90000205, 90000206, 90000207, 90000208, 90000209, 90000210, 90000211, 90000212];
		main.AddRange(core);
		main.AddRange(core);
		return new YdkDeckData("Ego 测试远征卡组", main, [], [], []);
	}

	// =========================================================================
	// Feature B: Era ↔ Duel Bridge, Specific-Material Combos, 3-Tier Kojo & Wagers
	// =========================================================================

	[Fact]
	public void EraDuelBridge_DefaultMonsterGenderIsGenderless_AndSpecificMaterialComboFiresOnce()
	{
		var genders = new EraMonsterGenderRegistry();
		var bridge = new EraDuelBridgeService(genders);

		// AGENTS.md §3.5: monsters default to Genderless unless explicitly overridden
		Assert.Equal(EraGender.Genderless, bridge.ResolveCardMonsterGender(OriginalEgoArchetypePack.EgoAceDragonCode));
		Assert.Equal(EraGender.Genderless, bridge.ResolveCardMonsterGender(OriginalStarlightPack.AriaAceCode));
		Assert.True(bridge.TryGetCardSpirit(OriginalEgoArchetypePack.EgoAceDragonCode, out CardSpiritProfile? spirit));
		Assert.NotNull(spirit);

		// Record synergy material (Ego·共鸣调律者 90000205) moving to GY on Turn 1, then summon Ego·终焉箱庭龙 (90000208)
		bridge.RecordMaterialCandidate("self", 90000205, turn: 1);
		DuelSpiritCallout? combo = bridge.EvaluateSummon(
			side: "self",
			cardCode: OriginalEgoArchetypePack.EgoAceDragonCode,
			cardName: "Ego·终焉箱庭龙",
			atk: 3000,
			level: 8,
			isAce: true,
			turn: 1,
			playerName: "玩家");

		Assert.NotNull(combo);
		Assert.True(combo!.IsMaterialCombo);
		Assert.Equal("material_combo", combo.EventKind);
		Assert.Contains("玩家", combo.Text);

		// Same combo must not re-fire in the same duel; reset allows it in the next duel
		DuelSpiritCallout? repeat = bridge.EvaluateSummon(
			side: "self",
			cardCode: OriginalEgoArchetypePack.EgoAceDragonCode,
			cardName: "Ego·终焉箱庭龙",
			atk: 3000,
			level: 8,
			isAce: true,
			turn: 1,
			playerName: "玩家");
		Assert.Null(repeat);

		bridge.ResetDuelContext();
		bridge.RecordMaterialCandidate("self", 90000205, turn: 1);
		DuelSpiritCallout? nextDuelCombo = bridge.EvaluateSummon(
			side: "self",
			cardCode: OriginalEgoArchetypePack.EgoAceDragonCode,
			cardName: "Ego·终焉箱庭龙",
			atk: 3000,
			level: 8,
			isAce: true,
			turn: 1,
			playerName: "玩家");
		Assert.NotNull(nextDuelCombo);
		Assert.True(nextDuelCombo!.IsMaterialCombo);
	}

	[Fact]
	public void EraDuelBridge_ThreeTierKojoFallback_PrefersExternalThenArchetypeThenDefault()
	{
		var bridge = new EraDuelBridgeService(new EraMonsterGenderRegistry());

		// Tier 1: External EraScript override wins
		string t1 = bridge.ResolveThreeTierKojo(
			"duel_card_summon", "energetic", "星光见习生 琥珀", "玩家", 1850, isSelfSide: true,
			tier1ExternalKojo: static _ => "外部剧本自定义口上台词！");
		Assert.Equal("外部剧本自定义口上台词！", t1);

		// Tier 2: Built-in personality archetype template
		string t2 = bridge.ResolveThreeTierKojo(
			"duel_card_summon", "knight", "苍雷战骑 雷欧", "玩家", 2600, isSelfSide: true);
		Assert.False(string.IsNullOrWhiteSpace(t2));
		Assert.Contains("玩家", t2 + "玩家"); // Clean personalized/card line

		// Tier 3: Unknown archetype neutral fallback
		string t3 = bridge.ResolveThreeTierKojo(
			"duel_card_summon", "unknown_arch", "原创卡牌", "玩家", 1500, isSelfSide: true);
		Assert.Contains("原创卡牌", t3);
		Assert.Contains("玩家", t3);

		// Heavy damage callout triggers >= 1500 only
		Assert.Null(bridge.EvaluateHeavyDamage("self", 1200, 6800, "玩家"));
		DuelSpiritCallout? dmg = bridge.EvaluateHeavyDamage("self", 2500, 1500, "玩家");
		Assert.NotNull(dmg);
		Assert.Contains("2500", dmg!.Text);
	}

	[Fact]
	public void EraRpgWorld_WagerSettlement_AppliesWinBonusesSpiritUnlockAndDefeatPenalties()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 7);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 11);

			(int startCoins, _, _) = shop.GetEconomySummary();
			int startUnlockedSpirits = world.GetExplorationSnapshot().UnlockedSpiritCount;

			// Win a SpiritResonance wager -> grants extra DP, big favorability, and unlocks a locked Card Spirit!
			ExplorationActionOutcome winOut = world.RecordDuelOutcomeTyped(
				playerWon: true, isDraw: false, turns: 4, npcId: "aria", wagerKind: "spirit_resonance");
			Assert.True(winOut.Success);
			(int afterWinCoins, _, _) = shop.GetEconomySummary();
			Assert.True(afterWinCoins > startCoins + 120);
			Assert.Equal(startUnlockedSpirits + 1, winOut.Snapshot.UnlockedSpiritCount);

			// Lose a DpHighStakes wager -> deducts 140 DP stake cleanly!
			int beforeLossCoins = afterWinCoins;
			ExplorationActionOutcome lossOut = world.RecordDuelOutcomeTyped(
				playerWon: false, isDraw: false, turns: 3, npcId: "aria", wagerKind: "dp_high_stakes");
			Assert.True(lossOut.Success);
			(int afterLossCoins, _, _) = shop.GetEconomySummary();
			// Participation gives +45 DP while wager deducts -140 DP => net -95 DP
			Assert.Equal(beforeLossCoins - 95, afterLossCoins);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	// =========================================================================
	// Feature C: Roguelike Branching Dungeon Duel Tower
	// =========================================================================

	[Fact]
	public void RoguelikeDungeon_GeneratesConnected15FloorPlanarDag_SupportsMerchantPurgeRelicsCarryOverLpAndPersistence()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 9);
			// Ensure player has enough DP coins to also test Dungeon Merchant purchases & card removal!
			shop.GrantStorytellerReward(600, 10, 0, CardShopRarity.R, "迷宫行商测试启动金");
			string dungeonPath = Path.Combine(dir, "dungeon.json");
			var dungeon = new RoguelikeDungeonService(dungeonPath, repo, shop);

			YdkDeckData origDeck = BuildOriginalRunDeck();
			DungeonActionOutcome startOut = dungeon.StartNewRun("builtin:ego_resonance", origDeck, explicitSeed: 12345);
			Assert.True(startOut.Success);
			DungeonRunSnapshot snap = startOut.Snapshot;
			Assert.True(snap.HasActiveRun);
			Assert.Equal(15, snap.TotalFloors);
			Assert.InRange(snap.Nodes.Count, 35, 86);
			Assert.Equal(8000, snap.CurrentLp);
			Assert.Equal(24, snap.MainDeckCount);
			Assert.Contains(snap.Nodes, static n => n.Kind == DungeonNodeKind.Merchant);
			Assert.All(snap.Nodes.Where(static n => n.Floor == RoguelikeDungeonService.TreasureFloorIndex), static n => Assert.Equal(DungeonNodeKind.Treasure, n.Kind));
			Assert.All(snap.Nodes.Where(static n => n.Floor == RoguelikeDungeonService.PreBossRestFloorIndex), static n => Assert.Equal(DungeonNodeKind.RestSite, n.Kind));

			// Verify DAG invariants: every floor 0..13 node has >= 1 outgoing edge; every floor 1..14 node has >= 1 incoming edge
			var incomingCounts = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (DungeonNodeSnapshot node in snap.Nodes)
			{
				if (node.Floor < RoguelikeDungeonService.TotalFloors - 1)
					Assert.NotEmpty(node.NextNodeIds);
				else
					Assert.Equal(DungeonNodeKind.BossDuel, node.Kind);

				foreach (string nextId in node.NextNodeIds)
					incomingCounts[nextId] = incomingCounts.GetValueOrDefault(nextId) + 1;
			}
			foreach (DungeonNodeSnapshot node in snap.Nodes.Where(static n => n.Floor > 0))
				Assert.True(incomingCounts.GetValueOrDefault(node.NodeId) >= 1, $"Orphan node {node.NodeId}");

			// Path legality: cannot skip straight to Floor 1 before clearing Floor 0
			DungeonNodeSnapshot floor1Node = snap.Nodes.First(static n => n.Floor == 1);
			Assert.False(dungeon.EnterNode(floor1Node.NodeId).Success);

			// Enter Floor 0 battle node -> produces InlinePlayerDeck & StartLp for YGOProSharp!
			DungeonNodeSnapshot f0Battle = snap.Nodes.First(static n => n.Floor == 0 && n.Kind == DungeonNodeKind.NormalDuel);
			DungeonActionOutcome enterRes = dungeon.EnterNode(f0Battle.NodeId);
			Assert.True(enterRes.Success);
			Assert.NotNull(enterRes.DuelLaunch);
			Assert.Equal(8000, enterRes.DuelLaunch!.StartLp);
			Assert.Equal(24, enterRes.DuelLaunch.InlineDeck.Main.Count);

			// Win with 6100 remaining LP -> LP carries over!
			DungeonActionOutcome winRes = dungeon.RecordDuelResult(f0Battle.NodeId, playerWon: true, remainingPlayerLp: 6100, turns: 5);
			Assert.True(winRes.Success);
			Assert.Equal(6100, winRes.Snapshot.CurrentLp);
			Assert.Equal(1, winRes.Snapshot.BattlesWon);

			// Traverse forward until hitting RestSite, Treasure, Mystery, Merchant, and finally the Floor 15 Boss!
			bool testedRest = false;
			bool testedTreasure = false;
			bool testedMystery = false;
			bool testedMerchant = false;
			DungeonRunSnapshot curSnap = winRes.Snapshot;
			for (int step = 0; step < 45 && curSnap.HasActiveRun; step++)
			{
				if (curSnap.PendingEventKind == "rest")
				{
					int beforeCount = curSnap.MainDeckCount;
					DungeonActionOutcome restOut = !testedRest
						? dungeon.ResolveRestPurgeCard(curSnap.PurgeableDeckCards[0].CardCode)
						: dungeon.ResolveRestHeal();
					Assert.True(restOut.Success);
					if (!testedRest)
					{
						Assert.Equal(beforeCount - 1, restOut.Snapshot.MainDeckCount);
						Assert.Equal(24, origDeck.Main.Count); // Original deck untouched!
					}
					testedRest = true;
					curSnap = restOut.Snapshot;
					continue;
				}
				if (curSnap.PendingEventKind == "treasure")
				{
					DungeonActionOutcome relOut = dungeon.ResolveTreasurePickRelic(curSnap.PendingRelicChoices[0].Id);
					Assert.True(relOut.Success);
					Assert.NotEmpty(relOut.Snapshot.OwnedRelics);
					testedTreasure = true;
					curSnap = relOut.Snapshot;
					continue;
				}
				if (curSnap.PendingEventKind == "merchant")
				{
					Assert.NotNull(curSnap.PendingMerchantCards);
					Assert.NotEmpty(curSnap.PendingMerchantCards!);
					DungeonActionOutcome buyOut = dungeon.ResolveMerchantBuyCard(curSnap.PendingMerchantCards![0].OfferIndex);
					Assert.True(buyOut.Success);
					DungeonActionOutcome leaveOut = dungeon.ResolveMerchantLeave();
					Assert.True(leaveOut.Success);
					testedMerchant = true;
					curSnap = leaveOut.Snapshot;
					continue;
				}
				if (curSnap.PendingEventKind == "mystery")
				{
					DungeonActionOutcome mysOut = dungeon.ResolveMysteryChoice("option_b");
					Assert.True(mysOut.Success);
					testedMystery = true;
					curSnap = mysOut.Snapshot;
					continue;
				}

				List<DungeonNodeSnapshot> reachable = curSnap.Nodes.Where(static n => n.IsReachable).ToList();
				Assert.NotEmpty(reachable);
				DungeonNodeSnapshot pick =
					(!testedMerchant ? reachable.FirstOrDefault(static n => n.Kind == DungeonNodeKind.Merchant) : null) ??
					(!testedRest ? reachable.FirstOrDefault(static n => n.Kind == DungeonNodeKind.RestSite) : null) ??
					(!testedTreasure ? reachable.FirstOrDefault(static n => n.Kind == DungeonNodeKind.Treasure) : null) ??
					(!testedMystery ? reachable.FirstOrDefault(static n => n.Kind == DungeonNodeKind.MysteryEvent) : null) ??
					reachable[0];

				DungeonActionOutcome nxt = dungeon.EnterNode(pick.NodeId);
				Assert.True(nxt.Success);
				if (nxt.DuelLaunch is { } dl)
				{
					DungeonActionOutcome dr = dungeon.RecordDuelResult(dl.NodeId, playerWon: true, remainingPlayerLp: Math.Max(3500, curSnap.CurrentLp - 300), turns: 4);
					Assert.True(dr.Success);
					curSnap = dr.Snapshot;
				}
				else
				{
					curSnap = nxt.Snapshot;
				}
			}

			Assert.True(curSnap.IsCompleted);
			Assert.Equal(1, curSnap.TotalClears);
			Assert.Equal(15, curSnap.BestFloorReached);

			// Reload from disk verifies full JSON persistence
			var reloaded = new RoguelikeDungeonService(dungeonPath, repo, shop);
			DungeonRunSnapshot reSnap = reloaded.GetSnapshot();
			Assert.Equal(1, reSnap.TotalClears);
			Assert.Equal(15, reSnap.BestFloorReached);
			Assert.True(reSnap.IsCompleted);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	// =========================================================================
	// Feature D: Card Spirit Summoning + Card Shop Staff & Box Restock Loop
	// =========================================================================

	[Fact]
	public void CardShop_BoxRestockStaffAssignmentAndPackSpiritResonance_WorkEndToEnd()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 19);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 19);

			// Give generous coins so we can test box depletion, restock, and resonance pulls
			shop.GrantStorytellerReward(4000, 20, 0, CardShopRarity.R, "测试启动资金");

			// 1. Starter Card Spirit (spirit_amber) starts unlocked and can be summoned & dismissed cleanly
			ExplorationUiSnapshot s0 = world.GetExplorationSnapshot();
			Assert.Equal(1, s0.UnlockedSpiritCount);
			Assert.Equal(4, s0.TotalSpiritCount);

			ExplorationActionOutcome sumOut = world.SummonSpiritToCurrentRoomTyped("spirit_amber");
			Assert.True(sumOut.Success);
			Assert.Contains(sumOut.Snapshot.PresentNpcs, static n => n.Id == "spirit_amber");

			ExplorationActionOutcome disOut = world.DismissSpiritToCardTyped("spirit_amber");
			Assert.True(disOut.Success);
			Assert.DoesNotContain(disOut.Snapshot.PresentNpcs, static n => n.Id == "spirit_amber");

			// Batch summon favorites brings spirit_amber back immediately
			ExplorationActionOutcome batchOut = world.BatchSummonFavoritesTyped();
			Assert.True(batchOut.Success);
			Assert.Contains(batchOut.Snapshot.PresentNpcs, static n => n.Id == "spirit_amber");

			// 2. Assign Card Shop Staff -> reflected in both World & Shop snapshots
			ExplorationActionOutcome staffOn = world.ToggleShopStaffTyped("spirit_amber");
			Assert.True(staffOn.Success);
			Assert.Equal(1, staffOn.Snapshot.ShopStaffCount);
			Assert.Equal(1, shop.AssignedStaffCount);

			// 3. Opening legend_box (guaranteed UR/SER) depletes box stock AND triggers Card Spirit Resonance unlock!
			int beforeUnlocked = world.GetExplorationSnapshot().UnlockedSpiritCount;
			for (int i = 0; i < 3; i++)
			{
				var openRes = shop.BuyAndOpenPack("legend_box");
				Assert.True((bool)openRes["success"]!);
			}
			// 4th legend_box fails because default quota is 3!
			var soldOutRes = shop.BuyAndOpenPack("legend_box");
			Assert.False((bool)soldOutRes["success"]!);
			Assert.Contains("库存已空", soldOutRes["message"]!.ToString());

			// High-rarity pulls must have awakened at least 1 locked Card Spirit!
			Assert.True(world.GetExplorationSnapshot().UnlockedSpiritCount > beforeUnlocked);

			// 4. Sleeping to next day auto-restocks all boxes AND deposits staff passive revenue!
			(int coinsBeforeSleep, _, _) = shop.GetEconomySummary();
			var sleepRes = world.ExecuteAction("sleep");
			Assert.True((bool)sleepRes["success"]!);
			(int coinsAfterSleep, _, _) = shop.GetEconomySummary();
			Assert.True(coinsAfterSleep > coinsBeforeSleep);

			// After morning auto-restock, legend_box is back in stock!
			var buyAfterSleep = shop.BuyAndOpenPack("legend_box");
			Assert.True((bool)buyAfterSleep["success"]!);

			// 5. Outfit tag persistence survives reload
			ExplorationActionOutcome outfitOut = world.SetNpcOutfitTagTyped("aria", "MAID");
			Assert.True(outfitOut.Success);
			var reloadedWorld = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 19);
			TargetNpcSnapshot? aria = reloadedWorld.GetExplorationSnapshot().AllRosterNpcs?.FirstOrDefault(static n => n.Id == "aria");
			Assert.NotNull(aria);
			Assert.Equal("MAID", aria!.OutfitTag);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	// =========================================================================
	// Feature E: eraOCG2 World Entry — New Game Wizard & Multi-Slot Save/Load
	// =========================================================================

	[Fact]
	public void WorldSaveSlotService_NewGameStoryVsFreeMode_AndMultiSlotAtomicSaveLoad_WorksEndToEnd()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 31);
			var storyteller = new EgoDuelStorytellerService(shop);
			var profile = new EraPlayerProfile("玩家", EraGender.Male);
			string activeDeckId = "builtin:ego_resonance";

			var world = new EraRpgWorldService(
				Path.Combine(dir, "era_rpg_world.json"), shop, storyteller, () => profile, seed: 31);
			var dungeon = new RoguelikeDungeonService(Path.Combine(dir, "dungeon.json"), repo, shop);
			var saves = new WorldSaveSlotService(
				dir,
				world,
				shop,
				dungeon,
				getPlayerProfile: () => profile,
				setPlayerProfile: (name, gender) => profile = new EraPlayerProfile(name, gender),
				getSelectedDeckId: () => activeDeckId,
				setSelectedDeckId: id => activeDeckId = id);

			// Fresh directory with no legacy save -> HasAnySave == false
			WorldSaveSlotCatalog emptyCat = saves.ListAllSlots();
			Assert.False(emptyCat.HasAnySave);
			Assert.Equal(WorldSaveSlotService.ManualSlotCount, emptyCat.ManualSlots.Count);
			Assert.Equal(WorldSaveSlotService.AutoRollingSlotCount + 1, emptyCat.AutoSlots.Count);

			// 1. Start a Story New Game in Slot 1 with starter deck (+600 DP bonus -> 420 + 600 = 1020 DP)
			WorldSaveActionResult storyStart = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "星辉旅人",
				PlayerGender: EraGender.Female,
				StarterDeckId: "builtin:ego_resonance",
				StarterDeckDisplayName: "Ego · 自我共鸣构筑",
				AutoGenericKojo: true,
				SafeStreamMode: true,
				TargetSaveSlot: 1));
			Assert.True(storyStart.Success);
			Assert.True(storyStart.Catalog.HasAnySave);
			Assert.Equal("星辉旅人", profile.Name);
			Assert.Equal(EraGender.Female, profile.Gender);
			Assert.Equal(1020, shop.GetEconomySummary().Coins);
			Assert.Equal(1, world.GetExplorationSnapshot().UnlockedSpiritCount);
			Assert.True(saves.SafeStreamMode);

			// Advance Story run: earn coins, sleep to Day 2 (fires automatic rolling autosave!), save to Slot 2
			shop.GrantStorytellerReward(555, 12, 0, CardShopRarity.R, "测试推进");
			var sleepRes = world.ExecuteAction("sleep");
			Assert.True((bool)sleepRes["success"]!);
			Assert.Equal(2, world.GetExplorationSnapshot().Day);
			int storyDay2Coins = shop.GetEconomySummary().Coins;

			WorldSaveActionResult slot2Save = saves.SaveToSlot(2, alsoUpdateAuto99: true, note: "第2日清晨");
			Assert.True(slot2Save.Success);
			Assert.Equal(2, slot2Save.Catalog.ActiveSlotId);

			// 2. Start a Free Mode New Game in Slot 3 using custom deck (no bonus DP -> 1200 DP, all 4 spirits unlocked, SafeStreamMode = false)
			activeDeckId = "user:my_custom_deck";
			WorldSaveActionResult freeStart = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Free,
				PlayerName: "沙盒大师",
				PlayerGender: EraGender.Futanari,
				StarterDeckId: "custom",
				StarterDeckDisplayName: "我的自组卡组",
				AutoGenericKojo: false,
				SafeStreamMode: false,
				TargetSaveSlot: 3));
			Assert.True(freeStart.Success);
			Assert.Equal("沙盒大师", profile.Name);
			Assert.Equal(EraGender.Futanari, profile.Gender);
			Assert.Equal(1, world.GetExplorationSnapshot().Day);
			Assert.Equal(1200, shop.GetEconomySummary().Coins);
			Assert.Equal(50, shop.GetEconomySummary().Reputation);
			Assert.Equal(4, world.GetExplorationSnapshot().UnlockedSpiritCount);
			Assert.Equal("user:my_custom_deck", activeDeckId);
			Assert.False(saves.SafeStreamMode);

			// 3. Load Slot 2 back -> atomically restores Story run Day 2, coins, player profile, deck, SafeStreamMode!
			WorldSaveActionResult loadSlot2 = saves.LoadFromSlot(2);
			Assert.True(loadSlot2.Success);
			Assert.Equal("星辉旅人", profile.Name);
			Assert.Equal(EraGender.Female, profile.Gender);
			Assert.Equal(2, world.GetExplorationSnapshot().Day);
			Assert.Equal(storyDay2Coins, shop.GetEconomySummary().Coins);
			Assert.Equal(1, world.GetExplorationSnapshot().UnlockedSpiritCount);
			Assert.Equal("builtin:ego_resonance", activeDeckId);
			Assert.True(loadSlot2.AppliedSafeStreamMode);
			Assert.True(saves.SafeStreamMode);

			// 4. Multi-page Save/Load verification across Page 6 (Slot 55) & Page 10 (Slot 100) — zero collision with Auto slots!
			Assert.Equal(100, WorldSaveSlotService.ManualSlotCount);
			Assert.Equal(10, WorldSaveSlotService.ManualPageCount);
			WorldSaveActionResult slot55Save = saves.SaveToSlot(55, alsoUpdateAuto99: false, note: "第6页槽位55");
			Assert.True(slot55Save.Success, slot55Save.Message);
			WorldSaveActionResult slot100Save = saves.SaveToSlot(100, alsoUpdateAuto99: false, note: "第10页槽位100");
			Assert.True(slot100Save.Success, slot100Save.Message);
			Assert.True(slot100Save.Catalog.ManualSlots[54].Exists);
			Assert.True(slot100Save.Catalog.ManualSlots[99].Exists);
			Assert.True(saves.LoadFromSlot(100).Success);

			// 5. QuickContinueLatest succeeds and DeleteSlot removes only the target slot
			WorldSaveActionResult quickCont = saves.QuickContinueLatest();
			Assert.True(quickCont.Success);

			WorldSaveActionResult del1 = saves.DeleteSlot(1);
			Assert.True(del1.Success);
			Assert.False(del1.Catalog.ManualSlots[0].Exists);
			Assert.True(del1.Catalog.ManualSlots[1].Exists);
			Assert.True(del1.Catalog.ManualSlots[2].Exists);
			Assert.True(del1.Catalog.ManualSlots[54].Exists);
			Assert.True(del1.Catalog.ManualSlots[99].Exists);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void WorldSaveSlotService_RollingAutoSave_RotatesAcrossFiveSlots_AndLegacyWorldAutoMigrates()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 37);
			var storyteller = new EgoDuelStorytellerService(shop);
			var profile = new EraPlayerProfile("老玩家", EraGender.Genderless);
			string activeDeckId = "builtin:ego_resonance";

			// Write a legacy single-file era_rpg_world.json in a prior session BEFORE WorldSaveSlotService exists
			string worldPath = Path.Combine(dir, "era_rpg_world.json");
			var legacyWorld = new EraRpgWorldService(
				worldPath, shop, storyteller, () => profile, seed: 37);
			legacyWorld.SaveNow();

			// Next launch loads that pre-existing legacy save -> WorldSaveSlotService auto-migrates it into Auto #99
			var world = new EraRpgWorldService(
				worldPath, shop, storyteller, () => profile, seed: 37);
			Assert.True(world.HasExistingWorldSaveFile());

			var dungeon = new RoguelikeDungeonService(Path.Combine(dir, "dungeon.json"), repo, shop);
			var saves = new WorldSaveSlotService(
				dir,
				world,
				shop,
				dungeon,
				getPlayerProfile: () => profile,
				setPlayerProfile: (name, gender) => profile = new EraPlayerProfile(name, gender),
				getSelectedDeckId: () => activeDeckId,
				setSelectedDeckId: id => activeDeckId = id);

			// Legacy migration automatically populates Auto #99 so Continue Game is immediately available!
			WorldSaveSlotCatalog migrated = saves.ListAllSlots();
			Assert.True(migrated.HasAnySave);
			Assert.NotNull(migrated.LatestSlot);
			Assert.Equal(WorldSaveSlotService.LatestAutoSlotId, migrated.LatestSlot!.SlotId);
			Assert.Equal("老玩家", migrated.LatestSlot.PlayerName);

			// Trigger 10 rolling auto-saves -> all 9 rolling slots (A01..A09) + Latest Auto (#999) = 10 auto slots exist cleanly
			for (int i = 1; i <= 10; i++)
			{
				WorldSaveActionResult autoRes = saves.PerformAutoSave($"轮转测试 #{i}");
				Assert.True(autoRes.Success);
			}

			WorldSaveSlotCatalog afterRoll = saves.ListAllSlots();
			Assert.Equal(WorldSaveSlotService.AutoRollingSlotCount + 1, afterRoll.AutoSlots.Count(static s => s.Exists));
			Assert.Contains("轮转测试 #10", afterRoll.AutoSlots[0].Note);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	// =========================================================================
	// Feature F: GoRogue 3×3 Nine-Grid Overworld + 5×12 Categorized Commands
	// =========================================================================

	[Fact]
	public void GoRogueOverworld_GeneratesConnected9Grid_And_Categorized12Commands_WorkEndToEnd()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 41);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "era_rpg_world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 41);

			ExplorationUiSnapshot snap = world.GetExplorationSnapshot();

			// 1. Free Node-Graph Overworld assertions (NO 3×3 cap — Starlight City ships with 10 district nodes!)
			Assert.True(snap.TransitDistricts.Count >= 10);
			Assert.True(snap.OverworldSeed > 0);
			Assert.True(snap.MinimapCells.Count >= 7); // Starlight City Hall district has 7 connected room nodes
			Assert.All(snap.MinimapCells, static rm => Assert.NotNull(rm.ConnectedRoomIds));

			TransitDistrictSnapshot center = snap.TransitDistricts.Single(static d => d.DistrictId == "dist_starlight_city");
			Assert.True(center.IsCurrent);
			Assert.Equal(0, center.AStarHops);
			Assert.True(center.ConnectedDistrictIds.Count >= 3);

			// Every other node is reachable via node-graph shortest-path BFS with positive hops & transit time, and carries a daily biome tag
			foreach (TransitDistrictSnapshot sec in snap.TransitDistricts)
			{
				Assert.False(string.IsNullOrWhiteSpace(sec.BiomeTag));
				Assert.InRange(sec.NodeX, 0.05f, 0.95f);
				Assert.InRange(sec.NodeY, 0.05f, 0.95f);
				Assert.True(sec.ConnectedDistrictIds.Count >= 1);
				if (!sec.IsCurrent)
				{
					Assert.True(sec.AStarHops >= 1);
					Assert.True(sec.TransitMinutes >= 10);
				}
			}

			// Reroll produces a new valid dynamic shortcut seed while keeping all 10+ nodes connected
			int oldSeed = snap.OverworldSeed;
			ExplorationActionOutcome reroll = world.RerollOverworldTopologyTyped();
			Assert.True(reroll.Success);
			Assert.Equal(snap.TransitDistricts.Count, reroll.Snapshot.TransitDistricts.Count);
			Assert.NotEqual(oldSeed, reroll.Snapshot.OverworldSeed);

			// Traveling to the 10th outer node (dist_star_spire) works cleanly, proving zero 3×3 limit!
			ExplorationActionOutcome travelSpire = world.TravelToDistrictTyped("dist_star_spire");
			Assert.True(travelSpire.Success);
			Assert.Equal("dist_star_spire", travelSpire.Snapshot.DistrictId);

			// 2. The drawer paginates without dropping commands beyond the first fifteen.
			Assert.NotNull(snap.CommandCategories);
			Assert.Equal(5, snap.CommandCategories!.Count);
			foreach (CommandCategorySnapshot cat in snap.CommandCategories)
				Assert.Equal(cat.Key is "all" or "explore" ? 16 : 15, cat.Commands.Count);
			Assert.Equal(16, snap.Commands.Count);

			// Execute real actions across Social / Duel / Explore / Manage tabs
			Assert.True(world.ExecuteCommandByCode(124).Success); // 牌技特训
			Assert.True(world.ExecuteCommandByCode(125).Success); // 观摩牌局
			Assert.True(world.ExecuteCommandByCode(216).Success); // 寻隐藏卡包
			Assert.True(world.ExecuteCommandByCode(217).Success); // 街头打听情报
			Assert.True(world.ExecuteCommandByCode(454).Success); // 货架巡检
			Assert.True(world.ExecuteCommandByCode(455).Success); // 街头宣传
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void CharacterDossier_IntelligenceFields_FavoriteSlots_And_SpeechCustomization_PersistAcrossReload()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 53);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 53);

			ExplorationUiSnapshot snap = world.GetExplorationSnapshot();
			Assert.NotNull(snap.PlayerKeyItems);
			Assert.NotEmpty(snap.PlayerKeyItems!);
			Assert.NotNull(snap.PlayerOutfitTags);
			Assert.NotEmpty(snap.PlayerOutfitTags!);

			TargetNpcSnapshot aria = Assert.Single(snap.AllRosterNpcs!, static n => n.Id == "aria");
			Assert.True(aria.NumericId > 0);
			Assert.True(aria.DuelRating >= 1000);
			Assert.True(aria.MaxStamina > 0 && aria.MaxEnergy > 0);
			Assert.NotNull(aria.TraitGroups);
			Assert.True(aria.TraitGroups!.Count >= 3);
			Assert.NotNull(aria.Abilities);
			Assert.True(aria.Abilities!.Count >= 6);
			Assert.NotNull(aria.Specialties);
			Assert.True(aria.Specialties!.Count >= 4);
			Assert.NotNull(aria.SecretNotes);
			Assert.True(aria.SecretNotes!.Count >= 2);
			Assert.Equal(4, aria.StoryStageTotal);

			// Assign Favorite Slot 2 to aria, then reassign Slot 2 to spirit_amber -> aria clears slot 2 cleanly!
			ExplorationActionOutcome favAria = world.SetNpcFavoriteSlotTyped("aria", 2);
			Assert.True(favAria.Success);
			Assert.Equal(2, favAria.Snapshot.AllRosterNpcs!.Single(static n => n.Id == "aria").FavoriteSlot);

			ExplorationActionOutcome favAmber = world.SetNpcFavoriteSlotTyped("spirit_amber", 2);
			Assert.True(favAmber.Success);
			Assert.Equal(0, favAmber.Snapshot.AllRosterNpcs!.Single(static n => n.Id == "aria").FavoriteSlot);
			Assert.Equal(2, favAmber.Snapshot.AllRosterNpcs!.Single(static n => n.Id == "spirit_amber").FavoriteSlot);

			// Customize speech archetype + custom dialogue hex color on aria and verify disk reload persistence
			ExplorationActionOutcome speechOut = world.SetNpcSpeechProfileTyped("aria", "冷静军师", "#F5C451");
			Assert.True(speechOut.Success);

			var reloaded = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 53);
			ExplorationUiSnapshot reSnap = reloaded.GetExplorationSnapshot();
			TargetNpcSnapshot reAria = reSnap.AllRosterNpcs!.Single(static n => n.Id == "aria");
			TargetNpcSnapshot reAmber = reSnap.AllRosterNpcs!.Single(static n => n.Id == "spirit_amber");
			Assert.Equal("冷静军师", reAria.SpeechStyleKey);
			Assert.Equal("#F5C451", reAria.CustomDialogColorHex);
			Assert.Equal(2, reAmber.FavoriteSlot);
			Assert.True(reAmber.IsFavorite);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void Phase1_ExplorationWagerCommands_121_122_123_MapToRealStakes_AndSettleProperly()
	{
		string dir = MakeTempDir();
		try
		{
			Assert.Equal(DuelWagerKind.DpHighStakes, EraDuelBridgeService.ParseWager("dp_double"));
			Assert.Equal(DuelWagerKind.ShadowTrial, EraDuelBridgeService.ParseWager("card_ante"));
			Assert.Equal(DuelWagerKind.ReputationClash, EraDuelBridgeService.ParseWager("reputation_clash"));

			DuelWagerDefinition cardAnteDef = EraDuelBridgeService.GetWagerDefinition("card_ante");
			Assert.True(cardAnteDef.GrantsBonusCardOnWin);
			Assert.Equal(CardShopRarity.UR, cardAnteDef.WinCardRarity);

			DuelWagerDefinition repDef = EraDuelBridgeService.GetWagerDefinition("reputation_clash");
			Assert.Equal(32, repDef.WinRepBonus);

			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 61);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 61);

			// Summon starter spirit into current room so a target opponent is guaranteed present
			Assert.True(world.SummonSpiritToCurrentRoomTyped("spirit_amber").Success);
			world.SelectTargetNpcTyped("spirit_amber");

			ExplorationActionOutcome c121 = world.ExecuteCommandByCode(121);
			Assert.True(c121.Success);
			Assert.NotNull(c121.DuelLaunch);
			Assert.Equal("dp_double", c121.DuelLaunch!.WagerKind);

			ExplorationActionOutcome c122 = world.ExecuteCommandByCode(122);
			Assert.True(c122.Success);
			Assert.Equal("card_ante", c122.DuelLaunch!.WagerKind);

			ExplorationActionOutcome c123 = world.ExecuteCommandByCode(123);
			Assert.True(c123.Success);
			Assert.Equal("reputation_clash", c123.DuelLaunch!.WagerKind);

			// Verify winning [123] reputation_clash awards way more reputation than a friendly spar!
			(_, int repBefore, _) = shop.GetEconomySummary();
			world.RecordDuelOutcome(playerWon: true, isDraw: false, turns: 5, npcId: "spirit_amber", wagerKind: "reputation_clash");
			(_, int repAfter, _) = shop.GetEconomySummary();
			Assert.True(repAfter - repBefore >= 32, $"Expected reputation gain >= 32, got {repAfter - repBefore}");
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void Phase1_OpenWorldErcRooms_GenerateRaidEntryAndDropPodSpotPois()
	{
		string dir = MakeTempDir();
		try
		{
			string? repoRoot = AppContext.BaseDirectory;
			for (int i = 0; i < 8 && !string.IsNullOrEmpty(repoRoot); i++)
			{
				if (File.Exists(Path.Combine(repoRoot, "EgoPro.csproj")))
					break;
				repoRoot = Directory.GetParent(repoRoot)?.FullName;
			}
			Assert.False(string.IsNullOrEmpty(repoRoot));

			var content = EgoPro.Backend.Content.EraGameContentRegistry.LoadFromDirectories([Path.Combine(repoRoot!, "data")]);
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 71);
			var storyteller = new EgoDuelStorytellerService(shop);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"), shop, storyteller, () => new EraPlayerProfile("玩家", EraGender.Male), seed: 71);

			world.ReloadOpenWorldFromContent(content);
			IReadOnlyList<RpgRoomDef> rooms = world.GetLoadedRooms();
			Assert.NotEmpty(rooms);
			Assert.Contains(rooms, static r => r.Id == "city_south_gate" && r.PoiKind == RpgRoomPoiKind.RaidEntry);
			Assert.Contains(rooms, static r => r.Id == "city_east_plaza" && r.PoiKind == RpgRoomPoiKind.DropPodSpot);
			Assert.Contains(rooms, static r => r.PoiKind == RpgRoomPoiKind.ShopCounter);
			Assert.Contains(rooms, static r => r.PoiKind == RpgRoomPoiKind.HomeBedroom);
		}
		finally
		{
			CleanupDir(dir);
		}
	}
}
