using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>个人密封品与散卡。借组、开局配方和外部卡库均不计入持有量。</summary>
public sealed record PackInventory(int Sealed, int Opened, ImmutableArray<StockCard> Cards, PackReceipt? Last)
{
    public static PackInventory Empty { get; } = new(0, 0, [], null);
}

public sealed record StockCard(int Code, string Rarity, int Quantity);

/// <summary>只保留最近一次实际拆封。Paid 为当次拆封支付额，从库存拆封时为零。</summary>
public sealed record PackReceipt(string Id, string PackId, string PackName, int Paid, int Balance,
    ImmutableArray<PackPull> Pulls);

public sealed record PackPull(int Code, string Name, string Rarity, int Before);
