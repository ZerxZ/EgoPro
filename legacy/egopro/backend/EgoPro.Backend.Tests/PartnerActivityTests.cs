using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class PartnerActivityTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-lessons-");
    private readonly string _data = EraGameContentRegistry.ProbeDefaultDataDirectory()!;
    private readonly EraRpgWorldService _world;
    private readonly string _mod;
    private readonly string[] _scripts;
    private readonly string _id;

    public PartnerActivityTests()
    {
        _mod = Path.Combine(Path.GetDirectoryName(_data)!, "mods", "era_training");
        _scripts = Directory.GetFiles(Path.Combine(_mod, "scripts"), "*", SearchOption.AllDirectories)
            .Where(EraScriptFileLocator.IsEraScriptOrKojo).ToArray();
        var shop = new PlayerCardShopService(Path.Combine(_temp.FullName, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository());
        _world = new EraRpgWorldService(Path.Combine(_temp.FullName, "world.json"), shop,
            new EgoDuelStorytellerService(shop), () => new EraPlayerProfile(), seed: 2);
        Assert.Empty(_world.GetPartnerActivityView(710));
        LoadMod();
        _id = (string)View()["npc"]!;
    }

    private void LoadMod()
    {
        var content = EraGameContentRegistry.LoadFromDirectories([_data, Path.Combine(_mod, "data")]);
        Assert.Empty(content.Diagnostics);
        _world.ReloadOpenWorldFromContent(content.WithLocalization(new ExternalLocalizationManager("en-US")));
        _world.AttachWorldScripts(_scripts);
        Assert.Equal("", _world.WorldScriptEngine!.LastError);
    }

    private Dictionary<string, object?> View() => _world.GetPartnerActivityView(710);
    private PartnerActivityProgress Progress() =>
        _world.ExportSaveDataCopy().Npcs.Single(x => x.Id == _id).Activities["era_training"];
    private ExplorationActionOutcome Step(string key) =>
        _world.PerformPartnerActivity(710, _id, "training_" + key, (int)View()["revision"]!);

    [Fact]
    public void PracticeThenUpgradeSurvivesSleepReloadAndModuleRemoval()
    {
        Assert.Equal("partner_activity", _world.ExecuteCommandByCode(710).OpenPanelKey);
        int start = (int)View()["revision"]!;
        Assert.False(Step("drill").Success);
        Assert.False(Step("review").Success);
        Assert.False(Step("rapport").Success);
        var talk = Step("listen");
        Assert.True(talk.Success, talk.Message);
        Assert.Contains(_world.ExportSaveDataCopy().RecentFeed, e => e.SpeakerId == _id && talk.Message.Contains(e.Text));
        Assert.False(_world.PerformPartnerActivity(710, _id, "training_listen", start).Success);
        Assert.True(Step("signal").Success);
        Assert.True(Step("drill").Success);
        Assert.True(Step("reflect").Success);
        Assert.Equal(1, Progress().Jewels);
        Assert.True(Step("rapport").Success);
        Assert.Equal(0, Progress().Jewels);
        Assert.Equal(1, Progress().Rapport);
        Assert.False(Step("technique").Success);
        var save = _world.ExportSaveDataCopy();
        Assert.All(save.Npcs.Where(n => n.Id != _id), n => Assert.Empty(n.Activities));
        _world.ReloadOpenWorldFromContent(EraGameContentRegistry.GetOrLoadDefault());
        _world.AttachWorldScripts([]);
        Assert.Empty(View());
        Assert.False(_world.PerformPartnerActivity(710, _id, "training_listen", start).Success);
        _world.ImportSaveData(save);
        LoadMod();
        Assert.Equal(1, Progress().Rapport);
        ((IEraWorldScriptHost)_world).AdvanceNextMorning(1, 50, 0);
        Assert.True(_world.MoveToRoomAndFocusTyped(((IEraWorldScriptHost)_world).GetCharaRoom(_id), _id).Success);
        Assert.False(Step("signal").Success);
        Assert.True(Step("listen").Success);
        Assert.Equal(1, Progress().Turns);
        Assert.Equal(1, Progress().Rapport);
    }

    [Fact]
    public void StaleNpcNoEnergyAndInvalidOverridesDoNotChargeAnyone()
    {
        var save = _world.ExportSaveDataCopy();
        Assert.False(_world.InviteCompanion("missing")["success"] as bool?);
        Assert.False(_world.ExecuteAction("gift", "missing")["success"] as bool?);
        Assert.False(_world.ExecuteAction("talk", "missing")["success"] as bool?);
        Assert.Empty(_world.GetPartnerActivityView(710, "missing"));
        Assert.False(_world.PerformPartnerActivity(710, "missing", "training_listen", (int)View()["revision"]!).Success);
        save.Spirit = 0;
        _world.ImportSaveData(save);
        Assert.False(Step("listen").Success);
        save.Spirit = 50;
        _world.ImportSaveData(save);
        var rule = Path.Combine(_temp.FullName, "override.activity.ers");
        File.WriteAllText(rule, "export function training_plan(action: string) { return { minutes: 0, favor: 9999 } }");
        _world.AttachWorldScripts([.._scripts, rule]);
        Assert.False(Step("listen").Success);
        Assert.Equal(save.MinuteOfDay, _world.ExportSaveDataCopy().MinuteOfDay);
        File.WriteAllText(rule, "export function training_plan(action: string) { return { minutes: 7, trust: 9 } }");
        _world.AttachWorldScripts([.._scripts, rule]);
        Assert.True(Step("listen").Success);
        Assert.Equal(9, Progress().Trust);
        Assert.Equal(save.MinuteOfDay + 7, _world.ExportSaveDataCopy().MinuteOfDay);
    }

    [Fact]
    public void ActivityFilesOnlyAffectPreviewAndKeepLastGoodRevisionOnTypingError()
    {
        var rule = Path.Combine(_temp.FullName, "lesson.activity.ers");
        File.WriteAllText(rule, """
            export function activity_probe() { return 123 }
            export function training_plan(action: string) { return { minutes: 8, trust: 9 } }
            """);
        _world.AttachWorldScripts([.._scripts, rule]);
        Assert.False(_world.WorldScriptEngine!.TryInvokeInt("activity_probe", out _));
        using var generic = new EraGameplayRulesEngine(initialScriptPaths: [rule]);
        Assert.False(generic.TryInvokeInt("activity_probe", out _));
        File.WriteAllText(rule, "export function training_plan(");
        _world.AttachWorldScripts([.._scripts, rule]);
        Assert.NotEmpty(_world.WorldScriptEngine.LastError);
        Assert.True(Step("listen").Success);
        Assert.Equal(9, Progress().Trust);
        _world.AttachWorldScripts([]);
        Assert.False(Step("listen").Success);
        Assert.Equal(9, Progress().Trust);
    }

    [Theory]
    [InlineData("set_min_dp(9999999)")]
    [InlineData("set_require_sleep(true)")]
    public void ActivityChecksModRequirementsAtEntryAndSubmission(string requirement)
    {
        var data = _temp.CreateSubdirectory("commands").FullName;
        File.WriteAllText(Path.Combine(data, "requirements.erc"), $"command(\"era_training\")\n    {requirement}\n");
        var content = EraGameContentRegistry.LoadFromDirectories([_data, Path.Combine(_mod, "data"), data]);
        Assert.Empty(content.Diagnostics);
        _world.ReloadOpenWorldFromContent(content);
        var before = _world.ExportSaveDataCopy();
        Assert.False(_world.ExecuteCommandByCode(710).Success);
        Assert.False(Step("listen").Success);
        Assert.Equal(before.MinuteOfDay, _world.ExportSaveDataCopy().MinuteOfDay);
    }

    public void Dispose()
    {
        _world.WorldScriptEngine?.Dispose();
        _temp.Delete(recursive: true);
    }
}
