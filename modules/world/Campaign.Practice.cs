using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    private PracticeInvitation CurrentInvite(string rival) =>
        Neighborhood?.Invitations.FirstOrDefault(i => rival == "" || i.RivalId == rival)
        ?? throw new CampaignException("error.intent");

    public void BookPractice(int minute) => BookPractice(minute.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public void BookPractice(string slotId, string rival = "")
    {
        var invite = CurrentInvite(rival);
        var slot = invite.Options.FirstOrDefault(s => s.Id == slotId) ?? throw new CampaignException("error.intent");
        var next = new PracticeBooking(invite.RivalId, slot.Minute, slot.Place, PracticeState.Booked);
        // 提前改期释放今天的座位。事后补约保留今天的缺席。
        if (slot.Tomorrow) SavePractice(invite.Booking is { State: PracticeState.Missed } missed ? missed : null, next);
        else SavePractice(next);
    }

    public void DeclinePractice(string rival = "")
    {
        var invite = CurrentInvite(rival);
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

    public void GoToPractice(string rival = "")
    {
        if (CurrentInvite(rival).Booking is not { State: PracticeState.Booked } booking)
            throw new CampaignException("error.intent");
        MoveTo(booking.Place);
    }

    public void FinishConversation(string scene)
    {
        var before = RequireCurrent();
        var after = _rules.District?.RememberTable(before.Profile, scene);
        if (after != null && after != before.Profile) Select(_store.Write(after, before));
    }

    public void JoinPractice() => JoinPractice("");

    public void JoinPractice(string rival)
    {
        var invite = CurrentInvite(rival);
        if (invite.Booking is not { } booking || !invite.CanMeet(RequireCurrent().Profile.Clock))
            throw new CampaignException("error.intent");
        Meeting(invite.RivalId);
        SavePractice(booking with { State = PracticeState.Attended });
    }

    private void SavePractice(PracticeBooking? booking, PracticeBooking? tomorrow = null)
    {
        var before = RequireCurrent();
        var id = (booking ?? tomorrow ?? throw new CampaignException("error.intent")).RivalId;
        Select(_store.Write(before.Profile.Reschedule(id, booking, tomorrow), before));
    }
}
