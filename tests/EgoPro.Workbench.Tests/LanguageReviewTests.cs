using System.Text.Json;
using EgoPro.Authoring;
using Xunit;

namespace EgoPro.Workbench.Tests;

public sealed partial class ReviewTests
{
    [Fact]
    public void CardPreviewCombinesTranslatedPartsAndKeepsModEffectOrder()
    {
        var card = Run("--card", "90000301", "--preview", "--locale", "ja-JP");
        Assert.True(card.Code == 0, card.Error);
        Assert.Contains("星鋼機師・素体コア", card.Output);
        Assert.Contains("①：このカードが召喚に成功した場合、デッキから", card.Output);
        Assert.DoesNotContain("{requirement}", card.Output);
        var mod = Run("--card", "90001001", "--locale", "ja", "--preview");
        Assert.True(mod.Code == 0, mod.Error);
        Assert.Contains("竜宮青璃", mod.Output);
        Assert.Contains("③：自分フィールドに青音", mod.Output);
        Assert.Equal(2, Run("--card", "90001001", "--resident", "ryugu_aori").Code);
        Assert.Equal(2, Run("--card", "invalid").Code);
        Assert.Equal(2, Run("--card", "-1").Code);
        Assert.Equal(1, Run("--card", "87777777").Code);
    }

    [Fact]
    public void PartialModTranslationChangesNeitherFamilyIdentityNorCardMechanics()
    {
        using var pack = new EditableCopy();
        var mods = pack.CopyMod("ryugu_sisters");
        var path = Path.Combine(mods, "ryugu_sisters/localization/en.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            [
              {"key":"data/residents/01_ryugu_aori.erc:resident.ryugu_aori.family","original":"龙宫三姐妹","translation":"The Sisters"},
              {"key":"data/cards/90001001.erc:card.c90001001.effects.2","original":"特召成功时，从卡组检索1只其他「青眼」怪兽。","translation":"Search."}
            ]
            """);
        var review = ProjectReview.Load(pack.DirectoryPath, mods, "en-US");
        var aori = review.Pack.Residents.Single(actor => actor.Id == "ryugu_aori");
        var aone = review.Pack.Residents.Single(actor => actor.Id == "ryugu_aone");
        Assert.Equal("The Sisters", aori.Family);
        Assert.NotEqual(aori.Family, aone.Family);
        Assert.Equal(aone.FamilyId, aori.FamilyId);
        var card = Assert.IsType<EgoPro.Cards.CardData>(review.FindCard(90001001));
        Assert.Equal("ryugu_sisters", card.AddonId);
        Assert.Equal("convergence", card.Ability);
        Assert.Equal(90001002, card.First);
        Assert.Equal(3000, card.Atk);
        Assert.Equal(3, card.Effects.Count);
        Assert.Equal("Search.", card.Effects[1]);
        Assert.Contains("③：青音", card.Desc);
        Assert.Contains("②：Search.", card.Desc);
    }

    [Fact]
    public void MissingCardPlaceholdersAreRejectedEvenWhenPreviewingAnotherLocale()
    {
        using var pack = new EditableCopy();
        var path = pack.FileAt("localization/en.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            [{"key":"data/cards/astral_mecha/90000301.erc:card.c90000301.effects.1","original":"{requirement}{resolution}","translation":"{resolution}"}]
            """);
        var result = Run("--project", pack.DirectoryPath, "--locale", "ja", "--card", "90000301");
        Assert.Equal(1, result.Code);
        Assert.Contains("ERA302", result.Error);
        Assert.Contains("en.json", result.Error);
        Assert.Contains("effects.1", result.Error);
        Assert.Empty(result.Output);
    }

    [Fact]
    public void ProjectAndBundledTranslationsArePreviewedAndExportedSeparately()
    {
        var intro = Run("--scene", "intro", "--preview", "--locale", "ja-JP");
        Assert.True(intro.Code == 0, intro.Error);
        Assert.Contains("{name}、この手紙、ちょっと押さえて！", intro.Output);
        Assert.Contains("场景 [intro]  4 句", intro.Output);
        var mod = Run("--scene", "welcome_ryugu", "--preview", "--locale", "ja");
        Assert.True(mod.Code == 0, mod.Error);
        Assert.Contains("座ってくれる人", mod.Output);
        Assert.Contains("04  竜宮三姉妹", mod.Output);
        Assert.Contains("竜宮青璃 [ryugu_aori]", mod.Output);
        var exported = Run("--export-text", "ryugu_sisters");
        Assert.True(exported.Code == 0, exported.Error);
        using var document = JsonDocument.Parse(exported.Output);
        var keys = document.RootElement.EnumerateArray().Select(e => e.GetProperty("key").GetString()!).ToArray();
        Assert.Contains("scripts/scenes/welcome_ryugu.erk:line.welcome.chorus.1", keys);
        Assert.Contains("data/cards/90001001.erc:card.c90001001.effects.3", keys);
        Assert.DoesNotContain(keys, key => key.Contains("cards/mods/") || key.EndsWith(".ability") || key.EndsWith(".credit"));
        Assert.DoesNotContain(keys, key => key.Contains("scenes/intro.erk"));
        Assert.Equal(2, Run("--export-text", "@base", "--preview").Code);
        Assert.Contains("无效语言标签", Run("--locale", "../ja").Error);
    }

    [Fact]
    public void InvalidPackagesFailBeforePreviewAndLeaveProjectUntouched()
    {
        using var pack = new EditableCopy();
        var path = pack.FileAt("localization/en.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{");
        var before = pack.Snapshot();
        var result = Run("--project", pack.DirectoryPath, "--locale", "en", "--preview");
        Assert.Equal(1, result.Code);
        Assert.Contains("en.json", result.Error);
        Assert.Empty(result.Output);
        var export = Run("--project", pack.DirectoryPath, "--export-text", "@base");
        Assert.True(export.Code == 0, export.Error);
        Assert.Contains("scripts/scenes/intro.erk:line.", export.Output);
        Assert.Contains("data/cards/astral_mecha/90000301.erc:card.c90000301.requirement", export.Output);
        Assert.Equal(before, pack.Snapshot());
    }
}
