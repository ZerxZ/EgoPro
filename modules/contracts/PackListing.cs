namespace EgoPro.Domain;

/// <summary>货架保留每款一行。个人库存和陈列共用 PackInventory 的一份冻结规格，售罄后只留商品摘要与销售历史。</summary>
public sealed record PackListing(string Id, string Name, int Cover, int Cost, int Quantity, int Price,
    int Sold, long Revenue, int LastSaleDay);
