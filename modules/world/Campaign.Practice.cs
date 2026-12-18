using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    private PracticeInvitation CurrentInvite() => Neighborhood?.Invite ?? throw new CampaignException("error.intent");

    public void BookPractice(int minute) => BookPractice(minute.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public void BookPractice(string slotId)
    {
        var invite = CurrentInvite();
        var slot = invite.Options.FirstOrDefault(s => s.Id == slotId) ?? throw new CampaignException("error.intent");
        var next = new PracticeBooking(invite.RivalId, slot.Minute, slot.Place, PracticeState.Booked);
        // 提前改期释放今天的座位。事后补约保留今天的缺席。
        if (slot.Tomorrow) SavePractice(invite.Booking is { State: PracticeState.Missed } missed ? missed : null, next);
        else SavePractice(next);
    }

    public void DeclinePractice()
    {
        var invite = CurrentInvite();
        if (invite.Tomorrow != null && invite.Booking is { State: PracticeState.Missed } missed)
        {
            SavePractice(missed);
            return;
        }
        if (invite.Tomorrow == null && invite.Booking?.State != PracticeState.Booked &&
            (invite.Booking != null || invite.Options.IsEmpty))
            throw new CampaignException("error.intent");
        SavePractice(new(invite.RivalId, 0, "", PracticeState.Declined));
    }

    public void GoToPractice()
    {
        if (CurrentInvite().Booking is not { State: PracticeState.Booked } booking)
            throw new CampaignException("error.intent");
        MoveTo(booking.Place);
    }

    public void JoinPractice()
    {
        var invite = CurrentInvite();
        if (invite.Booking is not { } booking || !invite.CanMeet(RequireCurrent().Profile.Clock))
            throw new CampaignException("error.intent");
        Meeting(invite.RivalId);
        SavePractice(booking with { State = PracticeState.Attended });
    }

    private void SavePractice(PracticeBooking? booking, PracticeBooking? tomorrow = null)
    {
        var before = RequireCurrent();
        Select(_store.Write(before.Profile with { Practice = booking, TomorrowPractice = tomorrow }, before));
    }
}
