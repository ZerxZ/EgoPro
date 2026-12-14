using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class WorkspaceCardArtTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-triad-");

    private string Put(string path, string value = "fixture")
    {
        string file = Path.Combine(_root.FullName, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, value);
        return file;
    }

    private EgoProWorkspaceLocator Workspace()
    {
        Put("egopro.project.json", "{}");
        return EgoProWorkspaceLocator.Resolve(explicitProjectRoot: _root.FullName);
    }

    [Fact]
    public void EnabledModsOverrideProjectByLoadOrderAndReloadRestoresProjectArt()
    {
        var workspace = Workspace();
        string original = Put("data/cards/art/90000301.png");
        Put("data/cards/art/90000301.jpg");
        using var mount = new ExternalDataMount(allowAutoDetect: false);
        mount.RefreshWorkspaceArt(workspace);
        Assert.Equal(original, mount.ResolveCardArtPath(90000301));
        long before = mount.ArtGeneration;
        void Mod(string id, int order, bool enabled) =>
            Put($"mods/{id}/mod.ers", $"mod(\"{id}\")\nset_name(\"{id}\")\nset_enabled({(enabled ? "true" : "false")})\nset_load_order({order})\n");
        Mod("late", 50, true);
        Mod("early", 1, true);
        string late = Put("mods/late/data/cards/art/90000301.webp");
        string early = Put("mods/early/data/cards/art/90000301.jpg");
        mount.RefreshWorkspaceArt(workspace);
        Assert.NotEqual(before, mount.ArtGeneration);
        Assert.Equal(late, mount.ResolveCardArtPath(90000301));
        Mod("late", 50, false);
        mount.RefreshWorkspaceArt(workspace);
        Assert.Equal(early, mount.ResolveCardArtPath(90000301));
        Mod("early", 1, false);
        mount.RefreshWorkspaceArt(workspace);
        Assert.Equal(original, mount.ResolveCardArtPath(90000301));
    }

    [Fact]
    public void AliasFallbackDoesNotPoisonOtherRequestsOrIdentifyHiddenCards()
    {
        var workspace = Workspace();
        using var mount = new ExternalDataMount(allowAutoDetect: false);
        Assert.Null(mount.ResolveCardArtPath(90000301));
        string image = Put("data/cards/art/90000302.png");
        mount.RefreshWorkspaceArt(workspace);
        Assert.Equal(image, mount.ResolveCardArtPath(90000301, 90000302));
        Assert.Null(mount.ResolveCardArtPath(0, 90000302));
        Assert.Null(mount.ResolveCardArtPath(90000301));
        string main = Put("data/cards/art/90000301.png");
        mount.RefreshWorkspaceArt(workspace);
        Assert.Equal(main, mount.ResolveCardArtPath(90000301, 90000302));
        Assert.Empty(mount.ArtDirectories);
    }

    [Theory]
    [InlineData("data/cards/art/90000301.png", true)]
    [InlineData("MyMod/data/cards/art/90000301.WEBP", true)]
    [InlineData("data/cards/art/90000301.png.import", false)]
    [InlineData("data/cards/art/0.png", false)]
    [InlineData("data/cards/art/hero.png", false)]
    [InlineData("other/art/90000301.png", false)]
    public void WatchesOnlyNumberedArtFiles(string path, bool supported) =>
        Assert.Equal(supported, WorkspaceCardArt.IsCardImage(path));

    public void Dispose() => _root.Delete(true);
}
