using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class OpeningCheckpointRecoveryTests : IDisposable
{
    private const string Opening = "tushan_newgame_onboarding";
    private const string Monthly = "tushan_monthly_collection";
    private const string OldSource = """
        @EVENT("tushan_newgame_onboarding", PRIORITY: 100)
        @KOJO old_start
            旧版登记处。
            @CHOICE "previous" 上一版选项
                @RETURN true

        @EVENT("tushan_monthly_collection", PRIORITY: 100)
        @KOJO old_bill
            旧版月账。
            @RETURN true
        """;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-opening-recovery-");
    private readonly EgoProWorkspaceLocator _workspace;
    private readonly DuelBackendService _service;
    private readonly string _script;
    private EraVnTheaterEngine Vn => _service.VnTheater;
    private IEraVnProgressStore Store => _service.RpgWorld;
    private EraVnCheckpoint Checkpoint => Assert.IsType<EraVnCheckpoint>(Vn.SavedCheckpoint);

    public OpeningCheckpointRecoveryTests()
    {
        _workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(_root.FullName);
        _workspace.Manifest.HotReloadEnabled = false;
        _service = new DuelBackendService(workspace: _workspace, allowAutoDetectExternal: false);
        _script = Path.Combine(_root.CreateSubdirectory("scripts/kojo").FullName, "tushan_onboarding.erk");
        File.WriteAllText(_script, OldSource);
        Assert.True(_service.WorldSaves.StartNewGame(new(CreateNewCharacter: true)).Success);
    }

    private EraVnCheckpoint SaveAndLoad(int slot = 2)
    {
        Assert.True(_service.WorldSaves.SaveToSlot(slot, alsoUpdateAuto99: false).Success);
        Assert.True(_service.WorldSaves.LoadFromSlot(slot).Success);
        return Checkpoint;
    }

    private async Task RecordChoice(string? path = null)
    {
        Assert.NotNull(await Vn.StartEventAsync(path ?? _script, Opening));
        var prompt = await Vn.AdvanceAsync();
        Assert.NotNull(prompt);
        Assert.Equal("previous", Assert.Single(prompt.Choices).Id);
        Assert.Equal(_workspace.Manifest.ProjectId, Checkpoint.ProjectId);
    }

    [Theory]
    [InlineData(false, 2, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, WorldSaveSlotService.LatestAutoSlotId, false)]
    public async Task ChangedProjectOpeningRestartsAtCurrentStage_WithoutReplayingChoicesOrRewritingSlot(
        bool signed, int slot, bool legacy)
    {
        if (signed) Assert.True(_service.RpgWorld.CompleteTushanDuelistRegistration());
        await RecordChoice();
        if (legacy) Store.SetVnCheckpoint(Checkpoint with { ProjectId = "" });
        var saved = SaveAndLoad(slot);
        string file = Assert.Single(Directory.GetFiles(_workspace.SavesRoot,
            slot == 2 ? "slot_0002.json" : "auto_latest.json", SearchOption.AllDirectories));
        byte[] before = File.ReadAllBytes(file);
        string source = EraScriptFileLocator.DiscoverScriptFiles()
            .First(path => path.EndsWith("tushan_onboarding.erk", StringComparison.OrdinalIgnoreCase));
        File.Copy(source, _script, overwrite: true);
        int coins = _service.CardShop.GetEconomySummary().Coins;
        var host = (IEraWorldScriptHost)_service.RpgWorld;
        int favor = host.GetCharaFavor("tushan_qingzhi");

        Assert.Null(await Vn.ResumeAsync(_script));
        Assert.Same(saved, Vn.SavedCheckpoint);
        var line = await _service.ResumeDialogueOrOpeningAsync(saved);
        for (int step = 0; line is { Choices.Count: 0 } && step < 32; ++step)
            line = await Vn.AdvanceAsync();

        Assert.Empty(Vn.LastError);
        Assert.NotNull(line);
        Assert.Equal(signed ? new[] { "mecha", "magica", "dragon" } : ["read_terms", "sign_register", "keep_starter"],
            line.Choices.Select(choice => choice.Id));
        Assert.Equal(signed ? "crisis_active" : "pending_intro", _service.RpgWorld.GetTushanOnboardingStage());
        Assert.Equal(favor, host.GetCharaFavor("tushan_qingzhi"));
        Assert.Equal(coins, _service.CardShop.GetEconomySummary().Coins);
        Assert.NotEqual(saved.ScriptDigest, Checkpoint.ScriptDigest);
        Assert.Equal(_workspace.Manifest.ProjectId, Checkpoint.ProjectId);
        Assert.Empty(Checkpoint.Selections);
        Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Fact]
    public async Task UnchangedSourceResumesAtSavedChoice_AndReplayDivergenceDoesNotRestart()
    {
        await RecordChoice();
        var saved = SaveAndLoad();
        var line = await _service.ResumeDialogueOrOpeningAsync(saved);
        Assert.NotNull(line);
        Assert.Equal(saved.Seq, line.Seq);
        Assert.Equal("previous", Assert.Single(line.Choices).Id);
        Store.SetVnCheckpoint(Checkpoint with { VisibleChoiceIds = ["different"] });
        saved = SaveAndLoad();
        Assert.Null(await _service.ResumeDialogueOrOpeningAsync(saved));
        Assert.NotEmpty(Vn.LastError);
        Assert.Same(saved, Vn.SavedCheckpoint);
    }

    [Theory]
    [InlineData("other_event")]
    [InlineData("other_project")]
    [InlineData("bad_digest")]
    [InlineData("bad_step")]
    [InlineData("completed")]
    [InlineData("moved_route")]
    [InlineData("mod_override")]
    [InlineData("mod_source")]
    [InlineData("missing_event")]
    public async Task ChangedSourceDoesNotReplaceUnrelatedOrInvalidCheckpoint(string scenario)
    {
        var world = _service.RpgWorld;
        if (scenario == "completed")
        {
            Assert.True(world.CompleteTushanDuelistRegistration());
            Assert.NotEmpty(world.AdoptCrisisStarterDeck("builtin:astral_mecha"));
        }
        string path = scenario switch
        {
            "mod_source" => MountMod(),
            "moved_route" => Path.Combine(_workspace.ScriptsRoot, "another.erk"),
            _ => _script,
        };
        File.WriteAllText(path, OldSource);
        if (scenario == "other_event") Assert.NotNull(await Vn.StartEventAsync(path, Monthly));
        else await RecordChoice(path);
        Store.SetVnCheckpoint(scenario switch
        {
            "other_project" => Checkpoint with { ProjectId = "other" },
            "bad_digest" => Checkpoint with { ScriptDigest = "damaged" },
            "bad_step" => Checkpoint with { Seq = 0 },
            _ => Checkpoint,
        });
        var saved = SaveAndLoad();
        if (scenario == "mod_override")
        {
            var modPath = MountMod();
            Assert.Equal(modPath, _service.ResolveVnTheaterScriptPath(saved.ScriptKey));
        }
        File.WriteAllText(path, scenario == "missing_event" ? """
            @EVENT("other", PRIORITY: 100)
            @KOJO tushan_newgame_onboarding
                不可投递到同名函数。
                @RETURN true
            """ : OldSource + "\n// new revision");
        Assert.Null(await _service.ResumeDialogueOrOpeningAsync(saved));
        Assert.Same(saved, Vn.SavedCheckpoint);
        Assert.False(Vn.IsActive);
        Assert.NotEmpty(Vn.LastError);
    }

    private string MountMod()
    {
        string dir = _root.CreateSubdirectory("mods/check").FullName;
        string path = Path.Combine(dir, "scripts", "kojo", "tushan_onboarding.erk");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(Path.Combine(dir, "mod.json"), """{"id":"check","name":"check","enabled":true}""");
        File.WriteAllText(path, OldSource);
        return path;
    }

    public void Dispose()
    {
        _service.Dispose();
        _root.Delete(recursive: true);
    }
}
