using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Decks;
using EgoPro.Profiles;
using EgoPro.World;

namespace EgoPro.Journey;

public enum Page { Title, Profiles, Registration, Dialogue, Draft, City, Practice, Rest, Letter, Challenge, Booster, Reveal, Replay, Retail, Singles }

/// <summary>一次运行中的页面与意图。只有 World 有权写入档案。</summary>
public sealed partial class Prologue(StoryPack pack, CardBook cards, string directory, bool allowTestFunds = false)
{
    private readonly Campaign _campaign = new(pack, directory, StreetTable.BuildPool(cards));
    private string _name = pack.Texts["profile.default"];
    private EraGender _gender = EraGender.Genderless;
    private readonly Reading _reading = new(pack, directory);
    private Func<Guid, DeckDraft?>? _storyDraft;
    private int[] _hand = [];
    public long Revision { get; private set; }
    public Page Screen { get; private set; } = Page.Title;
    public Duelist? Current => _campaign.Current;
    public NeighborhoodView? Neighborhood => _campaign.Neighborhood;
    public IEnumerable<PublicOuting> Outings => _campaign.Outings;
    public bool CanOpenDisplay => _campaign.CanOpenDisplay;
    public ShopCustomer[] Shoppers => _campaign.Shoppers();
    public (int Day, int Minute)? NextShopVisit(string buyer) => _campaign.NextShopVisit(buyer);
    public InquiryView[] ShopInquiries => Current == null ? [] : [.. _campaign.Inquiries(DraftSpareOverride())];
    public InquiryView[] ArrivedInquiries => Current == null ? [] : [.. _campaign.ArrivedInquiries(DraftSpareOverride())];
    public string? InquiringVisitor => Current?.Clock.Place == "shop" &&
        _campaign.Inquiry(null, DraftSpareOverride()) is { Present: true, Sale: null } view ? view.Item.Buyer : null;
    public bool CanInquire(string buyer) => Current is { Clock.Place: "shop" } &&
        _campaign.Inquiry(buyer, DraftSpareOverride()) is { Present: true, Sale: null };
    public void BindStoryDraft(Func<Guid, DeckDraft?>? resolver) => _storyDraft = resolver;

    private Func<int, int>? DraftSpareOverride()
    {
        if (Current is not { } player || _storyDraft?.Invoke(player.Id) is not { Dirty: true } draft ||
             draft.Source.Id != StoryStock.DeckId(player.Id)) return null;
        var planned = SingleCounter.PlannedLoose(ActiveDeck, draft);
        var stock = _campaign.SingleAvailability();
        return code =>
        {
            if (!stock.TryGetValue(code, out var slots)) return 0;
            int reserved = Math.Min(slots.Owned, Math.Max(slots.Reserved, planned.GetValueOrDefault(code)));
            return slots.Owned - reserved;
        };
    }
    public Duelist[] Profiles => _campaign.List();
    public StoryPack Pack => pack;
    public CardBook Cards => cards;
    public string Name => Current?.Name ?? _name;
    public EraGender Gender => Current?.Gender ?? _gender;
    public IReadOnlyList<int> Hand => Array.AsReadOnly(_hand);
    public Reading Dialogue => _reading;
    public StreetTable? Table { get; private set; }
    public BoosterCounter? Counter { get; private set; }
    public RetailCounter? Retail { get; private set; }
    public SingleCounter? Singles { get; private set; }
    public ShoppingCart? Cart { get; private set; }
    public bool HasMatchNote => Current is { } player && pack.Challenge?.HasNote(player) == true;
    public bool CanWrite => ChapterSummary.AllClues(pack, Current);
    public bool CanAfford(Activity activity) => new Balance(Current!.Dp, Current.Home.Price(activity)).CanSettle;
    public bool StaffBusy(string activity) => _campaign.StaffBusy(activity);
    public DistrictClock? Locate(Activity activity) => _campaign.Locate(activity);
    public Deck ActiveDeck => pack.Decks.First(d => d.Id == Current!.DeckId);
    public bool PersonalRoute { get; private set; }
    public int TestFunds => allowTestFunds ? Campaign.TestFunds : 0;
    public Deck PracticeDeck => Table != null
        ? PersonalRoute ? Table.Personal : Table.Loan
        : Current is { StoryDeck: not null } player ? StoryStock.Recipe(ActiveDeck, player) : ActiveDeck;

    private bool CanManageShop => Screen is Page.City or Page.Singles or Page.Retail &&
        Singles?.HasPending != true && Retail?.Pending == null && Retail?.BoxPending == null;

    public void ConfigureShop(long revision, bool open, ShopAutomation settings)
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        if (!CanManageShop) throw new CampaignException("error.intent");
        _campaign.ConfigureShop(open, settings);
        Revision++;
    }

    public void ScheduleStaff(long revision, IReadOnlyList<string> hired, IReadOnlyList<string> slots)
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        if (!CanManageShop) throw new CampaignException("error.intent");
        _campaign.ScheduleStaff(hired, slots);
        Revision++;
    }

    public void Act(long revision, string action, string value = "", string gender = "", bool protectDraft = false,
        Registration? registration = null)
    {
        if (revision != Revision || Table?.Active != null) throw new CampaignException("error.stale");
        var next = (Screen, action) switch
        {
            (Page.Title, "new") => Begin(),
            (Page.Title, "profiles") => Page.Profiles,
            (Page.Title or Page.Profiles, "resume") => Resume(value),
            (Page.Profiles or Page.Registration, "back") => Page.Title,
            (Page.Registration, "register") => Register(value, gender, registration),
            (Page.Dialogue, "advance" or "advance_auto" or "skip_read" or "rewind" or "skip" or "back") => Read(action, value, protectDraft),
            (Page.Draft, "back") => Page.Registration,
            (Page.Draft, "choose") => Choose(value),
            (Page.City, "visit") => Preview(value),
            (Page.City, "home_room" or "home_walk" or "home_do" or "home_chat" or "home_invite" or "home_farewell") => AtHome(action, value),
            (Page.City, "family_act") => FamilyAct(value),
            (Page.City, "deck_room") when pack.Challenge != null && Current?.Clock.Place == "home" &&
                Current.Home.Room == "cards" => OpenTable(pack.Challenge, personal: true),
            (Page.City, "district_move") when value is { Length: > 0 } => Travel(value, false),
            (Page.City, "district_wait") when value == "" => Travel(null, protectDraft),
            (Page.City, "district_meet") => Meet(value),
            (Page.City, "district_inquiry") when value is { Length: > 0 } && CanInquire(value) ||
                value == "" && Current?.Clock.Place == "shop" && ShopInquiries.Any(v => v.Recorded) =>
                OpenSingles("", inquiry: true, inquiryBuyer: value.Length > 0 ? value : ArrivedInquiries.FirstOrDefault()?.Item.Buyer ?? ""),
            (Page.City, "invite_book" or "invite_decline" or "invite_go") => RespondToInvite(action, value),
            (Page.City, "invite_join" or "invite_table") when pack.Challenge != null =>
                MeetAtTable(pack.Challenge, value, action == "invite_join"),
            (Page.City, "challenge") when pack.Challenge != null => OpenTable(pack.Challenge),
            (Page.Challenge, "loan_route" or "personal_route") => SelectRoute(action == "personal_route"),
            (Page.Challenge, "replay") when Current!.Challenge != null => Page.Replay,
            (Page.Replay, "back") => Page.Challenge,
            (Page.City or Page.Challenge, "shop") when pack.Booster != null => OpenShop(pack.Booster.Id),
            (Page.Challenge, "shop_pack") when PersonalRoute => OpenShop(value),
            (Page.Challenge, "shop_single") when PersonalRoute && value != "" => OpenSingles(value),
            (Page.Challenge, "shop_box") when PersonalRoute && pack.Booster != null => OpenShop(pack.Booster.Id, value),
            (Page.Booster, _) when Counter!.Quote == null && (Cart!.Locked || action.StartsWith("cart_", StringComparison.Ordinal))
                => Cart.Act(action, value),
            (Page.Booster, "retail") when Counter!.Quote == null => OpenRetail(),
            (Page.Booster, "singles") when Counter!.Quote == null => OpenSingles(""),
            (_, "shop_journal" or "shop_open" or "shop_close") when CanManageShop => ShopHours(action),
            (Page.Singles, _) => Singles!.Act(action, value),
            (Page.Booster, "browse_box") when Counter!.Quote == null && value != "" => OpenRetail(value),
            (Page.Booster, "test_funds") when allowTestFunds && Counter!.Quote == null => AddTestFunds(),
            (Page.Retail, _) => Retail!.Act(action, value),
            (Page.Booster, _) => Counter!.Act(action, Table == null ? Page.City : Page.Challenge, value),
            (Page.Reveal, "back") => Page.Booster,
            (Page.Challenge, "back") => Page.City,
            (Page.City, "notes") when pack.Replies.Length > 0 && Current!.ReplyId.Length == 0 => Page.Letter,
            (Page.Letter, "visit") when !CanWrite && !Current!.Discovered.Contains(value) => Preview(value),
            (Page.City, "letter") => Letter(),
            (Page.Letter, "reply") when CanWrite => SendLetter(value),
            (Page.Challenge, "notes") when HasMatchNote => Page.Letter,
            (Page.Letter, "file_note") when HasMatchNote => FileMatchNote(),
            (Page.Letter, "locate") when !CanWrite => Page.City,
            (Page.Letter, "back") => Table == null ? Page.City : Page.Challenge,
            (Page.City, "rest") => Page.Rest,
            (Page.Rest, "confirm") => Sleep(protectDraft),
            (Page.City, "back") => Leave(),
            (Page.City or Page.Challenge or Page.Practice, "practice") => Draw(),
            (Page.Practice, "back") when Table != null => Page.Challenge,
            (Page.Rest or Page.Practice, "back") => Page.City,
            _ => throw new CampaignException("error.intent")
        };
        if (next == Page.Reveal && action == "open_pack") Cart!.RefreshPack(Counter!.Product);
        if (action == "cart_pay") Counter!.ClearNotice();
        Screen = next;
        if (next != Page.Retail) Retail = null;
        if (next != Page.Singles) Singles = null;
        if (next is not (Page.Booster or Page.Reveal or Page.Retail or Page.Singles)) Counter = null;
        if (next is not (Page.Challenge or Page.Practice or Page.Replay or Page.Singles or Page.Letter) && Counter == null) Table = null;
        if (next != Page.Practice) _hand = [];
        Revision++;
    }

    private Page ShopHours(string action)
    {
        if (action != "shop_journal") _campaign.SetDisplayOpen(action == "shop_open");
        return Screen;
    }

    public void DecorateRoom(long revision, string room, RoomDesign design)
    {
        if (revision != Revision || Table?.Active != null) throw new CampaignException("error.stale");
        if (Screen != Page.City) throw new CampaignException("error.intent");
        _campaign.DecorateRoom(room, design);
        Revision++;
    }

    public bool CanRenew(ApartmentLease lease) => _campaign.CanRenew(lease);

    public void ChangeLease(long revision, string action, string tenant, int suite, long target = 0, int building = 0)
    {
        if (revision != Revision || Table?.Active != null) throw new CampaignException("error.stale");
        if (Screen != Page.City) throw new CampaignException("error.intent");
        _campaign.ChangeLease(action, tenant, suite, target, building);
        Revision++;
    }

    private Page Travel(string? destination, bool protectDraft)
    {
        if (destination == null) _campaign.WaitUntilNextPeriod(protectDraft);
        else _campaign.MoveTo(destination);
        return Page.City;
    }

    public bool CanServe(StreetVisitor visitor) =>
        visitor is { Id: "harbor_collector", Place: "shop", Activity: null, Scene: null } &&
        pack.Booster != null && CanOpenSingles;

    private bool CanOpenSingles => pack.SinglePrices.Length > 0 ||
        Current is { Buybacks.IsEmpty: false } or { Showcase.Slots.IsEmpty: false };

    private Page Meet(string person)
    {
        var visitor = _campaign.Meeting(person);
        if (visitor.Activity is { } activity) return Preview(activity);
        if (visitor.Scene is { } scene) return _reading.Open(scene, visitor: Current);
        if (CanServe(visitor)) return OpenSingles("");
        throw new CampaignException("error.intent");
    }

    private Page OpenSingles(string target, bool inquiry = false, string inquiryBuyer = "")
    {
        if (!CanOpenSingles) throw new CampaignException("error.intent");
        Singles = new SingleCounter(_campaign, pack, target)
        {
            FromVisitor = Screen == Page.City,
            OpenInquiry = inquiry,
            SelectedInquiry = inquiryBuyer
        };
        Counter?.ClearNotice();
        return Page.Singles;
    }

    private Page AddTestFunds()
    {
        _campaign.AddTestFunds();
        Counter!.ClearNotice();
        return Page.Booster;
    }

    private Page OpenRetail(string personalId = "")
    {
        Retail = new RetailCounter(_campaign, pack.Retail, personalId);
        Counter!.ClearNotice();
        return Page.Retail;
    }

    private Page OpenShop(string id, string? personalBox = null)
    {
        var counter = new BoosterCounter(_campaign, id, cards);
        if (personalBox != null)
        {
            if (string.IsNullOrEmpty(personalBox)) throw new CampaignException("error.intent");
            Retail = new RetailCounter(_campaign, pack.Retail, personalBox, fromDraft: true);
        }
        Counter = counter;
        Cart ??= new ShoppingCart(_campaign, pack);
        return personalBox == null ? Page.Booster : Page.Retail;
    }

    public IEnumerable<(Booster Product, PackInventory Inventory)> PackList(Duelist player) =>
        pack.Boosters.Select(p => (_campaign.Boosters.Product(player, p.Id), _campaign.Boosters.Stock(player, p.Id)));

    private Page AtHome(string action, string id)
    {
        _campaign.AtHome(action, id);
        return Page.City;
    }

    private Page RespondToInvite(string action, string value)
    {
        if (action == "invite_book")
        {
            var parts = value.Split('|', 2);
            _campaign.BookPractice(parts[^1], parts.Length == 2 ? parts[0] : "");
        }
        else if (action == "invite_decline") _campaign.DeclinePractice(value);
        else if (action == "invite_go") _campaign.GoToPractice(value);
        else throw new CampaignException("error.intent");
        return Page.City;
    }

    private Page MeetAtTable(StreetChallenge task, string rival, bool join)
    {
        if (rival == "") rival = task.RivalId;
        if (!Current!.RivalDecks.ContainsKey(rival) ||
            !join && !Current.Appointments.Any(b => b.RivalId == rival && b.State == PracticeState.Attended &&
                b.Minute == Current.Clock.Minute && b.Place == Current.Clock.Place))
            throw new CampaignException("error.intent");
        return OpenTable(task with { RivalId = rival }, meeting: join);
    }

    private Page OpenTable(StreetChallenge task, bool personal = false, bool meeting = false)
    {
        var table = new StreetTable(pack, task, _campaign);
        if (meeting) _campaign.JoinPractice(task.RivalId);
        Table = table;
        return SelectRoute(personal || Current!.Challenge?.Personal == true);
    }

    private Page SelectRoute(bool personal)
    {
        PersonalRoute = personal;
        return Page.Challenge;
    }

    private Page Begin()
    {
        Registration = EstateRules.Register(pack, null);
        _name = pack.Texts["profile.default"];
        _gender = EraGender.Genderless;
        return Page.Registration;
    }

    private Page Register(string name, string gender, Registration? registration)
    {
        var normalized = DuelistName.Normalize(name) ?? throw new CampaignException("error.name");
        if (!Enum.TryParse<EraGender>(gender, true, out var selected) || !Enum.IsDefined(selected)
            || selected.ToString().ToLowerInvariant() != gender) throw new CampaignException("error.gender");
        Registration = EstateRules.Register(pack, registration);
        _name = normalized;
        _gender = selected;
        return _reading.Open("intro");
    }

    private Page Resume(string id)
    {
        if (!Guid.TryParseExact(id, "N", out var guid)) throw new CampaignException("error.profile");
        var player = _campaign.Resume(guid);
        return _reading.TryResume(player, CanResume) ? Page.Dialogue : Page.City;

        bool CanResume(ReadingPosition mark)
        {
            // 书签只定位对白，活动资格与回信分支必须由刚读入的世界档案决定。
            if (mark.Activity is not null)
                return pack.Activities.Any(a => a.Id == mark.Activity && ChapterSummary.SceneFor(a, player) == mark.Scene &&
                    !player.CompletedToday.Contains(a.Id) && !StaffBusy(a.Id) && CanAfford(a) && _campaign.OnSite(a));
            if (Neighborhood is { } view && view.Visitors.Any(v => v.Scene == mark.Scene && v.Place == view.Place))
                return true;
            return mark.Scene == "arrival" || (CanWrite && player.ReplyId.Length > 0 && player.PendingReplyDay == 0 &&
                pack.Replies.Any(r => r.Id == player.ReplyId && r.Scene == mark.Scene));
        }
    }

    private Page Choose(string id)
    {
        _campaign.Create(_name, _gender, id, Registration);
        return _reading.Open("arrival", visitor: Current);
    }

    private bool _readingFromNotes;

    private Page Preview(string id)
    {
        var activity = pack.Activities.FirstOrDefault(x => x.Id == id) ?? throw new CampaignException("error.activity");
        var player = Current!;
        if (player.CompletedToday.Contains(id)) throw new CampaignException("error.completed");
        if (StaffBusy(id)) throw new CampaignException("error.staff_busy");
        if (!_campaign.OnSite(activity)) throw new CampaignException("error.not_here");
        if (!CanAfford(activity)) throw new CampaignException("error.dp");
        var page = _reading.Open(ChapterSummary.SceneFor(activity, player), activity, player);
        _readingFromNotes = Screen == Page.Letter;
        return page;
    }

    private Page Read(string action, string value, bool protectDraft)
    {
        bool intro = _reading.Activity is null && _reading.Scene == "intro";
        var origin = _readingFromNotes ? Page.Letter : Page.City;
        if (action == "back")
        {
            _reading.Close();
            _readingFromNotes = false;
            return intro ? Page.Registration : origin;
        }
        // 只有玩家明确确认最后一句才结算。提交失败时仍停在原句，保留书签。
        if (_reading.RequiresSettlement && action == "advance") _campaign.Visit(_reading.Activity!.Id, protectDraft);
        if (Current != null && _reading.Activity == null && _reading.Index == _reading.Count - 1 &&
            action is "advance" or "advance_auto") _campaign.FinishConversation(_reading.Scene);
        if (_reading.Handle(action, value)) return Page.Dialogue;
        _readingFromNotes = false;
        return intro ? Page.Draft : origin;
    }

    private Page FileMatchNote()
    {
        _campaign.FileMatchNote();
        return Page.Letter;
    }

    private Page Letter()
    {
        if (!CanWrite) throw new CampaignException("error.reply");
        string sent = Current!.ReplyId;
        if (sent.Length == 0 || Current.PendingReplyDay == Current.Day) return Page.Letter;
        if (Current.PendingReplyDay > 0) _campaign.OpenReply();
        return _reading.Open(pack.Replies.Single(r => r.Id == sent).Scene, visitor: Current);
    }

    private Page SendLetter(string id)
    {
        _campaign.SubmitReply(id);
        return Page.Letter;
    }

    private Page Draw()
    {
        _hand = PracticeHand.Deal(PracticeDeck, Random.Shared);
        return Page.Practice;
    }

    private Page Sleep(bool protectDraft)
    {
        _campaign.NextDay(protectDraft);
        return Page.City;
    }

    private Page Leave()
    {
        Cart = null;
        _campaign.Close();
        return Page.Title;
    }
}
