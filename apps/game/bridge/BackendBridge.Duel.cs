using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private PlayerFeed? _seat;

    private bool InDuel(long revision) => _desk?.Area == Area.Duel && _desk.Revision == revision;

    public void Play(long revision, string deckId, string opponentId)
    {
        if (!InDuel(revision) || _files is null) return;
        StopDuel();
        _seat = new PlayerFeed(_files.Sources, _desk!.DuelDecks, deckId, opponentId, _matchClock);
    }

    public void PlayTag(long revision, string[] lineup, int mode)
    {
        if (!InDuel(revision) || _files is null || lineup.Length != 4 ||
            !Enum.IsDefined((PartnerMode)mode)) return;
        var decks = _desk!.DuelDecks;
        if (lineup.Any(id => !decks.Any(d => d.Id == id))) return;
        StopDuel();
        _seat = new PlayerFeed(_files.Sources, decks, lineup, (PartnerMode)mode, _matchClock);
    }

    public Map ReadPartner(long revision)
    {
        if (!InDuel(revision) || _seat?.Recipe is not { } recipe) return new();
        return new ScoutPresenter(_desk!.Story).Show(_seat.Partner ?? new SeatCards(1, [], -1, false), recipe);
    }

    public Map ReadSeat(long revision) =>
        !_matchClock.Suspended && InDuel(revision) && _seat?.Read() is { } next ? PlayerPresenter.Show(next, _desk!.Story) : new();

    public Map ReadSeatFault(long revision) =>
        !_matchClock.Suspended && InDuel(revision) && _seat?.ReadFault() is { } fault
            ? PlayerPresenter.Show(fault, _desk!.Story) : new();

    // 预览只读当前真人席询问，不耗用票据，也不向原生房间提交操作。
    public Map PreviewMaterials(long revision, string session, long prompt, int[] choices)
    {
        if (!InDuel(revision) || _seat?.Preview(session, prompt, choices) is not { } plan) return new();
        return new Map
        {
            ["ready"] = plan.CanSubmit, ["selectable"] = plan.Selectable.ToArray(),
            ["totals"] = plan.Totals.ToArray(), ["truncated"] = plan.TotalsTruncated
        };
    }

    public bool Respond(long revision, string session, long prompt, int[] choices) =>
        !_matchClock.Suspended && InDuel(revision) && _seat?.Respond(new PlayerReply(session, prompt, choices)) == true;

    public void LeaveSeat(long revision)
    {
        if (InDuel(revision)) StopDuel();
    }

    private void StopDuel()
    {
        _seat?.Dispose();
        _seat = null;
    }
}
