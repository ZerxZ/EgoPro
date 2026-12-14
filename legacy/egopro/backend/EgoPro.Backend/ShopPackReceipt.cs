using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

/// <summary>最近一笔拆包的只读凭据。数组顺序就是包序和包内揭晓顺序，卡图不进入存档。</summary>
public sealed record ShopPackReceipt(
	string Id, string Source, string PackId, string PackName, int PackCount,
	int CardsPerPack, int Paid, int Balance, ShopPackPull[] Cards)
{
	internal bool IsValid() =>
		Guid.TryParseExact(Id, "N", out _) && Source is "purchase" or "stock" or "reward" &&
		!string.IsNullOrWhiteSpace(PackId) && !string.IsNullOrWhiteSpace(PackName) &&
		PackCount is >= 1 and <= 100 && CardsPerPack is >= 1 and <= 100 &&
		Paid >= 0 && Balance >= 0 && Cards is not null && Cards.Length == PackCount * CardsPerPack &&
		Cards.All(c => c is { Code: > 0, Name: not null, Before: >= 0, MarketPrice: >= 0 } && Enum.IsDefined(c.Rarity));
}

public sealed record ShopPackPull(int Code, string Name, CardShopRarity Rarity, int Before, int MarketPrice);

// 隔离可选记录损坏，避免一个未知稀有度导致整份店铺数据被重置。
internal sealed class ShopPackReceiptConverter : JsonConverter<ShopPackReceipt>
{
	public override ShopPackReceipt? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		using var doc = JsonDocument.ParseValue(ref reader);
		try
		{
			var value = doc.RootElement.Deserialize<ShopPackReceipt>(options);
			return value?.IsValid() == true ? value : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public override void Write(Utf8JsonWriter writer, ShopPackReceipt value, JsonSerializerOptions options) =>
		JsonSerializer.Serialize(writer, value, options);
}
