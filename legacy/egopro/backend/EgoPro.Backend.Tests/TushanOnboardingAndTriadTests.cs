using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class TushanOnboardingAndTriadTests
{
	[Fact]
	public void MultiFormTriadArchetypes_LoadFromErcWithGenderlessMonstersAndValidLuaScripts()
	{
		EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);

		// 1. Verify all 3 Multi-Form Original Archetype Starter Decks are loaded from data/cards/10_triad/decks/
		string[] expectedDecks =
		[
			EgoOriginalTriadCatalog.DeckIdAstralMecha,
			EgoOriginalTriadCatalog.DeckIdLyraMagica,
			EgoOriginalTriadCatalog.DeckIdChronoDragon,
		];
		foreach (string deckId in expectedDecks)
		{
			EraStarterDeckDef? deck = content.StarterDecks.FirstOrDefault(d =>
				string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase));
			Assert.NotNull(deck);
			Assert.Equal(40, deck!.MainCardCodes.Count);
			Assert.Contains(EgoOriginalTriadCatalog.CardBlankPactPrototype, deck.MainCardCodes);
			Assert.Contains(EgoOriginalTriadCatalog.CardEgoAwakeningArray, deck.MainCardCodes);
			Assert.Contains(EgoOriginalTriadCatalog.CardDarkEchoBacklash, deck.MainCardCodes);
			Assert.Contains(EgoOriginalTriadCatalog.CardSharedOriginMirror, deck.MainCardCodes);
		}

		// 2. Verify every monster in 90000301..90000340 defaults strictly to EraGender.Genderless
		var triadCards = content.Cards.Where(static c => c.Id >= 90000301 && c.Id <= 90000340).ToList();
		Assert.Equal(34, triadCards.Count);
		foreach (EraCardDef card in triadCards)
		{
			bool isMonster = (card.Type & 0x1) != 0;
			if (isMonster)
				Assert.Equal(EraGender.Genderless, card.Gender);
			Assert.False(string.IsNullOrWhiteSpace(card.EffectScriptFile), $"Card {card.Id} missing Lua script.");
		}

		// 3. Verify all 34 Lua scripts are discovered and loaded by OriginalStarlightPack.CreateScriptProvider
		InMemoryScriptProvider provider = OriginalStarlightPack.CreateScriptProvider(content);
		foreach (EraCardDef card in triadCards)
		{
			Assert.True(provider.TryGetScript($"c{card.Id}.lua", out byte[] luaBytes), $"Missing Lua script c{card.Id}.lua in script provider.");
			Assert.NotEmpty(luaBytes);
		}

		// 4. Verify OriginalEgoArchetypePack exposes all 3 starter deck builders
		Assert.Equal(40, OriginalEgoArchetypePack.CreateAstralMechaDeck(content).Main.Count);
		Assert.Equal(40, OriginalEgoArchetypePack.CreateLyraMagicaDeck(content).Main.Count);
		Assert.Equal(40, OriginalEgoArchetypePack.CreateChronoDragonDeck(content).Main.Count);
	}

	[Fact]
	public void EgoAwakeningSummonValidation_ChecksSynchroAlignmentOverlaySubstratesAndFieldHandDeckMaterials()
	{
		// Valid Field + Deck material alignment (Lv4 + Lv4 = 8, 2 substrates, 1 from Deck) for Astral Mecha Colossus
		EgoAwakeningCheckResult okMecha = EgoOriginalTriadCatalog.ValidateEgoAwakeningSummon(
			EgoOriginalTriadCatalog.CardMechaAwakeningColossus,
			[
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardMechaBase, 4, EgoOriginalTriadCatalog.SetcodeAstralMecha, EgoMaterialSourceMask.Field, IsResonanceOrAwakeningUnit: true),
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardMechaAssault, 4, EgoOriginalTriadCatalog.SetcodeAstralMecha, EgoMaterialSourceMask.Deck),
			]);
		Assert.True(okMecha.CanAwaken);
		Assert.Equal(8, okMecha.AlignedLevelSum);
		Assert.Equal(2, okMecha.OverlaySubstrateCount);
		Assert.True(okMecha.UsedDeckMaterial);

		// Valid Blank Card + Hand material for Magical Girl Awakening Diva
		EgoAwakeningCheckResult okMagica = EgoOriginalTriadCatalog.ValidateEgoAwakeningSummon(
			EgoOriginalTriadCatalog.CardMagicaAwakeningDiva,
			[
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardBlankPactPrototype, 4, EgoOriginalTriadCatalog.SetcodeSingularityCore, EgoMaterialSourceMask.Field, IsResonanceOrAwakeningUnit: true),
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardMagicaCrimson, 4, EgoOriginalTriadCatalog.SetcodeLyraMagica, EgoMaterialSourceMask.Hand),
			]);
		Assert.True(okMagica.CanAwaken);

		// Reject >1 Deck material pull
		EgoAwakeningCheckResult tooManyDeck = EgoOriginalTriadCatalog.ValidateEgoAwakeningSummon(
			EgoOriginalTriadCatalog.CardDragonAwakeningSovereign,
			[
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardDragonBase, 4, EgoOriginalTriadCatalog.SetcodeChronoDragon, EgoMaterialSourceMask.Deck),
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardDragonFuture, 4, EgoOriginalTriadCatalog.SetcodeChronoDragon, EgoMaterialSourceMask.Deck),
			]);
		Assert.False(tooManyDeck.CanAwaken);

		// Reject level mismatch (Synchro alignment failure: 4 + 3 != 8)
		EgoAwakeningCheckResult badLevel = EgoOriginalTriadCatalog.ValidateEgoAwakeningSummon(
			EgoOriginalTriadCatalog.CardDragonAwakeningSovereign,
			[
				new EgoAwakeningMaterialCandidate(EgoOriginalTriadCatalog.CardDragonBase, 4, EgoOriginalTriadCatalog.SetcodeChronoDragon, EgoMaterialSourceMask.Field),
				new EgoAwakeningMaterialCandidate(90000205, 3, EgoOriginalTriadCatalog.SetcodeSingularityCore, EgoMaterialSourceMask.Hand),
			]);
		Assert.False(badLevel.CanAwaken);
	}

	[Fact]
	public void TushanThreeSistersAndApartment_LoadFromErcWithStrictDifferentiationFromRyugu()
	{
		EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);

		EraCharaDef? qingzhi = content.Characters.FirstOrDefault(c => c.Id == "tushan_qingzhi");
		EraCharaDef? feiying = content.Characters.FirstOrDefault(c => c.Id == "tushan_feiying");
		EraCharaDef? ruotao = content.Characters.FirstOrDefault(c => c.Id == "tushan_ruotao");

		Assert.NotNull(qingzhi);
		Assert.NotNull(feiying);
		Assert.NotNull(ruotao);

		Assert.Contains("低马尾", qingzhi!.Bio);
		Assert.Contains("高挑纤秾", qingzhi.Bio);
		Assert.Contains("高马尾", feiying!.Bio);
		Assert.Contains("紧致健美", feiying.Bio);
		Assert.Contains("双马尾", ruotao!.Bio);
		Assert.Contains("娇小玲珑", ruotao.Bio);

		// Strict differentiation check: zero overlap with Ryugu Three Sisters lore
		foreach (EraCharaDef sister in new[] { qingzhi, feiying, ruotao })
		{
			Assert.DoesNotContain("银白", sister.Bio);
			Assert.DoesNotContain("冰蓝", sister.Bio);
			Assert.DoesNotContain("超乳", sister.Bio);
			Assert.DoesNotContain("未亡人", sister.Bio);
			Assert.DoesNotContain("虚拟主播", sister.Bio);
			Assert.Equal("scripts/kojo/tushan_onboarding.erk", sister.KojoScript);
		}

		// Verify Tushan Apartment 204 & 3 starter missions exist
		Assert.Contains(content.Rooms, r => r.RoomId == "tushan_apt_204" && r.CanSleep);
		Assert.Contains(content.Missions, m => m.Id == "tushan_register_duelist");
		Assert.Contains(content.Missions, m => m.Id == "tushan_crisis_deck_adapt");
		Assert.Contains(content.Missions, m => m.Id == "tushan_first_debt_payment");
	}

	[Fact]
	public void MonthlyDebtCollection_TriggersAtDay30_SupportsInterestRolloverAndAllThreeTushanReliefs()
	{
		int walletDp = 500;
		var favorByNpc = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

		EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);
		IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles();
		using var svc = new AlterSphereService(initialContent: content, initialScripts: scripts, seedDefaultBoard: false);
		svc.BindWorldCallbacks(
			addWorldDp: (dp, _) => { walletDp += dp; return walletDp; },
			trySpendWorldDp: (cost, _) => { if (walletDp < cost) return false; walletDp -= cost; return true; },
			addNpcFavor: (npc, delta) => { favorByNpc[npc] = favorByNpc.GetValueOrDefault(npc) + delta; return favorByNpc[npc]; },
			getWorldDp: () => walletDp);

		// Day 1: bill is not due yet
		Assert.False(svc.GetSnapshot().DebtLedger!.MonthlyBillDuePending);
		Assert.Equal(30, svc.GetSnapshot().DebtLedger!.NextCollectionDay);

		// Advance clock to Day 30 -> triggers 1st Monthly Collection!
		AlterSphereActionOutcome day30 = svc.AdvanceCycle(newDay: 30, newTimeSlot: AlterSphereTimeSlot.Morning);
		Assert.True(day30.Success);
		Assert.True(day30.Snapshot.DebtLedger!.MonthlyBillDuePending);
		Assert.Equal(1, day30.Snapshot.DebtLedger.MonthlyCollectionCount);
		Assert.True(day30.Snapshot.DebtLedger.MonthlyMinimumDueDp >= 50_000L);

		// 1. Interest Rollover extends deadline by 30 days with zero softlock
		AlterSphereActionOutcome rollover = svc.ResolveMonthlyCollection(AlterSphereDebtReliefKind.InterestRolloverExtend);
		Assert.True(rollover.Success);
		Assert.False(rollover.Snapshot.DebtLedger!.MonthlyBillDuePending);
		Assert.Equal(1, rollover.Snapshot.DebtLedger.InterestRolloverCount);
		Assert.True(rollover.Snapshot.DebtLedger.AccruedInterestDp > 0);
		Assert.Equal(60, rollover.Snapshot.DebtLedger.NextCollectionDay);
		long interestAfterRollover = rollover.Snapshot.DebtLedger.AccruedInterestDp;

		// 2. Day 60 -> Qingzhi Interest Restructure waives accrued interest & adds Qingzhi favor
		svc.AdvanceCycle(newDay: 60, newTimeSlot: AlterSphereTimeSlot.Morning);
		Assert.True(svc.GetSnapshot().DebtLedger!.MonthlyBillDuePending);
		AlterSphereActionOutcome qzRes = svc.ResolveMonthlyCollection(AlterSphereDebtReliefKind.QingzhiInterestRestructure);
		Assert.True(qzRes.Success);
		Assert.False(qzRes.Snapshot.DebtLedger!.MonthlyBillDuePending);
		Assert.True(qzRes.Snapshot.DebtLedger.AccruedInterestDp < interestAfterRollover);
		Assert.True(qzRes.DebtPaidDp > 0);
		Assert.True(favorByNpc.GetValueOrDefault("tushan_qingzhi") > 0);

		// 3. Day 90 -> Feiying Duel Offset wipes interest + pays DuelBounty principal + Feiying favor
		svc.AdvanceCycle(newDay: 90, newTimeSlot: AlterSphereTimeSlot.Morning);
		AlterSphereActionOutcome fyRes = svc.ResolveMonthlyCollection(AlterSphereDebtReliefKind.FeiyingDuelOffset);
		Assert.True(fyRes.Success);
		Assert.Equal(AlterSphereDebtRoute.DuelBounty, fyRes.DebtRoute);
		Assert.True(fyRes.DebtPaidDp > 0);
		Assert.True(favorByNpc.GetValueOrDefault("tushan_feiying") > 0);

		// 4. Day 120 -> Ruotao Commission Offset waives interest + grants 120 DP allowance + Ruotao favor
		int walletBeforeRuotao = walletDp;
		svc.AdvanceCycle(newDay: 120, newTimeSlot: AlterSphereTimeSlot.Morning);
		AlterSphereActionOutcome rtRes = svc.ResolveMonthlyCollection(AlterSphereDebtReliefKind.RuotaoCommissionOffset);
		Assert.True(rtRes.Success);
		Assert.Equal(120, rtRes.GrantedDp);
		Assert.True(walletDp >= walletBeforeRuotao + 120);
		Assert.True(favorByNpc.GetValueOrDefault("tushan_ruotao") > 0);

		// 5. Save/Load round-trip preserves monthly collection & rollover state losslessly
		AlterSphereSaveData exported = svc.ExportSaveData();
		using AlterSphereService restored = new(initialContent: content, initialScripts: scripts, seedDefaultBoard: false);
		restored.ImportSaveData(exported);
		AlterSphereDebtLedgerSnapshot ledger = restored.GetSnapshot().DebtLedger!;
		Assert.Equal(4, ledger.MonthlyCollectionCount);
		Assert.Equal(1, ledger.InterestRolloverCount);
		Assert.Equal(150, ledger.NextCollectionDay);
	}

	[Fact]
	public async Task TushanNewGameOnboardingAndCrisisSelection_EndToEndEraScriptVnFlow()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"EgoPro_TushanTest_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);
		try
		{
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(null);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles();
			string? onboardingErk = scripts.FirstOrDefault(p => p.EndsWith("tushan_onboarding.erk", StringComparison.OrdinalIgnoreCase));
			Assert.NotNull(onboardingErk);

			var cardShop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				OriginalStarlightPack.CreateNamedCardRepository(content),
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(cardShop, content: content);
			var player = new EraPlayerProfile { Name = "红帽路人", Gender = EraGender.Male };
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				cardShop,
				storyteller,
				() => player,
				seed: 101,
				initialContent: content);
			world.AttachWorldScripts(scripts);

			string? adoptedDeckFromHook = null;
			var recordedMissions = new List<string>();
			world.OnCrisisStarterDeckAdopted = deckId =>
			{
				adoptedDeckFromHook = deckId;
				var ydk = OriginalEgoArchetypePack.CreateAstralMechaDeck(content);
				cardShop.SeedDeckCardsIntoInventory([..ydk.Main, ..ydk.Extra, ..ydk.Side]);
				return content.StarterDecks.Single(d => d.Id == deckId).Title;
			};
			world.OnMissionProgressRecorded = (mId, _) => recordedMissions.Add(mId);

			// 1. ResetForNewGame marks onboarding pending and anchors Tushan sisters
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				"红帽路人",
				EraGender.Male,
				EgoOriginalTriadCatalog.DeckIdAstralMecha));
			Assert.Equal("pending_intro", world.GetTushanOnboardingStage());

			// 2. Run actual scripts/kojo/tushan_onboarding.erk through native EraVnTheaterEngine!
			using var vn = new EraVnTheaterEngine(world, () => world.GetExplorationSnapshot());
			EraVnLineState? line = await vn.StartEventAsync(onboardingErk!, "tushan_newgame_onboarding", isFilePath: true);
			Assert.NotNull(line);

			// Step through dialogue until registration choice ("sign_register")
			int guard = 0;
			while (line is not null && line.Choices.Count == 0 && guard++ < 40)
				line = await vn.AdvanceAsync();

			Assert.NotNull(line);
			Assert.Contains(line!.Choices, c => c.Id == "sign_register");

			// Choose registration -> triggers World.complete_duelist_registration() and enters Opening Crisis
			line = await vn.SelectChoiceAsync("sign_register");
			Assert.Equal("crisis_active", world.GetTushanOnboardingStage());
			Assert.Contains("tushan_register_duelist", recordedMissions);

			// Step through Opening Crisis until 3-archetype choice ("mecha" / "magica" / "dragon")
			guard = 0;
			while (line is not null && line.Choices.Count == 0 && guard++ < 40)
				line = await vn.AdvanceAsync();

			Assert.NotNull(line);
			Assert.Contains(line!.Choices, c => c.Id == "mecha");
			Assert.Contains(line.Choices, c => c.Id == "magica");
			Assert.Contains(line.Choices, c => c.Id == "dragon");

			// Select Tokusatsu Mecha ("mecha") -> adopts builtin:astral_mecha & completes onboarding!
			line = await vn.SelectChoiceAsync("mecha");
			Assert.Equal(EgoOriginalTriadCatalog.DeckIdAstralMecha, adoptedDeckFromHook);
			Assert.Equal("completed", world.GetTushanOnboardingStage());
			Assert.Contains("tushan_crisis_deck_adapt", recordedMissions);
			IReadOnlyDictionary<int, int> owned = cardShop.GetOwnedCardCountsByCode();
			Assert.True(owned.GetValueOrDefault(EgoOriginalTriadCatalog.CardBlankPactPrototype) >= 1);
			Assert.Equal(2, owned.GetValueOrDefault(EgoOriginalTriadCatalog.CardMechaAwakeningColossus));

			// Finish aftermath cleanly by choosing free_explore
			guard = 0;
			while (line is not null && line.Choices.Count == 0 && guard++ < 40)
				line = await vn.AdvanceAsync();
			if (line is { Choices.Count: > 0 })
				await vn.SelectChoiceAsync("free_explore");
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}
}
