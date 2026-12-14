using System.IO.Compression;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.Studio;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class CgSystemAndRyuguModTests
{
	private static string ResolveRepoRoot()
	{
		string? cur = AppContext.BaseDirectory;
		for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
		{
			if (File.Exists(Path.Combine(cur, "EgoPro.csproj")))
				return cur;
			cur = Directory.GetParent(cur)?.FullName;
		}
		return Directory.GetCurrentDirectory();
	}

	[Fact]
	public void RyuguSistersMod_UsesJapaneseRomanization_AndHasCompletePortraitsAndCgs()
	{
		string repoRoot = ResolveRepoRoot();
		string modRoot = Path.Combine(repoRoot, "mods", "ryugu_sisters");
		string legacyRoot = Path.Combine(repoRoot, "mods", "longgong_sisters");

		Assert.True(Directory.Exists(modRoot), $"Missing ryugu_sisters mod dir: {modRoot}");
		Assert.False(Directory.Exists(legacyRoot), "Legacy Chinese pinyin directory mods/longgong_sisters must not exist.");

		// Verify all 21 transparent cutout portraits (7 outfits × 3 sisters, incl. 旗袍装/泳装/婚礼装)
		string[] expectedPortraits =
		[
			"portraits/ryugu_aori/默认.png",
			"portraits/ryugu_aori/私服.png",
			"portraits/ryugu_aori/礼装.png",
			"portraits/ryugu_aori/居家.png",
			"portraits/ryugu_aori/旗袍装.png",
			"portraits/ryugu_aori/泳装.png",
			"portraits/ryugu_aori/婚礼装.png",
			"portraits/ryugu_aone/默认.png",
			"portraits/ryugu_aone/私服.png",
			"portraits/ryugu_aone/礼装.png",
			"portraits/ryugu_aone/居家.png",
			"portraits/ryugu_aone/旗袍装.png",
			"portraits/ryugu_aone/泳装.png",
			"portraits/ryugu_aone/婚礼装.png",
			"portraits/ryugu_aoya/日常形态.png",
			"portraits/ryugu_aoya/宅家形态.png",
			"portraits/ryugu_aoya/私服.png",
			"portraits/ryugu_aoya/礼装.png",
			"portraits/ryugu_aoya/旗袍装.png",
			"portraits/ryugu_aoya/泳装.png",
			"portraits/ryugu_aoya/婚礼装.png",
		];

		foreach (string rel in expectedPortraits)
		{
			string full = Path.Combine(modRoot, rel.Replace('/', Path.DirectorySeparatorChar));
			Assert.True(File.Exists(full), $"Missing portrait asset: {full}");
			Assert.True(new FileInfo(full).Length > 10_000, $"Portrait file unexpectedly tiny: {full}");
		}

		// Verify all 5 CG files (4 newly generated widescreen event CGs + 1 transparent family portrait)
		string[] expectedCgs =
		[
			"assets/ryugu_family.png",
			"cg/cg_ryugu_family_hall.png",
			"cg/cg_ryugu_aori_office.png",
			"cg/cg_ryugu_aone_teatime.png",
			"cg/cg_ryugu_aoya_stream.png",
		];

		foreach (string rel in expectedCgs)
		{
			string full = Path.Combine(modRoot, rel.Replace('/', Path.DirectorySeparatorChar));
			Assert.True(File.Exists(full), $"Missing CG asset: {full}");
			Assert.True(new FileInfo(full).Length > 10_000, $"CG file unexpectedly tiny: {full}");
		}
	}

	[Fact]
	public void EraCgGalleryService_LoadsRyuguErc_PersistsUnlocksAndFavorites()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_cg_test_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);

			Assert.True(content.Diagnostics.Count == 0, string.Join("\n", content.Diagnostics.Take(8)));
			Assert.Contains(content.Characters, c => c.Id == "ryugu_aori");
			Assert.Contains(content.Characters, c => c.Id == "ryugu_aone");
			Assert.Contains(content.Characters, c => c.Id == "ryugu_aoya");
			Assert.True(content.Cgs.Count >= 6, $"Expected >=6 CGs loaded from the project and Mod CG directories, got {content.Cgs.Count}");

			string savePath = Path.Combine(tempDir, "cg_gallery.json");
			var gallery = new EraCgGalleryService(savePath, content, workspace);
			CgGallerySnapshot initial = gallery.GetSnapshot();

			Assert.Equal(6, initial.TotalCount);
			Assert.Equal(3, initial.UnlockedCount);
			Assert.All(initial.Entries, e => Assert.True(e.ExistsOnDisk, $"CG path did not resolve on disk: {e.Id} -> {e.ImagePath}"));
			Assert.True(gallery.IsUnlocked("cg_tushan_first_meeting"));
			Assert.True(gallery.IsUnlocked("cg_ryugu_family_hall"));
			Assert.True(gallery.IsUnlocked("cg_ryugu_family_portrait"));
			Assert.False(gallery.IsUnlocked("cg_ryugu_aori_office"));
			Assert.False(gallery.IsUnlocked("cg_ryugu_aone_teatime"));
			Assert.False(gallery.IsUnlocked("cg_ryugu_aoya_stream"));

			// Unlock + favorite + show event CG
			var (shown, newlyUnlocked, shownEntry) = gallery.ShowEventCg("cg_ryugu_aori_office", "黄昏总裁室");
			Assert.True(shown);
			Assert.True(newlyUnlocked);
			Assert.NotNull(shownEntry);
			Assert.Equal("cg_ryugu_aori_office", gallery.GetSnapshot().ActiveCgId);
			Assert.Equal("黄昏总裁室", gallery.GetSnapshot().ActiveCgCaption);

			var (favFound, favOn) = gallery.ToggleFavorite("cg_ryugu_aori_office");
			Assert.True(favFound && favOn);
			Assert.Equal(1, gallery.GetSnapshot().FavoriteCount);

			Assert.True(gallery.HideEventCg());
			Assert.Equal("", gallery.GetSnapshot().ActiveCgId);

			// Reload from persisted cg_gallery.json
			var reloaded = new EraCgGalleryService(savePath, content, workspace);
			CgGallerySnapshot reloadedSnap = reloaded.GetSnapshot();
			Assert.Equal(4, reloadedSnap.UnlockedCount);
			Assert.Equal(1, reloadedSnap.FavoriteCount);
			Assert.True(reloaded.IsUnlocked("cg_ryugu_aori_office"));
			Assert.Contains(reloadedSnap.Entries, e => e.Id == "cg_ryugu_aori_office" && e.IsFavorite);

			// Unlock all remaining
			int newlyAll = reloaded.UnlockAll();
			Assert.Equal(2, newlyAll);
			Assert.Equal(6, reloaded.GetSnapshot().UnlockedCount);
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void RyuguSistersKojo_TriggersStoryShowCg_AndUpdatesExplorationSnapshot()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_cg_world_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);

			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var gallery = new EraCgGalleryService(Path.Combine(tempDir, "cg_gallery.json"), content, workspace);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile(EraGenderRules.DefaultPlayerName, EraGender.Male),
				seed: 2026,
				initialContent: content);
			world.AttachCgGallery(gallery);
			world.AttachWorldScripts(scripts);

			Assert.NotNull(world.WorldScriptEngine);
			Assert.True(
				string.IsNullOrEmpty(world.WorldScriptEngine!.LastError),
				$"World script error: {world.WorldScriptEngine.LastError}");

			// Move all 3 sisters into current room and talk twice to trigger stage 0 (hide) + stage 1 (show_cg!)
			string curRoom = ((IEraWorldScriptHost)world).CurrentRoomId;
			(string NpcId, string ExpectedCgId)[] cases =
			[
				("ryugu_aori", "cg_ryugu_aori_office"),
				("ryugu_aone", "cg_ryugu_aone_teatime"),
				("ryugu_aoya", "cg_ryugu_aoya_stream"),
			];

			foreach ((string npcId, string expectedCgId) in cases)
			{
				Assert.True(((IEraWorldScriptHost)world).MoveCharaToRoom(npcId, curRoom));
				Assert.True(world.SelectTargetNpcTyped(npcId).Success);
				Assert.False(gallery.IsUnlocked(expectedCgId));

				// Stage 0: normal talk (hides CG)
				ExplorationActionOutcome talk1 = world.ExecuteCommandByCode(100);
				Assert.True(talk1.Success);
				Assert.Equal("", talk1.Snapshot.ActiveCgId);

				// Keep sister in current room in case the 15-minute talk tick triggered autonomous room stroll
				Assert.True(((IEraWorldScriptHost)world).MoveCharaToRoom(npcId, curRoom));
				Assert.True(world.SelectTargetNpcTyped(npcId).Success);

				// Stage 1: intimate talk -> Story.show_cg(...) auto-unlocks and activates Event CG!
				ExplorationActionOutcome talk2 = world.ExecuteCommandByCode(100);
				Assert.True(talk2.Success);
				Assert.True(
					gallery.IsUnlocked(expectedCgId),
					$"Expected {expectedCgId} unlocked after talking to {npcId}. LastError=[{world.WorldScriptEngine.LastError}] | Scripts=[{string.Join(", ", scripts.Select(Path.GetFileName))}] | Logs=[{string.Join(" || ", talk2.Snapshot.NarrativeLogs.TakeLast(4).Select(l => l.Text))}]");
				Assert.Equal(expectedCgId, talk2.Snapshot.ActiveCgId);
				Assert.True(File.Exists(talk2.Snapshot.ActiveCgImagePath));
			}

			ExplorationUiSnapshot finalSnap = world.GetExplorationSnapshot();
			Assert.Equal(6, finalSnap.TotalCgCount);
			Assert.Equal(6, finalSnap.UnlockedCgCount);

			// Moving rooms automatically clears the active stage Event CG
			string? adjRoom = finalSnap.MinimapCells.FirstOrDefault(static c => c.Exists && c.IsAdjacent)?.RoomId;
			if (!string.IsNullOrEmpty(adjRoom))
			{
				ExplorationActionOutcome moved = world.MoveToRoomTyped(adjRoom);
				Assert.True(moved.Success);
				Assert.Equal("", moved.Snapshot.ActiveCgId);
			}
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void NewGameAndOldSaveImport_PreserveAndMergeModCharacters_WithLegacyMigration()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_mod_merge_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile(EraGenderRules.DefaultPlayerName, EraGender.Male),
				seed: 777,
				initialContent: content);
			world.AttachWorldScripts(scripts);

			// 1. New Game MUST merge all enabled Mod & .erc characters immediately into their home room (city_hall)
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				EraGenderRules.DefaultPlayerName,
				EraGender.Male,
				"builtin:ego_resonance",
				AutoGenericKojo: true,
				TargetSaveSlot: 1));
			ExplorationUiSnapshot newGameSnap = world.GetExplorationSnapshot();
			Assert.NotNull(newGameSnap.AllRosterNpcs);
			Assert.Contains(newGameSnap.AllRosterNpcs!, n => n.Id == "ryugu_aori" && n.RoomId == "city_hall");
			Assert.Contains(newGameSnap.AllRosterNpcs!, n => n.Id == "ryugu_aone" && n.RoomId == "city_hall");
			Assert.Contains(newGameSnap.AllRosterNpcs!, n => n.Id == "ryugu_aoya" && n.RoomId == "city_hall");
			Assert.Contains(newGameSnap.PresentNpcs, n => n.Id == "ryugu_aori");
			Assert.Contains(newGameSnap.PresentNpcs, n => n.Id == "ryugu_aone");
			Assert.Contains(newGameSnap.PresentNpcs, n => n.Id == "ryugu_aoya");

			// 2. Importing a pre-mod save containing ONLY base NPCs MUST merge all enabled Mod characters automatically
			EraRpgSaveData oldSave = world.ExportSaveDataCopy();
			oldSave.Npcs.RemoveAll(n => n.Id.StartsWith("ryugu_", StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(oldSave.Npcs, n => n.Id.StartsWith("ryugu_", StringComparison.OrdinalIgnoreCase));

			world.ImportSaveData(oldSave);
			ExplorationUiSnapshot loadedSnap = world.GetExplorationSnapshot();
			Assert.NotNull(loadedSnap.AllRosterNpcs);
			Assert.Contains(loadedSnap.AllRosterNpcs!, n => n.Id == "ryugu_aori" && n.RoomId == "city_hall");
			Assert.Contains(loadedSnap.AllRosterNpcs!, n => n.Id == "ryugu_aone" && n.RoomId == "city_hall");
			Assert.Contains(loadedSnap.AllRosterNpcs!, n => n.Id == "ryugu_aoya" && n.RoomId == "city_hall");

			// 3. Importing a legacy save with old Chinese pinyin ID "longgong_aori" migrates favorability without duplicates
			EraRpgSaveData legacySave = world.ExportSaveDataCopy();
			legacySave.Npcs.RemoveAll(n => n.Id.StartsWith("ryugu_", StringComparison.OrdinalIgnoreCase));
			legacySave.Npcs.Add(new RpgNpcState
			{
				Id = "longgong_aori",
				Name = "银龙长姊 · 龙宫青璃",
				AvatarKey = "longgong_aori",
				CurrentRoomId = "city_hall",
				HomeDistrictId = "dist_starlight_city",
				Favorability = 333,
				TalkStage = 4,
			});
			legacySave.SelectedTargetNpcId = "longgong_aori";

			world.ImportSaveData(legacySave);
			ExplorationUiSnapshot migratedSnap = world.GetExplorationSnapshot();
			Assert.NotNull(migratedSnap.AllRosterNpcs);
			Assert.DoesNotContain(migratedSnap.AllRosterNpcs!, n => n.Id == "longgong_aori");
			TargetNpcSnapshot aori = Assert.Single(migratedSnap.AllRosterNpcs!, n => n.Id == "ryugu_aori");
			Assert.Equal(333, aori.Favorability);
			Assert.Equal("ryugu_aori", aori.AvatarKey);
			Assert.Equal("ryugu_aori", migratedSnap.SelectedTargetId);
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void FocusedNpc_NeverLeavesDuringRepeatedInteractions_AndTravelAndFocusLocksDestination()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_stay_lock_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile(EraGenderRules.DefaultPlayerName, EraGender.Male),
				seed: 12345,
				initialContent: content);
			world.AttachWorldScripts(scripts);
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				EraGenderRules.DefaultPlayerName,
				EraGender.Male,
				"builtin:ego_resonance",
				AutoGenericKojo: true,
				TargetSaveSlot: 1));

			// Select ryugu_aori in city_hall and talk 6 times consecutively WITHOUT re-moving her:
			// she MUST remain in city_hall and stay focused after every single interaction!
			Assert.True(world.SelectTargetNpcTyped("ryugu_aori").Success);
			for (int i = 0; i < 6; i++)
			{
				ExplorationActionOutcome talk = world.ExecuteCommandByCode(100);
				Assert.True(talk.Success, $"Talk #{i + 1} failed: {talk.Message}");
				Assert.Contains(talk.Snapshot.PresentNpcs, n => n.Id == "ryugu_aori");
				Assert.Equal("ryugu_aori", talk.Snapshot.SelectedTargetId);
			}

			// Move away to another district, then use MoveToRoomAndFocusTyped to go meet ryugu_aone:
			// ryugu_aone MUST NOT flee during travel and MUST be focused immediately upon arrival!
			Assert.True(world.MoveToRoomTyped("home_shop_floor").Success);
			ExplorationUiSnapshot awaySnap = world.GetExplorationSnapshot();
			Assert.NotNull(awaySnap.AllRosterNpcs);
			TargetNpcSnapshot aoneLoc = Assert.Single(awaySnap.AllRosterNpcs!, n => n.Id == "ryugu_aone");
			Assert.False(string.IsNullOrEmpty(aoneLoc.RoomId));

			ExplorationActionOutcome arrived = world.MoveToRoomAndFocusTyped(aoneLoc.RoomId, "ryugu_aone");
			Assert.True(arrived.Success, arrived.Message);
			Assert.Equal(aoneLoc.RoomId, arrived.Snapshot.RoomId);
			Assert.Contains(arrived.Snapshot.PresentNpcs, n => n.Id == "ryugu_aone");
			Assert.Equal("ryugu_aone", arrived.Snapshot.SelectedTargetId);
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public async Task EraVnTheaterEngine_RunsRyuguModTheaterAndWorldKojoWithGlobalsAndChoices()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_vn_ryugu_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var gallery = new EraCgGalleryService(Path.Combine(tempDir, "cg_gallery.json"), content, workspace);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile(EraGenderRules.DefaultPlayerName, EraGender.Male),
				seed: 2026,
				initialContent: content);
			world.AttachCgGallery(gallery);
			world.AttachWorldScripts(scripts);
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				EraGenderRules.DefaultPlayerName,
				EraGender.Male,
				"builtin:ego_resonance",
				AutoGenericKojo: true,
				TargetSaveSlot: 1));
			Assert.True(world.SelectTargetNpcTyped("ryugu_aori").Success);

			using var vn = new EraVnTheaterEngine(world, () => world.GetExplorationSnapshot());
			string ryuguErk = Path.Combine(repoRoot, "mods", "ryugu_sisters", "scripts", "kojo", "ryugu_sisters.erk");

			// 1. Run interactive @EVENT("vn_theater_ryugu_aori") with candidate fallback list
			EraVnLineState? line1 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aori|world_talk_ryugu_aori|vn_theater|start", isFilePath: true);
			Assert.NotNull(line1);
			Assert.Equal("", vn.LastError);
			Assert.Equal("ryugu_aori", line1!.SpeakerKey);
			Assert.Contains("星辉决斗大厅", line1.RawText);

			EraVnLineState? line2 = await vn.AdvanceAsync();
			Assert.NotNull(line2);
			EraVnLineState? choicePrompt = line2!.Choices.Count > 0 ? line2 : await vn.AdvanceAsync();
			Assert.NotNull(choicePrompt);
			Assert.True(choicePrompt!.Choices.Count >= 3, $"Expected >=3 choices in vn_theater_ryugu_aori, got {choicePrompt.Choices.Count}");

			EraVnLineState? afterChoice = await vn.SelectChoiceAsync("aori_office");
			Assert.NotNull(afterChoice);
			Assert.True(gallery.IsUnlocked("cg_ryugu_aori_office"));
			Assert.Equal("cg_ryugu_aori_office", world.GetExplorationSnapshot().ActiveCgId);

			vn.Stop();

			// 2. Also verify a standard world_talk_<id> kojo (using room_name / target_name / talk_stage) runs cleanly inside EraVnTheaterEngine
			Assert.True(world.SelectTargetNpcTyped("ryugu_aone").Success);
			EraVnLineState? worldLine = await vn.StartEventAsync(ryuguErk, "world_talk_ryugu_aone", isFilePath: true);
			Assert.NotNull(worldLine);
			Assert.Equal("", vn.LastError);
			Assert.Equal("ryugu_aone", worldLine!.SpeakerKey);
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public void AndroidEgoProMobileLayout_AndZipModInstaller_AndBrokenScriptIsolation_WorkCleanly()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_android_mod_{Guid.NewGuid():N}");
		string sandboxRoot = Path.Combine(tempDir, "sandbox_userdata");
		string publicRoot = Path.Combine(tempDir, "EgoProMobile");
		Directory.CreateDirectory(Path.Combine(sandboxRoot, "saves"));
		File.WriteAllText(Path.Combine(sandboxRoot, "saves", "legacy_save.json"), "{\"day\":3}");

		try
		{
			// 1. Android public EgoProMobile workspace creates full directory tree + migrates sandbox saves non-destructively
			EgoProWorkspaceLocator? ws = EgoProWorkspaceLocator.TryEnsureAndroidPublicWorkspace(sandboxRoot, publicRoot);
			Assert.NotNull(ws);
			Assert.Equal("android_egopromobile", ws!.ResolutionSource);
			Assert.True(Directory.Exists(ws.ModsRoot));
			Assert.True(Directory.Exists(ws.ScriptsRoot));
			Assert.True(Directory.Exists(ws.DataRoot));
			Assert.True(Directory.Exists(ws.DecksRoot));
			Assert.True(File.Exists(Path.Combine(ws.GameRoot, "README_ANDROID_MODS.txt")));
			Assert.True(File.Exists(Path.Combine(ws.SavesRoot, "legacy_save.json")));

			// 2. One-click .zip Mod installation (with Zip-Slip traversal entry safely ignored)
			string zipPath = Path.Combine(tempDir, "sample_mod.zip");
			using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
			{
				ZipArchiveEntry m = zip.CreateEntry("sample_pack/mod.json");
				using (var w = new StreamWriter(m.Open()))
					w.Write("{\"id\":\"sample_pack\",\"name\":\"示例测试模组\",\"version\":\"1.0.0\",\"enabled\":true}");
				ZipArchiveEntry s = zip.CreateEntry("sample_pack/scripts/sample.erk");
				using (var w = new StreamWriter(s.Open()))
					w.Write("@EVENT(\"sample_ev\")\n@KOJO on_sample\n    player.smile: 测试成功\n    @RETURN true\n");
				ZipArchiveEntry evil = zip.CreateEntry("../../escape.txt");
				using (var w = new StreamWriter(evil.Open()))
					w.Write("blocked");
			}

			var (ok, mod, msg) = StudioManifestService.InstallModFromZip(zipPath, ws.ModsRoot);
			Assert.True(ok, msg);
			Assert.NotNull(mod);
			Assert.Equal("sample_pack", mod!.FolderName);
			Assert.True(File.Exists(Path.Combine(ws.ModsRoot, "sample_pack", "scripts", "sample.erk")));
			Assert.False(File.Exists(Path.Combine(tempDir, "escape.txt")));
			Assert.Contains(ws.EnumerateOrderedEnabledModDirectories(), d => d.EndsWith("sample_pack", StringComparison.OrdinalIgnoreCase));

			// 3. Per-file fault isolation: one broken script does NOT break ryugu_sisters.erk kojo!
			string brokenScript = Path.Combine(tempDir, "broken_mod.erk");
			File.WriteAllText(brokenScript, "@EVENT(\"bad\")\n@KOJO bad_fn\n    @IF ((\n");

			var repoWs = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(repoWs);
			var allScripts = EraScriptFileLocator.DiscoverScriptFiles(repoWs).ToList();
			allScripts.Add(brokenScript);

			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(Path.Combine(tempDir, "s.json"), cards, (_, _) => null, initialContent: content);
			var st = new EgoDuelStorytellerService(shop, content: content);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "w.json"),
				shop,
				st,
				() => new EraPlayerProfile(EraGenderRules.DefaultPlayerName, EraGender.Male),
				seed: 42,
				initialContent: content);
			world.AttachWorldScripts(allScripts);
			Assert.True(world.WorldScriptEngine!.LoadedScriptCount >= 5);
			Assert.True(world.WorldScriptEngine.TryInvokeKojoEvent(["world_talk_ryugu_aori"], "ryugu_aori"));
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Theory]
	[InlineData(EraGender.Male, "决斗者先生", "决斗者哥哥", "杂鱼哥哥")]
	[InlineData(EraGender.Female, "决斗者小姐", "决斗者姐姐", "杂鱼姐姐")]
	[InlineData(EraGender.Futanari, "决斗者小姐", "决斗者姐姐", "杂鱼姐姐")]
	[InlineData(EraGender.Genderless, "决斗者阁下", "决斗者前辈", "杂鱼前辈")]
	public async Task RyuguSisters_AdaptHonorificsAcrossAllFourGenders_AndFourFavorabilityTiers(
		EraGender gender,
		string expectedFormal,
		string expectedDuelistSibling,
		string expectedTease)
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_ryugu_gender_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var gallery = new EraCgGalleryService(Path.Combine(tempDir, "cg_gallery.json"), content, workspace);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile("星辰", gender),
				seed: 2026,
				initialContent: content);
			world.AttachCgGallery(gallery);
			world.AttachWorldScripts(scripts);
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				"星辰",
				gender,
				"builtin:ego_resonance",
				AutoGenericKojo: true,
				TargetSaveSlot: 1));

			IEraWorldScriptHost host = world;
			string ryuguErk = Path.Combine(repoRoot, "mods", "ryugu_sisters", "scripts", "kojo", "ryugu_sisters.erk");
			using var vn = new EraVnTheaterEngine(world, () => world.GetExplorationSnapshot());

			// Lv.1 (< 120): Aori uses formal gender honorific ({player_honorific})
			Assert.True(world.SelectTargetNpcTyped("ryugu_aori").Success);
			EraVnLineState? aoriLv1 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aori", isFilePath: true);
			Assert.NotNull(aoriLv1);
			Assert.Equal("", vn.LastError);
			Assert.Contains(expectedFormal, aoriLv1!.RawText);
			vn.Stop();

			// Lv.4 (>= 540): Aori switches to "我的决斗者"
			host.AddCharaFavor("ryugu_aori", 500);
			EraVnLineState? aoriLv4 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aori", isFilePath: true);
			Assert.NotNull(aoriLv4);
			Assert.Contains("我的决斗者", aoriLv4!.RawText);
			vn.Stop();

			// Lv.2 (120..359): Aoya switches to gender-adapted sibling honorific ({player_duelist_sibling})
			Assert.True(world.SelectTargetNpcTyped("ryugu_aoya").Success);
			host.AddCharaFavor("ryugu_aoya", 100);
			EraVnLineState? aoyaLv2 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aoya", isFilePath: true);
			Assert.NotNull(aoyaLv2);
			Assert.Contains(expectedDuelistSibling, aoyaLv2!.RawText);
			vn.Stop();

			// Lv.3 (360..539): Aoya switches to playful gender-adapted tease title ({player_tease_title})
			host.AddCharaFavor("ryugu_aoya", 220);
			EraVnLineState? aoyaLv3 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aoya", isFilePath: true);
			Assert.NotNull(aoyaLv3);
			Assert.Contains(expectedTease, aoyaLv3!.RawText);
			vn.Stop();

			// Lv.4 (>= 540): Aone switches to "亲爱的"
			Assert.True(world.SelectTargetNpcTyped("ryugu_aone").Success);
			host.AddCharaFavor("ryugu_aone", 500);
			EraVnLineState? aoneLv4 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_aone", isFilePath: true);
			Assert.NotNull(aoneLv4);
			Assert.Contains("亲爱的", aoneLv4!.RawText);
			vn.Stop();
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}

	[Fact]
	public async Task RyuguSisters_SweetRivalryAndTrinitySharedRoute_RunAllThreeSistersWithLockGateAndCg()
	{
		string repoRoot = ResolveRepoRoot();
		string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_ryugu_trinity_{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempDir);

		try
		{
			var workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: repoRoot);
			EraGameContentSnapshot content = EraGameContentRegistry.LoadFromWorkspace(workspace);
			IReadOnlyList<string> scripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
			var cards = OriginalStarlightPack.CreateNamedCardRepository(content);
			var shop = new PlayerCardShopService(
				Path.Combine(tempDir, "shop.json"),
				cards,
				(_, _) => null,
				initialContent: content,
				initialScripts: scripts);
			var storyteller = new EgoDuelStorytellerService(shop, content: content);
			var gallery = new EraCgGalleryService(Path.Combine(tempDir, "cg_gallery.json"), content, workspace);
			var world = new EraRpgWorldService(
				Path.Combine(tempDir, "world.json"),
				shop,
				storyteller,
				() => new EraPlayerProfile("星辰", EraGender.Female),
				seed: 2026,
				initialContent: content);
			world.AttachCgGallery(gallery);
			world.AttachWorldScripts(scripts);
			world.ResetForNewGame(new WorldNewGameOptions(
				EraWorldGameMode.Story,
				"星辰",
				EraGender.Female,
				"builtin:ego_resonance",
				AutoGenericKojo: true,
				TargetSaveSlot: 1));

			IEraWorldScriptHost host = world;
			string ryuguErk = Path.Combine(repoRoot, "mods", "ryugu_sisters", "scripts", "kojo", "ryugu_sisters.erk");
			using var vn = new EraVnTheaterEngine(world, () => world.GetExplorationSnapshot());

			// 1. Before reaching Lv.3 (360) for all 3 sisters, trinity_shared is locked, while Sweet Rivalry is playable!
			EraVnLineState? entry = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_trinity", isFilePath: true);
			Assert.NotNull(entry);
			Assert.Equal("", vn.LastError);
			EraVnLineState? menu = entry!.Choices.Count > 0 ? entry : await vn.AdvanceAsync();
			Assert.NotNull(menu);
			EraVnChoiceOption lockedTrinity = Assert.Single(menu!.Choices, c => c.Id == "trinity_shared");
			Assert.False(lockedTrinity.IsAllowed);
			Assert.Contains("360", lockedTrinity.LockReason);

			// Play Sweet Rivalry ("rivalry_all") and confirm all 3 sisters speak & concurrent also_say lines fire!
			int aoriBefore = host.GetCharaFavor("ryugu_aori");
			int aoneBefore = host.GetCharaFavor("ryugu_aone");
			int aoyaBefore = host.GetCharaFavor("ryugu_aoya");

			EraVnLineState? cur = await vn.SelectChoiceAsync("trinity_rivalry");
			var seenSpeakers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			bool sawConcurrent = false;
			int guard = 0;
			while (cur is not null && guard++ < 25)
			{
				if (!string.IsNullOrEmpty(cur.SpeakerKey))
					seenSpeakers.Add(cur.SpeakerKey);
				if (cur.ConcurrentLines is { Count: > 0 })
				{
					sawConcurrent = true;
					foreach (EraVnConcurrentLine co in cur.ConcurrentLines)
						seenSpeakers.Add(co.SpeakerKey);
				}
				cur = cur.Choices.Count > 0
					? await vn.SelectChoiceAsync("rivalry_all")
					: await vn.AdvanceAsync();
			}

			Assert.Equal("", vn.LastError);
			Assert.Contains("ryugu_aori", seenSpeakers);
			Assert.Contains("ryugu_aone", seenSpeakers);
			Assert.Contains("ryugu_aoya", seenSpeakers);
			Assert.True(sawConcurrent, "Expected simultaneous @DO also_say(...) reactions in Sweet Rivalry.");
			Assert.True(host.GetCharaFavor("ryugu_aori") >= aoriBefore + 18);
			Assert.True(host.GetCharaFavor("ryugu_aone") >= aoneBefore + 18);
			Assert.True(host.GetCharaFavor("ryugu_aoya") >= aoyaBefore + 18);
			vn.Stop();

			// 2. Raise all 3 sisters to >= 360 (Lv.3), then unlock & run the Three-Sisters Shared Route!
			host.AddCharaFavor("ryugu_aori", 300);
			host.AddCharaFavor("ryugu_aone", 300);
			host.AddCharaFavor("ryugu_aoya", 300);

			EraVnLineState? entry2 = await vn.StartEventAsync(ryuguErk, "vn_theater_ryugu_trinity", isFilePath: true);
			Assert.NotNull(entry2);
			EraVnLineState? menu2 = entry2!.Choices.Count > 0 ? entry2 : await vn.AdvanceAsync();
			Assert.NotNull(menu2);
			EraVnChoiceOption unlockedTrinity = Assert.Single(menu2!.Choices, c => c.Id == "trinity_shared");
			Assert.True(unlockedTrinity.IsAllowed);

			EraVnLineState? tCur = await vn.SelectChoiceAsync("trinity_shared");
			bool sawFemaleAoyaLine = false;
			int tGuard = 0;
			while (tCur is not null && tGuard++ < 25)
			{
				if (tCur.SpeakerKey == "ryugu_aoya" && tCur.RawText.Contains("决斗者姐姐"))
					sawFemaleAoyaLine = true;
				tCur = await vn.AdvanceAsync();
			}

			Assert.Equal("", vn.LastError);
			Assert.True(sawFemaleAoyaLine, "Expected female-gender adapted Aoya line inside Trinity Shared Route.");
			Assert.Equal("cg_ryugu_family_hall", world.GetExplorationSnapshot().ActiveCgId);
		}
		finally
		{
			try { Directory.Delete(tempDir, recursive: true); } catch { }
		}
	}
}
