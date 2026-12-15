using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string HarbourTheme = """
        ui_theme("harbour")
            set_name("港湾")
            set_accent("#ffeeaa")
            set_base("#112233")
            set_gold("#F6D835")
        """;

    [Fact]
    public void UiThemeFromAddonLoadsWithLocalizedNameAndStableColors()
    {
        var files = Sample();
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>());
        var mod = new Dictionary<string, string> { ["data/themes/harbour.erc"] = HarbourTheme };
        ContentAddons.Include(files, "harbour", AddonTests.Manifest, mod);
        languages.Include("harbour", mod.Keys, new Dictionary<string, string> { ["en.json"] = """
            [{"key":"data/themes/harbour.erc:ui_theme.harbour.name","original":"港湾","translation":"Harbour","stage":1}]
            """ });
        var texts = languages.Open("en");
        var (_, themes) = PackReader.ReadWithThemes(files, texts);
        texts.Validate();
        Assert.Equal(["sky", "tide", "dusk", "harbour"], themes.Select(t => t.Id));
        Assert.Equal(new UiTheme("harbour", "Harbour", "#FFEEAA", "#112233", "#F6D835"), themes.Last());
    }

    [Theory]
    [InlineData("harbour", "sky")]
    [InlineData("harbour", "custom")]
    [InlineData("harbour", "Bad-ID")]
    [InlineData("港湾", " ")]
    [InlineData("set_base(\"#112233\")", "")]
    [InlineData("#F6D835", "#fff")]
    [InlineData("#ffeeaa", "#00FG00")]
    [InlineData("set_base", "set_accent")]
    [InlineData("set_base", "set_extra")]
    public void UiThemeRejectsInvalidOrConflictingEntries(string before, string after)
    {
        const string path = "data/themes/harbour.erc";
        var files = Sample();
        files[path] = HarbourTheme.Replace(before, after);
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(path, error.Message);
    }
}
