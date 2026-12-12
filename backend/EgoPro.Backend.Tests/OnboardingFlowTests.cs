using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class OnboardingFlowTests : IDisposable
{
	private const string Entry = "tushan_newgame_onboarding";
	private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-onboarding-");
	private readonly EraGameContentSnapshot _content = EraGameContentRegistry.GetOrLoadDefault();
	private readonly string _script = EraScriptFileLocator.DiscoverScriptFiles()
		.First(path => path.EndsWith("tushan_onboarding.erk", StringComparison.OrdinalIgnoreCase));
	private readonly PlayerCardShopService _shop;
	private readonly EraRpgWorldService _world;
	private readonly EraVnTheaterEngine _vn;
	private readonly WorldSaveSlotService _saves;
	private readonly List<string> _missions = [];
	private readonly List<string> _materialized = [];
	private EraPlayerProfile _player = new();
	private string _activeDeck = "local:practice";
	private IEraWorldScriptHost Host => _world;

	public OnboardingFlowTests()
	{
		string dir = _temp.FullName;
		var cards = OriginalStarlightPack.CreateNamedCardRepository(_content);
		_shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), cards, deterministicSeed: 17);
		_world = new EraRpgWorldService(Path.Combine(dir, "world.json"), _shop, new EgoDuelStorytellerService(_shop),
			() => _player, seed: 17, initialContent: _content);
		_vn = new EraVnTheaterEngine(_world, _world.GetExplorationSnapshot);
		_saves = new WorldSaveSlotService(dir, _world, _shop,
			new RoguelikeDungeonService(Path.Combine(dir, "dungeon.json"), cards, _shop),
			() => _player, (name, gender) => _player = new(name, gender), () => _activeDeck, deck => _activeDeck = deck,
			materializeStarterStoryDeck: (_, id) => Materialize(id),
			beforeWorldReplace: () => _vn.Stop(keepCheckpoint: true));
		_world.OnMissionProgressRecorded = (id, _) => _missions.Add(id);
		_world.OnCrisisStarterDeckAdopted = id =>
		{
			var (copy, title) = Materialize(id);
			_saves.SetActiveStoryDeck(copy, title);
			return title;
		};
	}

	private (string, string) Materialize(string id)
	{
		_materialized.Add(id);
		return ("story:" + id, _content.StarterDecks.Single(d => d.Id == id).Title);
	}

	private async Task<EraVnLineState> UntilChoice(Task<EraVnLineState?> action)
	{
		var line = await action;
		for (int step = 0; line is { Choices.Count: 0 } && step < 40; step++)
			line = await _vn.AdvanceAsync();
		Assert.Equal("", _vn.LastError);
		Assert.NotNull(line);
		Assert.NotEmpty(line.Choices);
		return line;
	}

	[Fact]
	public void FreeGame_RespectsCustomDeckAcrossLoadAndCannotRunStoryRewards()
	{
		var result = _saves.StartNewGame(new WorldNewGameOptions(EraWorldGameMode.Free, "旅行者", EraGender.Genderless,
			"custom", "实战原稿", CreateNewCharacter: true));
		Assert.True(result.Success);
		Assert.Equal("completed", _world.GetTushanOnboardingStage());
		Assert.Equal("local:practice", result.AppliedDeckId);
		Assert.Empty(_materialized);
		_activeDeck = "local:changed";
		Assert.True(_saves.LoadFromSlot(1).Success);
		Assert.Equal("local:practice", _activeDeck);
		Assert.Equal(EraGender.Genderless, _player.Gender);
		var old = _world.ExportSaveDataCopy();
		old.ScriptFlags[EraRpgWorldService.FlagOnboardingStage] = "pending_intro";
		_world.ImportSaveData(old);
		Assert.Equal("completed", _world.GetTushanOnboardingStage());
		Assert.False(_world.CompleteTushanDuelistRegistration());
		Assert.Empty(_world.AdoptCrisisStarterDeck(_content.StoryStarterDeckId));
		Assert.Empty(_missions);
		Assert.Empty(_materialized);
	}

	[Fact]
	public async Task FastStart_PreservesStarterAndCompletesBothTasksOnce()
	{
		var created = _saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: _content.StoryStarterDeckId));
		var prompt = await UntilChoice(_vn.StartEventAsync(_script, Entry));
		Assert.Contains(prompt.Choices, choice => choice.Id == "keep_starter");
		Assert.Empty(_world.AdoptCrisisStarterDeck(_content.StoryStarterDeckId));
		Assert.Null(await _vn.SelectChoiceAsync("keep_starter"));
		Assert.Equal("", _vn.LastError);
		Assert.Equal("completed", _world.GetTushanOnboardingStage());
		Assert.Equal(created.AppliedDeckId, _saves.ActiveStoryDeckId);
		Assert.Single(_materialized);
		Assert.Equal(["tushan_register_duelist", "tushan_crisis_deck_adapt"], _missions);
		Assert.True(_saves.LoadFromSlot(WorldSaveSlotService.LatestAutoSlotId).Success);
		Assert.Equal("completed", _world.GetTushanOnboardingStage());
		Assert.False(_world.CompleteTushanDuelistRegistration());
		Assert.Empty(_world.AdoptCrisisStarterDeck("builtin:chrono_dragon"));
		Assert.Single(_materialized);
	}

	[Fact]
	public async Task Story_SignedAutoSaveReturnsToChoiceAndManualCheckpointReplaysWithoutAwards()
	{
		_saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: _content.StoryStarterDeckId));
		await UntilChoice(_vn.StartEventAsync(_script, Entry));
		await UntilChoice(_vn.SelectChoiceAsync("read_terms"));
		await UntilChoice(_vn.SelectChoiceAsync("sign_register"));
		Assert.Equal("crisis_active", _world.GetTushanOnboardingStage());
		Assert.True(_saves.LoadFromSlot(WorldSaveSlotService.LatestAutoSlotId).Success);
		Assert.Null(_vn.SavedCheckpoint);
		var deck = await UntilChoice(_vn.StartEventAsync(_script, Entry));
		Assert.Equal(["mecha", "magica", "dragon"], deck.Choices.Select(choice => choice.Id));
		Assert.Empty(_world.AdoptCrisisStarterDeck("missing_deck"));
		Assert.Equal("crisis_active", _world.GetTushanOnboardingStage());
		Assert.Single(_missions);
		int mentorFavor = Host.GetCharaFavor("tushan_qingzhi");
		var next = await UntilChoice(_vn.SelectChoiceAsync("dragon"));
		Assert.Contains(next.Choices, option => option.Id == "trial_duel");
		Assert.Contains(next.Choices, option => option.Id == "free_explore");
		Assert.Equal("story:builtin:chrono_dragon", _saves.ActiveStoryDeckId);
		Assert.True(_saves.SaveManualSlot(2, alsoUpdateAuto: false).Success);
		int coins = _shop.GetEconomySummary().Coins;
		int newFavor = Host.GetCharaFavor("tushan_qingzhi");
		Assert.True(newFavor > mentorFavor);
		Assert.True(_saves.LoadFromSlot(WorldSaveSlotService.LatestAutoSlotId).Success);
		Assert.Equal(newFavor, Host.GetCharaFavor("tushan_qingzhi"));
		Assert.True(_saves.LoadFromSlot(2).Success);
		var resumed = await _vn.ResumeAsync(_script);
		Assert.NotNull(resumed);
		Assert.Equal(next.Seq, resumed.Seq);
		await UntilChoice(_vn.SelectChoiceAsync("choose_companion"));
		Assert.False(Host.InviteCharaCompanion("missing"));
		Assert.Equal(0, Host.PartyCount);
		Assert.NotNull(await _vn.SelectChoiceAsync("walk_feiying"));
		Assert.True(Host.IsCharaFollowing("tushan_feiying"));
		Assert.True(_saves.LoadFromSlot(WorldSaveSlotService.LatestAutoSlotId).Success);
		Assert.True(Host.IsCharaFollowing("tushan_feiying"));

		// 进入重温分支，改选另一套卡组，也不改变现有角色和资产。
		await UntilChoice(_vn.StartEventAsync(_script, Entry));
		await UntilChoice(_vn.SelectChoiceAsync("sign_register"));
		await UntilChoice(_vn.SelectChoiceAsync("magica"));
		Assert.Equal("story:builtin:chrono_dragon", _saves.ActiveStoryDeckId);
		Assert.Equal(coins, _shop.GetEconomySummary().Coins);
		Assert.Equal(newFavor, Host.GetCharaFavor("tushan_qingzhi"));
		Assert.Equal(["tushan_register_duelist", "tushan_crisis_deck_adapt"], _missions);
		Assert.Equal(2, _materialized.Count);
	}

	[Fact]
	public async Task SelectingExistingStoryDeckDoesNotCopyItAgainAndCanDepartAlone()
	{
		_saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: "builtin:astral_mecha"));
		await UntilChoice(_vn.StartEventAsync(_script, Entry));
		await UntilChoice(_vn.SelectChoiceAsync("sign_register"));
		await UntilChoice(_vn.SelectChoiceAsync("mecha"));
		await UntilChoice(_vn.SelectChoiceAsync("choose_companion"));
		Assert.Null(await _vn.SelectChoiceAsync("walk_solo"));
		Assert.Equal("", _vn.LastError);
		Assert.Equal(0, Host.PartyCount);
		Assert.Single(_materialized);
	}

	[Fact]
	public async Task TrialDuelIsOfferedOnceAtTheEndOfTheScene()
	{
		_saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: _content.StoryStarterDeckId));
		Assert.Equal(Entry, _world.GetOpeningSceneKey());
		Assert.Equal("tushan_monthly_collection", _world.GetMonthlySceneKey());
		await UntilChoice(_vn.StartEventAsync(_script, Entry));
		await UntilChoice(_vn.SelectChoiceAsync("sign_register"));
		await UntilChoice(_vn.SelectChoiceAsync("magica"));
		var line = await _vn.SelectChoiceAsync("trial_duel");
		for (int step = 0; line is not null && step < 12; step++)
			line = await _vn.AdvanceAsync();
		Assert.Null(line);
		Assert.Equal("", _vn.LastError);
		var invitation = Assert.IsType<PendingExplorationDuelLaunch>(_vn.TakeCompletedDuel());
		Assert.Equal("single_1v1", invitation.ModeKey);
		Assert.Equal("tushan_feiying", invitation.NpcId);
		Assert.Equal("friendly", invitation.WagerKind);
		Assert.Null(_vn.TakeCompletedDuel());
		Assert.Null(_world.ExecuteCommandByCode(601).DuelLaunch);
	}

	[Fact]
	public async Task ModChangesOpeningAndKeepsExistingDeckUntilRemoved()
	{
		var data = EraGameContentRegistry.ProbeDefaultDataDirectory()!;
		string root = Path.GetDirectoryName(data)!;
		var content = EraGameContentRegistry.LoadFromDirectories([data, Path.Combine(root, "mods", "harbor_opening", "data")]);
		Assert.Empty(content.Diagnostics);
		_world.ReloadOpenWorldFromContent(content);
		_saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: _content.StoryStarterDeckId));
		Assert.Equal("story.opening", _world.GetOpeningSceneKey());
		var scene = content.DialogueScenes[_world.GetOpeningSceneKey()];
		string script = Path.Combine(root, scene.Script);
		var choices = await UntilChoice(_vn.StartEventAsync(script, scene.Entry));
		Assert.Equal(["pier_match", "pier_leave"], choices.Choices.Select(choice => choice.Id));
		Assert.Equal(scene.Script, _vn.SavedCheckpoint?.ScriptKey);
		Assert.Equal("completed", _world.GetTushanOnboardingStage());
		Assert.Single(_materialized);
		Assert.Null(await _vn.SelectChoiceAsync("pier_match"));
		Assert.Equal("tushan_feiying", _vn.TakeCompletedDuel()?.NpcId);
		_world.ReloadOpenWorldFromContent(_content);
		Assert.Equal(Entry, _world.GetOpeningSceneKey());
	}

	[Fact]
	public async Task InterruptedRequestDoesNotEscapeAndResumesOnlyFromItsOwnCheckpoint()
	{
		const string source = """
			@EVENT("lesson", PRIORITY: 100)
			@KOJO lesson_start
			    @DO Story.trigger_duel("tushan_feiying", "", "friendly")
			    桌上的牌已洗好。
			    @RETURN true
			""";
		string path = Path.Combine(_temp.FullName, "lesson.erk");
		File.WriteAllText(path, source);
		_saves.StartNewGame(new WorldNewGameOptions(StarterDeckId: _content.StoryStarterDeckId));
		Assert.NotNull(await _vn.StartEventAsync(path, "lesson"));
		Assert.Null(_vn.TakeCompletedDuel());
		_vn.Stop(keepCheckpoint: true);
		Assert.Null(_vn.TakeCompletedDuel());
		Assert.NotNull(await _vn.ResumeAsync(path));
		Assert.Null(await _vn.AdvanceAsync());
		Assert.Equal("tushan_feiying", _vn.TakeCompletedDuel()?.NpcId);
		Assert.Null(_vn.TakeCompletedDuel());
		Assert.False(Host.QueueStoryDuel("missing", "", "friendly"));
	}

	public void Dispose()
	{
		_vn.Dispose();
		_world.WorldScriptEngine?.Dispose();
		_temp.Delete(recursive: true);
	}
}
