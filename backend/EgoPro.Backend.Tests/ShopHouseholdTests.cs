using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ShopHouseholdTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-market-day-");
    private readonly EraGameContentSnapshot _content = EraGameContentRegistry.GetOrLoadDefault();

    private PlayerCardShopService OpenShop() =>
        new(Path.Combine(_root.FullName, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(_content), deterministicSeed: 42);

    private EraRpgWorldService OpenWorld(PlayerCardShopService shop) =>
        new(Path.Combine(_root.FullName, "world.json"), shop, new EgoDuelStorytellerService(shop),
            () => new EraPlayerProfile("住家店主", EraGender.Genderless), seed: 42);

    private static Dictionary<string, object?>[] Products(PlayerCardShopService shop, string source = "supply") =>
        (Dictionary<string, object?>[])shop.GetMarketView()[source]!;

    [Fact]
    public void MidnightRestocksAndSettlesRentAndRetailOncePerDayEvenAcrossSaves()
    {
        var shop = OpenShop();
        shop.ResetForNewGame(9000);
        var world = OpenWorld(shop);
        string home = world.ResidenceRoomId;
        string npc = world.GetExplorationSnapshot().PresentNpcs.First(n => !n.IsCardSpirit).Id;
        Assert.True(world.ManageBuilding("move_in", home, 0, npc).Success);
        Assert.True(world.ManageBuilding("outlet", home).Success);
        string outlet = world.ExportSaveDataCopy().Buildings.Last().Id;
        Assert.True((bool)shop.Trade("buy", "pack:starter_pack")["success"]!);
        var dayOne = shop.ExportSaveDataCopy();
        dayOne.TodayRevenue = 500;
        shop.ImportSaveData(dayOne);
        int rent = (int)world.GetHousingView(home, 0)["income"]!;
        int retail = (int)world.GetHousingView(outlet, 0)["income"]!;
        Assert.True(retail > 0 && rent > 0);
        var host = (IEraWorldScriptHost)world;
        host.AdvanceTime(1440 - world.ExportSaveDataCopy().MinuteOfDay);
        var dayTwo = shop.ExportSaveDataCopy();
        Assert.Equal(dayOne.Coins + rent + retail, dayTwo.Coins);
        Assert.Equal(dayOne.MarketDaySeed + 1, dayTwo.MarketDaySeed);
        Assert.Equal(0, dayTwo.TodayRevenue);
        Assert.Equal(dayTwo.PackRestockQuota["starter_pack"], dayTwo.PackBoxStock["starter_pack"]);
        Assert.Equal(1, dayTwo.SealedStock["pack:starter_pack"]);

        shop = OpenShop();
        world = OpenWorld(shop);
        Assert.Equal(2, world.ExportSaveDataCopy().Day);
        Assert.Equal(rent + retail, world.GetHousingView(home, 0)["yesterday"]);
        Assert.Equal(dayTwo.Coins, shop.GetEconomySummary().Coins);
        ((IEraWorldScriptHost)world).AdvanceTime(2 * 1440 + 1);
        Assert.Equal(4, world.ExportSaveDataCopy().Day);
        Assert.Equal(1, world.ExportSaveDataCopy().MinuteOfDay);
        Assert.Equal(dayTwo.Coins + rent * 2, shop.GetEconomySummary().Coins);
        Assert.Equal(dayTwo.MarketDaySeed + 2, shop.ExportSaveDataCopy().MarketDaySeed);
        ((IEraWorldScriptHost)world).AdvanceNextMorning(1, 50, 0);
        Assert.Equal(5, OpenWorld(OpenShop()).ExportSaveDataCopy().Day);
        Assert.Equal(dayTwo.Coins + rent * 3, OpenShop().GetEconomySummary().Coins);
    }

    [Fact]
    public void TenantKeepsLeaseDuringDelegationAndReturnsHomeAfterShift()
    {
        var shop = OpenShop();
        var world = OpenWorld(shop);
        string home = world.ResidenceRoomId;
        string npc = world.GetExplorationSnapshot().PresentNpcs.First(n => !n.IsCardSpirit).Id;
        Assert.True(world.ManageBuilding("move_in", home, 0, npc).Success);
        Assert.True(world.ToggleShopStaffTyped(npc).Success);
        Assert.True(world.ManageBuilding("move_in", home, 1, npc).Success);
        Assert.Equal(world.GetHousingView(home, 0)["shop"], world.ExportSaveDataCopy().Npcs.Single(n => n.Id == npc).CurrentRoomId);
        Assert.True((bool)shop.Trade("delegate", "")["success"]!);
        Assert.True((bool)shop.SetOpen(true)["success"]!);
        shop = OpenShop();
        world = OpenWorld(shop);
        Assert.True(shop.RulesEngine.ExecuteSource("export function shop_staff_minimum_percent() { return 1 }", "delegation_test.ers").Success);
        Assert.True(shop.TickWorld(120));
        Assert.Equal(1, shop.ExportSaveDataCopy().StaffSales);
        Assert.True(world.ToggleShopStaffTyped(npc).Success);
        var after = OpenShop().ExportSaveDataCopy();
        Assert.Empty(after.AssignedStaff);
        Assert.False(after.Delegated);
        var saved = OpenWorld(shop).ExportSaveDataCopy();
        Assert.Equal(home, saved.Npcs.Single(n => n.Id == npc).CurrentRoomId);
        Assert.Equal(npc, Assert.Single(saved.Buildings.Single(b => b.Id == home).Residents).Value);
        Assert.Equal(npc, saved.Buildings.Single(b => b.Id == home).Residents[1]);
    }

    [Fact]
    public void DeclinedGiftLeavesSealedAndSingleCardStockUntouched()
    {
        var shop = OpenShop();
        var world = OpenWorld(shop);
        string npc = world.GetExplorationSnapshot().PresentNpcs.First(n => !n.IsCardSpirit).Id;
        Assert.True(shop.RulesEngine.ExecuteSource("export function calc_trade_gift(kind: string, market: int) { return -1 }", "invalid_gift.ers").Success);
        string cardId = (string)Products(shop).First(p => p["kind"]!.Equals("card"))["id"]!;
        foreach (var id in new[] { "pack:starter_pack", cardId })
        {
            Assert.True((bool)shop.Trade("buy", id)["success"]!);
            int owned = (int)Products(shop, "stock").Single(p => p["id"]!.Equals(id))["stock"]!;
            Assert.Equal(owned, Products(shop).Single(p => p["id"]!.Equals(id))["stock"]);
            Assert.False(world.GiveShopItem(npc, id).Success);
            Assert.Equal(owned, Products(shop, "stock").Single(p => p["id"]!.Equals(id))["stock"]);
            Assert.Equal(owned, Products(OpenShop(), "stock").Single(p => p["id"]!.Equals(id))["stock"]);
        }
    }

    [Fact]
    public void BatchQuoteMatchesAffordableCountPurchaseLimitAndActualCharge()
    {
        var shop = OpenShop();
        shop.ResetForNewGame(9000);
        Assert.True(shop.RulesEngine.ExecuteSource("""
            export function shop_purchase_batch_size() { return 6 }
            export function shop_purchase_batch_limit() { return 3 }
            """, "batch_test.ers").Success);
        Dictionary<string, object?> Quote() => ((List<object?>)shop.GetSnapshot()["packs"]!)
            .Cast<Dictionary<string, object?>>().Single(p => p["id"]!.Equals("starter_pack"));
        int unit = (int)Quote()["cost"]!;
        Assert.Equal(3, Quote()["batch_count"]);
        shop.ResetForNewGame(unit * 2 + 1);
        var before = shop.ExportSaveDataCopy();
        Assert.False((bool)shop.BuyAndOpenPackBatch("starter_pack", 0)["success"]!);
        Assert.Equal(before.Coins, shop.GetEconomySummary().Coins);
        var quote = Quote();
        Assert.Equal(2, quote["batch_count"]);
        Assert.Equal(unit * 2, quote["batch_cost"]);
        var result = shop.BuyAndOpenPackBatch("starter_pack", (int)quote["batch_count"]!);
        Assert.True((bool)result["success"]!);
        Assert.Equal(2, result["packs_opened_now"]);
        Assert.Equal(1, shop.GetEconomySummary().Coins);
        Assert.False((bool)Quote()["can_open"]!);
        Assert.Equal(0, Quote()["batch_count"]);
        Assert.Equal(1, OpenShop().GetEconomySummary().Coins);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
