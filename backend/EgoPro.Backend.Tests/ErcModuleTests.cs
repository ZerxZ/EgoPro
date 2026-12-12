using EgoPro.Backend.Content;
using EgoPro.Backend.World;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ErcModuleTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-erc-modules-");

    [Fact]
    public void BuiltInCharacterFilesDeclareOneMatchingIdAndModsStillOverrideById()
    {
        string data = EraGameContentRegistry.ProbeDefaultDataDirectory()!;
        string characters = Path.Combine(data, "characters");
        string sisters = Path.Combine(data, "..", "mods", "ryugu_sisters", "data", "characters");
        var files = new[] { characters, sisters }
            .SelectMany(d => Directory.EnumerateFiles(d, "*.erc", SearchOption.AllDirectories)).ToArray();
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            var actor = Assert.Single(EraGameContentRegistry.LoadFromFiles([file]).Characters);
            string key = Path.GetFileNameWithoutExtension(file);
            Assert.True(key == actor.Id || key.EndsWith("_" + actor.Id, StringComparison.Ordinal), file);
        }

        var original = EraGameContentRegistry.LoadFromDirectories([characters, sisters]).Characters;
        Assert.Equal(files.Length, original.Count);
        string id = original[0].Id;
        File.WriteAllText(Path.Combine(_root.FullName, "override.erc"), $"chara(\"{id}\")\n    set_name(\"新名字\")\n");
        var merged = EraGameContentRegistry.LoadFromDirectories([characters, sisters, _root.FullName]);
        Assert.Empty(merged.Diagnostics);
        Assert.Equal(original.Count, merged.Characters.Count);
        Assert.Equal("新名字", Assert.Single(merged.Characters, c => c.Id == id).Name);
    }

    private string CreateMap()
    {
        string maps = Path.Combine(_root.FullName, "world", "maps");
        string city = Directory.CreateDirectory(Path.Combine(maps, "10_demo")).FullName;
        File.WriteAllText(Path.Combine(maps, "00_cities.erc"), "city(\"demo\")\n    set_name(\"测试城市\")\n");
        File.WriteAllText(Path.Combine(city, "00_districts.erc"),
            "district(\"garden\")\n    set_city(\"demo\")\n    set_entry_room(\"gate\")\n");
        File.WriteAllText(Path.Combine(city, "01_garden.erc"),
            "// 分区备注\nroom(\"gate\")\n    set_district(\"garden\")\n    set_name(\"大门\")\n\n" +
            "room(\"closed\")\n    set_district(\"garden\")\n\n" +
            "// 保留这段说明\nroom(\"keep\")\n    set_district(\"garden\")\n");
        return maps;
    }

    [Fact]
    public void StudioWritesChangesInPlaceAndNewRoomsStayWithTheirDistrict()
    {
        string maps = CreateMap();
        Assert.Equal(maps, OpenWorldCatalog.ResolveSavePath(_root.FullName));
        string cities = Path.Combine(maps, "00_cities.erc");
        byte[] untouched = File.ReadAllBytes(cities);
        var snapshot = EraGameContentRegistry.LoadFromDirectories([maps]);
        var catalog = new OpenWorldCatalog(snapshot);
        var gate = snapshot.Rooms.Single(r => r.RoomId == "gate");
        Assert.True(catalog.UpsertRoom(gate with { Name = "南门" }));
        Assert.True(catalog.MoveRoomNode("gate", .25f, .75f));
        Assert.True(catalog.DeleteRoom("closed"));
        Assert.True(catalog.UpsertRoom(new EraRoomDef("pond", "garden", "水池", "", 0, 0, "P")));
        catalog.SaveToErcFile(maps);
        Assert.True(catalog.ToggleRoomLink("pond", "gate"));
        catalog.SaveToErcFile(maps);

        var restored = EraGameContentRegistry.LoadFromDirectories([_root.FullName]);
        Assert.Empty(restored.Diagnostics);
        Assert.Equal(untouched, File.ReadAllBytes(cities));
        Assert.Equal(3, restored.LoadedFiles.Count);
        Assert.DoesNotContain(restored.Rooms, r => r.RoomId == "closed");
        var renamed = Assert.Single(restored.Rooms, r => r.RoomId == "gate");
        Assert.Equal("南门", renamed.Name);
        Assert.Equal(.25f, renamed.NodeX);
        Assert.Equal(.75f, renamed.NodeY);
        Assert.Contains("pond", renamed.ResolvedLinks);
        Assert.All(restored.Rooms, r => Assert.Equal(gate.SourceFile, r.SourceFile));
        Assert.Contains("// 保留这段说明", File.ReadAllText(gate.SourceFile));
        Assert.False(File.Exists(Path.Combine(_root.FullName, "world", "open_world.erc")));
    }

    [Fact]
    public void StudioCreatesSeparateFilesForFirstDistrictAndRoomInANewCity()
    {
        string maps = CreateMap();
        var catalog = new OpenWorldCatalog(EraGameContentRegistry.LoadFromDirectories([maps]));
        Assert.True(catalog.UpsertCity(new EraCityDef("bay", "海湾", "", "沿海", "#007090", "sea", 25, "")));
        Assert.True(catalog.UpsertDistrict(new EraDistrictDef("shore", "bay", "岸边", "", "#007090", "beach", 0, 0, "pier")));
        Assert.True(catalog.UpsertRoom(new EraRoomDef("pier", "shore", "码头", "", 0, 0, "P")));
        catalog.SaveToErcFile(maps);

        var restored = EraGameContentRegistry.LoadFromDirectories([maps]);
        Assert.Empty(restored.Diagnostics);
        Assert.Equal(2, restored.Cities.Count);
        Assert.EndsWith("91_districts.erc", Assert.Single(restored.Districts, d => d.DistrictId == "shore").SourceFile);
        Assert.EndsWith("92_rooms.erc", Assert.Single(restored.Rooms, r => r.RoomId == "pier").SourceFile);
    }

    [Fact]
    public void StudioDoesNotMergeModRoomsOrOverwriteTheirSource()
    {
        string maps = CreateMap();
        string mod = Directory.CreateDirectory(Path.Combine(_root.FullName, "mod")).FullName;
        string path = Path.Combine(mod, "extra.erc");
        const string extra = "room(\"extra\")\n    set_district(\"garden\")\n";
        File.WriteAllText(path, extra);
        var catalog = new OpenWorldCatalog(EraGameContentRegistry.LoadFromDirectories([maps, mod]));
        Assert.True(catalog.MoveRoomNode("gate", .3f, .6f));
        catalog.SaveToErcFile(maps);
        Assert.DoesNotContain(EraGameContentRegistry.LoadFromDirectories([maps]).Rooms, r => r.RoomId == "extra");
        Assert.True(catalog.DeleteRoom("extra"));
        Assert.Throws<InvalidDataException>(() => catalog.SaveToErcFile(maps));
        Assert.Equal(extra, File.ReadAllText(path));
    }

    [Fact]
    public void LegacyProjectStillSavesASingleMapFile()
    {
        string path = OpenWorldCatalog.ResolveSavePath(_root.FullName);
        Assert.Equal(Path.Combine(_root.FullName, "world", "open_world.erc"), path);
        var world = new OpenWorldCatalog(EraGameContentRegistry.LoadFromSource(""));
        world.SaveToErcFile(path);
        Assert.True(EraGameContentRegistry.LoadFromFiles([path]).HasWorldContent);
    }

    public void Dispose() => _root.Delete(true);
}
