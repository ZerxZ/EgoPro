using Xunit;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class PlayerPortraitSaveAndStoryDeckTests
{
	private static string MakeTempDir(string prefix = "egopro_portrait_save_test_")
	{
		string dir = Path.Combine(Path.GetTempPath(), $"{prefix}{Guid.NewGuid():N}");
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
			// Best-effort temp cleanup on Windows.
		}
	}

	private static string FindRepoRoot()
	{
		string? dir = AppContext.BaseDirectory;
		while (!string.IsNullOrEmpty(dir))
		{
			if (File.Exists(Path.Combine(dir, "project.godot")))
				return dir;
			dir = Path.GetDirectoryName(dir);
		}
		return Directory.GetCurrentDirectory();
	}

	// Minimal valid 1×1 PNG bytes for custom/mod portrait file tests
	private static readonly byte[] s_tinyPng = Convert.FromBase64String(
		"iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

	[Fact]
	public void PlayerPortraitCatalog_Bundled12Portraits_CustomImportDelete_AndModDiscovery()
	{
		string repoRoot = FindRepoRoot();
		Assert.Equal(12, PlayerPortraitCatalog.BuiltInPortraits.Count);

		// Verify every bundled res:// PNG exists on disk inside assets/portraits/player/
		foreach (PlayerPortraitOption opt in PlayerPortraitCatalog.BuiltInPortraits)
		{
			Assert.StartsWith("res://assets/portraits/player/", opt.ResourcePath, StringComparison.OrdinalIgnoreCase);
			string rel = opt.ResourcePath["res://".Length..].Replace('/', Path.DirectorySeparatorChar);
			string fullPath = Path.Combine(repoRoot, rel);
			Assert.True(File.Exists(fullPath), $"Bundled player portrait missing on disk: {fullPath}");
		}

		string dir = MakeTempDir();
		try
		{
			string savesDir = Path.Combine(dir, "saves");
			string modsDir = Path.Combine(dir, "mods");
			string modPortraitDir = Path.Combine(modsDir, "demo_portrait_mod", "assets", "portraits", "player", "female");
			Directory.CreateDirectory(modPortraitDir);
			File.WriteAllBytes(Path.Combine(modPortraitDir, "mod_starlight_girl.png"), s_tinyPng);

			string externalSrc = Path.Combine(dir, "my_hero_stand.png");
			File.WriteAllBytes(externalSrc, s_tinyPng);

			var catalog = new PlayerPortraitCatalog(savesDir, projectRootDir: dir, modsRootDir: modsDir);

			// Built-ins + 1 Mod portrait
			IReadOnlyList<PlayerPortraitOption> all = catalog.ListAllPortraits();
			Assert.Equal(13, all.Count);
			Assert.Contains(all, p => p.SourceKind == "mod" && p.ModId == "demo_portrait_mod" && p.GenderTag == "female");

			// Male filter includes 6 male + 1 neutral ("any") = 7
			IReadOnlyList<PlayerPortraitOption> maleList = catalog.ListPortraits("male");
			Assert.Equal(7, maleList.Count);

			// Female filter includes 5 female + 1 neutral ("any") + 1 female mod = 7
			IReadOnlyList<PlayerPortraitOption> femaleList = catalog.ListPortraits("female");
			Assert.Equal(7, femaleList.Count);

			// Import custom portrait into saves/custom_portraits/player/male/
			var (ok, _, imported) = catalog.ImportCustomPortrait(externalSrc, "male");
			Assert.True(ok);
			Assert.NotNull(imported);
			Assert.Equal("custom", imported!.SourceKind);
			Assert.Equal("male", imported.GenderTag);
			Assert.True(File.Exists(imported.FilePath!));

			IReadOnlyList<PlayerPortraitOption> customAndMod = catalog.ListPortraits("custom");
			Assert.Equal(2, customAndMod.Count);
			Assert.Contains(customAndMod, p => p.Id == imported.Id);

			// Delete custom portrait cleanly
			Assert.True(catalog.DeleteCustomPortrait(imported.Id));
			Assert.False(File.Exists(imported.FilePath!));
			Assert.Single(catalog.ListPortraits("custom"));
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void TwoTierSaveHierarchy_UnlimitedCharacters_UnlimitedManualSlots_AndMax10PeriodicAutoSave()
	{
		string dir = MakeTempDir();
		try
		{
			INamedCardRepository repo = OriginalStarlightPack.CreateNamedCardRepository();
			var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), repo, deterministicSeed: 101);
			var storyteller = new EgoDuelStorytellerService(shop);
			EraPlayerProfile profile = new("玩家", EraGender.Male, PlayerPortraitCatalog.DefaultMalePortraitId);
			var world = new EraRpgWorldService(
				Path.Combine(dir, "world.json"),
				shop,
				storyteller,
				() => profile,
				seed: 101);
			var dungeon = new RoguelikeDungeonService(Path.Combine(dir, "dungeon.json"), repo, shop);
			string activeDeckId = "builtin:ego_resonance";

			var saves = new WorldSaveSlotService(
				savesRootDir: Path.Combine(dir, "saves"),
				world: world,
				cardShop: shop,
				dungeon: dungeon,
				getPlayerProfile: () => profile,
				setPlayerProfile: (name, gender) => profile = new EraPlayerProfile(name, gender, profile.PortraitId),
				getSelectedDeckId: () => activeDeckId,
				setSelectedDeckId: id => activeDeckId = id,
				setPlayerProfileWithPortrait: (name, gender, portraitId) =>
					profile = new EraPlayerProfile(name, gender, string.IsNullOrWhiteSpace(portraitId) ? PlayerPortraitCatalog.ResolveDefaultPortraitId(gender) : portraitId));

			// 1. Create 3 independent characters (Tier 1 unlimited character profiles)
			WorldSaveActionResult c1 = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "星辉少年",
				PlayerGender: EraGender.Male,
				PlayerPortraitId: "builtin:male_03_cool",
				CreateNewCharacter: true));
			Assert.True(c1.Success);
			string char1Id = c1.AppliedCharacterId;
			Assert.False(string.IsNullOrWhiteSpace(char1Id));

			// Save beyond old 100-slot cap -> manual slots are unlimited!
			shop.GrantStorytellerReward(777, 0, 0, CardShopRarity.R, "测试资金");
			WorldSaveActionResult mNew = saves.CreateNewManualSlot("进度二");
			Assert.True(mNew.Success);
			Assert.Equal(2, mNew.SlotMeta!.SlotId);

			WorldSaveActionResult m105 = saves.SaveManualSlot(105, note: "超百档位测试");
			Assert.True(m105.Success);
			Assert.Equal(105, m105.SlotMeta!.SlotId);

			WorldSaveActionResult m120 = saves.SaveManualSlot(120, note: "无限槽位验证");
			Assert.True(m120.Success);
			Assert.Equal(120, m120.SlotMeta!.SlotId);
			Assert.Equal(121, m120.Catalog.NextManualSlotId);
			Assert.Contains(m120.Catalog.ExistingManualSlots!, s => s.SlotId == 120 && s.Exists);
			Assert.Contains(m120.Catalog.ExistingManualSlots!, s => s.SlotId == 105 && s.Exists);

			// 2. Auto-save strictly capped at 10 even after 15 triggers!
			for (int i = 0; i < 15; i++)
			{
				WorldSaveActionResult autoRes = saves.PerformAutoSave($"轮转测试 #{i + 1}");
				Assert.True(autoRes.Success);
			}
			WorldSaveSlotCatalog catAfterAuto = saves.ListAllSlots(char1Id);
			Assert.Equal(WorldSaveSlotService.MaxAutoSaveCount, catAfterAuto.AutoSlots.Count);
			Assert.Equal(10, catAfterAuto.AutoSlots.Count(static s => s.Exists));
			string autoDir = Path.Combine(dir, "saves", "characters", char1Id, "auto");
			int autoFilesOnDisk = Directory.EnumerateFiles(autoDir, "*.json").Count();
			Assert.True(autoFilesOnDisk <= 10, $"Auto-save disk count must never exceed 10, found {autoFilesOnDisk}");

			// 3. Periodic 10-minute (600s) auto-save cadence
			Assert.Null(saves.TickPeriodicAutoSave(599.0));
			Assert.Equal(1, saves.SecondsUntilNextAutoSave);
			WorldSaveActionResult? periodic = saves.TickPeriodicAutoSave(2.0);
			Assert.NotNull(periodic);
			Assert.True(periodic!.Success);
			Assert.Equal(600, saves.SecondsUntilNextAutoSave);

			// 4. Create Character 2 (Female) and Character 3 (Male), verify total 3 isolated character archives
			WorldSaveActionResult c2 = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Free,
				PlayerName: "绯红少女",
				PlayerGender: EraGender.Female,
				PlayerPortraitId: "builtin:female_03_ponytail_glam",
				CreateNewCharacter: true));
			Assert.True(c2.Success);
			string char2Id = c2.AppliedCharacterId;
			Assert.NotEqual(char1Id, char2Id);

			WorldSaveActionResult c3 = saves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "临时旅人",
				PlayerGender: EraGender.Male,
				PlayerPortraitId: "builtin:male_05_longhair",
				CreateNewCharacter: true));
			Assert.True(c3.Success);
			string char3Id = c3.AppliedCharacterId;

			WorldSaveSlotCatalog multiCat = saves.ListAllSlots();
			Assert.Equal(3, multiCat.Characters!.Count);

			// 5. Load Character 1's slot #120 -> restores Character 1 name/gender/portrait accurately!
			WorldSaveActionResult loadC1 = saves.LoadManualSlot(char1Id, 120);
			Assert.True(loadC1.Success);
			Assert.Equal(char1Id, saves.ActiveCharacterId);
			Assert.Equal("星辉少年", profile.Name);
			Assert.Equal(EraGender.Male, profile.Gender);
			Assert.Equal("builtin:male_03_cool", profile.PortraitId);

			// 6. Delete Character 3 cleanly without affecting Character 1 or Character 2
			WorldSaveActionResult delC3 = saves.DeleteCharacterProfile(char3Id);
			Assert.True(delC3.Success);
			Assert.Equal(2, delC3.Catalog.Characters!.Count);
			Assert.DoesNotContain(delC3.Catalog.Characters!, c => c.CharacterId == char3Id);
			Assert.Contains(delC3.Catalog.Characters!, c => c.CharacterId == char1Id);
			Assert.Contains(delC3.Catalog.Characters!, c => c.CharacterId == char2Id);
		}
		finally
		{
			CleanupDir(dir);
		}
	}

	[Fact]
	public void StoryMode_DeckEditorAndOwnedCardPool_FullyIsolatedFromLobbyAndAtomicallyPersisted()
	{
		string dir = MakeTempDir("egopro_story_iso_");
		try
		{
			EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(dir);
			using var svc = new DuelBackendService(workspace: ws, allowAutoDetectExternal: false);

			// Create a Lobby/Free-Play deck in the global DeckWorkspace
			DeckEditSession lobbyDeck = svc.DeckWorkspace.CreateNewDeck("大厅竞技卡组");
			Assert.StartsWith(DeckWorkspaceService.LocalIdPrefix, lobbyDeck.DeckId, StringComparison.OrdinalIgnoreCase);
			svc.SetSelectedPlayerDeckId(lobbyDeck.DeckId);

			// Start Character A in Story Mode
			WorldSaveActionResult startA = svc.WorldSaves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "故事主角A",
				PlayerGender: EraGender.Female,
				PlayerPortraitId: "builtin:female_02_ponytail_slim",
				StarterDeckId: "builtin:ego_resonance",
				CreateNewCharacter: true));
			Assert.True(startA.Success);
			Assert.True(svc.IsStoryModeOwnedCardPoolActive);
			string charAId = startA.AppliedCharacterId;

			// 1. Story Mode Deck Workspace is 100% isolated from Lobby decks!
			IReadOnlyList<DeckListItem> storyDecksA = svc.StoryDeckWorkspace.ListAllDecks();
			Assert.NotEmpty(storyDecksA);
			Assert.All(storyDecksA, d => Assert.StartsWith(DeckWorkspaceService.StoryIdPrefix, d.Id, StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(storyDecksA, d => string.Equals(d.Id, lobbyDeck.DeckId, StringComparison.OrdinalIgnoreCase));
			Assert.StartsWith(DeckWorkspaceService.StoryIdPrefix, svc.ActiveStoryDeckId, StringComparison.OrdinalIgnoreCase);

			// Lobby selected deck must NOT be clobbered by Story Mode!
			Assert.Equal(lobbyDeck.DeckId, svc.SelectedPlayerDeckId);

			// 2. Story Mode card pool enforcement: creating a new Story deck with ownedCardLimits cannot exceed owned cards,
			//    and adding an unowned card is blocked!
			IReadOnlyDictionary<int, int> ownedA = svc.CardShop.GetOwnedCardCountsByCode();
			Assert.NotEmpty(ownedA);
			int unownedCardCode = OriginalStarlightPack.CreateNamedCardRepository()
				.GetAllCards()
				.Select(static c => c.Id)
				.First(code => !ownedA.ContainsKey(code));

			DeckEditSession customStoryDeck = svc.StoryDeckWorkspace.CreateNewDeck(
				"主角A故事专卡组",
				ownedCardLimits: ownedA);
			Assert.StartsWith(DeckWorkspaceService.StoryIdPrefix, customStoryDeck.DeckId, StringComparison.OrdinalIgnoreCase);
			// Global lobby workspace must NOT contain Story deck
			Assert.DoesNotContain(svc.DeckWorkspace.ListAllDecks(), d => string.Equals(d.Id, customStoryDeck.DeckId, StringComparison.OrdinalIgnoreCase));

			// Attempting to add an unowned card fails in Story Mode
			DeckMutationResult addUnowned = customStoryDeck.TryAddCard(unownedCardCode, DeckZoneKind.Main);
			Assert.False(addUnowned.Success);

			// Attempting to add an owned card succeeds up to owned quantity
			int ownedCode = ownedA.Keys.First();
			DeckMutationResult addOwned = customStoryDeck.TryAddCard(ownedCode, DeckZoneKind.Main);
			Assert.True(addOwned.Success);
			Assert.True(svc.StoryDeckWorkspace.SaveSession(customStoryDeck).Success);
			svc.SetActiveStoryDeck(customStoryDeck.DeckId, customStoryDeck.DeckName);

			// Save Character A to Manual Slot #2 (snapshots Story decks + Story owned cards!)
			WorldSaveActionResult saveA2 = svc.WorldSaves.SaveManualSlot(2, note: "主角A专属卡组已存");
			Assert.True(saveA2.Success);

			// 3. Start Character B (separate Story Mode character) -> does NOT see Character A's Story deck!
			WorldSaveActionResult startB = svc.WorldSaves.StartNewGame(new WorldNewGameOptions(
				GameMode: EraWorldGameMode.Story,
				PlayerName: "故事主角B",
				PlayerGender: EraGender.Male,
				PlayerPortraitId: "builtin:male_04_tall",
				StarterDeckId: "builtin:starlight_aria",
				CreateNewCharacter: true));
			Assert.True(startB.Success);
			string charBId = startB.AppliedCharacterId;
			Assert.NotEqual(charAId, charBId);
			Assert.DoesNotContain(svc.StoryDeckWorkspace.ListAllDecks(), d => d.Name == "主角A故事专卡组");

			// 4. Reload Character A Manual Slot #2 -> restores Character A's Story deck, active deck ID, and portrait!
			WorldSaveActionResult reloadA = svc.WorldSaves.LoadManualSlot(charAId, 2);
			Assert.True(reloadA.Success);
			Assert.Equal("故事主角A", svc.PlayerProfile.Name);
			Assert.Equal("builtin:female_02_ponytail_slim", svc.PlayerProfile.PortraitId);
			Assert.Contains(svc.StoryDeckWorkspace.ListAllDecks(), d => d.Name == "主角A故事专卡组");
			Assert.Equal(customStoryDeck.DeckId, svc.ActiveStoryDeckId);

			// Lobby deck remains untouched through the entire Story lifecycle!
			Assert.Equal(lobbyDeck.DeckId, svc.SelectedPlayerDeckId);
		}
		finally
		{
			CleanupDir(dir);
		}
	}
}
