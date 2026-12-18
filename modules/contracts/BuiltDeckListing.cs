namespace EgoPro.Domain;

/// <summary>首次装盒时固定卡表、封面和两档售价。售出的货不再入库，清空货架后仍保留成交记录。</summary>
public sealed record BuiltDeckListing(string Id, StoryDeck Recipe, int Cover, int Quantity,
    int Standard, int Premium, int Price, int Sold, int LastSaleDay, long Revenue);
