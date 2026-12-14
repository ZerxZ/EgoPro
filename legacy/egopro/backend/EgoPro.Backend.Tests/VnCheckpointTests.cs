using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class VnCheckpointTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-vn-save-");
    private readonly EraRpgWorldService _world;
    private readonly EraVnTheaterEngine _vn;
    private readonly WorldSaveSlotService _saves;
    private readonly string _script;

    private IEraWorldScriptHost Host => _world;

    public VnCheckpointTests()
    {
        string dir = _root.FullName;
        var cards = OriginalStarlightPack.CreateNamedCardRepository();
        var shop = new PlayerCardShopService(Path.Combine(dir, "shop.json"), cards, deterministicSeed: 11);
        var profile = new EraPlayerProfile("River", EraGender.Genderless);
        string selectedDeck = "builtin:ego_resonance";
        _world = new EraRpgWorldService(Path.Combine(dir, "world.json"), shop,
            new EgoDuelStorytellerService(shop, seed: 11), () => profile, seed: 11);
        var dungeon = new RoguelikeDungeonService(Path.Combine(dir, "dungeon.json"), cards, shop);
        _vn = new EraVnTheaterEngine(_world, _world.GetExplorationSnapshot);
        _saves = new WorldSaveSlotService(dir, _world, shop, dungeon, () => profile,
            (name, gender) => profile = new EraPlayerProfile(name, gender), () => selectedDeck, id => selectedDeck = id,
            beforeWorldReplace: () => _vn.Stop(keepCheckpoint: true));
        Assert.True(_saves.StartNewGame(new WorldNewGameOptions(PlayerName: "River")).Success);

        _script = Path.Combine(_root.CreateSubdirectory("mods/check/scripts/kojo").FullName, "visit.erk");
        File.WriteAllText(_script, """
            @EVENT("visit", PRIORITY: 100)
            @KOJO visit_start
                aria.smile: Welcome, {player}.
                @CHOICE "hidden" Hidden [WHEN: dp < 0]
                    @DO World.add_dp(999, "hidden")
                @CHOICE "locked" Locked [LOCK: rep < 10000, REASON: "Reputation"]
                    @DO World.add_dp(999, "locked")
                @CHOICE "visit" Visit
                    @DO World.add_dp(10, "visit")
                    @DO Chara.add_favor("aria", 7)
                    @TOAST "First reward"
                    aria.happy: First reward.
                    @DO World.add_dp(3, "conclusion")
                    aria.smile: End.
                @CHOICE "leave" Return
                    aria.normal: Goodbye.
                @RETURN true
            """);
    }

    [Fact]
    public async Task SlotRestoresStageCg_WithoutRegrantingRewardsOrRollingBackFavorites()
    {
        var content = new EraGameContentSnapshot
        {
            Cgs = [
                new("station", "Station", "Platform", "story", "", "", "", "", "", ""),
                new("postcard", "Postcard", "Desk", "story", "", "", "", "", "", ""),
            ],
        };
        var workspace = new EgoProWorkspaceLocator(_root.FullName, new(), "test");
        string path = Path.Combine(_root.FullName, "gallery.json");
        var gallery = new EraCgGalleryService(path, content, workspace);
        _world.AttachCgGallery(gallery);
        File.WriteAllText(_script, """
            @EVENT("arrive", PRIORITY: 100)
            @KOJO visit_start
                @DO Story.show_cg("station", "The last train.")
                aria.smile: Welcome.
                @DO Story.hide_cg()
                aria.smile: All aboard!
                @RETURN true
            """);
        var first = await _vn.StartEventAsync(_script, "arrive");
        Assert.True(first is not null, _vn.LastError);
        Assert.Equal("station", gallery.GetActiveStageState().Id);
        Assert.True(_saves.SaveManualSlot(7, alsoUpdateAuto: false).Success);
        Assert.NotNull(await _vn.AdvanceAsync());
        Assert.Empty(gallery.GetActiveStageState().Id);
        Assert.True(_saves.SaveManualSlot(8, alsoUpdateAuto: false).Success);
        Assert.True(gallery.ToggleFavorite("station").Found);
        byte[] permanent = File.ReadAllBytes(path);
        Assert.True(_saves.LoadFromSlot(7).Success);
        Assert.NotNull(await _vn.ResumeAsync(_script));
        Assert.Equal("station", gallery.GetActiveStageState().Id);
        Assert.Equal("The last train.", gallery.GetActiveStageState().Caption);
        Assert.Equal(1, gallery.GetSnapshot().FavoriteCount);
        Assert.True(_saves.LoadFromSlot(8).Success);
        Assert.NotNull(await _vn.ResumeAsync(_script));
        Assert.Empty(gallery.GetActiveStageState().Id);

        var invalid = _world.ExportSaveDataCopy();
        invalid.ActiveCgId = "postcard";
        _world.ImportSaveData(invalid);
        Assert.False(gallery.IsUnlocked("postcard"));
        Assert.Empty(gallery.GetActiveStageState().Id);
        Assert.Equal(permanent, File.ReadAllBytes(path));
        var reloaded = new EraCgGalleryService(path, content, workspace);
        Assert.True(Assert.Single(reloaded.GetSnapshot().Entries, e => e.Id == "station").IsFavorite);
    }

    private async Task<EraVnLineState> OpenChoices()
    {
        var line = await _vn.StartEventAsync(_script, "missing|visit");
        Assert.True(line is not null, _vn.LastError);
        var prompt = await _vn.AdvanceAsync();
        Assert.True(prompt is not null && prompt.Choices.Count > 0, _vn.LastError);
        return prompt;
    }

    [Fact]
    public async Task InvalidChoiceCannotAdvanceOrGrantRewards_AndRevisitRemembersTheChosenId()
    {
        var choices = await OpenChoices();
        Assert.Equal("visit", _vn.SavedCheckpoint!.EventName);
        Assert.Equal("mods/check/scripts/kojo/visit.erk", _vn.SavedCheckpoint.ScriptKey);
        Assert.DoesNotContain(choices.Choices, c => c.Id == "hidden");
        Assert.Contains(choices.Choices, c => c.Id == "locked" && !c.IsAllowed);
        Assert.DoesNotContain(choices.Choices, c => c.WasSelected);
        int before = Host.PlayerDp;
        foreach (string invalid in new[] { "locked", "hidden", "unknown", "" })
            Assert.Same(choices, await _vn.SelectChoiceAsync(invalid));
        Assert.Same(choices, await _vn.AdvanceAsync());
        Assert.Equal(before, Host.PlayerDp);
        Assert.NotNull(await _vn.SelectChoiceAsync("leave"));
        Assert.Null(await _vn.AdvanceAsync());
        Assert.Null(_vn.SavedCheckpoint);
        var repeat = await OpenChoices();
        Assert.Equal("leave", Assert.Single(repeat.Choices, c => c.WasSelected).Id);
    }

    [Fact]
    public async Task ManualAndAutoSlots_RebuildPromptAndChosenBranchWithoutRepeatingWritesOrCues()
    {
        var firstPrompt = await OpenChoices();
        int before = Host.PlayerDp;
        int favor = Host.GetCharaFavor("aria");
        Assert.True(_saves.SaveManualSlot(7, alsoUpdateAuto: false).Success);
        var afterSelection = await _vn.SelectChoiceAsync("visit");
        Assert.NotNull(afterSelection);
        Assert.Equal(before + 10, Host.PlayerDp);
        Assert.Equal(favor + 7, Host.GetCharaFavor("aria"));
        Assert.True(_saves.SaveManualSlot(8, alsoUpdateAuto: true).Success);

        Assert.NotNull(await _vn.AdvanceAsync());
        Assert.Equal(before + 13, Host.PlayerDp);
        Assert.True(_saves.LoadFromSlot(7).Success);
        Assert.False(_vn.IsActive);
        Assert.Equal(before, Host.PlayerDp);
        var prompt = await _vn.ResumeAsync(_script);
        Assert.True(prompt is not null, _vn.LastError);
        Assert.Equal(firstPrompt.Seq, prompt.Seq);
        Assert.Equal(firstPrompt.RawText, prompt.RawText);
        Assert.Equal(firstPrompt.Choices, prompt.Choices);
        Assert.NotNull(await _vn.SelectChoiceAsync("leave"));

        Assert.True(_saves.LoadAutoSlot(_saves.ActiveCharacterId, WorldSaveSlotService.LatestAutoSlotId).Success);
        int cues = 0;
        int published = 0;
        _vn.StageCueEmitted += _ => cues++;
        _vn.StateChanged += _ => published++;
        var restored = await _vn.ResumeAsync(_script);
        Assert.True(restored is not null, _vn.LastError);
        Assert.Equal(afterSelection.Seq, restored.Seq);
        Assert.Equal(afterSelection.RawText, restored.RawText);
        Assert.Equal(0, cues);
        Assert.Equal(1, published);
        Assert.Equal(before + 10, Host.PlayerDp);
        Assert.Equal(favor + 7, Host.GetCharaFavor("aria"));
        Assert.NotNull(await _vn.AdvanceAsync());
        Assert.Equal(before + 13, Host.PlayerDp);
        Assert.Null(await _vn.AdvanceAsync());
        Assert.Null(_vn.SavedCheckpoint);
    }

    [Fact]
    public async Task ChangedScriptCannotExecuteDuringResume_OriginalScriptRemainsRecoverable()
    {
        var prompt = await OpenChoices();
        int before = Host.PlayerDp;
        string original = File.ReadAllText(_script);
        File.WriteAllText(_script, original.Replace("Welcome, {player}.", "New revision."));
        Assert.Null(await _vn.ResumeAsync(_script));
        Assert.NotEmpty(_vn.LastError);
        Assert.False(_vn.IsActive);
        Assert.NotNull(_vn.SavedCheckpoint);
        Assert.Equal(before, Host.PlayerDp);
        File.WriteAllText(_script, original);
        Assert.Equal(prompt.Seq, (await _vn.ResumeAsync(_script))!.Seq);
        _vn.Stop();
        Assert.Null(_vn.SavedCheckpoint);
    }

    [Fact]
    public async Task EventLookupUsesActualCandidateAndReportsMissingEvents()
    {
        var passed = new List<string>();
        _vn.CuePassed += passed.Add;
        Assert.Null(await _vn.StartEventAsync(_script, "missing"));
        Assert.False(_vn.IsActive);
        Assert.NotEmpty(_vn.LastError);
        Assert.Empty(passed);
        await OpenChoices();
        Assert.Equal("visit", Assert.Single(passed));
    }

    [Fact]
    public async Task RebuildPublishesOnlyFinalPersistentStageState()
    {
        const string script = """
            @EVENT("stage", PRIORITY: 100)
            @KOJO opening
                @BG "morning"
                @BGM "walk"
                @TOAST "Seen once"
                aria.smile: First
                @BG "evening"
                aria.happy: Second
                @RETURN true
            """;
        Assert.NotNull(await _vn.StartEventAsync(script, "stage", isFilePath: false));
        var end = await _vn.AdvanceAsync();
        Assert.NotNull(end);
        _vn.Stop(keepCheckpoint: true);
        var cues = new List<EraVnStageCue>();
        _vn.StageCueEmitted += cues.Add;
        Assert.Equal(end.Seq, (await _vn.ResumeAsync(script, isFilePath: false))!.Seq);
        Assert.Equal(2, cues.Count);
        Assert.Contains(cues, cue => cue.Kind == "bg" && cue.Value == "evening");
        Assert.Contains(cues, cue => cue.Kind == "bgm" && cue.Value == "walk");
    }

    [Fact]
    public async Task ReplayUsesRecordedFlagAndResourceReadsThenReturnsToLiveWorld()
    {
        const string script = """
            @EVENT("flags", PRIORITY: 100)
            @KOJO flags_start
                @IF World.has_flag("visited_station")
                    aria.smile: Revisit
                @ELSE
                    @DO World.set_flag("visited_station", "yes")
                    @DO World.add_dp(17, "station")
                    aria.happy: First
                @DO World.add_dp(1, "later")
                aria.normal: Later
                @RETURN true
            """;
        int dp = Host.PlayerDp;
        Assert.Equal("First", (await _vn.StartEventAsync(script, "flags", isFilePath: false))!.RawText);
        Assert.True(Host.HasFlag("visited_station"));
        Assert.Equal(dp + 17, Host.PlayerDp);
        Assert.Equal("First", (await _vn.ResumeAsync(script, isFilePath: false))!.RawText);
        Assert.Equal(dp + 17, Host.PlayerDp);
        Assert.Equal("Later", (await _vn.AdvanceAsync())!.RawText);
        Assert.Equal(dp + 18, Host.PlayerDp);
        Assert.Equal("Revisit", (await _vn.StartEventAsync(script, "flags", isFilePath: false))!.RawText);
        Assert.Equal(dp + 18, Host.PlayerDp);
    }

    public void Dispose()
    {
        _vn.Dispose();
        _world.WorldScriptEngine?.Dispose();
        _root.Delete(recursive: true);
    }
}
