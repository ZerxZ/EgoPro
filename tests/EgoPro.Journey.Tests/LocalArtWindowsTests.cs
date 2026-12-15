using EgoPro.Profiles;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LocalArtWindowsTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"art-windows-{Guid.NewGuid():N}");
    private string Preferences => Path.Combine(_root, "local-art-windows.prefs");
    private static readonly LocalArtWindow Crop = new(.125f, .25f, .75f, .5f);
    private static readonly LocalArtWindow Full = new(0, 0, 1, 1);

    [Fact]
    public void FullImageAndAutomaticAreDistinctAcrossReloads()
    {
        Assert.Empty(LocalArtWindows.Read(_root));
        Assert.True(LocalArtWindows.TrySave(_root, 7, default));
        Assert.False(Directory.Exists(_root));
        Assert.True(LocalArtWindows.TrySave(_root, 7, Crop));
        Assert.True(LocalArtWindows.TrySave(_root, 8, Full));
        var saved = LocalArtWindows.Read(_root);
        Assert.Equal(Crop, saved[7]);
        Assert.Equal(Full, saved[8]);
        Assert.True(LocalArtWindows.TrySave(_root, 7, default));
        Assert.Equal(Full, Assert.Single(LocalArtWindows.Read(_root)).Value);
        Assert.True(LocalArtWindows.TrySave(_root, 8, Crop));
        Assert.Equal(Crop, LocalArtWindows.Read(_root)[8]);
        Assert.True(LocalArtWindows.TrySave(_root, 8, default));
        Assert.Empty(LocalArtWindows.Read(_root));
    }

    [Fact]
    public void RoundingAtEdgesIsClampedAndInvalidValuesLeavePriorSettingsAlone()
    {
        Assert.True(LocalArtWindows.TrySave(_root, 7, new(-.000005f, .900005f, 1.000005f, .1f)));
        Assert.Equal(new LocalArtWindow(0, .9f, 1, .1f), LocalArtWindows.Read(_root)[7]);
        var original = File.ReadAllBytes(Preferences);
        Assert.False(LocalArtWindows.TrySave(_root, 0, Crop));
        Assert.False(LocalArtWindows.TrySave(_root, -1, default));
        LocalArtWindow[] bad =
        [
            new(-.00002f, 0, 1, 1), new(0, .91f, 1, .1f), new(0, 0, .099f, 1), new(0, 0, 1, .099f),
            new(0, .2f, 0, 0), new(0, 0, 1, float.NaN), new(float.PositiveInfinity, 0, .1f, 1)
        ];
        foreach (var region in bad) Assert.False(LocalArtWindows.TrySave(_root, 7, region));
        Assert.Equal(original, File.ReadAllBytes(Preferences));
    }

    [Fact]
    public void BrokenOrUnavailablePreferencesCannotBeSilentlyReplaced()
    {
        Assert.True(LocalArtWindows.TrySave(_root, 7, Crop));
        using (File.Open(Preferences, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(LocalArtWindows.TrySave(_root, 7, Full));
        Assert.Equal(Crop, LocalArtWindows.Read(_root)[7]);
        var truncated = File.ReadAllBytes(Preferences)[..^1];
        File.WriteAllBytes(Preferences, truncated);
        Assert.Empty(LocalArtWindows.Read(_root));
        Assert.False(LocalArtWindows.TrySave(_root, 8, Full));
        Assert.Equal(truncated, File.ReadAllBytes(Preferences));
        File.Delete(Preferences);
        Directory.CreateDirectory(Preferences);
        try
        {
            Assert.False(LocalArtWindows.TrySave(_root, 7, Full));
            Assert.Empty(Directory.GetFiles(_root));
        }
        finally { Directory.Delete(Preferences); }
    }

    [Fact]
    public void CannotReadOrReplacePreferencesThroughLinks()
    {
        Assert.True(LocalArtWindows.TrySave(_root, 7, Crop));
        var link = _root + "-link";
        try { Directory.CreateSymbolicLink(link, _root); }
        catch (IOException ex) when (OperatingSystem.IsWindows() && (ex.HResult & 0xffff) == 1314) { return; }
        try
        {
            Assert.Empty(LocalArtWindows.Read(link));
            Assert.False(LocalArtWindows.TrySave(link, 7, Full));
        }
        finally { Directory.Delete(link); }

        var target = Path.Combine(_root, "target");
        File.Move(Preferences, target);
        try
        {
            File.CreateSymbolicLink(Preferences, target);
            Assert.Empty(LocalArtWindows.Read(_root));
            Assert.False(LocalArtWindows.TrySave(_root, 7, Full));
            Assert.Equal(target, new FileInfo(Preferences).LinkTarget);
        }
        finally
        {
            File.Delete(Preferences);
            File.Move(target, Preferences);
        }
        Assert.Equal(Crop, LocalArtWindows.Read(_root)[7]);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_root)) return;
        File.Delete(Preferences);
        Directory.Delete(_root);
    }
}
