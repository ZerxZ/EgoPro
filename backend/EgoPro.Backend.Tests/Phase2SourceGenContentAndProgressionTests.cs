using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.Core;

namespace EgoPro.Backend.Tests;

public sealed class Phase2SourceGenContentAndProgressionTests
{
	[Fact]
	public void SourceGeneratedErcRegistry_LoadsAllExternalizedDataTablesWithZeroDiagnostics()
	{
		EraGameContentRegistry.InvalidateCache();
		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();

		Assert.Empty(snap.Diagnostics);
		var sky = Assert.Single(snap.UiThemes, t => t.Id == LauncherUserSettings.DefaultUiTheme);
		Assert.True(sky.IsLight && sky.Colors.Count >= 53);
		Assert.Equal("#ADD8E6", sky.Colors["BgCyberTop"]);
		Assert.Equal("#B8D0E1", sky.Colors["BgCyberBot"]);
		Assert.Equal("#9FBFDC", sky.Colors["BgSettingCard"]);
		Assert.Equal("#69A5D3", sky.Colors["Accent"]);
		var white = Assert.Single(snap.UiThemes, t => t.Id == "azure");
		Assert.True(white.IsLight);
		Assert.Equal("#006EAD", white.Colors["Accent"]);
		var dark = snap.UiThemes.Where(t => t.Id is "midnight" or "dusk" or "pine").ToArray();
		Assert.All(dark, t => Assert.False(t.IsLight));
		Assert.Equal(3, dark.Select(t => t.Colors["BgModalTop"]).Distinct().Count());
		Assert.Equal(3, dark.Select(t => t.Colors["Accent"]).Distinct().Count());
		Assert.Contains(snap.UiEntries, e => e.Kind == "map_art" && e.Art == "dist_home_shop");
		foreach (string id in new[] { "lagoon", "iris" })
		{
			var accent = Assert.Single(snap.UiThemes, t => t.Id == id);
			Assert.True(accent.IsLight);
			Assert.Equal(white.Colors["TextPrimary"], accent.Colors["TextPrimary"]);
			Assert.Equal(white.Colors["BgModalTop"], accent.Colors["BgModalTop"]);
			Assert.NotEqual(white.Colors["Accent"], accent.Colors["Accent"]);
		}
		Assert.Contains(snap.UiEntries, e => e.Kind == "banner" && e.Action == "deck");
		Assert.Equal(59, snap.Cards.Count);
		Assert.True(snap.StarterDecks.Count >= 6);
		Assert.Equal(10, snap.BiomeAffixes.Count);
		Assert.Equal(6, snap.DuelWagers.Count);
		Assert.Equal(16, snap.CardSpirits.Count);
		Assert.Equal(3, snap.MaterialCombos.Count);
		Assert.Equal(23, snap.Cosmetics.Count);
		Assert.Equal(5, snap.SoloGates.Count);
		Assert.Equal(14, snap.SoloNodes.Count);
		Assert.True(snap.Missions.Count >= 9);
		Assert.True(snap.TalentSchemas.Count >= 38);
		Assert.Equal(15, snap.AbilitySchemas.Count);
		Assert.Equal(25, snap.StatSchemas.Count);
		Assert.True(snap.Commands.Count >= 48);

		// Verify ErcCharacterSchemaCatalog hydrates cleanly from data/schema/characters/ + data/schema/cast_traits/ (+ any custom project .erc talents!)
		Assert.Equal(5, ErcCharacterSchemaCatalog.CharacterCategories.Count);
		Assert.Equal(5, ErcCharacterSchemaCatalog.TalentCategories.Count);
		Assert.Equal(snap.TalentSchemas.Count, ErcCharacterSchemaCatalog.Talents.Count);
		// 工作台按角色逐个校验。每个随项目提供的特质都应能在编辑器中勾选并保存。
		var castTraits = snap.Characters.SelectMany(c => c.Talents ?? []).Distinct(StringComparer.Ordinal).ToArray();
		Assert.NotEmpty(castTraits);
		Assert.All(castTraits, key => Assert.Contains(snap.TalentSchemas, t => t.Key == key));
		Assert.Equal(15, ErcCharacterSchemaCatalog.Abilities.Count);

		// Verify DeckCosmeticsCatalog & EraDuelBridgeService hydrate from .erc
		Assert.True(DeckCosmeticsCatalog.BuiltInCases.Count >= 6);
		Assert.True(DeckCosmeticsCatalog.BuiltInProtectors.Count >= 6);
		Assert.True(DeckCosmeticsCatalog.BuiltInFields.Count >= 6);
		Assert.True(DeckCosmeticsCatalog.BuiltInMates.Count >= 5);
		Assert.Equal(6, EraDuelBridgeService.WagerCatalog.Count);
		Assert.Equal(DuelWagerKind.DpHighStakes, EraDuelBridgeService.ParseWager("dp_double"));
		Assert.Equal(DuelWagerKind.BoosterPack, EraDuelBridgeService.ParseWager("pack"));
		Assert.Equal(DuelWagerKind.ShadowTrial, EraDuelBridgeService.ParseWager("card_ante"));
	}

	[Fact]
	public void ExternalCardLuaScripts_All16OriginalEffectScriptsLoadFromDisk()
	{
		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
		InMemoryScriptProvider scripts = OriginalStarlightPack.CreateScriptProvider(snap);

		int[] expectedEffectCardCodes =
		[
			90000109, 90000110,
			90000201, 90000202, 90000203, 90000205, 90000206, 90000207, 90000208,
			90000209, 90000210, 90000211, 90000212, 90000213, 90000214, 90000215,
		];

		foreach (int code in expectedEffectCardCodes)
		{
			string scriptName = $"c{code}.lua";
			Assert.True(scripts.TryGetScript(scriptName, out byte[] luaBytes), $"Expected external Lua script {scriptName}");
			Assert.NotEmpty(luaBytes);
		}
	}

	[Fact]
	public void SourceGeneratedErcRegistry_SupportsDefaultsExtendsAndModIncrementalOverrides()
	{
		string tempRoot = Path.Combine(Path.GetTempPath(), $"egopro_p2_erc_{Guid.NewGuid():N}");
		string baseDataDir = Path.Combine(tempRoot, "data", "duel");
		string modDir = Path.Combine(tempRoot, "mods", "01_balance_patch");
		string modDataDir = Path.Combine(modDir, "data", "duel");
		Directory.CreateDirectory(baseDataDir);
		Directory.CreateDirectory(modDataDir);

		try
		{
			File.WriteAllText(Path.Combine(baseDataDir, "wagers.erc"), """
				defaults("duel_wager")
				    set_accent("#38E1FF")
				    set_card_rarity("SR")

				duel_wager("base_trial")
				    set_kind("friendly")
				    set_label("基础试炼")
				    set_short_badge("试炼")
				    set_reward_summary("基础奖励")
				    set_risk_summary("无风险")
				    set_win_dp(100)
				    add_aliases("trial_a", "trial_b")

				duel_wager("elite_trial")
				    extends("base_trial")
				    set_label("精英试炼")
				    set_win_dp(250)
				""");

			// Mod overrides ONLY win_dp and removes one alias while preserving inherited accent/reward_summary/other aliases!
			File.WriteAllText(Path.Combine(modDataDir, "patch.erc"), """
				duel_wager("elite_trial")
				    set_win_dp(420)
				    remove_aliases("trial_a")
				    add_aliases("trial_elite")
				""");

			EraGameContentSnapshot snap = EraGameContentRegistry.LoadFromDirectories(
			[
				Path.Combine(tempRoot, "data"),
				Path.Combine(modDir, "data"),
			]);
			Assert.Empty(snap.Diagnostics);
			Assert.Equal(2, snap.DuelWagers.Count);

			EraDuelWagerDef elite = snap.DuelWagers.Single(w => w.Id == "elite_trial");
			Assert.Equal("精英试炼", elite.Label);
			Assert.Equal("#38E1FF", elite.AccentHex); // from defaults("duel_wager")
			Assert.Equal("SR", elite.WinCardRarity); // from defaults("duel_wager")
			Assert.Equal("基础奖励", elite.RewardSummary); // inherited from extends("base_trial")
			Assert.Equal(420, elite.WinDpBonus); // overridden by Mod
			Assert.DoesNotContain("trial_a", elite.ResolvedAliases);
			Assert.Contains("trial_b", elite.ResolvedAliases);
			Assert.Contains("trial_elite", elite.ResolvedAliases);
		}
		finally
		{
			if (Directory.Exists(tempRoot))
				Directory.Delete(tempRoot, recursive: true);
		}
	}

	[Fact]
	public void DeclarativeCommandMatrix_IncludesEveryConfiguredActionAcrossPages()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p2_cmds_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				OriginalStarlightPack.CreateNamedCardRepository());
			var st = new EgoDuelStorytellerService(shop, seed: 7);
			var player = new EraPlayerProfile("玩家", EraGender.Female);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				st,
				() => player,
				seed: 11);

			ExplorationUiSnapshot snap = world.GetExplorationSnapshot();
			Assert.NotNull(snap.CommandCategories);
			Assert.Equal(5, snap.CommandCategories!.Count);
			foreach (CommandCategorySnapshot cat in snap.CommandCategories)
			{
				var codes = world.RegisteredEraCommands.Where(c => c.CategoryId == cat.Key || c.ResolvedExtraCategories.Contains(cat.Key))
					.Select(c => c.Code);
				Assert.Equal(codes, cat.Commands.Select(c => c.Code));
			}
			Assert.Equal(8, snap.RadialCommands.Count);
			Assert.Contains(snap.Commands, static c => c.Code == 430);
			Assert.Contains(snap.Commands, static c => c.Code == 605); // VN Theater directly accessible on 'all' tab
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void StoryModeOwnedCardPool_SeedsStarterDeckEnforcesOwnedLimitsAndLeavesFreeModeUnrestricted()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p2_storypool_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var namedRepo = OriginalStarlightPack.CreateNamedCardRepository();
			var cardRepo = OriginalStarlightPack.CreateCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(tempDir, "shop.json"), namedRepo, deterministicSeed: 12);
			var st = new EgoDuelStorytellerService(shop, seed: 12);
			var profile = new EraPlayerProfile("玩家", EraGender.Genderless);
			string selectedDeckId = "builtin:ego_resonance";
			var world = new EraRpgWorldService(Path.Combine(tempDir, "world.json"), shop, st, () => profile, seed: 12);
			var dungeon = new RoguelikeDungeonService(Path.Combine(tempDir, "dungeon.json"), namedRepo, shop);
			var saves = new WorldSaveSlotService(
				tempDir,
				world,
				shop,
				dungeon,
				getPlayerProfile: () => profile,
				setPlayerProfile: (n, g) => profile = new EraPlayerProfile(n, g),
				getSelectedDeckId: () => selectedDeckId,
				setSelectedDeckId: id => selectedDeckId = id);

			// 1. Start Story Mode New Game with builtin:ego_resonance -> seeds starter deck into shop inventory
			WorldSaveActionResult startRes = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "玩家",
				PlayerGender: EraGender.Genderless,
				StarterDeckId: "builtin:ego_resonance",
				TargetSaveSlot: 1));
			Assert.True(startRes.Success);
			Assert.Equal(EraWorldGameMode.Story, world.CurrentGameMode);

			IReadOnlyDictionary<int, int> owned = shop.GetOwnedCardCountsByCode();
			Assert.True(owned.GetValueOrDefault(OriginalEgoArchetypePack.EgoAceDragonCode, 0) >= 1);

			// 2. Create an editable DeckEditSession bound to Story Mode OwnedCardLimits
			var mount = new ExternalDataMount(explicitRoot: tempDir, allowAutoDetect: false);
			var banlists = BanlistCatalog.LoadFromSources([], []);
			var workspace = new DeckWorkspaceService(Path.Combine(tempDir, "decks"), mount, namedRepo, cardRepo, banlists);
			DeckEditSession session = workspace.CreateNewDeck("故事构筑测试");
			session.OwnedCardLimits = new Dictionary<int, int>
			{
				[90000201] = 2, // Player owns only 2 copies of 90000201, and 0 copies of 90000101
			};

			Assert.True(session.TryAddCard(90000201).Success);
			Assert.True(session.TryAddCard(90000201).Success);
			DeckMutationResult thirdCopy = session.TryAddCard(90000201);
			Assert.False(thirdCopy.Success);
			Assert.Contains("持有 2 张", thirdCopy.Message);

			DeckMutationResult unownedCard = session.TryAddCard(90000101);
			Assert.False(unownedCard.Success);
			Assert.Contains("尚未持有", unownedCard.Message);

			// 3. Clearing OwnedCardLimits (Free Mode / Main Lobby) immediately allows full 3 copies
			session.OwnedCardLimits = null;
			Assert.True(session.TryAddCard(90000201).Success);
			Assert.True(session.TryAddCard(90000101).Success);
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void LobbyProgressionService_PersistsSoloClearsAndMissionClaimsAndGrantsRealPacksAndDp()
	{
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_p2_lobbyprog_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);
		string shopPath = Path.Combine(tempDir, "shop.json");
		string progPath = Path.Combine(tempDir, "lobby_progression.json");

		try
		{
			var namedRepo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(shopPath, namedRepo, deterministicSeed: 55);
			var prog = new LobbyProgressionService(progPath, shop);

			(int coinsStart, _, _) = shop.GetEconomySummary();
			int totalOwnedBefore = shop.GetOwnedCardCountsByCode().Values.Sum();

			// 1. Launch a practice solo node -> completes immediately on first clear & grants DP
			LobbyRewardClaimResult? pracReward = prog.RecordSoloNodeLaunched("sl_prac_1");
			Assert.NotNull(pracReward);
			Assert.True(pracReward!.Success);
			Assert.True(pracReward.TotalCoinsGained > 0);

			// Second launch of the same practice node must NOT double-grant first-clear rewards
			Assert.Null(prog.RecordSoloNodeLaunched("sl_prac_1"));

			// 2. Launch a duel solo node (sl_duel_2 rewards +260 DP + ego_resonance_pack) and win the duel
			Assert.Null(prog.RecordSoloNodeLaunched("sl_duel_2"));
			LobbyRewardClaimResult? duelReward = prog.NotifyDuelFinished(playerWon: true, isDraw: false, isSolitaire: false);
			Assert.NotNull(duelReward);
			Assert.True(duelReward!.Success);
			Assert.True(duelReward.TotalCoinsGained >= 260);
			Assert.Equal(1, duelReward.TotalPacksGranted);
			Assert.Equal(5, duelReward.TotalCardsPulled);

			// 3. Claim all unlocked missions (visit_mission, play_duel, solo_practice, clear_solo_duel)
			LobbyRewardClaimResult claimAll = prog.ClaimAllMissions();
			Assert.True(claimAll.Success);
			Assert.True(claimAll.ClaimedCount >= 3);
			Assert.True(claimAll.TotalCoinsGained > 0);

			(int coinsAfter, _, _) = shop.GetEconomySummary();
			int totalOwnedAfter = shop.GetOwnedCardCountsByCode().Values.Sum();
			Assert.True(coinsAfter > coinsStart + 400);
			Assert.True(totalOwnedAfter >= totalOwnedBefore + 5);

			// 4. Reload LobbyProgressionService from disk -> completed solo nodes & claimed missions persist!
			var reloaded = new LobbyProgressionService(progPath, shop);
			IReadOnlyList<LobbySoloGateView> gates = reloaded.GetSoloGates(hasExternalEraScript: false);
			LobbySoloGateView introGate = gates.Single(g => g.Id == "gate_starlight_intro");
			Assert.True(introGate.Nodes.Single(n => n.Id == "sl_prac_1").Completed);
			Assert.True(introGate.Nodes.Single(n => n.Id == "sl_duel_2").Completed);

			IReadOnlyList<LobbyMissionView> missions = reloaded.GetMissions();
			Assert.True(missions.Single(m => m.Id == "play_duel").Claimed);
			Assert.True(missions.Single(m => m.Id == "clear_solo_duel").Claimed);
			Assert.False(reloaded.ClaimAllMissions().Success); // Nothing left unclaimed!
		}
		finally
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, recursive: true);
		}
	}
}
