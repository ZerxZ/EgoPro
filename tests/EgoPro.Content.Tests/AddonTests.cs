using Xunit;

namespace EgoPro.Content.Tests;

public sealed class AddonTests
{
    internal const string Manifest = """
        mod("harbour")
        set_name("港口的朋友")
        set_enabled(true)
        set_bundle(true)
        """;

    [Theory]
    [InlineData("set_enabled")]
    [InlineData("set_bundle")]
    public void DisabledContentDoesNotParticipateInMerging(string key)
    {
        var files = new Dictionary<string, string> { ["scripts/scenes/intro.erk"] = "intro" };
        var manifest = Manifest.Replace($"{key}(true)", $"{key}(false)");
        var extras = new Dictionary<string, string> { ["scripts/scenes/intro.erk"] = "override" };
        Assert.Null(ContentAddons.BundledName("harbour", manifest));
        Assert.False(ContentAddons.Include(files, "harbour", "\uFEFF" + manifest, extras));
        Assert.Equal("intro", files["scripts/scenes/intro.erk"]);
    }

    [Theory]
    [InlineData("harbour", "other")]
    [InlineData("set_enabled(true)", "set_enabled(1)")]
    [InlineData("set_enabled(true)", "set_enabled(not false)")]
    [InlineData("set_bundle(true)", "set_bundle(true)\nset_bundle(false)")]
    [InlineData("set_name(\"港口的朋友\")", "set_name(io.read())")]
    [InlineData("港口的朋友", "   ")]
    [InlineData("港口的朋友", "\") do_thing(\"")]
    [InlineData("set_name", "set_namex")]
    public void OnlyLiteralManifestWithMatchingIdIsAccepted(string from, string to)
    {
        Assert.Throws<InvalidDataException>(() => ContentAddons.IsBundled("harbour", Manifest.Replace(from, to)));
    }

    [Theory]
    [InlineData("scripts/scenes/intro.erk")]
    [InlineData("scripts/scenes/InTrO.erk")]
    [InlineData("scripts/deal.ers")]
    [InlineData("scripts/text/lobby.erk")]
    [InlineData("scripts/duel/default.erk")]
    [InlineData("scripts/duel/01_hayate.erk")]
    [InlineData("scripts/duel/../lan.erk")]
    [InlineData("data/residents/../../pack.erc")]
    [InlineData("data/residents/..\\pack.erc")]
    [InlineData("data/rivals/01_hayate.erc")]
    [InlineData("data/residents/.erc")]
    public void ConflictOrUnsafePathRejectsTheWholeBatch(string badPath)
    {
        var files = new Dictionary<string, string> { ["scripts/scenes/intro.erk"] = "intro" };
        var extras = new Dictionary<string, string> { ["data/residents/01_lan.erc"] = "lan", [badPath] = "x" };
        Assert.Throws<InvalidDataException>(() => ContentAddons.Include(files, "harbour", Manifest, extras));
        Assert.Equal("intro", Assert.Single(files).Value);
    }
}
