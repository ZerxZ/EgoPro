using System.Text.Json;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Tests;

public sealed class PackReceiptTests : IDisposable
{
	private readonly string _directory = Path.Combine(Path.GetTempPath(), $"pack_receipt_{Guid.NewGuid():N}");
	private string FileName => Path.Combine(_directory, "shop.json");
	private const string ProductId = "pack:starter_pack";
	private const string PackId = "starter_pack";
	private const int Code = 90027001;
	private readonly PlayerCardShopService _shop;

	private static INamedCardRepository Pool() => new InMemoryNamedCardRepository(
		[new NamedCard(Code, 1, 0, 0, (int)CardType.Spell, 0, 0, 0, 0, 0, 0, 0, 0, "归航信标", "卡片详情。")]);

	public PackReceiptTests()
	{
		_shop = new(FileName, Pool(), deterministicSeed: 22);
		_shop.ResetForNewGame(10_000);
	}

	public void Dispose()
	{
		if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
	}

	private string Quote(int count = 1) =>
		Assert.IsType<string>(_shop.QuotePackPurchase(ProductId, count)["token"]);

	[Fact]
	public void TenPacks_ConfirmedOnce_PersistsExactOrder_AndReplayOnlyReads()
	{
		var before = _shop.ExportSaveDataCopy();
		int start = before.Inventory.Sum(i => i.Quantity);
		int resonances = 0;
		_shop.CardPulledResonanceResolver = (_, _) => { resonances++; return "信标"; };
		string token = Quote(10);
		Assert.Equal(before.Coins, _shop.ExportSaveDataCopy().Coins);
		var result = _shop.ConfirmPackPurchase(token);
		Assert.True((bool)result["success"]!);
		Assert.False((bool)_shop.ConfirmPackPurchase(token)["success"]!);
		var after = _shop.ExportSaveDataCopy();
		var receipt = Assert.IsType<ShopPackReceipt>(after.LastPackReceipt);
		Assert.Equal(receipt.Id, result["receipt_id"]);
		Assert.Equal(800, receipt.Paid);
		Assert.Equal(9200, after.Coins);
		Assert.Equal(0, after.PackBoxStock[PackId]);
		Assert.Equal(50 + start, after.Inventory.Sum(i => i.Quantity));
		Assert.Equal(10, after.PacksOpened);
		Assert.Equal(50, receipt.Cards.Length);
		var pulled = (List<object?>)result["pulled_cards"]!;
		for (int i = 0; i < receipt.Cards.Length; i++)
		{
			var line = receipt.Cards[i];
			Assert.Equal(i + start, line.Before);
			Assert.Equal(line.Rarity.ToString(), ((Dictionary<string, object?>)pulled[i]!)["rarity"]);
			if ((i + 1) % 5 == 0) Assert.True(line.Rarity >= CardShopRarity.R);
		}

		byte[] saved = File.ReadAllBytes(FileName);
		var replay = _shop.GetPackReceipt(receipt.Id);
		var rows = (Dictionary<string, object?>[])replay["cards"]!;
		var groups = (Dictionary<string, object?>[])replay["groups"]!;
		Assert.Equal(50, groups.Sum(group => (int)group["quantity"]!));
		Assert.All(groups, group =>
		{
			var first = rows[(int)group["first"]!];
			var sameRarity = after.Inventory.Single(i => i.Rarity.ToString() == (string)first["rarity"]!);
			Assert.Equal(sameRarity.Quantity, group["current"]);
		});
		Assert.Equal(10, rows[^1]["pack"]);
		Assert.Equal(5, rows[^1]["slot"]);
		Assert.Equal("卡片详情。", _shop.InspectPackCard(receipt.Id, 0)["description"]);
		Assert.Empty(_shop.InspectPackCard("other", 0));
		Assert.Empty(_shop.InspectPackCard(receipt.Id, -1));
		Assert.Empty(_shop.InspectPackCard(receipt.Id, 50));
		var original = JsonSerializer.Serialize(replay);
		rows[0]["name"] = "外部改动";
		receipt.Cards[0] = receipt.Cards[0] with { Code = 90027002 };
		Assert.Equal(original, JsonSerializer.Serialize(_shop.GetPackReceipt()));
		Assert.Equal(50, resonances);
		var reopened = new PlayerCardShopService(FileName, Pool());
		Assert.Equal(original, JsonSerializer.Serialize(reopened.GetPackReceipt()));
		Assert.Equal(saved, File.ReadAllBytes(FileName));
	}

	[Fact]
	public void Quote_FailsClosed_OnCancellationShortageAndSlotChange()
	{
		string token = Quote();
		_shop.CancelPackPurchase(token);
		Assert.False((bool)_shop.ConfirmPackPurchase(token)["success"]!);
		Assert.False((bool)_shop.QuotePackPurchase(ProductId, 11)["success"]!);
		Assert.False((bool)_shop.QuotePackPurchase("pack:legend_box", 10)["success"]!);
		token = Quote(10);
		_shop.Trade("buy", ProductId);
		Assert.False((bool)_shop.ConfirmPackPurchase(token)["success"]!);
		Assert.Equal(9920, _shop.ExportSaveDataCopy().Coins);
		token = Quote();
		_shop.ResetForNewGame(100);
		Assert.False((bool)_shop.ConfirmPackPurchase(token)["success"]!);
		Assert.False((bool)_shop.QuotePackPurchase(ProductId, 10)["success"]!);
		Assert.Empty(_shop.GetPackReceipt());
		Assert.Equal(100, _shop.ExportSaveDataCopy().Coins);
	}

	[Fact]
	public void SealedAndRewardPacks_KeepTheirSource_SlotRestoresReceiptWithoutRegrant()
	{
		_shop.Trade("buy", ProductId);
		var result = _shop.Trade("open", ProductId);
		var slot = _shop.ExportSaveDataCopy();
		Assert.Equal("stock", _shop.GetPackReceipt()["source"]);
		Assert.Equal(0, _shop.GetPackReceipt()["paid"]);
		Assert.Equal(9920, slot.Coins);
		_shop.GrantProgressionReward(80, PackId, 2, Code);
		Assert.Equal("reward", _shop.GetPackReceipt()["source"]);
		Assert.Equal(10, _shop.ExportSaveDataCopy().LastPackReceipt!.Cards.Length);
		Assert.Empty(_shop.GetPackReceipt((string)result["receipt_id"]!));
		_shop.ImportSaveData(slot);
		Assert.Equal(result["receipt_id"], _shop.GetPackReceipt()["id"]);
		Assert.Equal(slot.Inventory.Sum(i => i.Quantity), _shop.ExportSaveDataCopy().Inventory.Sum(i => i.Quantity));
		slot.LastPackReceipt = null;
		_shop.ImportSaveData(slot);
		Assert.Empty(_shop.GetPackReceipt());
		Assert.Equal(slot.Coins, _shop.ExportSaveDataCopy().Coins);
	}

	[Fact]
	public void InvalidReceipt_DoesNotResetShopOrGrantCards()
	{
		_shop.BuyAndOpenPack(PackId);
		var slot = _shop.ExportSaveDataCopy();
		slot.LastPackReceipt = slot.LastPackReceipt! with { Cards = [] };
		_shop.ImportSaveData(slot);
		Assert.Empty(_shop.GetPackReceipt());
		Assert.Equal(9920, _shop.ExportSaveDataCopy().Coins);
		Assert.Equal(1, _shop.ExportSaveDataCopy().PacksOpened);
	}

	[Fact]
	public void FailedCommit_PreservesBalanceStockAndPreviousReceipt_SkipsResonance()
	{
		_shop.BuyAndOpenPack(PackId);
		var before = JsonSerializer.Serialize(_shop.ExportSaveDataCopy());
		int calls = 0;
		_shop.CardPulledResonanceResolver = (_, _) => { calls++; return null; };
		File.Move(FileName, Path.Combine(_directory, "backup.json"));
		Directory.CreateDirectory(FileName);
		Assert.False((bool)_shop.ConfirmPackPurchase(Quote())["success"]!);
		Assert.Equal(before, JsonSerializer.Serialize(_shop.ExportSaveDataCopy()));
		Assert.Equal(0, calls);
		Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
	}
}
