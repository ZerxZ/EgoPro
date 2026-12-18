using System.Collections.Immutable;

namespace EgoPro.Domain;

public enum EraGender { Male, Female, Futanari, Genderless }

public sealed partial record Duelist(
    Guid Id,
    string Name,
    EraGender Gender,
    string DeckId,
    IReadOnlyDictionary<string, string> RivalDecks,
    int Day,
    int Dp,
    string[] CompletedToday)
{
    public string[] Discovered { get; init; } = [];
    public DistrictClock Clock { get; init; } = new();
    public PracticeBooking? Practice { get; init; }
    public PracticeBooking? YesterdayPractice { get; init; }
    // 明天的预约与今天的缺席可同时存在。换日时才接管现场时段。
    public PracticeBooking? TomorrowPractice { get; init; }
    public ImmutableDictionary<string, long> Wallets { get; init; } = ImmutableDictionary<string, long>.Empty;
    public Estate? Estate { get; init; }
    public WarehouseStock Warehouse { get; init; } = WarehouseStock.Empty;
    public HomeDay Home { get; init; } = new();
    public ImmutableDictionary<string, string> Housemates { get; init; } = ImmutableDictionary<string, string>.Empty;
    public ImmutableDictionary<string, HomeMemory> HomeMemories { get; init; } = ImmutableDictionary<string, HomeMemory>.Empty;
    // 住宅布置按房间保存，和每天更新的起居状态、主卧选择分开。
    public ImmutableDictionary<string, RoomDesign> RoomDesigns { get; init; } = ImmutableDictionary<string, RoomDesign>.Empty;
    // 角色档的 Tenancy 允许空值，领域内始终用空账簿表示尚未出租。
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public ApartmentBook Tenancy { get; init => field = value ?? ApartmentBook.Empty; } = ApartmentBook.Empty;
    public string ReplyId { get; init; } = "";
    // 待收信时记录寄出日。首次拆信后归零，信尾仍由 ReplyId 锁定。
    public int PendingReplyDay { get; init; }
    public ChallengeRecord? Challenge { get; init; }
    public StoryDeck? StoryDeck { get; init; }
    public PackInventory Inventory { get; init; } = PackInventory.Empty;
    public ImmutableArray<Supplement> Supplements { get; init; } = [];
    public ImmutableArray<PersonalBox> Boxes { get; init; } = [];
    public ImmutableArray<SingleAccount> SingleAccounts { get; init; } = [];
    public ImmutableArray<Buyback> Buybacks { get; init; } = [];
    public Showcase Showcase { get; init; } = Showcase.Empty;
    public ShopJournal Journal { get; init; } = ShopJournal.Empty;
    public string RecentBox { get; init; } = "";
    public string RecentPack { get; init; } = "";
    public RetailStock Retail { get; init; } = RetailStock.Empty;
    public ImmutableArray<PackListing> PackShelf { get; init; } = [];
    public ImmutableArray<BuiltDeckListing> BuiltDecks { get; init; } = [];
}
