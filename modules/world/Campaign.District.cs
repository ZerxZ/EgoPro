using EgoPro.Domain;
using EgoPro.Economy;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public NeighborhoodView? Neighborhood => _current == null ? null : _rules.District?.At(_current.Profile);

    public IEnumerable<PublicOuting> Outings =>
        _current != null && _rules.District != null ? _rules.District.Forecast(_current.Profile) : [];

    public DistrictClock? Locate(Activity activity) => _rules.District?.Locate(RequireCurrent().Profile, activity);

    public bool OnSite(Activity activity) => _rules.District?.OnSite(RequireCurrent().Profile, activity) ?? true;

    public void MoveTo(string place) => Travel(RequireCurrent().Profile.Clock with { Place = place, Building = 0 });

    public void WaitUntilNextPeriod() => WaitUntilNextPeriod(false);

    public void WaitUntilNextPeriod(bool protectDraft)
    {
        var clock = RequireCurrent().Profile.Clock;
        int minute = DistrictVisits.Next(clock.Minute) ?? throw new CampaignException("error.intent");
        Travel(clock with { Minute = minute }, protectDraft);
    }

    private void Travel(DistrictClock clock, bool protectDraft = false)
    {
        var before = RequireCurrent();
        if (_rules.District == null || !DistrictVisits.Valid(clock) || clock == before.Profile.Clock ||
            !_rules.District.OpenToVisitors(clock.Place) ||
            clock.Place == "apartment" && !_rules.District.CanVisitApartments(before.Profile))
            throw new CampaignException("error.intent");
        var prior = before.Profile;
        if (clock.Place == "home" && prior.Clock.Place != "home")
            prior = prior with { Home = prior.Home with { Room = "entry" } };
        var after = clock.Minute == prior.Clock.Minute ? prior with { Clock = clock } :
            _rules.District.AdvanceLeisure(FinishPeriod(prior, protectDraft) with { Clock = clock });
        Select(_store.Write(after, before));
    }

    public StreetVisitor Meeting(string person)
    {
        var view = Neighborhood ?? throw new CampaignException("error.intent");
        return view.Visitors.FirstOrDefault(v => v.Id == person && v.Place == view.Place && !v.OnDuty)
            ?? throw new CampaignException("error.intent");
    }

    public bool StaffBusy(string activity) =>
        _current != null && _rules.District?.Busy(_current.Profile, activity) == true;

    public void ScheduleStaff(IReadOnlyList<string> hired, IReadOnlyList<string> slots)
    {
        var before = RequireCurrent();
        var scheduled = _rules.Roster.Schedule(before.Profile, hired, slots);
        if (_rules.District?.ValidMemories(scheduled) == false) throw new CampaignException("error.invite_busy");
        if (scheduled != before.Profile) Select(_store.Write(scheduled, before));
    }

    private IEnumerable<string> CustomersAt(Duelist player, string place) =>
        CustomersAt(player, _rules.District?.At(player).Visitors ?? [], place);

    private static IEnumerable<string> CustomersAt(Duelist player, System.Collections.Immutable.ImmutableArray<StreetVisitor> visitors, string place, string? occupied = null) =>
        // 赴约者与耗时活动同行者占用这个时段，不因到场再生成一笔店内或远程消费。
        visitors.Where(v => v.Id != occupied && !v.OnDuty && !v.Practicing && v.Place == place &&
            !player.Reserved(v.Id, player.Clock.Minute)).Select(v => v.Id);

    private ShopShift Shift(Duelist player, string? occupied = null)
    {
        var visitors = _rules.District?.At(player, occupied).Visitors ?? [];
        return new(_rules.Customers, CustomersAt(player, visitors, "shop", occupied),
            CustomersAt(player, visitors, "street", occupied), occupied);
    }

    public InquiryView? Inquiry() => Inquiry(null);

    public void RememberInquiry(string buyer, int code, Func<int, int>? spareOverride = null)
    {
        var before = RequireCurrent();
        if (Inquiry(buyer, spareOverride) is not { Recorded: false, Present: true } view ||
            view.Item.Buyer != buyer || view.Item.Code != code) throw new CampaignException("error.stale");
        var profile = before.Profile;
        Select(_store.Write(profile with
        {
            Journal = profile.Journal with { Inquiries = profile.Journal.Inquiries.Add(view.Item) }
        }, before));
    }

    public bool CanOpenDisplay => _rules.Customers.Enabled;

    public (int Day, int Minute)? NextShopVisit(string buyer) =>
        _rules.District?.NextShopVisit(RequireCurrent().Profile, buyer);

    public ShopCustomer[] Shoppers()
    {
        var player = RequireCurrent().Profile;
        return Shift(player).Preview(player);
    }

    public void SetDisplayOpen(bool open)
    {
        var journal = RequireCurrent().Profile.Journal;
        if (open == journal.Open) throw new CampaignException("error.intent");
        ConfigureShop(open, journal.Automation with { Daily = false });
    }

    public void ConfigureShop(bool open, ShopAutomation settings)
    {
        if (settings == null || !settings.Valid() || settings.Daily && !open || open && !CanOpenDisplay)
            throw new CampaignException("error.intent");
        var before = RequireCurrent();
        var player = before.Profile;
        var journal = player.Journal with { Open = open, Automation = settings };
        if (journal != player.Journal) Select(_store.Write(player with { Journal = journal }, before));
    }

    private Duelist FinishPeriod(Duelist player, bool protectDraft, string? occupied = null)
    {
        if (player.Journal.Open || !player.Journal.Staff.Today.IsEmpty)
            player = Shift(player, occupied).Close(player);
        player = _rules.District?.RememberTable(player) ?? player;
        player = FamilyStory.ClosePeriod(player.ClosePracticePeriod());
        return _rules.Supplies.Finish(player, protectDraft);
    }

    private Duelist CloseForNight(Duelist player, bool protectDraft)
    {
        // 直接休息也处理今天余下的营业时段，和换日一起提交，不把中间时刻写进角色档。
        player = FinishPeriod(player, protectDraft);
        while (DistrictVisits.Next(player.Clock.Minute) is { } next)
            player = FinishPeriod(player with { Clock = player.Clock with { Minute = next } }, protectDraft);
        var journal = player.Journal;
        var staff = journal.Staff with { Yesterday = journal.Staff.Today, Today = [] };
        var carried = _rules.Customers.CarryOverInquiries(player);
        return player with { Journal = journal with
        {
            Open = journal.Automation.Daily, Yesterday = journal.Today, Today = [], Staff = staff, Inquiries = carried
        } };
    }
}
