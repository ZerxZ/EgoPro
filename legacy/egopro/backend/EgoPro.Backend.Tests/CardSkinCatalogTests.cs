using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class CardSkinCatalogTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-card-skin-");
    private string Mount => Path.Combine(_temp.FullName, "portable");

    [Fact]
    public void AutomaticDiscoverySkipsUnrelatedImageAndFontFolders()
    {
        Put(Mount, "image/card/cover.png");
        Put(Mount, "font/regular.woff2");
        string other = Path.Combine(_temp.FullName, "second");
        string path = Put(other, "yugioh/image/card/card-effect.png");
        var selected = CardSkinCatalog.Discover([Mount, other], requireFrames: true);
        Assert.Equal(path, selected?.Find("image/card/card-effect.png"));
        Assert.Null(selected?.Find("font/regular.woff2"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("resources/yugioh-card/yugioh")]
    [InlineData("yugioh-card/yugioh")]
    [InlineData("yugioh")]
    public void FindsOneSkinFromEachSupportedMount(string layout)
    {
        string root = Path.GetFullPath(Path.Combine(Mount, layout));
        string marker = Put(root, "image/level/level.PNG");
        string frame = Put(root, "image/rd frame/foil/test.svg");
        string font = Put(root, "font/Test Family.woff2");
        Put(root, "image/level/font.woff2");
        Put(root, "font/font-list.json");
        Put(root, "font/unused.png");
        Put(root, "image/level/demo.png.exe");
        Put(root, "other/unrelated.png");

        var catalog = Assert.IsType<CardSkinCatalog>(CardSkinCatalog.Discover([Mount + Path.DirectorySeparatorChar]));
        Assert.Equal(root, catalog.Root);
        Assert.Equal(3, catalog.Count);
        Assert.Equal(2, catalog.ImageCount);
        Assert.Equal(1, catalog.FontCount);
        Assert.Equal(1, catalog.PngCount);
        Assert.Equal(1, catalog.SvgCount);
        Assert.Equal(1, catalog.Woff2Count);
        Assert.Equal(marker, catalog.Find("image/level/level.png"));
        Assert.Equal(frame, catalog.Find(@"IMAGE\rd frame\foil\test.svg"));
        Assert.Equal(font, catalog.Find("font/Test Family.woff2"));
        Assert.Null(catalog.Find("font/font-list.json"));
        Assert.Null(catalog.Find("image/level/demo.png.exe"));
    }

    [Fact]
    public void IgnoresInvalidAndEmptyRootsAndNeverMixesSkins()
    {
        Put(Mount, "image/deep/a/b/c/d/e/f/g/ignored.png");
        Put(Mount, "arbitrary/yugioh/image/ignored.png");
        Put(Mount, "font/unused.json");
        string[] invalid = ["", " ", "missing\0path", Path.Combine(Mount, "absent"), Mount];
        Assert.Null(CardSkinCatalog.Discover(invalid));
        string first = Path.Combine(_temp.FullName, "first");
        string second = Path.Combine(_temp.FullName, "second");
        string font = Put(first, "font/one.woff2");
        Put(second, "image/two.png");
        var catalog = Assert.IsType<CardSkinCatalog>(CardSkinCatalog.Discover([.. invalid, first, second]));
        Assert.Equal(first, catalog.Root);
        Assert.Equal(font, catalog.Find("font/one.woff2"));
        Assert.Null(catalog.Find("image/two.png"));
    }

    [Fact]
    public void RejectsUnindexedNamesAndRechecksMissingFiles()
    {
        string marker = Put(Mount, "image/marker.png");
        Put(_temp.FullName, "outside.png");
        var catalog = Assert.IsType<CardSkinCatalog>(CardSkinCatalog.Discover([Mount]));
        foreach (string key in new[] { marker, "", " ", "/image/marker.png", @"\image\marker.png",
            "image//marker.png", "image/./marker.png", "image/../image/marker.png",
            @"image\..\..\outside.png", "image/marker.png:stream", "image/\0.png", "image/missing.png" })
            Assert.Null(catalog.Find(key));
        Put(Mount, "image/later.png");
        Assert.Null(catalog.Find("image/later.png"));
        File.Delete(marker);
        Assert.Null(catalog.Find("image/marker.png"));
        Assert.Equal(1, catalog.Count);
    }

    [Fact]
    public void SkipsLinkedMountsLayoutSegmentsFoldersAndFilesEvenAfterDiscovery()
    {
        string outside = Path.Combine(_temp.FullName, "outside");
        string target = Put(outside, "yugioh-card/yugioh/image/level/icon.png");
        string original = Put(Mount, "image/level/icon.png");
        string alias = Path.Combine(_temp.FullName, "alias");
        try { Directory.CreateSymbolicLink(alias, Mount); }
        catch (Exception e) when (OperatingSystem.IsWindows() &&
            (e is UnauthorizedAccessException || e is IOException && (e.HResult & 0xFFFF) == 1314))
        {
            // Windows 未开启开发人员模式时，普通用户可能没有创建符号链接的权限。
            return;
        }

        Directory.CreateSymbolicLink(Path.Combine(Mount, "resources"), outside);
        Directory.CreateSymbolicLink(Path.Combine(Mount, "image", "linked"), Path.GetDirectoryName(target)!);
        File.CreateSymbolicLink(Path.Combine(Mount, "image", "link.png"), target);
        Assert.Null(CardSkinCatalog.Discover([alias]));
        var catalog = Assert.IsType<CardSkinCatalog>(CardSkinCatalog.Discover([Mount]));
        Assert.Equal(Mount, catalog.Root);
        Assert.Equal(1, catalog.Count);
        Assert.Null(catalog.Find("image/linked/icon.png"));
        Assert.Null(catalog.Find("image/link.png"));
        Assert.Equal(original, catalog.Find("image/level/icon.png"));

        File.Delete(original);
        File.CreateSymbolicLink(original, target);
        Assert.Null(catalog.Find("image/level/icon.png"));
        File.Delete(original);
        string folder = Path.GetDirectoryName(original)!;
        Directory.Delete(folder);
        Directory.CreateSymbolicLink(folder, Path.GetDirectoryName(target)!);
        Assert.Null(catalog.Find("image/level/icon.png"));
    }

    private static string Put(string root, string relative)
    {
        string path = Path.GetFullPath(Path.Combine(root, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [1]);
        return path;
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
