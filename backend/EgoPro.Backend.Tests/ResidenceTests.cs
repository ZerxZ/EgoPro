using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ResidenceTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "egopro_housing_" + Guid.NewGuid().ToString("N"));
    private readonly PlayerCardShopService _shop;
    private readonly EraRpgWorldService _world;

    public ResidenceTests()
    {
        Directory.CreateDirectory(_path);
        var content = EraGameContentRegistry.GetOrLoadDefault();
        _shop = new(Path.Combine(_path, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(content), deterministicSeed: 42);
        _shop.ResetForNewGame(50000);
        _world = LoadWorld();
    }

    private EraRpgWorldService LoadWorld() => new(Path.Combine(_path, "world.json"), _shop,
        new EgoDuelStorytellerService(_shop), () => new EraPlayerProfile("住家测试", EraGender.Genderless), seed: 42);

    [Fact]
    public void UpgradeTo512_RehouseAndEvict_OnlyOneLeaseAndOneRentPayment()
    {
        string home = _world.ResidenceRoomId;
        Assert.Equal("home_bedroom", home);
        Assert.Equal(8, _world.GetHousingView(home, 0)["capacity"]);
        var npc = _world.GetExplorationSnapshot().PresentNpcs.First(n => !n.IsCardSpirit);
        Assert.False(_world.ManageBuilding("move_in", home, 8, npc.Id).Success);
        Assert.True(_world.ManageBuilding("move_in", home, 0, npc.Id).Success);
        Assert.False(_world.ManageBuilding("move_in", home, 0, npc.Id).Success);
        for (int i = 1; i < 5; i++) Assert.True(_world.ManageBuilding("upgrade", home).Success);
        Assert.Equal(512, _world.GetHousingView(home, 63)["capacity"]);
        Assert.False(_world.ManageBuilding("upgrade", home).Success);
        Assert.True(_world.ManageBuilding("move_in", home, 511, npc.Id).Success);
        var reloaded = LoadWorld();
        reloaded.ReloadOpenWorldFromContent(EraGameContentRegistry.GetOrLoadDefault());
        Assert.Equal(1, reloaded.GetHousingView(home, 63)["used"]);
        int before = _shop.GetEconomySummary().Coins;
        int rent = (int)reloaded.GetHousingView(home, 0)["income"]!;
        ((IEraWorldScriptHost)reloaded).AdvanceNextMorning(1, 50, 0);
        Assert.Equal(before + rent, _shop.GetEconomySummary().Coins);
        var resident = reloaded.GetExplorationSnapshot().AllRosterNpcs!.Single(n => n.Id == npc.Id);
        Assert.Equal(home, resident.RoomId);
        Assert.Contains("6509", resident.RoomName);
        Assert.False(reloaded.ManageBuilding("move_out", home, 511, "wrong").Success);
        Assert.True(reloaded.ManageBuilding("move_out", home, 511, npc.Id).Success);
        Assert.Equal(0, reloaded.GetHousingView(home, 0)["income"]);
    }

    [Fact]
    public void DecorAndBuildings_ArePersistedAndNavigable_WithoutLeakingAcrossSlots()
    {
        var original = _world.ExportSaveDataCopy();
        string home = _world.ResidenceRoomId;
        Assert.True(_world.ManageBuilding("finish", home, target: "wood").Success);
        int charged = _shop.GetEconomySummary().Coins;
        Assert.True(_world.ManageBuilding("finish", home).Success);
        Assert.True(_world.ManageBuilding("finish", home, target: "wood").Success);
        Assert.Equal(charged, _shop.GetEconomySummary().Coins);
        Assert.True(_world.ManageBuilding("apartment", home).Success);
        Assert.True(_world.ManageBuilding("outlet", home).Success);
        var buildings = _world.ExportSaveDataCopy().Buildings;
        Assert.Equal(4, buildings.Count);
        string branch = buildings.Last().Id;
        Assert.True(_world.MoveToRoomTyped(branch).Success);
        var restored = LoadWorld();
        Assert.Equal(branch, restored.GetExplorationSnapshot().RoomId);
        Assert.True(restored.Rooms.Single(r => r.Id == branch).HasCardShopCounter);
        Assert.Contains(branch, restored.GetExplorationSnapshot().MinimapCells.Single(c => c.RoomId == "home_shop_floor").ConnectedRoomIds!);
        Assert.Equal("dist_workshop", restored.PropertyArt(home));
        restored.ImportSaveData(original);
        Assert.DoesNotContain(restored.Rooms, room => room.Id == branch);
        Assert.False(restored.MoveToRoomTyped(branch).Success);
        Assert.NotEqual("dist_workshop", restored.PropertyArt(home));
    }

    [Fact]
    public void InsufficientFundsAndInvalidInput_DoNotChangeWorld()
    {
        string home = _world.ResidenceRoomId;
        _shop.ResetForNewGame(1);
        Assert.False(_world.ManageBuilding("finish", home, target: "missing").Success);
        Assert.False(_world.ManageBuilding("finish", home, target: "wood").Success);
        Assert.False(_world.ManageBuilding("move_in", home, 0, "missing").Success);
        Assert.False(_world.ManageBuilding("upgrade", home).Success);
        Assert.False(_world.ManageBuilding("outlet", home).Success);
        Assert.Equal(1, _shop.GetEconomySummary().Coins);
        Assert.Equal(2, _world.ExportSaveDataCopy().Buildings.Count);
    }

    [Fact]
    public void PublicVenues_AreExtensibleVisitDestinationsAndPayOncePerMorning()
    {
        Assert.True(_shop.RulesEngine.TryInvokeInt("public_venue_value", out int price, "venue_cafe", "build", 1, 0));
        Assert.Equal(280, price);
        var content = EraGameContentRegistry.GetOrLoadDefault();
        var mod = new EraUiEntryDef("test_hall", "public_venue", "交流中心", "创作交流", "dist_workshop", "plaza", 90);
        var extended = new EraGameContentSnapshot
        {
            Cities = content.Cities, Districts = content.Districts, Rooms = content.Rooms, Characters = content.Characters,
            UiEntries = [.. content.UiEntries, mod]
        };
        _world.ReloadOpenWorldFromContent(extended);
        string home = _world.ResidenceRoomId;
        foreach (string key in new[] { "venue_cafe", "venue_market", "venue_expo", "venue_arcade", "venue_restaurant", mod.Id })
        {
            Assert.True(_world.ManageBuilding("venue", home, target: key).Success);
            int balance = _shop.GetEconomySummary().Coins;
            Assert.False(_world.ManageBuilding("venue", home, target: key).Success);
            Assert.Equal(balance, _shop.GetEconomySummary().Coins);
        }
        var venues = _world.ExportSaveDataCopy().Buildings.Where(b => b.Venue != "").ToArray();
        Assert.Equal(6, venues.Length);
        string room = venues.Last().Id;
        Assert.Equal("dist_workshop", _world.PropertyArt(room));
        Assert.Equal(0, _world.GetHousingView(room, 0)["capacity"]);
        Assert.True(_world.MoveToRoomTyped(room).Success);
        var reloaded = LoadWorld();
        reloaded.ReloadOpenWorldFromContent(extended);
        Assert.Contains("交流中心", reloaded.Rooms.Single(r => r.Id == room).Name);
        Assert.Contains(room, reloaded.GetExplorationSnapshot().MinimapCells.Single(c => c.RoomId == "home_shop_floor").ConnectedRoomIds!);
        int start = _shop.GetEconomySummary().Coins;
        ((IEraWorldScriptHost)reloaded).AdvanceNextMorning(1, 50, 0);
        int income = (int)reloaded.GetHousingView(home, 0)["yesterday"]!;
        Assert.True(income >= 6 * 18);
        Assert.Equal(start + income, _shop.GetEconomySummary().Coins);
        reloaded.ReloadOpenWorldFromContent(content);
        Assert.Equal(0, reloaded.GetHousingView(room, 0)["income"]);
        reloaded.ReloadOpenWorldFromContent(extended);
        Assert.Equal("dist_workshop", reloaded.PropertyArt(room));
    }

    public void Dispose() => Directory.Delete(_path, recursive: true);
}
