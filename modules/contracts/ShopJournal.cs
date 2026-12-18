using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace EgoPro.Domain;

public enum ShopOutcome { Manual, Auto, Empty, Budget, Served, Limit, Browsing }

public enum Merchandise { Single, Pack, Box, Built }

public enum RefillStatus { None, Done, Budget, Unavailable, Missing, Draft, Filled, Canceled, FromWarehouse }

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

/// <summary>店主记下的求购需求。不预扣钱、不冻结库存，未成交需求可跨日保留。</summary>
public sealed record ShopInquiry(string Buyer, int Code, int Minute, int Day = 1);

/// <summary>仅存晨起余额和营业流水以外的收支，包括当天收到的补租。</summary>
public sealed record DailyFunds(int Opening, long Wholesale = 0, long Cards = 0, long DebtPaid = 0, long RentRecovered = 0, long Improvements = 0);

public sealed record ShopJournal(bool Open, ImmutableArray<ShopEntry> Today, ImmutableArray<ShopEntry> Yesterday,
    ImmutableArray<CustomerCard> Collection)
{
    public static ShopJournal Empty { get; } = new(false, [], [], []);
    public DailyFunds? Funds { get; init; }
    public DailyFunds? YesterdayFunds { get; init; }
    public ImmutableArray<ShopInquiry> Inquiries { get; init; } = [];
    [JsonIgnore]
    public ShopInquiry? Inquiry => Inquiries.IsDefaultOrEmpty ? null : Inquiries[0];
    public ShopAutomation Automation { get; init; } = new();
    public ShopStaff Staff { get; init; } = ShopStaff.Empty;
}
