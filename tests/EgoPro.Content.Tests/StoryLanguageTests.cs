using EraScript.Localization;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void RuntimeOnlyRequestsActiveLanguageAndFallbackFiles()
    {
        Assert.Equal(["ja-jp.json", "ja.json", "zh.json"], PackLanguages.FilesFor("ja_JP"));
        Assert.Equal(["zh-hans-cn.json", "zh-hans.json", "zh.json"], PackLanguages.FilesFor("zh_Hans_CN"));
    }

    [Fact]
    public void ActorTranslationsLeaveScriptConditionsAndActivityRulesOnSourceValues()
    {
        var files = Sample();
        files["scripts/scenes/intro.erk"] = """
            @EVENT("intro")
            @KOJO opening
                @IF hayate.name == "林飒"
                    hayate: 见到你真好。
                @ELSE
                    shiori: 不该进入这里。
            """;
        var entries = Template(files);
        ParaTranzEntry Translate(string key, string value) =>
            entries.Single(e => e.Key.EndsWith(":" + key, StringComparison.Ordinal)) with { Translation = value };
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>
        {
            ["en.json"] = ParaTranzExtractor.ToJson([
                Translate("rival.hayate.name", "Hayate"), Translate("activity.shop.title", "Help at the shop"),
                Translate("activity.shop.description", "Set prices.")])
        });
        var pack = PackReader.Load(files, languages, "en_US");
        var line = Assert.Single(pack.Scenes["intro"]);
        Assert.Equal("hayate", line.SpeakerId);
        Assert.Equal("Hayate", line.Speaker);
        Assert.Equal("见到你真好。", line.Text);
        Assert.Equal("Hayate", pack.Rivals.Single(r => r.Id == "hayate").Name);
        var activity = pack.Activities.Single(a => a.Id == "shop");
        Assert.Equal("Help at the shop", activity.Title);
        Assert.Equal("Set prices.", activity.Description);
        Assert.Equal("shop", activity.Scene);
        Assert.Equal(200, activity.DpChange);
        Assert.DoesNotContain(entries, e => e.Key.EndsWith(".portrait") || e.Key.EndsWith(".scene"));
    }

    [Fact]
    public void StandaloneStoryCanReadAPackageWithCardTranslationsButFullLoadRequiresCardBinding()
    {
        var files = Sample();
        const string file = "data/cards/other/90001111.erc";
        files[file] = "";
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>
        {
            ["ja.json"] = ParaTranzExtractor.ToJson([new ParaTranzEntry(file + ":card.c90001111.name", "甲", "A", "")])
        });
        Assert.Equal("starcity", PackReader.Load(files, languages, "ja").Id);
        var texts = languages.Open("ja");
        PackReader.Read(files, texts);
        Assert.Contains(file, Assert.Throws<InvalidDataException>(texts.Validate).Message);
    }

    private static ParaTranzEntry[] Template(Dictionary<string, string> files)
    {
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>());
        return ParaTranzExtractor.FromJson(PackReader.ExportTexts(files, languages, "@base")).ToArray();
    }

    [Fact]
    public void TextsAreScopedToTheFileAndFallBackIndependently()
    {
        var files = Sample();
        var template = Template(files);
        ParaTranzEntry Translate(string key, string text) => template.Single(e => e.Key == key) with { Translation = text };
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>
        {
            ["fr.json"] = ParaTranzExtractor.ToJson([
                Translate("data/text/probe.erc:text.test.greeting", "Bonjour"),
                Translate("scripts/text/lobby.erk:text.title.line", "La lettre est arrivée."),
                Translate("scripts/scenes/reply_wait.erk:text.reply", "Attendre au magasin"),
                Translate("scripts/scenes/talk_tushan_qingzhi.erk:text.greeting", "Salut !")
            ]),
            ["zh.json"] = ParaTranzExtractor.ToJson([Translate("scripts/scenes/reply_sail.erk:text.reply", "坐船去接你")]),
            ["fr-ca.json"] = ParaTranzExtractor.ToJson([Translate("data/text/probe.erc:text.test.greeting", "")])
        });
        var localized = PackReader.Load(files, languages, "fr_CA");
        Assert.Equal("Bonjour", localized.Texts["test.greeting"]);
        Assert.Equal("La lettre est arrivée.", localized.Texts["title.line"]);
        Assert.Equal("Attendre au magasin", localized.Replies.Single(r => r.Id == "wait").Title);
        Assert.Equal("坐船去接你", localized.Replies.Single(r => r.Id == "sail").Title);
        Assert.Equal("Salut !", localized.Residents.Single(r => r.Scene == "talk_tushan_qingzhi").Greeting);
        var original = PackReader.Load(files, languages, null);
        Assert.Equal("你好", original.Texts["test.greeting"]);
        Assert.Equal("搭船去接你", original.Replies.Single(r => r.Id == "sail").Title);
    }

    [Fact]
    public void TranslatedDuelPoolsKeepOrderingAndLengthLimits()
    {
        var files = Sample();
        string actual = files.Keys.Single(p => p.StartsWith("scripts/duel/") && p.EndsWith("hayate.erk"));
        files[actual] = "@EVENT(\"draw\")\n@KOJO start\n    hayate: 一。 [ID: turn.one]\n    hayate: 二。";
        var entry = Template(files).Single(e => e.Key == actual + ":duel.draw.turn.one");
        PackLanguages Translate(string value)
        {
            var packs = new PackLanguages();
            packs.Include("@base", files.Keys, new Dictionary<string, string>
            {
                ["en.json"] = ParaTranzExtractor.ToJson([entry with { Translation = value }])
            });
            return packs;
        }
        var pack = PackReader.Load(files, Translate("First."), "en");
        Assert.Equal(["First.", "二。"], pack.DuelLines["hayate"].Draw);
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files, Translate(new string('x', 49)), "en"));
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files, Translate(new string('x', 49)), null));
    }

    [Theory]
    [InlineData("bad original", "{name}!", "原文已更新")]
    [InlineData("{name}，帮我按住这封信！", "Hold this!", "ERA302")]
    [InlineData("{name}，帮我按住这封信！", "{name}![@VOICE wrong]", "ERA303")]
    public void InvalidTranslationsAreRejectedWithLocation(string original, string translated, string diagnostic)
    {
        var files = Sample();
        var lines = Template(files);
        var entry = lines.Single(e => e.Original == "{name}，帮我按住这封信！");
        var packs = new PackLanguages();
        packs.Include("@base", files.Keys, new Dictionary<string, string>
        {
            ["ja.json"] = ParaTranzExtractor.ToJson([entry with { Original = original, Translation = translated }])
        });
        string message = Assert.Throws<InvalidDataException>(() => PackReader.Load(files, packs, "ja")).Message;
        Assert.Contains("ja.json", message);
        Assert.Contains(entry.Key, message);
        Assert.Contains(diagnostic, message);
    }

    [Fact]
    public void ModTranslationsCannotOverrideBaseAndLanguageFilesRequireCanonicalNames()
    {
        const string path = "scripts/scenes/intro.erk";
        var entry = new ParaTranzEntry(path + ":text.greeting", "Hi", "Hey", "");
        var packs = new PackLanguages();
        packs.Include("@base", [path], new Dictionary<string, string>());
        Assert.Throws<InvalidDataException>(() => packs.Include("extra", ["scripts/scenes/extra.erk"],
            new Dictionary<string, string> { ["ja.json"] = ParaTranzExtractor.ToJson([entry]) }));
        packs.Include("extra", ["scripts/scenes/extra.erk"], new Dictionary<string, string>());
        foreach (string file in new[] { "../ja.json", "JA_jp.json", "en--gb.json", "en.json.json" })
            Assert.Throws<InvalidDataException>(() => new PackLanguages().Include("@base", [path],
                new Dictionary<string, string> { [file] = "[]" }));
    }
}
