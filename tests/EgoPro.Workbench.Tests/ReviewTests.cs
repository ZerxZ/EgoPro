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
        var result = Run("--rival", "shiori", "--activity", "shop", "--preview");
        Assert.Equal(0, result.Code);
        Assert.Contains("活动 [shop]", result.Output);
        Assert.Contains("场景 [shop]", result.Output);
        Assert.Contains("林飒 [hayate]", result.Output);
        Assert.Contains("白栞 [shiori]", result.Output);
        Assert.Contains("{name}", result.Output);
        Assert.DoesNotContain("场景 [intro]", result.Output);
        Assert.DoesNotContain("回信 [sail]", result.Output);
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
