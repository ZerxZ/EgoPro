using EgoPro.Backend.Content;
using EgoPro.Backend.Studio;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class StudioRoundTripTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-erc-");

    [Fact]
    public void SharedCharacterFile_PreservesNeighborsRuntimeFieldsAndStableIds()
    {
        const string prefix = """
            // Non-character configuration must not be discarded.
            ui_text("sample")
                set_text("keep")
            """;
        const string suffix = """
            chara("guest")
                set_name("Guest")
                set_script_only(true)
            """;
        const string actor = """
            chara("host")
                set_name("Before")
                set_short_name("Short")
                set_accent("#33AABB")
                set_spawn_room("home")
                set_spawn_order(-2)
                set_opening_rank(3)
                set_archetype("bright")
                set_duel_drive(75)
                set_shop_curiosity(23)
                set_start_thought("Note")
                set_signature_card(90000101)
                set_initially_unlocked(true)
                set_initially_favorite(true)
                set_kojo("scripts/kojo/guest.erk")
            """;
        string path = Path.Combine(_root.FullName, "cast.erc");
        File.WriteAllText(path, string.Join("\n\n", prefix, actor, suffix));
        var workspace = new ErcCharacterWorkspaceService(_root.FullName, new EraMonsterGenderRegistry());
        var draft = workspace.FindByKey("host");
        Assert.NotNull(draft);
        draft.Name = "Edited";
        draft.CallName = "Guide";
        draft.ColorHex = "#2277BB";
        var result = workspace.SaveCharacter(draft, "host", path);
        Assert.True(result.Success, result.Message);
        string actual = File.ReadAllText(path);
        Assert.Contains(prefix, actual);
        Assert.Contains(suffix, actual);
        Assert.Contains("Edited", actual);
        var loaded = EraGameContentRegistry.LoadFromDirectories([_root.FullName]);
        Assert.Equal("keep", loaded.UiText("sample"));
        var ch = Assert.Single(loaded.Characters, c => c.Id == "host");
        Assert.Equal("Edited", ch.Name);
        Assert.Equal("Guide", ch.ShortName);
        Assert.Equal("#2277BB", ch.AccentHex);
        Assert.Equal("home", ch.SpawnRoom);
        Assert.Equal(-2, ch.SpawnOrder);
        Assert.Equal(3, ch.OpeningRank);
        Assert.Equal("bright", ch.Archetype);
        Assert.Equal(75, ch.DuelDrive);
        Assert.Equal(23, ch.ShopCuriosity);
        Assert.Equal("Note", ch.StartThought);
        Assert.Equal(90000101, ch.SignatureCard);
        Assert.True(ch.InitiallyUnlocked);
        Assert.True(ch.InitiallyFavorite);
        Assert.Equal("scripts/kojo/guest.erk", ch.KojoScript);
        Assert.True(Assert.Single(loaded.Characters, c => c.Id == "guest").ScriptOnly);
        Assert.Equal("Edited", workspace.FindByKey("host")!.Name);
        Assert.Single(Directory.GetFiles(_root.FullName, "*.erc", SearchOption.AllDirectories),
            file => File.ReadAllText(file).Contains("chara(\"host\")"));
    }

    [Fact]
    public void NewCharacter_RuntimeUsesStableKeyInsteadOfNumericEditorId()
    {
        var workspace = new ErcCharacterWorkspaceService(_root.FullName, new EraMonsterGenderRegistry());
        var draft = workspace.CreateNewDraft("partner", "station_host");
        draft.Name = "Host";
        draft.InitialFavor = 0;
        var result = workspace.SaveCharacter(draft);
        Assert.True(result.Success, result.Message);
        var loaded = EraGameContentRegistry.LoadFromDirectories([_root.FullName]);
        var ch = Assert.Single(loaded.Characters);
        Assert.Equal(draft.Key, ch.Id);
        Assert.Equal(draft.InitialFavor, ch.StartFavor);
        Assert.Equal(draft.Id, workspace.FindByKey(draft.Key)!.Id);
    }

    [Fact]
    public void WritableScopeWins_AndCopyOfModActorRetainsExtendedFields()
    {
        var workspace = new EgoProWorkspaceLocator(_root.FullName, new(), "test");
        string core = _root.CreateSubdirectory("data").FullName;
        string mod = _root.CreateSubdirectory("mods/travel/data").FullName;
        string source = Path.Combine(mod, "traveler.erc");
        string corePath = Path.Combine(core, "host.erc");
        File.WriteAllText(corePath, """
            chara("host")
                set_name("Core")
            """);
        File.WriteAllText(source, """
            chara("host")
                set_name("Mod")
                set_spawn_room("platform")
                set_spawn_order(-7)
                set_kojo("scripts/kojo/host.erk")
                set_initially_unlocked(true)
            chara("passenger")
                set_name("Traveler")
                set_script_only(true)
            """);
        var editor = new ErcCharacterWorkspaceService(core, new EraMonsterGenderRegistry(), workspace);
        Assert.Equal("Core", editor.FindByKey("host")!.Name);
        var visitor = editor.FindByKey("passenger")!;
        Assert.True(visitor.IsReadOnlyModSource);
        Assert.False(editor.SaveCharacter(visitor).Success);
        editor.SetCustomDataDirectory(mod);
        var draft = editor.FindByKey("host")!;
        Assert.Equal("Mod", draft.Name);
        Assert.False(draft.IsReadOnlyModSource);
        draft.Name = "Edited";
        var edited = editor.SaveCharacter(draft);
        Assert.True(edited.Success, edited.Message);
        var clone = editor.DuplicateCharacter("host")!;
        var saved = editor.SaveCharacter(clone);
        Assert.True(saved.Success, saved.Message);
        var loaded = EraGameContentRegistry.LoadFromDirectories([mod]);
        var actor = Assert.Single(loaded.Characters, c => c.Id == clone.Key);
        Assert.Equal("platform", actor.SpawnRoom);
        Assert.Equal(-7, actor.SpawnOrder);
        Assert.Equal("scripts/kojo/host.erk", actor.KojoScript);
        Assert.True(actor.InitiallyUnlocked);
        Assert.Contains("Edited", File.ReadAllText(source));
        Assert.DoesNotContain("Edited", File.ReadAllText(corePath));
    }

    [Fact]
    public void ScriptPreviewCannotWrite_EditsPreserveUntouchedDirectivesAndLineEndings()
    {
        const string contents = """
            @EVENT("greet", PRIORITY: 70)
            @KOJO welcome

                guide.smile: Before.
                @CHOICE "ask" Ask [LOCK: dp < 10, REASON: "Missing"]
                    @RETURN true
            """;
        string path = Path.Combine(_root.FullName, "prologue.erk");
        File.WriteAllText(path, contents);
        var doc = StudioScriptAndAssetService.BuildDocument(path, "prologue.erk", "core", contents);
        Assert.Equal(contents, StudioScriptAndAssetService.SourceFromBlocks(doc));
        doc.IsPreview = true;
        doc.IsDirty = true;
        Assert.Single(doc.Blocks, b => b.Kind == StudioBlockKind.Dialogue).Text = "After.";
        Assert.False(StudioScriptAndAssetService.SaveDocument(doc).Success);
        Assert.True(doc.IsDirty);
        Assert.Equal(contents, File.ReadAllText(path));

        doc.IsPreview = false;
        Assert.True(StudioScriptAndAssetService.SaveDocument(doc).Success);
        Assert.False(doc.IsDirty);
        Assert.Equal(contents.Replace("Before.", "After."), File.ReadAllText(path));
        Assert.Equal(doc.RawSource, StudioScriptAndAssetService.SourceFromBlocks(doc));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
