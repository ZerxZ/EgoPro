using System.IO.Compression;
using EgoPro.Backend.Studio;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ModManifestScriptTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-manifest-");
    public void Dispose() => _root.Delete(true);

    [Fact]
    public void ScaffoldAndEditorPreserveBundlingAndLiteralFields()
    {
        var result = StudioManifestService.CreateModScaffold(_root.FullName, "racer", "晨星", "Me");
        Assert.True(result.Success, result.Message);
        var mod = Assert.Single(StudioManifestService.ScanMods(_root.FullName));
        Assert.False(File.Exists(Path.Combine(mod.FolderPath, "mod.json")));
        Assert.True(File.Exists(Path.Combine(mod.FolderPath, "mod.ers")));
        mod.Bundle = true;
        mod.LoadOrder = -3;
        mod.Enabled = false;
        mod.Description = "测试 \"引号\" \\ 路径\n第二行";
        mod.Tags = ["racing", "shop"];
        mod.Dependencies = ["basic"];
        var saved = StudioManifestService.SaveModManifest(mod.Clone());
        Assert.True(saved.Success, saved.Message);
        var parsed = Assert.Single(StudioManifestService.ScanMods(_root.FullName));
        Assert.Empty(parsed.ManifestError);
        Assert.True(parsed.Bundle);
        Assert.False(parsed.Enabled);
        Assert.Equal(-3, parsed.LoadOrder);
        Assert.Equal(mod.Description, parsed.Description);
        Assert.Equal(mod.Tags, parsed.Tags);
        Assert.Equal(mod.Dependencies, parsed.Dependencies);
    }

    [Theory]
    [InlineData("")]
    [InlineData("top/")]
    public void ZipPrefersScriptOverLegacyManifest(string prefix)
    {
        var path = Path.Combine(_root.FullName, "install.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var old = new StreamWriter(zip.CreateEntry(prefix + "mod.json").Open()))
                old.Write("""{"id":"older","name":"Earlier"}""");
            using var script = new StreamWriter(zip.CreateEntry(prefix + "mod.ers").Open());
            script.Write("mod(\"bike\")\nset_name(\"车库\")\nset_bundle(true)\n");
        }
        var result = StudioManifestService.InstallModFromZip(path, _root.FullName);
        Assert.True(result.Success, result.Message);
        Assert.Equal("bike", result.Mod!.FolderName);
        Assert.True(result.Mod.Bundle);
    }

    [Theory]
    [InlineData("set_bundle(1)")]
    [InlineData("set_bundle(true)\nset_bundle(false)")]
    [InlineData("set_enabled(check())")]
    [InlineData("unknown(\"wrong\")")]
    public void InvalidManifestNeverFallsThroughToLegacyOrUserEnable(string invalid)
    {
        var dir = _root.CreateSubdirectory("broken").FullName;
        File.WriteAllText(Path.Combine(dir,"mod.json"), """{"id":"old","name":"old","enabled":true}""");
        File.WriteAllText(Path.Combine(dir,"mod.ers"), "mod(\"broken\")\nset_name(\"Test\")\n" + invalid);
        File.WriteAllText(Path.Combine(_root.FullName,"mod_load_order.json"), """{"ordered_mod_folders":["broken"]}""");
        var mod = Assert.Single(StudioManifestService.ScanMods(_root.FullName));
        Assert.NotEmpty(mod.ManifestError);
        Assert.False(mod.Enabled);
    }
}
