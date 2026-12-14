using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string Edition = """

            set_keepsake("L-01")
            set_lineage("青眼白龙")
            set_motif("fusion")
            set_element(16)
            set_stars(8)
            set_aura("#8DBAFF")
            set_focus_x(55)
            set_period(12)
            set_credit("© Harbour")
        """;

    private static Dictionary<string, string> WithPrint(string text)
    {
        var files = Sample();
        var addon = Guest();
        addon[ResidentPath] += text;
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest, addon));
        return files;
    }

    [Fact]
    public void AddonPrintBelongsOnlyToItsResidentAndReloadIsIndependent()
    {
        var files = WithPrint(Edition);
        var pack = PackReader.Load(files);
        var guest = Assert.Single(pack.Residents, r => r.Keepsake != null);
        Assert.Equal("lan", guest.Id);
        Assert.Equal(new Domain.ResidentKeepsake("L-01", "青眼白龙", "fusion", 16, 8, "#8DBAFF", 55, 12, "© Harbour", ""), guest.Keepsake);
        files[ResidentPath] += "\n    set_stars(9)";
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Equal(8, guest.Keepsake!.Stars);
        files[ResidentPath] = Guest()[ResidentPath];
        Assert.All(PackReader.Load(files).Residents, r => Assert.Null(r.Keepsake));
    }

    [Theory]
    [InlineData("set_motif(\"fusion\")", "")]
    [InlineData("fusion", "../local.gdshader")]
    [InlineData("L-01", "a/b")]
    [InlineData("set_credit(\"© Harbour\")", "set_credit(\"© Harbour\")\n    set_full_portrait(\"lan_full\")")]
    [InlineData("set_credit(\"© Harbour\")", "set_credit(\"© Harbour\")\n    set_monster(90001001)\n    set_full_portrait(\"../lan\")")]
    [InlineData("© Harbour", " ")]
    [InlineData("set_credit(\"© Harbour\")", "set_credit(\"© Harbour\")\n    set_inscription(\" \")")]
    [InlineData("青眼白龙", " ")]
    [InlineData("#8DBAFF", "#ZZZZZZ")]
    [InlineData("element(16)", "element(17)")]
    [InlineData("stars(8)", "stars(13)")]
    [InlineData("period(12)", "period(0)")]
    [InlineData("period(12)", "period(4294967308)")]
    [InlineData("focus_x(55)", "focus_x(101)")]
    public void InvalidPrintIdentifiesItsSource(string from, string to)
    {
        var files = WithPrint(Edition.Replace(from, to));
        Assert.Contains(ResidentPath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void PrintCodesCannotCollideEvenAcrossPacks()
    {
        var files = WithPrint(Edition);
        var path = "data/residents/01_tushan_qingzhi.erc";
        files[path] = files[path].TrimEnd() + Edition.Replace("L-01", "l-01");
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(ResidentPath, error.Message);
        Assert.Contains(path, error.Message);
    }
}
