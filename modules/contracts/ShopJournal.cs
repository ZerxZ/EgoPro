using System.Collections.Immutable;

namespace EgoPro.Domain;

public enum ShopOutcome { Manual, Auto, Empty, Budget, Served, Limit, Browsing }

public enum Merchandise { Single, Pack, Box, Built }

public enum RefillStatus { None, Done, Budget, Unavailable, Missing, Draft, Filled, Canceled }

/// <summary>当日是否营业另看 Open。Daily 表示换日后继续营业。采购上限每日重算。</summary>
public sealed record ShopAutomation(bool Daily = false, bool Restock = false, bool Pack = true,
    bool Box = true, bool Single = false, bool Built = false, int Budget = 500, int Reserve = 0)
{
    public bool Includes(Merchandise kind) => Restock && kind switch
    {
        Merchandise.Pack => Pack,
        Merchandise.Box => Box,
        Merchandise.Single => Single,
        Merchandise.Built => Built,
        _ => false
    };

    public bool Valid() => Budget is >= 0 and <= 999999 && Reserve is >= 0 and <= 999999 &&
        (!Restock || Pack || Box || Single || Built);
}

public sealed record ShopEntry(int Minute, string Buyer, ShopOutcome Outcome, int Code = 0, int Price = 0)
{
    public Merchandise Kind { get; init; }
    public string Product { get; init; } = "";
    public int Target { get; init; }
    public bool Premium { get; init; }
    public DisplayTier Tier { get; init; }
    public int Slot { get; init; }
    public RefillStatus Refill { get; init; }
    public int Cost { get; init; }
    public string Clerk { get; init; } = "";
    public bool Remote { get; init; }
}

/// <summary>具名顾客的收藏。按人物与卡号累计，不保留长期逐笔流水。</summary>
public sealed record CustomerCard(string Buyer, int Code, int Count);

/// <summary>店主今天记下的询价。只记本人和卡号，不锁货、不承诺成交。</summary>
public sealed record ShopInquiry(string Buyer, int Code, int Minute);

/// <summary>仅存角色晨起余额和营业流水以外的购销，不复制每笔交易。</summary>
public sealed record DailyFunds(int Opening, long Wholesale = 0, long Cards = 0);

public sealed record ShopJournal(bool Open, ImmutableArray<ShopEntry> Today, ImmutableArray<ShopEntry> Yesterday,
    ImmutableArray<CustomerCard> Collection)
{
    public static ShopJournal Empty { get; } = new(false, [], [], []);
    public DailyFunds? Funds { get; init; }
    public DailyFunds? YesterdayFunds { get; init; }
    public ShopInquiry? Inquiry { get; init; }
    public ShopAutomation Automation { get; init; } = new();
    public ShopStaff Staff { get; init; } = ShopStaff.Empty;
}
