using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private PlayerFeed? _seat;
    private bool _familyCardSeen;

    private bool InDuel(long revision) => _desk?.Area == Area.Duel && _desk.Revision == revision;

    public void Play(long revision, string deckId, string opponentId)
    {
        if (!InDuel(revision) || _files is null || FreeDuel || _desk!.FamilyPractice != null) return;
        if (_desk!.Borrowed is { } round && (_seat != null || !round.Matches(deckId, opponentId))) return;
        if (_desk.LocalTrial && _authorizedTrial != revision) return;
        if (_desk.LocalTrial && _desk.Borrowed == null &&
            (deckId != _desk.TrialDeck?.Id || !_desk.Workshop.Playable.Any(deck => deck.Id == opponentId))) return;
        StopDuel();
        _authorizedTrial = null;
        if (_desk.Borrowed != null) _recording = new();
        _seat = new PlayerFeed(_files.Sources, _desk.DuelDecks, deckId, opponentId, _matchClock,
            _recording == null ? null : _recording.Capture, _desk.LocalTrial ? _trialSource : null);
    }

    public void PlayTag(long revision, string[] lineup, int mode)
    {
        if (!InDuel(revision) || _files is null || FreeDuel || _desk!.Borrowed != null || _desk.LocalTrial || lineup.Length != 4 ||
            !Enum.IsDefined((PartnerMode)mode)) return;
        var decks = _desk!.DuelDecks;
        if (_desk.FamilyPractice != null &&
            (mode != (int)PartnerMode.Independent || !lineup.SequenceEqual(decks.Select(d => d.Id)))) return;
        if (lineup.Any(id => !decks.Any(d => d.Id == id))) return;
        StopDuel();
        _seat = new PlayerFeed(_files.Sources, decks, lineup, (PartnerMode)mode, _matchClock);
    }

    public Map ReadPartner(long revision)
    {
        if (!InDuel(revision) || _seat?.Recipe is not { } recipe) return new();
        return new ScoutPresenter(_desk!.Story, _freeSource, mixed: true)
            .Show(_seat.Partner ?? new SeatCards(1, [], -1, false), recipe);
    }

    public Map ReadSeat(long revision)
    {
        if (_matchClock.Suspended || !InDuel(revision) || _seat?.Read() is not { } next) return new();
        var source = _desk!.LocalTrial ? _trialSource : _freeSource;
        var view = PlayerPresenter.Show(next, _desk.Story, source == null ? null : source.Card);
        if (_desk.FamilyPractice is { } team)
        {
            // 只记我方台面确实亮过的牌。公开场格不足以证明是哪位搭档打出的。
            if (!_familyCardSeen && next.Frame?.Board.TeamA is { } side)
                _familyCardSeen = side.Monsters.Concat(side.Spells).Any(c => !c.FaceDown && c.Code == team.Keepsake);
            if (next.Result != null)
                view["family_note"] = _desk.Story.Pack.Texts[_familyCardSeen ? "family_deck.seen" : "family_deck.after"]
                    .Replace("{card}", _desk.Story.Cards[team.Keepsake].Name).Replace("{name}", team.Daughter);
            return view;
        }
        if (next.Result is not { } report) return view;
        if (_desk.LocalTrial) view["local_trial"] = true;
        if (_desk.Borrowed is not { } round) return view;

        // 仅本页当前真人房间的完整终场可落盘。前端没有上报胜负、回合或 DP 的接口。
        var outcome = report.Winner switch
        {
            Outcome.TeamA => ChallengeOutcome.Win,
            Outcome.TeamB => ChallengeOutcome.Loss,
            Outcome.Draw => ChallengeOutcome.Draw,
            _ => throw new InvalidDataException()
        };
        try
        {
            round.Finish(report.Session, outcome, report.Turns);
            CommitRecording();
        }
        catch (CampaignException ex) { view["save_error"] = ex.Key; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            view["save_error"] = "error.io";
        }
        view["earned"] = _desk.Story.Table!.Earned ?? 0;
        if (!round.Personal && _desk.Story.Table.Earned > 0 && _desk.Story.Pack.Booster is { } booster)
            view["reward_pack"] = booster.Name;
        return view;
    }

    public Map ReadSeatFault(long revision)
    {
        if (_matchClock.Suspended || !InDuel(revision) || _seat?.ReadFault() is not { } fault) return new();
        var source = _desk!.LocalTrial ? _trialSource : _freeSource;
        return PlayerPresenter.Show(fault, _desk.Story, source == null ? null : source.Card);
    }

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
        _familyCardSeen = false;
        _freePlay.Cancel();
        _freeSource = null;
        _recording = null;
        _seat?.Dispose();
        _seat = null;
    }
}
