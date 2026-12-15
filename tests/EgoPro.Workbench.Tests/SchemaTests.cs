using System.Text.Json;
using Xunit;

namespace EgoPro.Workbench.Tests;

public sealed partial class ReviewTests
{
    [Fact]
    public void EditorSchemaMatchesTheGeneratedContentAndCardBindings()
    {
        var exported = Run("--export-schema");
        Assert.Equal(0, exported.Code);
        Assert.Empty(exported.Error);
        using var document = JsonDocument.Parse(exported.Output);
        var blocks = document.RootElement.GetProperty("blocks").EnumerateArray()
            .ToDictionary(b => b.GetProperty("kind").GetString()!);
        Assert.Contains("card", blocks.Keys);
        Assert.Contains("activity", blocks.Keys);
        var cover = blocks["booster"].GetProperty("verbs").EnumerateArray()
            .Single(v => v.GetProperty("name").GetString() == "set_cover");
        Assert.Equal("int", cover.GetProperty("signature").GetProperty("parameters")[0].GetProperty("type").GetString());
        Assert.Contains("封面卡", cover.GetProperty("documentation").GetString());

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "EgoPro.slnx")))
            directory = directory.Parent ?? throw new DirectoryNotFoundException("找不到 EgoPro 仓库根目录");
        string checkedIn = File.ReadAllText(Path.Combine(directory.FullName, "content", "erascript.schema.json"));
        Assert.Equal(exported.Output.Trim(), checkedIn.Trim(), ignoreLineEndingDifferences: true);
        Assert.Equal(2, Run("--export-schema", "--preview").Code);
    }
}
