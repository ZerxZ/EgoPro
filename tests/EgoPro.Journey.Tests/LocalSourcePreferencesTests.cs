using EgoPro.Profiles;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LocalSourcePreferencesTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"sources-{Guid.NewGuid():N}");
    private string Preferences => Path.Combine(_root, "local-sources.prefs");
    private static readonly LocalSourcePreference[] Clients =
        [new("ygopro2", "", false), new("mdpro", "", true), new("ygopro", "", true)];
    private const string Storage = "content://com.android.externalstorage.documents/";
    private const string Downloads = "content://com.android.providers.downloads.documents/";
    private const string MobileTree = Storage + "tree/primary%3AGames%2FYGOProMobile";

    [Fact]
    public void FirstRunOrderAndDisabledOfflineSourcesRoundTripWithoutCopyingData()
    {
        Assert.Null(LocalSourcePreferences.Read(_root));
        LocalSourcePreference[] sources =
        [
            Clients[0], new("", Path.Combine(_root, "离线客户端 1.2"), true), Clients[1],
            new("", Path.Combine(_root, "独立 库#1.CDB"), false), Clients[2]
        ];
        Assert.True(LocalSourcePreferences.Valid(sources));
        Assert.False(Directory.Exists(_root));
        LocalSourcePreferences.Write(_root, sources);
        Assert.Equal(sources, LocalSourcePreferences.Read(_root));
        LocalSourcePreferences.Write(_root, Clients);
        Assert.Equal(Clients, LocalSourcePreferences.Read(_root));
        Assert.Equal(Preferences, Assert.Single(Directory.GetFileSystemEntries(_root)));
    }

    [Fact]
    public void RejectsBadSourcesWithoutReplacingWorkingOrder()
    {
        LocalSourcePreferences.Write(_root, Clients);
        string folder = Path.Combine(_root, "cards");
        Reject([Clients[0], Clients[1], Clients[0]]);
        Reject([.. Clients, new("unknown", "", true)]);
        Reject([Clients[0] with { Path = folder + ".CDB" }, Clients[1], Clients[2]]);
        Reject([Clients[0] with { Path = folder }, Clients[1], Clients[2], new("", folder, true)]);
        Reject([.. Clients, new("", folder, true), new("", folder + Path.DirectorySeparatorChar, false)]);
        var maximum = Clients.Concat(Enumerable.Range(1, LocalSourcePreferences.Maximum - 3)
            .Select(i => new LocalSourcePreference("", folder + i, true))).ToArray();
        Assert.True(LocalSourcePreferences.Valid(maximum));
        Reject([.. maximum, new("", folder, true)]);
        foreach (var bad in new[] { "", "cards.cdb", @"\\host\share\a.cdb", "//host/share", "https://host/game",
                     folder + "\t1", folder + "\n", folder + "*", folder + ":stream", folder + new string('a', 4096) })
            Reject([.. Clients, new("", bad, false)]);
        Assert.Equal(Clients, LocalSourcePreferences.Read(_root));

        void Reject(LocalSourcePreference[] sources)
        {
            Assert.False(LocalSourcePreferences.Valid(sources));
            Assert.Throws<InvalidDataException>(() => LocalSourcePreferences.Write(_root, sources));
        }
    }

    [Fact]
    public void ClientOverridesAreIndependentAndClearingOneRestoresOnlyThatDefault()
    {
        var defaults = LocalSourcePreferences.Defaults();
        Assert.Equal(["mdpro", "ygopro", "ygopro2"], defaults.Select(x => x.Client));
        Assert.All(defaults, source => Assert.True(source.Path == "" && source.Enabled));
        var rows = defaults.Select(s => s with { Path = Path.Combine(_root, s.Client + " 1.2") }).ToArray();
        LocalSourcePreferences.Write(_root, rows);
        Assert.Equal(rows, LocalSourcePreferences.Read(_root));
        rows[1] = rows[1] with { Path = "" };
        LocalSourcePreferences.Write(_root, rows);
        Assert.Equal(rows, LocalSourcePreferences.Read(_root));
        Assert.False(LocalSourcePreferences.Valid([rows[0], rows[1], rows[2] with { Path = rows[0].Path }]));
        Assert.False(LocalSourcePreferences.Valid([.. defaults, new("", MobileTree, true)]));
    }

    [Fact]
    public void AndroidTreeAndDocumentsUseTheirOwnFileAndKeepGrantedUriSpelling()
    {
        var mobile = Assert.Single(LocalSourcePreferences.Defaults(android: true));
        Assert.Equal(new LocalSourcePreference("ygopromobile", "", true), mobile);
        LocalSourcePreferences.Write(_root, Clients);
        Assert.Null(LocalSourcePreferences.Read(_root, true));
        LocalSourcePreference[] sources =
        [
            new("", Downloads + "document/msf%3A120", false),
            mobile with { Path = MobileTree },
            new("", Storage + "document/primary%3Acards%20cn.cdb", true),
            new("", Downloads + "tree/downloads", true)
        ];
        LocalSourcePreferences.Write(_root, sources, true);
        Assert.Equal(sources, LocalSourcePreferences.Read(_root, true));
        Assert.Equal(Clients, LocalSourcePreferences.Read(_root));
        LocalSourcePreferences.Write(_root, [mobile], true);
        Assert.Equal(mobile, Assert.Single(LocalSourcePreferences.Read(_root, true)!));
        Assert.False(LocalSourcePreferences.Valid(sources));
        Assert.False(LocalSourcePreferences.Valid(Clients, true));
        Assert.False(LocalSourcePreferences.Valid([mobile, .. Clients], true));
        Assert.False(LocalSourcePreferences.Valid([mobile, mobile], true));
        Assert.False(LocalSourcePreferences.Valid([sources[0]], true));
    }

    [Fact]
    public void AndroidRejectsNonTreeOverridesDuplicatesAndUnsafeDocumentReferences()
    {
        var mobile = new LocalSourcePreference("ygopromobile", MobileTree, true);
        Assert.False(LocalSourcePreferences.Valid([mobile with { Path = Downloads + "document/45" }], true));
        foreach (var bad in new[]
                 {
                     MobileTree.Replace("%2F", "%2f"), MobileTree + "?a=1", MobileTree + "#x", MobileTree + "%0a",
                     Storage + "tree/", Storage + "tree/primary%3A..%2Fcards", Storage + "document/a/b",
                     Storage + "document/abc%ZZ", Storage + "tree/%2E", Storage + "tree/%23",
                     Storage + "document/%2Foutside", Storage + "tree/%252e%252e",
                     "content://cloud.example/tree/root", "https://host/c.cdb", "file:///storage/cards.cdb",
                     "content://com.android.externalstorage.documents@host/tree/root", Path.Combine(_root, "local.cdb")
                 })
            Assert.False(LocalSourcePreferences.Valid([mobile, new("", bad, true)], true));
    }

    [Fact]
    public void CorruptOrPartialConfigurationReturnsToSetupWithoutOverwritingIt()
    {
        LocalSourcePreferences.Write(_root, Clients);
        var bytes = File.ReadAllBytes(Preferences);
        byte[][] malformed = [[], [0xff, 0x80], bytes[..^1], new byte[256 * 1024]];
        foreach (byte[] content in malformed)
        {
            File.WriteAllBytes(Preferences, content);
            Assert.Null(LocalSourcePreferences.Read(_root));
            Assert.Equal(content, File.ReadAllBytes(Preferences));
        }
    }

    public void Dispose()
    {
        if (!Directory.Exists(_root)) return;
        File.Delete(Preferences);
        File.Delete(Path.Combine(_root, "local-sources-android.prefs"));
        Directory.Delete(_root);
    }
}
