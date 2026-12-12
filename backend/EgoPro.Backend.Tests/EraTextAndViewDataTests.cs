using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Presentation;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Tests;

public sealed class EraTextAndViewDataTests
{
    [Fact]
    public void Texts_UseLanguageThenSourceAndInterpolateOnce()
    {
        var source = EraGameContentRegistry.LoadFromSource("""
            ui_text("story.greeting")
                set_text("旧原文")
            ui_text("story.greeting")
                set_text("你好 {user} {unknown}")
            """);
        Assert.Empty(source.Diagnostics);
        var locale = new ExternalLocalizationManager("en-GB");
        var view = source.WithLocalization(locale);
        var temp = Directory.CreateTempSubdirectory("egopro-translation-");
        try
        {
            string file = Path.Combine(temp.FullName, "en-US.json");
            File.WriteAllText(file, """{"story.greeting":"{count} for {user}!"}""");
            locale.ReloadFromFiles([file], temp.FullName);
            Assert.Equal("42 for $1{count}!", view.FormatText("story.greeting", ("user", "$1{count}"), ("count", 42)));
            Assert.Equal("你好 {user} {unknown}", source.UiText("story.greeting"));
            locale.SetLocale("ja-JP");
            Assert.Equal("你好 A {unknown}", view.FormatText("story.greeting", ("user", "A")));
            Assert.Equal("missing", view.UiText("missing"));
            Assert.Equal("fallback", view.UiText("missing", "fallback"));
            locale.SetLocale("en-US");
            File.WriteAllText(file, """{"story.greeting":"Hi {user}!"}""");
            locale.ReloadFromFiles([file], temp.FullName);
            Assert.Equal("Hi B!", view.FormatText("story.greeting", ("user", "B")));
        }
        finally { temp.Delete(true); }
    }

    [Fact]
    public void ProjectDecksAndMapCosts_ComeFromErc()
    {
        var data = EraGameContentRegistry.LoadFromSource("""
            game("sample")
                set_default_player_deck("one")
                set_default_bot_deck("two")
                set_story_starter_deck("three")
            chara("guest")
                set_signature_card(90000009)
            field_economy("default")
                set_reforge_cost(123)
                set_gift_cost(65)
                set_free_below(33)
                set_repayment(0)
            """);
        Assert.Empty(data.Diagnostics);
        Assert.Equal(("one", "two", "three"), (data.PlayerDeckId, data.BotDeckId, data.StoryStarterDeckId));
        Assert.Equal(90000009, data.SignatureCard("guest", "one"));
        int dp = 33;
        using var field = new AlterSphereService(data, [], seedDefaultBoard: false);
        field.BindWorldCallbacks(getWorldDp: () => dp);
        Assert.Equal((123, 65, 1), field.GetMapPrices());
        dp--;
        Assert.Equal((0, 65, 1), field.GetMapPrices());
    }

    [Fact]
    public void DuelDefaults_RespectExplicitPracticeAndTagValuesBeforeWorldBonuses()
    {
        var data = EraGameContentRegistry.LoadFromSource("""
            duel_defaults("default")
                set_start_lp(7700)
                set_tag_lp(23501)
                set_start_hand(6)
                set_practice_hand(13)
            """);
        Assert.Empty(data.Diagnostics);
        var settings = data.DuelDefaults;
        Assert.Equal((23501, 6), settings.Resolve(true));
        Assert.Equal((7700, 13), settings.Resolve(false, practice: true));
        Assert.Equal((9350, 8), settings.Resolve(true, false, 9000, 7, 350, 1));
        Assert.Equal((99999, 15), settings.Resolve(true, bonusLp: int.MaxValue, bonusHand: int.MaxValue));
    }

    [Fact]
    public void CardInspector_DecodesVisibleMetadataAndOptions()
    {
        var content = EraGameContentRegistry.GetOrLoadDefault();
        Assert.Empty(content.Diagnostics);
        Assert.True(content.Texts.Count > 3000);
        Assert.Equal("scripts/kojo/starlight_vn_theater.erk", content.DialogueScenes["vn_theater"].Script);
        string label = CardInspector.Describe(content, new(
            (int)(CardType.Monster | CardType.Link), (int)CardAttribute.Light, 0,
            1, 0, (int)CardLinkMarker.Top, 0, 0, ""));
        Assert.Contains("↑", label);
        Assert.DoesNotContain("duel.card.", label);
        Assert.DoesNotContain("{", label);
        Assert.Equal("FaceDownDefence", DuelChoicePresentation.Parse("position", "A (FaceDownDefence)", "", false).Position);
        Assert.True(DuelChoicePresentation.Parse("finish", "A (Finish)", "", false).Finish);
        Assert.False(DuelChoicePresentation.Parse("finish", "A (Cancel)", "", false).Finish);
        Assert.Equal("A", DuelChoicePresentation.Parse("option", "选项 #2： A", "1:hand", true).Label);
        Assert.True(DuelChoicePresentation.Parse("card", "A", "1:hand", false).IsOpponent);
    }
}
