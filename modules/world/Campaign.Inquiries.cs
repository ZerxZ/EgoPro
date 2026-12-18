using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Economy;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public ImmutableArray<InquiryView> Inquiries(Func<int, int>? spareOverride = null)
    {
        var player = RequireCurrent().Profile;
        return _rules.Customers.Inquiries(player, CustomersAt(player, "shop"), spareOverride);
    }

    public InquiryView? Inquiry(string? buyer)
    {
        var player = RequireCurrent().Profile;
        return _rules.Customers.Inquiry(player, CustomersAt(player, "shop"), buyer);
    }

    public ImmutableArray<InquiryView> ArrivedInquiries(Func<int, int>? spareOverride = null) =>
        [.. Inquiries(spareOverride).Where(v => v.Arrived)];

    public void ForgetInquiry(string buyer)
    {
        var before = RequireCurrent();
        var profile = before.Profile;
        if (string.IsNullOrEmpty(buyer)) throw new CampaignException("error.intent");
        var item = profile.Journal.Inquiries.FirstOrDefault(i => i.Buyer == buyer)
            ?? throw new CampaignException("error.stale");
        if (profile.Journal.Today.Any(e => e.Buyer == buyer && e.Code == item.Code && e.Price > 0))
            throw new CampaignException("error.intent");
        var updated = profile.Journal.Inquiries.Remove(item);
        Select(_store.Write(profile with { Journal = profile.Journal with { Inquiries = updated } }, before));
    }

    private InquiryView? ActiveInquiryFor(Duelist player, DisplaySlot card, string buyer)
    {
        var views = _rules.Customers.Inquiries(player, CustomersAt(player, "shop"));
        if (buyer.Length > 0)
            return views.FirstOrDefault(v => v.Active && v.Item.Buyer == buyer && v.Item.Code == card.Code);
        var matches = views.Where(v => v.Active && v.Item.Code == card.Code).ToArray();
        if (matches.Length == 0) return null;
        return matches.FirstOrDefault(v => card.Price <= v.Budget) ?? matches[0];
    }
}
