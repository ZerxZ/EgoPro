using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class PlayerCardShopTests
{
	private static INamedCardRepository CreateOriginalCardPool()
	{
		// 100% 原创测试卡池（90020001+），零第三方版权素材
		var cards = new List<NamedCard>
		{
			new(90020001, 1, 0, 0, (int)(CardType.Monster | CardType.Effect), 4, 0, 0, (int)CardRace.SpellCaster, (int)CardAttribute.Light, 1800, 1200, 0, "星辉见习魔导", "原创卡店测试卡。"),
			new(90020002, 1, 0, 0, (int)(CardType.Monster | CardType.Effect), 7, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 2800, 2200, 0, "星辉圣翼龙", "高攻原创王牌。"),
			new(90020003, 1, 0, 0, (int)(CardType.Monster | CardType.Synchro | CardType.Effect), 8, 0, 0, (int)CardRace.Warrior, (int)CardAttribute.Wind, 3000, 2500, 0, "苍岚星轨剑圣", "额外卡组同调王牌。"),
			new(90020004, 1, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0, 0, "星尘补给阵", "原创速攻魔法。"),
			new(90020005, 1, 0, 0, (int)(CardType.Trap | CardType.Counter), 0, 0, 0, 0, 0, 0, 0, 0, "星幕反击结界", "原创反击陷阱。"),
			new(90020006, 1, 0, 0, (int)(CardType.Monster | CardType.Link | CardType.Effect), 3, 0, 0, (int)CardRace.Cyberse, (int)CardAttribute.Dark, 2400, 0x0007, 0x0007, "星网构筑师", "原创连接怪兽。"),
			new(90020007, 1, 0, 0, (int)(CardType.Monster | CardType.Token), 1, 0, 0, (int)CardRace.Rock, (int)CardAttribute.Earth, 0, 0, 0, "测试衍生物", "Token 应被卡店自动排除。"),
		};
		return new InMemoryNamedCardRepository(cards);
	}

	private static string MakeTempSavePath() =>
		Path.Combine(Path.GetTempPath(), $"egopro_cardshop_test_{Guid.NewGuid():N}", "player_card_shop.json");

	[Fact]
	public void StarterShop_InitializesWithCoinsStarterCardsAndPreListedShelves()
	{
		string savePath = MakeTempSavePath();
		try
		{
			var shop = new PlayerCardShopService(savePath, CreateOriginalCardPool(), deterministicSeed: 42);
			var snap = shop.GetSnapshot();

			Assert.Equal("决斗者星辉卡店", snap["shop_name"]);
			Assert.Equal(420, (int)snap["coins"]!);
			Assert.Equal(1, (int)snap["shop_level"]!);
			Assert.Equal(6, (int)snap["playable_card_pool_count"]!); // Token excluded!
			Assert.False((bool)snap["is_open"]!);

			var shelves = (List<object?>)snap["shelves"]!;
			Assert.Equal(4, shelves.Count);
			int occupiedCount = shelves.Count(s => (bool)((Dictionary<string, object?>)s!)["occupied"]!);
			Assert.Equal(2, occupiedCount); // Pre-listed 2 starter cards!

			var inv = (List<object?>)snap["inventory"]!;
			Assert.NotEmpty(inv);
		}
		finally
		{
			if (Directory.Exists(Path.GetDirectoryName(savePath)!))
				Directory.Delete(Path.GetDirectoryName(savePath)!, recursive: true);
		}
	}

	[Fact]
	public void BuyAndOpenPack_DeductsCoinsAndHonorsGuaranteedMinimumRarity()
	{
		string savePath = MakeTempSavePath();
		try
		{
			var shop = new PlayerCardShopService(savePath, CreateOriginalCardPool(), deterministicSeed: 77);
			// Grant extra coins via a duel reward so we can afford legend_box (520)
			shop.ClaimDuelReward();
			int beforeCoins = (int)shop.GetSnapshot()["coins"]!;
			Assert.True(beforeCoins >= 520);

			var res = shop.BuyAndOpenPack("legend_box");
			Assert.True((bool)res["success"]!);
			var pulled = (List<object?>)res["pulled_cards"]!;
			Assert.Equal(5, pulled.Count);

			// Guaranteed at least 1 UR or SER card!
			bool hasHighRarity = pulled.Any(p =>
			{
				string r = (string)((Dictionary<string, object?>)p!)["rarity"]!;
				return r is "UR" or "SER";
			});
			Assert.True(hasHighRarity);
			Assert.Equal(beforeCoins - 520, (int)shop.GetSnapshot()["coins"]!);
		}
		finally
		{
			if (Directory.Exists(Path.GetDirectoryName(savePath)!))
				Directory.Delete(Path.GetDirectoryName(savePath)!, recursive: true);
		}
	}

	[Fact]
	public void AutoStockRemoveShelfAndCustomerCheckout_CompleteFullSalesLoop()
	{
		string savePath = MakeTempSavePath();
		try
		{
			var shop = new PlayerCardShopService(savePath, CreateOriginalCardPool(), deterministicSeed: 123);

			// Auto-stock remaining 2 empty shelves -> all 4 occupied
			var stockRes = shop.AutoStockEmptyShelves();
			Assert.True((bool)stockRes["success"]!);
			var shelves = (List<object?>)shop.GetSnapshot()["shelves"]!;
			Assert.Equal(4, shelves.Count(s => (bool)((Dictionary<string, object?>)s!)["occupied"]!));

			// Remove slot 3 back to inventory
			var rmRes = shop.RemoveShelfItem(3);
			Assert.True((bool)rmRes["success"]!);
			Assert.Equal(3, ((List<object?>)shop.GetSnapshot()["shelves"]!).Count(s => (bool)((Dictionary<string, object?>)s!)["occupied"]!));

			// Open shop -> spawns initial customer immediately!
			var openRes = shop.SetOpen(true);
			Assert.True((bool)openRes["success"]!);
			Assert.True(shop.IsOpen);

			var custs = (List<object?>)shop.GetSnapshot()["customers"]!;
			Assert.NotEmpty(custs);
			var firstCust = (Dictionary<string, object?>)custs[0]!;
			string custId = (string)firstCust["customer_id"]!;
			int offerPrice = (int)firstCust["offer_price"]!;
			int coinsBeforeSale = (int)shop.GetSnapshot()["coins"]!;

			// Accept sale -> earns coins, increases sales count & reputation, frees shelf!
			var saleRes = shop.ServeCustomer(custId, "accept");
			Assert.True((bool)saleRes["success"]!);
			var afterSnap = shop.GetSnapshot();
			Assert.Equal(coinsBeforeSale + offerPrice, (int)afterSnap["coins"]!);
			Assert.Equal(1, (int)afterSnap["total_sales"]!);
			Assert.Equal(2, ((List<object?>)afterSnap["shelves"]!).Count(s => (bool)((Dictionary<string, object?>)s!)["occupied"]!));
		}
		finally
		{
			if (Directory.Exists(Path.GetDirectoryName(savePath)!))
				Directory.Delete(Path.GetDirectoryName(savePath)!, recursive: true);
		}
	}

	[Fact]
	public void DuelPromotionAndTierUpgrade_PersistsCleanlyAcrossReload()
	{
		string savePath = MakeTempSavePath();
		try
		{
			var pool = CreateOriginalCardPool();
			var shop = new PlayerCardShopService(savePath, pool, deterministicSeed: 999);
			Assert.True((bool)shop.RenameShop("星海精品卡屋")["success"]!);
			Assert.True((bool)shop.SetOpen(true)["success"]!);

			// Launch duel-to-close on first customer, then claim duel victory reward
			var firstCust = (Dictionary<string, object?>)((List<object?>)shop.GetSnapshot()["customers"]!)[0]!;
			string custId = (string)firstCust["customer_id"]!;
			var duelStart = shop.ServeCustomer(custId, "duel");
			Assert.True((bool)duelStart["launch_duel"]!);

			var reward = shop.ClaimDuelReward(custId);
			Assert.True((bool)reward["success"]!);
			Assert.Equal(1, (int)shop.GetSnapshot()["total_sales"]!);

			// Earn enough coins + reputation for Lv.2 upgrade (600 coins, 35 rep)
			shop.ClaimDuelReward();
			var upRes = shop.UpgradeShopTier();
			Assert.True((bool)upRes["success"]!);
			Assert.Equal(2, (int)shop.GetSnapshot()["shop_level"]!);
			Assert.Equal(6, (int)shop.GetSnapshot()["shelf_capacity"]!);

			// Reload from disk and verify full persistence!
			var reloaded = new PlayerCardShopService(savePath, pool, deterministicSeed: 999);
			var snap = reloaded.GetSnapshot();
			Assert.Equal("星海精品卡屋", snap["shop_name"]);
			Assert.Equal(2, (int)snap["shop_level"]!);
			Assert.Equal(6, (int)snap["shelf_capacity"]!);
			Assert.Equal(1, (int)snap["total_sales"]!);
		}
		finally
		{
			if (Directory.Exists(Path.GetDirectoryName(savePath)!))
				Directory.Delete(Path.GetDirectoryName(savePath)!, recursive: true);
		}
	}

	[Fact]
	public void FacilityBlueprintsBatchPacksRepriceAndRecycle_WorkEndToEndAndPersist()
	{
		string savePath = MakeTempSavePath();
		try
		{
			var pool = CreateOriginalCardPool();
			var shop = new PlayerCardShopService(savePath, pool, deterministicSeed: 314);
			shop.GrantStorytellerReward(2200, 80, 0, CardShopRarity.SR, "旗舰装修启动资金");
			Assert.True((bool)shop.UpgradeShopTier()["success"]!); // Lv.1 -> Lv.2 unlocks auto_logistics

			// Upgrade auto_logistics -> reduces pack cost by 7%
			var facRes = shop.UpgradeFacility("auto_logistics");
			Assert.True((bool)facRes["success"]!);

			// Batch open 5 starter packs (25 cards) -> generates surplus N/R duplicates
			var batchRes = shop.BuyAndOpenPackBatch("starter_pack", 5);
			Assert.True((bool)batchRes["success"]!);
			var pulled = (List<object?>)batchRes["pulled_cards"]!;
			Assert.Equal(25, pulled.Count);

			// Reprice shelf 0 directly
			var repRes = shop.RepriceShelfItem(0, 145);
			Assert.True((bool)repRes["success"]!);
			var shelf0 = (Dictionary<string, object?>)((List<object?>)shop.GetSnapshot()["shelves"]!)[0]!;
			Assert.Equal(145, (int)shelf0["ask_price"]!);

			// Recycle surplus N/R duplicates (>1 per stack) into DP coins
			int beforeRecycleCoins = (int)shop.GetSnapshot()["coins"]!;
			var recRes = shop.RecycleSurplusCommonCards(keepPerStack: 1);
			Assert.True((bool)recRes["success"]!);
			Assert.True((int)shop.GetSnapshot()["coins"]! > beforeRecycleCoins);

			// Reload and verify facility level persisted
			var reloaded = new PlayerCardShopService(savePath, pool, deterministicSeed: 314);
			var facilities = (List<object?>)reloaded.GetSnapshot()["facilities"]!;
			var logistics = facilities.Cast<Dictionary<string, object?>>().First(f => (string)f["id"]! == "auto_logistics");
			Assert.Equal(1, (int)logistics["level"]!);
		}
		finally
		{
			if (Directory.Exists(Path.GetDirectoryName(savePath)!))
				Directory.Delete(Path.GetDirectoryName(savePath)!, recursive: true);
		}
	}
}
