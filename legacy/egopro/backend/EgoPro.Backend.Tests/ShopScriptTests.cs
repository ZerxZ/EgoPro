using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ShopScriptTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("egopro-shop-rules-");
    private readonly EraGameContentSnapshot _content = EraGameContentRegistry.GetOrLoadDefault();

    private PlayerCardShopService CreateShop(IReadOnlyList<string>? scripts = null, EraGameContentSnapshot? data = null) =>
        new(Path.Combine(_directory.FullName, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(_content),
            deterministicSeed: 42, initialContent: data ?? _content, initialScripts: scripts);

    [Fact]
    public void ModQuotesApplyToMarketAndCounterWithoutResettingStock()
    {
        var shop = CreateShop();
        var before = shop.ExportSaveDataCopy();
        var script = shop.RulesEngine.ExecuteSource("""
            export function shop_staff_capacity(level: int) { return 7 }
            export function shop_heat_limit() { return 19 }
            export function shop_ask_minimum() { return 14 }
            export function shop_ask_step() { return 3 }
            export function shop_offer_count() { return 1 }
            export function shop_card_price(rarity: string, family: string, attack: int, level: int, variation: int, heat: int, surge: int) {
                return 211
            }
            """, "shop_test.ers");
        Assert.True(script.Success, script.Error);
        var view = shop.GetMarketView();
        Assert.Equal(7, view["max_staff"]);
        Assert.Equal(19, view["heat_limit"]);
        Assert.Equal(3, view["price_step"]);
        Assert.Equal(14, view["price_min"]);
        var products = (Dictionary<string, object?>[])view["supply"]!;
        Assert.Single(products, p => p["kind"]!.Equals("card"));
        Assert.Equal(211, shop.ComputeMarketPrice(before.Shelves[0].CardCode, CardShopRarity.R));
        Assert.True((bool)shop.RepriceShelfItem(0, -50)["success"]!);
        var slot = (Dictionary<string, object?>)((List<object?>)shop.GetMarketView()["shelves"]!)[0]!;
        Assert.Equal(14, slot["ask_price"]);
        Assert.Equal(14, slot["price_down"]);
        Assert.Equal(17, slot["price_up"]);
        Assert.Equal(before.Coins, shop.GetEconomySummary().Coins);
        Assert.Equal(before.Inventory.Count, shop.ExportSaveDataCopy().Inventory.Count);
        Assert.Equal("", shop.RulesEngine.LastError);
    }

    [Fact]
    public void StarterSettingsApplyOnlyToFreshShopsAndExistingSavesSurviveRuleChanges()
    {
        var mod = Path.Combine(_directory.FullName, "override.ers");
        File.WriteAllText(mod, """
            export function shop_initial_coins(free_mode: bool) { return 882 }
            export function shop_initial_reputation(free_mode: bool) { return 44 }
            export function shop_initial_rarities() { return "R,R,SR" }
            export function shop_initial_display_count() { return 1 }
            """);
        var shop = CreateShop([.. EraScriptFileLocator.DiscoverScriptFiles(), mod]);
        var state = shop.ExportSaveDataCopy();
        Assert.Equal(882, state.Coins);
        Assert.Equal(44, state.Reputation);
        Assert.Single(state.Shelves);
        Assert.Equal(2, state.Inventory.Sum(i => i.Quantity));
        Assert.True(shop.TrySpendCoins(10));
        var reloaded = CreateShop().ExportSaveDataCopy();
        Assert.Equal(872, reloaded.Coins);
        Assert.Equal(44, reloaded.Reputation);
        Assert.Single(reloaded.Shelves);
    }

    [Fact]
    public void LowerConstructionLimitsPreservePurchasedBuildingsAndRejectInvalidQuotes()
    {
        var shop = CreateShop();
        shop.ResetForNewGame(5000);
        EraRpgWorldService World() => new(Path.Combine(_directory.FullName, "world.json"), shop,
            new EgoDuelStorytellerService(shop), () => new EraPlayerProfile("住家测试", EraGender.Genderless), seed: 42);
        var world = World();
        string home = world.ResidenceRoomId;
        Assert.True(world.ManageBuilding("apartment", home).Success);
        Assert.True(world.ManageBuilding("upgrade", home).Success);
        int before = shop.GetEconomySummary().Coins;
        var mod = shop.RulesEngine.ExecuteSource("""
            export function housing_first_floor() { return 4 }
            export function housing_units_per_floor() { return 6 }
            export function housing_annex_limit() { return 0 }
            export function housing_level_limit() { return 1 }
            export function property_value(kind: string, level: int, count: int) {
                return kind == "capacity" ? 13 : -1
            }
            """, "housing_test.ers");
        Assert.True(mod.Success, mod.Error);
        var restored = World();
        var view = restored.GetHousingView(home, 1);
        Assert.Equal(2, view["level"]);
        Assert.Equal(4, view["first_floor"]);
        Assert.Equal(3, view["floors"]);
        Assert.Equal(3, restored.ExportSaveDataCopy().Buildings.Count);
        Assert.False((bool)view["can_build"]!);
        Assert.False(restored.ManageBuilding("outlet", home).Success);
        Assert.False(restored.ManageBuilding("finish", home, target: "wood").Success);
        Assert.False(restored.ManageBuilding("upgrade", home).Success);
        Assert.Equal(before, shop.GetEconomySummary().Coins);
    }

    [Fact]
    public void ReloadSeedsOnlyNewPacksAndPreservesSavedTierAcrossSparseCatalogs()
    {
        var shop = CreateShop();
        var original = shop.ExportSaveDataCopy();
        var pack = _content.ShopPacks.First();
        original.PackBoxStock[pack.Id] = 0;
        original.ShopLevel = 3;
        shop.ImportSaveData(original);
        var mod = new EraGameContentSnapshot
        {
            ShopPacks = [pack, pack with { Id = "festival", DefaultQuota = 3, Cost = 1 }],
            ShopTiers = [_content.ShopTiers.First() with { Level = 1 }, _content.ShopTiers.Last() with { Level = 5 }],
            Texts = new Dictionary<string, string> { ["shop.pack.festival.name"] = "Festival" }
        };
        shop.ReloadFromContent(mod);
        Assert.Equal(0, shop.ExportSaveDataCopy().PackBoxStock[pack.Id]);
        Assert.Equal(3, shop.ExportSaveDataCopy().PackBoxStock["festival"]);
        Assert.Equal(1, shop.GetCurrentTier().Level);
        Assert.Equal(5, shop.GetNextTier()?.Level);
        Assert.True((bool)shop.Trade("buy", "pack:festival")["success"]!);
        var stock = (Dictionary<string, object?>[])shop.GetMarketView()["stock"]!;
        Assert.Equal("Festival", Assert.Single(stock, p => p["id"]!.Equals("pack:festival"))["name"]);
        shop.ReloadFromContent(mod);
        Assert.Equal(2, shop.ExportSaveDataCopy().PackBoxStock["festival"]);
        var reloaded = CreateShop(data: new EraGameContentSnapshot());
        Assert.Equal(3, reloaded.ExportSaveDataCopy().ShopLevel);
        reloaded.ReloadFromContent(_content);
        Assert.Equal(3, reloaded.GetCurrentTier().Level);
    }

    [Fact]
    public void EmptyProjectAndInvalidRatesDoNotCreateFreePurchases()
    {
        var shop = CreateShop([], new EraGameContentSnapshot());
        Assert.Empty(shop.ExportSaveDataCopy().Shelves);
        Assert.Empty((Dictionary<string, object?>[])shop.GetMarketView()["supply"]!);
        Assert.False((bool)shop.Trade("buy", "missing")["success"]!);
        Assert.False(shop.TrySpendCoins(-1));
        Assert.Equal(0, shop.GetEconomySummary().Coins);
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
