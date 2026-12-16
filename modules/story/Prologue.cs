using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Decks;
using EgoPro.Profiles;
using EgoPro.World;

namespace EgoPro.Journey;

public enum Page { Title, Profiles, Registration, Dialogue, Draft, City, Practice, Rest, Letter, Challenge, Booster, Reveal, Replay, Retail, Singles }

/// <summary>一次运行中的页面与意图。只有 World 有权写入档案。</summary>
public sealed class Prologue(StoryPack pack, CardBook cards, string directory, bool allowTestFunds = false)
{
    private readonly Campaign _campaign = new(pack, directory, StreetTable.BuildPool(cards));
    private string _name = pack.Texts["profile.default"];
    private EraGender _gender = EraGender.Genderless;
    private readonly Reading _reading = new(pack, directory);
    private int[] _hand = [];
    public long Revision { get; private set; }
    public Page Screen { get; private set; } = Page.Title;
    public Duelist? Current => _campaign.Current;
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
    public bool CanWrite => ChapterSummary.AllClues(pack, Current);
    public bool CanAfford(Activity activity) => new Balance(Current!.Dp, activity.DpChange).CanSettle;
    public Deck ActiveDeck => pack.Decks.First(d => d.Id == Current!.DeckId);
    public bool PersonalRoute { get; private set; }
    public int TestFunds => allowTestFunds ? Campaign.TestFunds : 0;
    public Deck PracticeDeck => Table != null
        ? PersonalRoute ? Table.Personal : Table.Loan
        : Current is { StoryDeck: not null } player ? StoryStock.Recipe(ActiveDeck, player) : ActiveDeck;

    public void Act(long revision, string action, string value = "", string gender = "")
    {
        if (revision != Revision || Table?.Active != null) throw new CampaignException("error.stale");
        var next = (Screen, action) switch
        {
            (Page.Title, "new") => Begin(),
            (Page.Title, "profiles") => Page.Profiles,
            (Page.Title or Page.Profiles, "resume") => Resume(value),
            (Page.Profiles or Page.Registration, "back") => Page.Title,
            (Page.Registration, "register") => Register(value, gender),
            (Page.Dialogue, "advance" or "advance_auto" or "skip_read" or "rewind" or "skip" or "back") => Read(action, value),
            (Page.Draft, "back") => Page.Registration,
            (Page.Draft, "choose") => Choose(value),
            (Page.City, "visit") => Preview(value),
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
            (Page.Singles, _) => Singles!.Act(action, value),
            (Page.Booster, "browse_box") when Counter!.Quote == null && value != "" => OpenRetail(value),
            (Page.Booster, "test_funds") when allowTestFunds && Counter!.Quote == null => AddTestFunds(),
            (Page.Retail, _) => Retail!.Act(action, value),
            (Page.Booster, _) => Counter!.Act(action, Table == null ? Page.City : Page.Challenge, value),
            (Page.Reveal, "back") => Page.Booster,
            (Page.Challenge, "back") => Page.City,
            (Page.City, "letter") => Letter(),
            (Page.Letter, "reply") => SendLetter(value),
            (Page.Letter, "back") => Page.City,
            (Page.City, "rest") => Page.Rest,
            (Page.Rest, "confirm") => Sleep(),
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
        if (next is not (Page.Challenge or Page.Practice or Page.Replay or Page.Singles) && Counter == null) Table = null;
        if (next != Page.Practice) _hand = [];
        Revision++;
    }

    private Page OpenSingles(string target)
    {
        if (pack.SinglePrices.Length == 0 && Current is { Buybacks.IsEmpty: true, Showcase.Slots.IsEmpty: true })
            throw new CampaignException("error.intent");
        Singles = new SingleCounter(_campaign, pack, target);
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

    private Page OpenTable(StreetChallenge task)
    {
        Table = new StreetTable(pack, task, _campaign);
        return SelectRoute(Current!.Challenge?.Personal == true);
    }

    private Page SelectRoute(bool personal)
    {
        PersonalRoute = personal;
        return Page.Challenge;
    }

    private Page Begin()
    {
        _name = pack.Texts["profile.default"];
        _gender = EraGender.Genderless;
        return Page.Registration;
    }

    private Page Register(string name, string gender)
    {
        var normalized = DuelistName.Normalize(name) ?? throw new CampaignException("error.name");
        if (!Enum.TryParse<EraGender>(gender, true, out var selected) || !Enum.IsDefined(selected)
            || selected.ToString().ToLowerInvariant() != gender) throw new CampaignException("error.gender");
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
                return pack.Activities.Any(a => a.Id == mark.Activity && a.Scene == mark.Scene &&
                    !player.CompletedToday.Contains(a.Id) && CanAfford(a));
            return mark.Scene == "arrival" || (CanWrite && player.ReplyId.Length > 0 &&
                pack.Replies.Any(r => r.Id == player.ReplyId && r.Scene == mark.Scene));
        }
    }

    private Page Choose(string id)
    {
        _campaign.Create(_name, _gender, id);
        return _reading.Open("arrival", visitor: Current);
    }

    private Page Preview(string id)
    {
        var activity = pack.Activities.FirstOrDefault(x => x.Id == id) ?? throw new CampaignException("error.activity");
        var player = Current!;
        if (player.CompletedToday.Contains(id)) throw new CampaignException("error.completed");
        if (!CanAfford(activity)) throw new CampaignException("error.dp");
        return _reading.Open(activity.Scene, activity, player);
    }

    private Page Read(string action, string value)
    {
        bool intro = _reading.Activity is null && _reading.Scene == "intro";
        if (action == "back")
        {
            _reading.Close();
            return intro ? Page.Registration : Page.City;
        }
        // 只有玩家明确确认最后一句才结算。提交失败时仍停在原句，保留书签。
        if (_reading.RequiresSettlement && action == "advance") _campaign.Visit(_reading.Activity!.Id);
        return _reading.Handle(action, value) ? Page.Dialogue : intro ? Page.Draft : Page.City;
    }

    private Page Letter()
    {
        if (!CanWrite) throw new CampaignException("error.reply");
        string sent = Current!.ReplyId;
        if (sent.Length == 0) return Page.Letter;
        return _reading.Open(pack.Replies.Single(r => r.Id == sent).Scene, visitor: Current);
    }

    private Page SendLetter(string id)
    {
        _campaign.SubmitReply(id);
        return Letter();
    }

    private Page Draw()
    {
        _hand = PracticeHand.Deal(PracticeDeck, Random.Shared);
        return Page.Practice;
    }

    private Page Sleep()
    {
        _campaign.NextDay();
        return Page.City;
    }

    private Page Leave()
    {
        Cart = null;
        _campaign.Close();
        return Page.Title;
    }
}
