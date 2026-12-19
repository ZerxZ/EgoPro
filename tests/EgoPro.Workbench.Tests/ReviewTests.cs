using EgoPro.Workbench;
using Xunit;

namespace EgoPro.Workbench.Tests;

public sealed partial class ReviewTests
{
    [Fact]
    public void SummarizesActualPackWithoutLeakingPreview()
    {
        var result = Run();
        Assert.Equal(0, result.Code);
        Assert.Empty(result.Error);
        Assert.Contains("starcity", result.Output);
        Assert.Contains("卡片 64", result.Output);
        Assert.Contains("预组 7（故事 3、自由追加 4）", result.Output);
        Assert.Contains("故事预组 [astral_mecha]", result.Output);
        Assert.Contains("自由追加 [starlight_aria]", result.Output);
        Assert.Contains("自由追加 [ryugu_oath]", result.Output);
        Assert.Contains("角色 [hayate] 林飒", result.Output);
        Assert.Contains("场景 [shop]", result.Output);
        Assert.Contains("回信 [sail]", result.Output);
        Assert.Contains("图像映射问题 0", result.Output);
        Assert.DoesNotContain("{name}", result.Output);
    }

    [Fact]
    public void RoleAndActivityLeadToTheCompleteScene()
    {
        var result = Run("--rival", "shiori", "--activity", "shiori", "--preview");
        Assert.Equal(0, result.Code);
        Assert.Contains("活动 [shiori]", result.Output);
        Assert.Contains("场景 [shiori]", result.Output);
        Assert.Contains("白栞 [shiori]", result.Output);
        Assert.Contains("渡轮票根", result.Output);
        Assert.Contains("喝杯可可", result.Output);
        Assert.DoesNotContain("场景 [intro]", result.Output);
        Assert.DoesNotContain("回信 [sail]", result.Output);
    }

    [Fact]
    public void ShopCommissionDoesNotIncludeTheRival()
    {
        var result = Run("--rival", "shiori", "--activity", "shop", "--preview");
        Assert.Equal(1, result.Code);
        Assert.Contains("筛选条件没有共同场景", result.Error);
    }

    [Fact]
    public void ReplyResolvesToADifferentEventId()
    {
        var result = Run("--reply", "wait");
        Assert.Equal(0, result.Code);
        Assert.Contains("场景 [reply_wait]", result.Output);
        Assert.DoesNotContain("场景 [reply_sail]", result.Output);
    }

    [Theory]
    [InlineData("--scene", "missing")]
    [InlineData("--rival", "林飒")]
    [InlineData("--resident", "hayate")]
    [InlineData("--rival", "ryugu_aori")]
    [InlineData("--activity", "missing")]
    [InlineData("--reply", "missing")]
    public void UnresolvedIdsAreNotSilent(string filter, string id)
    {
        var result = Run(filter, id);
        Assert.Equal(1, result.Code);
        Assert.Contains(id, result.Error);
    }

    [Fact]
    public void ReportsMultipleBadImagesWhileKeepingTheScriptReviewable()
    {
        using var pack = new EditableCopy();
        var missing = "art/cards/90000305.png";
        var damaged = "art/scenes/shiori.png";
        File.Delete(pack.FileAt(missing));
        File.WriteAllText(pack.FileAt(damaged), "invalid image");
        var before = pack.Snapshot();
        var result = Run("--project", pack.DirectoryPath, "--scene", "intro");
        Assert.Equal(1, result.Code);
        Assert.Contains(missing, result.Error);
        Assert.Contains(damaged, result.Error);
        Assert.Contains("场景 [intro]", result.Output);
        Assert.Equal(before, pack.Snapshot());
    }

    [Fact]
    public void AppearanceChecksUseThePortraitOwnerAndValidateFallbackPng()
    {
        using var pack = new EditableCopy();
        string scene = pack.FileAt("scripts/scenes/intro.erk");
        File.WriteAllText(scene, File.ReadAllText(scene).Replace("    shiori.normal:",
            "    @LOOK shiori coat\n    shiori.normal:"));
        const string image = "art/actors/shiori/coat/normal.png";
        var missing = Run("--project", pack.DirectoryPath);
        Assert.Equal(1, missing.Code);
        Assert.Contains(image, missing.Error);

        Directory.CreateDirectory(Path.GetDirectoryName(pack.FileAt(image))!);
        File.Copy(pack.FileAt("art/scenes/shiori.png"), pack.FileAt(image));
        Assert.Equal(0, Run("--project", pack.DirectoryPath).Code);
        var broken = pack.FileAt("art/actors/shiori/coat/smile.png");
        File.WriteAllText(broken, "bad");
        Assert.Contains("smile.png", Run("--project", pack.DirectoryPath).Error);

        var mods = pack.CopyMod("ryugu_sisters");
        var foreign = Path.Combine(mods, "ryugu_sisters/art/actors/hayate/default/smile.png");
        Directory.CreateDirectory(Path.GetDirectoryName(foreign)!);
        File.Copy(pack.FileAt(image), foreign);
        var wrongOwner = Run("--project", pack.DirectoryPath, "--mods", mods);
        Assert.Equal(1, wrongOwner.Code);
        Assert.Contains("同包基础立绘", wrongOwner.Error);
    }

    [Fact]
    public void WebpPortraitsUseTheSelectedFileAndRejectBrokenHeaders()
    {
        using var pack = new EditableCopy();
        const string image = "art/actors/shiori/coat/normal.webp";
        string intro = pack.FileAt("scripts/scenes/intro.erk");
        File.WriteAllText(intro, File.ReadAllText(intro).Replace("    shiori.normal:",
            "    @LOOK shiori coat\n    shiori.normal:"));
        Directory.CreateDirectory(Path.GetDirectoryName(pack.FileAt(image))!);
        // 1 × 1 的 VP8、VP8L 及带透明通道的 VP8X，始终保留 PNG 备选。
        byte[] vp8 = Convert.FromBase64String("UklGRiQAAABXRUJQVlA4IBgAAAAwAQCdASoBAAEAAgA0JaQAA3AA/vv9UAA=");
        byte[] lossless = Convert.FromBase64String("UklGRhoAAABXRUJQVlA4TA4AAAAvAAAAAAcQEf0PRET/Aw==");
        const string normal = "art/actors/shiori/default/normal.webp";
        byte[] extended = File.ReadAllBytes(pack.FileAt(normal));
        File.Copy(pack.FileAt("art/scenes/shiori.png"), pack.FileAt(Path.ChangeExtension(normal, ".png")));
        File.WriteAllBytes(pack.FileAt(image), vp8);
        string smile = pack.FileAt("art/actors/shiori/coat/smile.webp");
        File.WriteAllBytes(smile, lossless);
        var result = Run("--project", pack.DirectoryPath, "--rival", "shiori");
        Assert.True(result.Code == 0, result.Error);
        Assert.Contains(normal, result.Output);

        vp8[26] = 0;       // 有损帧宽度为零
        lossless[20] = 0;  // 破坏 VP8L 签名
        extended[24] = 2;  // 画布宽度与帧不一致
        File.WriteAllBytes(pack.FileAt(image), vp8);
        File.WriteAllBytes(smile, lossless);
        File.WriteAllBytes(pack.FileAt(normal), extended);
        var broken = Run("--project", pack.DirectoryPath);
        Assert.Equal(1, broken.Code);
        Assert.Contains(image, broken.Error);
        Assert.Contains("coat/smile.webp", broken.Error);
        Assert.Contains(normal, broken.Error);
    }

    [Fact]
    public void WebpCannotShadowAnotherPacksPngScene()
    {
        using var pack = new EditableCopy();
        var mods = pack.CopyMod("ryugu_sisters");
        File.Copy(pack.FileAt("art/actors/shiori/default/normal.webp"),
            Path.Combine(mods, "ryugu_sisters/art/scenes/shiori.webp"));
        var result = Run("--project", pack.DirectoryPath, "--mods", mods);
        Assert.Equal(1, result.Code);
        Assert.Contains("不允许覆盖", result.Error);
        Assert.Contains("art/scenes/shiori.png", result.Error);
    }

    [Fact]
    public void LocalizedArtworkChecksPngAndPackOwnership()
    {
        using var pack = new EditableCopy();
        const string image = "art/locales/ja/scenes/shiori.png";
        Directory.CreateDirectory(Path.GetDirectoryName(pack.FileAt(image))!);
        File.Copy(pack.FileAt("art/scenes/shiori.png"), pack.FileAt(image));
        Assert.Equal(0, Run("--project", pack.DirectoryPath).Code);
        File.WriteAllText(pack.FileAt(image), "invalid image");
        Assert.Contains(image, Run("--project", pack.DirectoryPath).Error);

        var mods = pack.CopyMod("ryugu_sisters");
        string path = Path.Combine(mods, "ryugu_sisters/art/locales/ja/scenes/hayate.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(pack.FileAt("art/scenes/hayate.png"), path);
        Assert.Contains("同包基础立绘", Run("--project", pack.DirectoryPath, "--mods", mods).Error);
    }

    [Fact]
    public void ReusesCompilerDiagnosticsForDuplicateDeclarations()
    {
        using var pack = new EditableCopy();
        File.Copy(pack.FileAt("data/rivals/01_hayate.erc"), pack.FileAt("data/rivals/z.erc"));
        var result = Run("--project", pack.DirectoryPath);
        Assert.Equal(1, result.Code);
        Assert.Contains("data/rivals/z.erc", result.Error);
        Assert.Contains("hayate", result.Error);
    }

    [Fact]
    public void UnknownMainCardInFreeRecipeIsRejected()
    {
        using var pack = new EditableCopy();
        var path = pack.FileAt("data/free_decks/01_ego_resonance.erc");
        File.WriteAllText(path, File.ReadAllText(path).Replace("90000207", "99999999"));
        var result = Run("--project", pack.DirectoryPath);
        Assert.Equal(1, result.Code);
        Assert.Contains("ego_resonance", result.Error);
    }

    [Fact]
    public void DuplicateCardFilesIdentifyBothSources()
    {
        using var pack = new EditableCopy();
        File.Copy(pack.FileAt("data/cards/astral_mecha/90000305.erc"), pack.FileAt("data/cards/90000305.erc"));
        var result = Run("--project", pack.DirectoryPath);
        Assert.Equal(1, result.Code);
        Assert.Contains("data/cards/astral_mecha/90000305.erc", result.Error);
        Assert.Contains("data/cards/90000305.erc", result.Error);
    }

    [Fact]
    public void InvalidArgumentsAreDistinctFromContentProblems()
    {
        Assert.Equal(2, Run("--activity").Code);
        Assert.Equal(2, Run("--scene", "shop", "--scene", "shop").Code);
        Assert.Equal(2, Run("--write").Code);
        Assert.Equal(0, Run("--help").Code);
    }

    private static (int Code, string Output, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int code = WorkbenchCommand.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }
}
