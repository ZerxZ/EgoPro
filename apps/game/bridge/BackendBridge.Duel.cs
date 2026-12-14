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
        _seat = new PlayerFeed(_files.Sources, _desk!.DuelDecks, deckId, opponentId);
    }

    public Map ReadSeat(long revision) =>
        InDuel(revision) && _seat?.Read() is { } next ? PlayerPresenter.Show(next, _desk!.Story) : new();

    public bool Respond(long revision, string session, long prompt, int[] choices) =>
        InDuel(revision) && _seat?.Respond(new PlayerReply(session, prompt, choices)) == true;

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
