using System.Collections.Immutable;

namespace EgoPro.Domain;

public enum RetailAction { Restock, Standard, Premium, Unlist, Sell, Consign }

/// <summary>店内盒装预组独立于个人收藏。毛利只抵扣已售出的进货成本。</summary>
public sealed record RetailStock(ImmutableArray<RetailLine> Lines, long Revenue, long Profit)
{
    public static RetailStock Empty { get; } = new([], 0, 0);

    public RetailLine For(string deckId) =>
        Lines.FirstOrDefault(line => line.DeckId == deckId) ?? new(deckId, 0, 0, 0, 0, null, 0, 0);

    /// <summary>同批补货与销售沿用原价，售罄后才采用新报价。</summary>
    public RetailProduct Offer(RetailProduct product) => For(product.DeckId).Batch ?? product;
}

/// <summary>Price 为 0 表示未挂牌。售罄后仍保留当日成交记录与累计销量。</summary>
public sealed record RetailLine(string DeckId, int Quantity, int Price, int Sold, int LastSaleDay,
    RetailProduct? Batch, long Revenue, long SoldCost)
{
    public int Consigned { get; init; }
    public int ConsignedSold { get; init; }
}
