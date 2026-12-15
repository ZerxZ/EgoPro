using EgoPro.Content;
using EraScript.Localization;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ReadingLanguageTests : StarCityCase
{
    [Fact]
    public void SwitchingLanguagesKeepsTheBeatPositionAndUsesSourceCues()
    {
        var source = new PackLanguages();
        source.Include("@base", Files.Keys, new Dictionary<string, string>());
        var entries = ParaTranzExtractor.FromJson(PackReader.ExportTexts(Files, source, "@base"));
        var first = entries.Single(e => e.Original == "{name}，帮我按住这封信！");
        var second = entries.Single(e => e.Original == "海风已经把它送到街对面两次了。");
        var languages = new PackLanguages();
        languages.Include("@base", Files.Keys, new Dictionary<string, string>
        {
            ["en.json"] = ParaTranzExtractor.ToJson([
                first with { Translation = "{name}, hold this letter!" },
                second with { Translation = "The wind blew it across the street twice." }
            ])
        });
        var translated = PackReader.Load(Files, languages, "en-GB");
        var original = new Reading(Pack, ProfileRoot);
        original.Open("intro");
        original.RecordBeat(1);
        var resumed = new Reading(translated, ProfileRoot);
        resumed.Open("intro");
        Assert.True(resumed.Resumed);
        Assert.Equal(1, resumed.Beat);
        Assert.Equal(original.Current.ContentKey, resumed.Current.ContentKey);
        Assert.Equal(original.Current.Text, resumed.Current.OriginalText);
        var beats = resumed.RenderBeats("Sky", null);
        Assert.Equal("Sky, hold this letter!", beats[0].Text);
        Assert.Equal("The wind blew it across the street twice.", beats[1].Text);
        Assert.Equal("intro.wind", beats[1].Voice?.Key);
        Assert.Equal(original.Current.Beats[1].Directions[0].Motion, beats[1].Directions[0].Motion);
        Assert.True(resumed.Next());
        Assert.Contains("Sky, hold this letter!", resumed.History("Sky", null).Single().Text);
        var back = new Reading(Pack, ProfileRoot);
        back.Open("intro");
        Assert.True(back.Resumed);
        Assert.Equal(1, back.Index);
        Assert.Contains("海风", back.History("Sky", null).Single().Text);
    }
}
