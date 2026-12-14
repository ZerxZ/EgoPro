namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private int Quarter => (Math.Max(1, _state.Day) - 1) / 90;
    private int SeasonDay => (Math.Max(1, _state.Day) - 1) % 90 + 1;
    private string SeasonTitle() => CircuitText("season", ("year", Quarter / 4 + 1),
        ("name", CircuitText($"season.{Quarter % 4}")), ("day", SeasonDay));

    private sealed record CupWindow(string Key, int Start, int End, bool Playable);

    private CupWindow Window(CircuitSeason entry)
    {
        int open = CircuitNumber("circuit_cup", "qualifiers");
        int region = CircuitNumber("circuit_cup", "region");
        int finals = CircuitNumber("circuit_cup", "finals");
        if (!(open > 0 && open < region && region < finals && finals <= 90))
            return new("offline", 0, 0, false);
        var round = entry.Wins switch
        {
            0 or 1 => new CupWindow("open", 1, open, true),
            2 => new CupWindow("region", open + 1, region, true),
            3 => new CupWindow("semi", region + 1, finals, true),
            4 => new CupWindow("final", region + 1, finals, true),
            _ => new CupWindow("winner", 1, finals, false)
        };
        if (SeasonDay > round.End && round.Playable) return new("closed", 0, 0, false);
        return round with { Playable = round.Playable && SeasonDay >= round.Start };
    }

    private string LoanId(CircuitSeason entry) => CircuitRule("circuit_loan", entry.Loan);
    private string OpponentDeck(CircuitSeason entry) => CircuitRule("circuit_opponent", entry.Wins);

    private string CupDeckName(string deckId)
    {
        var deck = _worldContent.StarterDecks.FirstOrDefault(d => d.Id == deckId &&
            d.MainCardCodes.Count is >= 40 and <= 60 && d.ExtraCardCodes.Count <= 15 && d.SideCardCodes.Count <= 15);
        return deck is null ? "" : _worldContent.UiText($"deck.{deckId}.title", deck.Title);
    }

    private Dispatch CupPage()
    {
        var entry = Circuit.Seasons.GetValueOrDefault(Quarter) ?? new();
        var window = Window(entry);
        string loan = CupDeckName(LoanId(entry));
        string opponent = CupDeckName(OpponentDeck(entry));
        bool ready = loan.Length > 0 && opponent.Length > 0;
        var options = new List<CircuitOption>();
        if (window.Playable && ready)
            options.Add(entry.Registered ? Option("duel", "duel") : Option("join"));
        if (window.Playable) options.Add(Option("rotate"));
        if (HasCupReport && !InquiryClosed) options.Add(Option("investigate", "academy"));
        int score = Circuit.Seasons.Where(p => p.Key / 4 == Quarter / 4 && p.Key <= Quarter).Sum(p => p.Value.Score);
        string note = CircuitText("standing", ("matches", entry.Matches), ("points", entry.Score), ("total", score));
        if (entry.LastResult.Length != 0) note += CircuitText("result." + entry.LastResult);
        else if (Circuit.Seasons.TryGetValue(Quarter - 1, out var previous))
            note += CircuitText("previous", ("points", previous.Score));
        string title = CircuitText("round." + window.Key);
        string state = !ready ? "offline" : window.Key is "closed" or "winner" or "offline" ? window.Key :
            !window.Playable ? "wait" : entry.Registered ? "duel" : "join";
        string body = CircuitText("cup." + state, ("start", window.Start), ("end", window.End),
            ("deck", loan), ("opponent", opponent), ("minutes", CircuitNumber("circuit_cup", "minutes")));
        return new("arena", title, SeasonTitle(), CircuitText("office"), body, note, options.ToArray(),
            CircuitText("wins", ("count", entry.Wins)), entry.Wins, 5);
    }

    private ExplorationActionOutcome EnterCup(string action)
    {
        if (action is not ("rotate" or "join")) return FailCommand(CircuitText("changed"));
        if (!Circuit.Seasons.TryGetValue(Quarter, out var entry)) Circuit.Seasons[Quarter] = entry = new();
        if (action == "rotate") entry.Loan = (entry.Loan + 1) % 3;
        else entry.Registered = true;
        return CommitCircuit(CircuitText("action." + action) + " · " + CupDeckName(LoanId(entry)));
    }
}
