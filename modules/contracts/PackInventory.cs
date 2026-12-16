using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>个人密封品与散卡。借组、开局配方和外部卡库均不计入持有量。</summary>
public sealed record PackInventory(int Sealed, int Opened, ImmutableArray<StockCard> Cards, PackReceipt? Last)
{
    public static PackInventory Empty { get; } = new(0, 0, [], null);
    public PackSpecification? Specification { get; init; }
    public ImmutableArray<PackEdition> Editions { get; init; } = [];
}

public sealed record Supplement(string Id, PackInventory Inventory);

/// <summary>相同包大小与卡池只记累计拆封数，最新一笔所用的规格放在末尾。</summary>
public sealed record PackEdition(PackSpecification Specification, int Opened);

/// <summary>密封库存按批次冻结。只存卡号和数值，不持有内容包里的可变数组。</summary>
public sealed record PackSpecification(string Id, string Name, int Cover, int Price, int Size,
    ImmutableArray<int> Common, ImmutableArray<int> Rare, ImmutableArray<int> Super, ImmutableArray<int> Ultra,
    int RareRate, int SuperRate, int UltraRate)
{
    public static PackSpecification Capture(Booster pack) => new(pack.Id, pack.Name, pack.Cover, pack.Price, pack.Size,
        [.. pack.Common], [.. pack.Rare], [.. pack.Super], [.. pack.Ultra], pack.RareRate, pack.SuperRate, pack.UltraRate);

    public Booster Product() => new(Id, Name, Cover, Price, Size, [.. Common], [.. Rare], [.. Super], [.. Ultra],
        RareRate, SuperRate, UltraRate);
}

public sealed record StockCard(int Code, string Rarity, int Quantity);

/// <summary>只保留最近一次实际拆封。Paid 为当次拆封支付额，从库存拆封时为零。</summary>
public sealed record PackReceipt(string Id, string PackId, string PackName, int Paid, int Balance,
    ImmutableArray<PackPull> Pulls)
{
    public int Size { get; init; }
    public int Cover { get; init; }
    public int UnitPrice { get; init; }
}

public sealed record PackPull(int Code, string Name, string Rarity, int Before);
