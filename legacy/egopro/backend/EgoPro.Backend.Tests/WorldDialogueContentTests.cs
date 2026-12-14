using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class WorldDialogueContentTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-dialogue-");
    private readonly ExternalLocalizationManager _language = new("zh-CN");
    private readonly string _root = FindProjectRoot();
    private EraRpgWorldService? _world;

    private string SavePath => Path.Combine(_temp.FullName, "world.json");

    private static string FindProjectRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "EgoPro.csproj")))
                return dir.FullName;
        throw new DirectoryNotFoundException("EgoPro.csproj");
    }

    private EraRpgWorldService StartWorld()
    {
        var repo = OriginalStarlightPack.CreateNamedCardRepository();
        var shop = new PlayerCardShopService(Path.Combine(_temp.FullName, "shop.json"), repo,
            static (_, _) => null, deterministicSeed: 11);
        _world = new EraRpgWorldService(SavePath, shop, new EgoDuelStorytellerService(shop, seed: 11),
            static () => new EraPlayerProfile("River", EraGender.Genderless), seed: 11,
            initialContent: EraGameContentRegistry.GetOrLoadDefault().WithLocalization(_language));
        Assert.Equal("", _world.WorldScriptEngine!.LastError);
        return _world;
    }

    private void LoadEnglish(string json)
    {
        var source = Path.Combine(_temp.FullName, "en-US.json");
        File.WriteAllText(source, json);
        _language.ReloadFromFiles([source], _temp.FullName);
        _language.SetLocale("en-US");
    }

    [Fact]
    public void GalleryUsesActiveLanguageWhileKeepingUnlockedAndFavoriteState()
    {
        var content = new EraGameContentSnapshot
        {
            Cgs = [new("station", "Station", "Platform", "story", "guide", "Traveler", "", "", "Notes", "Pass")],
        }.WithLocalization(_language);
        var workspace = new EgoProWorkspaceLocator(_temp.FullName, new(), "test");
        var gallery = new EraCgGalleryService(Path.Combine(_temp.FullName, "gallery.json"), content, workspace);
        gallery.ShowEventCg("station");
        gallery.ToggleFavorite("station");
        LoadEnglish("""
            {
              "cg.station.title": "Evening station",
              "cg.station.subtitle": "Departure",
              "cg.station.character_label": "Conductor",
              "cg.station.description": "The last train",
              "cg.station.unlock_hint": "Show a ticket",
              "gallery.category.story": "Narrative"
            }
            """);
        gallery.ReloadFromContent(content, workspace);
        var view = gallery.GetSnapshot();
        var entry = Assert.Single(view.Entries);
        Assert.True(entry.IsUnlocked && entry.IsFavorite);
        Assert.Equal("Evening station", view.ActiveCgTitle);
        Assert.Equal("Departure", view.ActiveCgCaption);
        Assert.Equal("Conductor", entry.CharacterLabel);
        Assert.Equal("The last train", entry.Description);
        Assert.Equal("Show a ticket", entry.UnlockHint);
        Assert.Equal("Narrative", Assert.Single(view.Categories, c => c.Key == "story").Label);
        _language.SetLocale("zh-CN");
        gallery.ReloadFromContent(content, workspace);
        Assert.Equal("Station", gallery.GetSnapshot().ActiveCgTitle);
    }

    [Fact]
    public void LanguageChange_RefreshesTextAndNewKojoWithoutRewritingHistoryOrSave()
    {
        var world = StartWorld();
        world.SaveNow();
        var initial = world.GetExplorationSnapshot();
        var save = File.ReadAllBytes(SavePath);
        LoadEnglish("""
            {
              "room.city_hall.name": "Central Hall",
              "chara.aria.name": "Guide",
              "chara.aria.short_name": "A",
              "world.companion.reply": "Ready, {player}! {target_name} is here."
            }
            """);
        world.RefreshLocalizedContent();
        var localized = world.GetExplorationSnapshot();
        Assert.True(localized.Revision > initial.Revision);
        Assert.Equal("Central Hall", localized.RoomName);
        Assert.Contains(localized.PresentNpcs, x => x.Id == "aria" && x.Name == "Guide" && x.ShortName == "A");
        Assert.Equal(initial.NarrativeLogs.Select(x => x.Text), localized.NarrativeLogs.Select(x => x.Text));
        Assert.Equal(save, File.ReadAllBytes(SavePath));

        Assert.True((bool)world.InviteCompanion("aria")["success"]!);
        Assert.Contains(world.GetExplorationSnapshot().NarrativeLogs, x =>
            x.Kind == "npc_speech" && x.Text == "Ready, River! Guide is here.");
        var state = world.ExportSaveDataCopy();
        var guide = state.Npcs.Single(n => n.Id == "aria");
        Assert.NotEqual("Guide", guide.Name);
        guide.Name = "Custom";
        world.ImportSaveData(state);
        world.RefreshLocalizedContent();
        Assert.Contains(world.GetExplorationSnapshot().PresentNpcs, x => x.Id == "aria" && x.Name == "Custom");
    }

    [Fact]
    public void ModContent_AddsResidentsAndScriptSpeakersWithoutResettingSavedProgress()
    {
        var world = StartWorld();
        string file = Path.Combine(_temp.FullName, "visitors.erc");
        File.WriteAllText(file, """
            chara("self")
                set_name("Impersonator")
            chara("guest")
                set_name("Guest")
                set_spawn_room("city_hall")
                set_home_room("city_hall")
                set_opening_rank(1)
                set_favor(4)
                set_initially_favorite(true)
            chara("announcer")
                set_name("Announcer")
                set_script_only(true)
            ui_text("world.companion.reply")
                set_text("Welcome {player}!")
            """);
        var content = EraGameContentRegistry.LoadFromDirectories([Path.Combine(_root, "data"), _temp.FullName]);
        world.ReloadOpenWorldFromContent(content);
        Assert.DoesNotContain(content.Characters, ch => ch.Id == "self");
        Assert.Contains(((IEraWorldScriptHost)world).GetAllCharacters(), ch => ch.Id == "announcer");
        Assert.DoesNotContain(world.ExportSaveDataCopy().Npcs, n => n.Id == "announcer");
        var guest = world.ExportSaveDataCopy().Npcs.Single(n => n.Id == "guest");
        Assert.Equal("city_hall", guest.CurrentRoomId);
        Assert.Equal(20, guest.Favorability);
        Assert.Equal(content.Project!.DefaultBotDeckId, guest.PreferredDeckId);
        Assert.True(guest.IsFavorite);

        Assert.True((bool)world.InviteCompanion("guest")["success"]!);
        Assert.Contains(world.GetExplorationSnapshot().NarrativeLogs, x =>
            x.Kind == "npc_speech" && x.Text == "Welcome River!");
        world.ReloadOpenWorldFromContent(content);
        var persisted = world.ExportSaveDataCopy().Npcs.Single(n => n.Id == "guest");
        Assert.True(persisted.IsFollowingPlayer);
        Assert.Equal(28, persisted.Favorability);
    }

    [Fact]
    public void NewGame_ExpandsIntroVariablesAndPreservesPlayerIdentity()
    {
        var world = StartWorld();
        world.ResetForNewGame(new WorldNewGameOptions(EraWorldGameMode.Free, "River", EraGender.Genderless));
        var snapshot = world.GetExplorationSnapshot();
        Assert.Equal("River", snapshot.PlayerName);
        Assert.Contains(snapshot.NarrativeLogs, line => line.Kind == "npc_speech" && line.Text.Contains("River"));
        Assert.DoesNotContain(snapshot.NarrativeLogs, line => line.Text.Contains('{'));
        Assert.Equal("", world.WorldScriptEngine!.LastError);
    }

    [Fact]
    public async Task VnChoice_TranslatesLabelsAndLockReasonsWithoutChangingIdsOrAvailability()
    {
        LoadEnglish("""
            {
              "vn.vn_theater.choice.coffee": "Coffee with {player}",
              "vn.vn_theater.choice.legend.reason": "Requires more reputation."
            }
            """);
        var world = StartWorld();
        using var vn = new EraVnTheaterEngine(world, world.GetExplorationSnapshot, _language);
        string script = Path.Combine(_root, "scripts", "kojo", "starlight_vn_theater.erk");
        Assert.NotNull(await vn.StartEventAsync(script, "vn_theater", isFilePath: true));
        Assert.NotNull(await vn.AdvanceAsync());
        var prompt = await vn.AdvanceAsync();
        Assert.NotNull(prompt);
        Assert.Contains(prompt.Choices, x => x.Id == "coffee" && x.IsAllowed && x.Label == "Coffee with River");
        Assert.Contains(prompt.Choices, x => x.Id == "legend" && !x.IsAllowed && x.LockReason == "Requires more reputation.");
        vn.Stop();
        _language.SetLocale("zh-CN");
        Assert.NotNull(await vn.StartEventAsync(script, "vn_theater", isFilePath: true));
        Assert.NotNull(await vn.AdvanceAsync());
        var original = await vn.AdvanceAsync();
        Assert.NotNull(original);
        Assert.Contains(original.Choices, x => x.Id == "coffee" && x.Label != "Coffee with River");
        Assert.Contains(original.Choices, x => x.Id == "legend" && !x.IsAllowed && x.LockReason != "Requires more reputation.");
    }

    [Fact]
    public async Task StreetActivitiesShareResourceHintsAcrossLanguagesWithoutRequiringEnrollment()
    {
        LoadEnglish("""
            {
              "vn.street.choice.ride": "Try a D-Wheel",
              "world.dialogue.min_dp": "Requires {amount} DP",
              "world.dialogue.min_stamina": "Requires {amount} stamina",
              "world.dialogue.resources_missing": "Not enough resources"
            }
            """);
        const string script = """
            @EVENT("street")
            @KOJO public_course
                @CHOICE "ride" 试骑 [MIN_DP: 1, MIN_STAMINA: 9999]
                    @RETURN true
                @CHOICE "walk" 旁听
                    @RETURN true
            """;
        var world = StartWorld();
        using var vn = new EraVnTheaterEngine(world, world.GetExplorationSnapshot, _language);
        var en = await vn.StartEventAsync(script, "street", isFilePath: false);
        Assert.True(en is not null, vn.LastError);
        Assert.Equal("Try a D-Wheel · Requires 1 DP · Requires 9999 stamina", en.Choices[0].Label);
        Assert.Equal("Not enough resources", en.Choices[0].LockReason);
        vn.Stop();
        _language.SetLocale("zh-CN");
        var zh = await vn.StartEventAsync(script, "street", isFilePath: false);
        Assert.NotNull(zh);
        Assert.Equal("试骑 · 需 1 DP · 需 9999 体力", zh.Choices[0].Label);
        Assert.Equal("当前资源不足", zh.Choices[0].LockReason);
        Assert.Equal(["ride", "walk"], zh.Choices.Select(choice => choice.Id));
        Assert.Equal([false, true], zh.Choices.Select(choice => choice.IsAllowed));
    }

    public void Dispose()
    {
        _world?.WorldScriptEngine?.Dispose();
        _temp.Delete(recursive: true);
    }
}
