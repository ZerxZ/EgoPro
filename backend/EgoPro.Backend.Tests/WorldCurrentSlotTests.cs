using EgoPro.Backend.Content;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class WorldCurrentSlotTests : IDisposable
{
	private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-current-save-");
	private readonly PlayerCardShopService _shop;
	private readonly EraRpgWorldService _world;
	private readonly RoguelikeDungeonService _dungeon;
	private readonly WorldSaveSlotService _saves;
	private EraPlayerProfile _profile = new();
	private string _deck = "local:practice";
	private string SaveRoot => Path.Combine(_temp.FullName, "saves");

	public WorldCurrentSlotTests()
	{
		var cards = OriginalStarlightPack.CreateNamedCardRepository();
		_shop = new PlayerCardShopService(Path.Combine(_temp.FullName, "shop.json"), cards, deterministicSeed: 17);
		_world = new EraRpgWorldService(Path.Combine(_temp.FullName, "world.json"), _shop,
			new EgoDuelStorytellerService(_shop), () => _profile, seed: 17);
		_dungeon = new RoguelikeDungeonService(Path.Combine(_temp.FullName, "dungeon.json"), cards, _shop);
		_saves = Reopen();
	}

	private WorldSaveSlotService Reopen(EraRpgWorldService? live = null) => new(SaveRoot, live ?? _world, _shop, _dungeon, () => _profile,
		(name, gender) => _profile = new(name, gender), () => _deck, id => _deck = id,
		setPlayerProfileWithPortrait: (name, gender, portrait) => _profile = new(name, gender, portrait!));

	private string[] SaveSnapshot() => Directory.EnumerateFiles(SaveRoot, "*", SearchOption.AllDirectories)
		.OrderBy(static file => file).Select(file => $"{file}|{File.GetLastWriteTimeUtc(file).Ticks}|{File.ReadAllText(file)}").ToArray();

	[Fact]
	public void DefaultNameIsDuelist_ButAnExplicitOlderNameIsNotRewritten()
	{
		Assert.Equal("决斗者", new EraPlayerProfile().Name);
		Assert.Equal("决斗者", new LauncherUserSettings().PlayerName);
		Assert.Equal("决斗者", new WorldNewGameOptions().PlayerName);
		Assert.Null(_saves.GetCurrentSlot());
		var first = _saves.StartNewGame(new(PlayerName: "  ", CreateNewCharacter: true));
		Assert.Equal("决斗者", first.Catalog.CurrentSlot!.PlayerName);
		var content = EraGameContentRegistry.GetOrLoadDefault();
		string greeting = content.FormatText("world.intro.greeting", ("player", first.Catalog.CurrentSlot.PlayerName),
			("starter_deck_label", "测试套牌"));
		Assert.Contains("决斗者", greeting);
		Assert.DoesNotContain("决斗者 决斗者", greeting);
		Assert.DoesNotContain("决斗者决斗者", greeting);
		_saves.StartNewGame(new(PlayerName: "玩家", CreateNewCharacter: true));
		Assert.Equal("玩家", Reopen().QuickContinueLatest().SlotMeta!.PlayerName);
	}

	[Fact]
	public void OlderManualSaveWinsOverNewerFilesAndBrowsingOtherCharacters_EvenOnRestart()
	{
		var created = _saves.StartNewGame(new(PlayerName: "星禾", PlayerGender: EraGender.Futanari,
			PlayerPortraitId: "custom:jade", CreateNewCharacter: true));
		string a = created.AppliedCharacterId;
		var world = _world.ExportSaveDataCopy();
		world.Day = 8;
		world.Stamina = 52;
		world.Spirit = 43;
		world.TotalDuelsWon = 4;
		_world.ImportSaveData(world);
		var shop = _shop.ExportSaveDataCopy();
		shop.Coins = 3210;
		shop.Reputation = 17;
		shop.ShopLevel = 2;
		_shop.ImportSaveData(shop);
		Assert.True(_saves.SaveManualSlot(2, alsoUpdateAuto: false).Success);
		_profile = new("秋水", EraGender.Male, "custom:fall");
		Assert.True(_saves.SaveManualSlot(3, alsoUpdateAuto: false).Success);
		string b = _saves.StartNewGame(new(EraWorldGameMode.Free, "桥西", EraGender.Genderless,
			PlayerPortraitId: "custom:west", CreateNewCharacter: true)).AppliedCharacterId;
		Assert.True(_saves.LoadManualSlot(a, 2).Success);
		var before = SaveSnapshot();
		Assert.Equal(3, _saves.ListAllSlots(a).LatestSlot!.SlotId);
		Assert.Equal(b, _saves.ListAllSlots(b).LatestSlot!.CharacterId);
		var selected = _saves.ListAllSlots(b).CurrentSlot!;
		Assert.Equal(_saves.GetCurrentSlot(), selected);
		Assert.Equal((a, 2, false), (selected.CharacterId, selected.SlotId, selected.IsAutoSlot));
		Assert.Equal(("星禾", EraGender.Futanari, "custom:jade"),
			(selected.PlayerName, selected.PlayerGender, selected.PlayerPortraitId));
		Assert.Equal((8, 52, 43, 4), (selected.Day, selected.Stamina, selected.Spirit, selected.DuelsWon));
		Assert.Equal((3210, 17, 2), (selected.DpCoins, selected.Reputation, selected.ShopLevel));
		_profile = new("大厅设置", EraGender.Female, "custom:other");
		var restarted = Reopen();
		Assert.Equal("大厅设置", _profile.Name);
		Assert.Equal(selected, restarted.GetCurrentSlot());
		restarted.SyncActiveCharacterProfileFromPlayer();
		restarted.SetActiveStoryDeck("unrelated");
		Assert.Null(restarted.TickPeriodicAutoSave(660));
		Assert.False(restarted.PerformAutoSave().Success);
		Assert.False(restarted.SaveManualSlot(1).Success);
		Assert.Equal(before, SaveSnapshot());
		Assert.Equal(selected, restarted.QuickContinueLatest().SlotMeta);
		Assert.Equal(new EraPlayerProfile("星禾", EraGender.Futanari, "custom:jade"), _profile);
		Assert.Equal(3210, _shop.ExportSaveDataCopy().Coins);
		Assert.Equal(b, restarted.QuickContinueLatest(b).AppliedCharacterId);
		Assert.Equal(a, restarted.QuickContinueLatest(a).AppliedCharacterId);
		Assert.Equal("星禾", _profile.Name);
	}

	[Fact]
	public async Task TemporarySeatAndSpectatorNamesNeverReplaceTheSelectedProfile()
	{
		var workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(Path.Combine(_temp.FullName, "duel"));
		await using var service = new DuelBackendService(workspace: workspace, allowAutoDetectExternal: false);
		var created = service.WorldSaves.StartNewGame(new(PlayerName: "星禾", PlayerGender: EraGender.Female,
			PlayerPortraitId: "custom:jade", CreateNewCharacter: true));
		string path = Path.Combine(workspace.SavesRoot, "characters", created.AppliedCharacterId, "profile.json");
		var expected = new EraPlayerProfile("星禾", EraGender.Female, "custom:jade");
		string before = File.ReadAllText(path);
		foreach (bool observing in new[] { false, true })
		{
			await service.StartDuelAsync(new(PlayerName: "临时席位", AiVsAiSpectate: observing, PlayerGender: EraGender.Male));
			Assert.NotNull(service.GetCurrentObservation());
			Assert.Equal(expected, service.PlayerProfile);
			await service.StopDuelAsync();
			Assert.Equal(expected, service.PlayerProfile);
			Assert.Equal(before, File.ReadAllText(path));
		}
		Assert.Equal(expected.PortraitId, service.WorldSaves.PerformAutoSave().SlotMeta!.PlayerPortraitId);
	}

	[Fact]
	public void AutoAndManualOfSameNumberAreDistinct_AndRollingSelectionSurvivesRestart()
	{
		string a = _saves.StartNewGame(new(PlayerName: "雾", CreateNewCharacter: true)).AppliedCharacterId;
		const int latest = WorldSaveSlotService.LatestAutoSlotId;
		const int first = WorldSaveSlotService.AutoSlotBase;
		Assert.True(_saves.SaveManualSlot(latest).Success);
		Assert.False(_saves.GetCurrentSlot()!.IsAutoSlot);
		Assert.Equal(latest, _saves.GetCurrentSlot()!.SlotId);
		Assert.True(_saves.PerformAutoSave().Success);
		Assert.True(_saves.GetCurrentSlot()!.IsAutoSlot);
		Assert.Equal(latest, _saves.GetCurrentSlot()!.SlotId);
		Assert.True(_saves.LoadAutoSlot(a, first).Success);
		var restarted = Reopen();
		Assert.Equal(first, restarted.GetCurrentSlot()!.SlotId);
		Assert.True(restarted.QuickContinueLatest().SlotMeta!.IsAutoSlot);
		Assert.Equal(latest, restarted.ActiveSlotId);
		Assert.True(restarted.LoadManualSlot(a, latest).Success);
		Assert.False(Reopen().QuickContinueLatest().SlotMeta!.IsAutoSlot);
	}

	[Fact]
	public void DeletedCharacterCannotOverwriteAnotherCharacterOrReappearFromWorkingFile()
	{
		string a = _saves.StartNewGame(new(PlayerName: "东", CreateNewCharacter: true)).AppliedCharacterId;
		string b = _saves.StartNewGame(new(PlayerName: "西", CreateNewCharacter: true)).AppliedCharacterId;
		Assert.Equal(a, _saves.DeleteCharacterProfile(b).Catalog.CurrentSlot!.CharacterId);
		var before = SaveSnapshot();
		Assert.False(_saves.SaveToSlot(1).Success);
		Assert.False(_saves.CreateNewManualSlot().Success);
		Assert.False(_saves.PerformAutoSave().Success);
		Assert.False(_saves.QuickContinueLatest(b).Success);
		Assert.Equal(before, SaveSnapshot());
		Assert.Equal("东", _saves.QuickContinueLatest().SlotMeta!.PlayerName);
		Assert.True(_saves.DeleteCharacterProfile(a).Success);
		var restored = new EraRpgWorldService(Path.Combine(_temp.FullName, "world.json"), _shop,
			new EgoDuelStorytellerService(_shop), () => _profile, seed: 18);
		using var scripts = restored.WorldScriptEngine;
		Assert.True(restored.HasExistingWorldSaveFile());
		var restarted = Reopen(restored);
		Assert.Null(restarted.GetCurrentSlot());
		Assert.False(restarted.PerformAutoSave().Success);
		Assert.Empty(restarted.ListCharacters());
	}

	[Fact]
	public void ForeignBundlesAndInvalidSlotAliasesNeverSelectOrDeleteTheDefaultSave()
	{
		string a = _saves.StartNewGame(new(PlayerName: "默认档案")).AppliedCharacterId;
		Assert.Equal(WorldSaveSlotService.DefaultCharacterId, a);
		Assert.True(_saves.PerformAutoSave().Success);
		string b = _saves.StartNewGame(new(PlayerName: "另一位", CreateNewCharacter: true)).AppliedCharacterId;
		string Manual(string id) => Path.Combine(SaveRoot, "characters", id, "manual", "slot_0001.json");
		File.Copy(Manual(a), Manual(b), overwrite: true);
		Assert.False(_saves.LoadManualSlot(b, 1).Success);
		Assert.Empty(_saves.ListAllSlots(b).ExistingManualSlots!);
		Assert.Equal(b, _saves.GetCurrentSlot()!.CharacterId);
		Assert.True(_saves.GetCurrentSlot()!.IsAutoSlot);
		Assert.False(_saves.DeleteAutoSlot(a, 1).Success);
		Assert.False(_saves.LoadAutoSlot(a, 1).Success);
		Assert.False(_saves.DeleteCharacterProfile("../").Success);
		Assert.False(_saves.LoadManualSlot("!", 1).Success);
		Assert.False(_saves.QuickContinueLatest("../").Success);
		Assert.True(_saves.LoadManualSlot(a, 1).Success);
		Assert.True(_saves.LoadAutoSlot(a, WorldSaveSlotService.AutoSlotBase).Success);
	}

	public void Dispose()
	{
		_world.WorldScriptEngine?.Dispose();
		_shop.RulesEngine.Dispose();
		_dungeon.RulesEngine.Dispose();
		_temp.Delete(recursive: true);
	}
}
