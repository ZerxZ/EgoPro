using Xunit;

namespace EgoPro.Workbench.Tests;

public sealed partial class ReviewTests
{
    [Fact]
    public void ResidentAppearingOnlyInAChorusIsListedByIdAndPreviewedOnce()
    {
        using var pack = new EditableCopy();
        var mods = pack.CopyMod("ryugu_sisters");
        File.WriteAllText(Path.Combine(mods, "ryugu_sisters/scripts/scenes/welcome_ryugu.erk"), """
            @EVENT("welcome_ryugu")
            @KOJO welcome
                ryugu_aori,ryugu_aone,ryugu_aoya.smile: 一起吃饭吧！ [AS: 三姐妹]
            """);
        var result = Run("--project", pack.DirectoryPath, "--mods", mods, "--resident", "ryugu_aone", "--preview");
        Assert.Equal(0, result.Code);
        Assert.Contains("场景 [welcome_ryugu]  1 句  ·  龙宫青璃 [ryugu_aori]、龙宫青音 [ryugu_aone]、龙宫青夜 [ryugu_aoya]", result.Output);
        Assert.Contains("01  三姐妹  一起吃饭吧！", result.Output);
        Assert.Contains("welcome_ryugu", result.Output.Split('\n').Single(line => line.Contains("出场")));
    }

    [Fact]
    public void BuiltInReviewFindsBundledResidentsAndPreservesGroupDialogue()
    {
        var result = Run("--resident", "ryugu_aori", "--preview");
        Assert.Equal(0, result.Code);
        Assert.Empty(result.Error);
        Assert.Contains("宿敌 2  住民 6", result.Output);
        Assert.Contains("住民 [ryugu_aori] 龙宫青璃", result.Output);
        Assert.Contains("龙宫三姐妹", result.Output);
        Assert.Contains("纪念卡 [RYG-001] 青眼白龙  ·  fusion  ·  8 星", result.Output);
        Assert.Contains("我们三个都在手里？ / 那就只差一张「融合」了。", result.Output);
        Assert.Contains("战略性留白", result.Output);
        Assert.Contains("art/scenes/ryugu_aori.webp", result.Output);
        Assert.Contains("场景 [welcome_ryugu]", result.Output);
        Assert.Contains("场景 [talk_ryugu_aori]", result.Output);
        Assert.Contains("龙宫青夜 [ryugu_aoya]", result.Output);
        Assert.DoesNotContain("场景 [intro]", result.Output);
    }

    [Fact]
    public void ExternalProjectLoadsOnlyExplicitlySelectedMods()
    {
        using var pack = new EditableCopy();
        var mods = pack.CopyMod("ryugu_sisters");
        var before = pack.Snapshot();
        var standalone = Run("--project", pack.DirectoryPath, "--resident", "tushan_qingzhi");
        Assert.Equal(0, standalone.Code);
        Assert.Contains("住民 3", standalone.Output);
        Assert.Contains("场景 [welcome_tushan]", standalone.Output);
        Assert.DoesNotContain("战略性留白", standalone.Output);
        Assert.Equal(1, Run("--project", pack.DirectoryPath, "--resident", "ryugu_aori").Code);

        var withMod = Run("--project", pack.DirectoryPath, "--mods", mods, "--resident", "ryugu_aori",
            "--scene", "talk_ryugu_aori", "--preview");
        Assert.Equal(0, withMod.Code);
        Assert.Contains("场景 [talk_ryugu_aori]", withMod.Output);
        Assert.DoesNotContain("场景 [welcome_ryugu]", withMod.Output);
        Assert.Equal(before, pack.Snapshot());
    }

    [Fact]
    public void FindsBadResidentPortraitAndSkipsTheDisabledMod()
    {
        using var pack = new EditableCopy();
        var mods = pack.CopyMod("ryugu_sisters");
        const string image = "art/scenes/ryugu_aori.webp";
        File.Delete(Path.Combine(mods, "ryugu_sisters", image));
        var damaged = Run("--project", pack.DirectoryPath, "--mods", mods);
        Assert.Equal(1, damaged.Code);
        Assert.Contains(image, damaged.Error);
        var manifest = Path.Combine(mods, "ryugu_sisters", "mod.ers");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("set_enabled(true)", "set_enabled(false)"));
        var result = Run("--project", pack.DirectoryPath, "--mods", mods);
        Assert.Equal(0, result.Code);
        Assert.DoesNotContain("ryugu_aori", result.Output);
        Assert.DoesNotContain("纪念卡 [RYG-", result.Output);
    }
}
