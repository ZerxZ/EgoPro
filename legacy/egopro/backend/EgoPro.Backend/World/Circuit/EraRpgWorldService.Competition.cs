namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    internal bool IsCurrentCircuitSeat(string stamp)
    {
        lock (_sync) return stamp == CircuitStamp;
    }

    internal (int Licenses, bool Closed, bool Loan, bool Owned) GetCircuitMilestones()
    {
        lock (_sync)
            return (Circuit.Licenses.Count, InquiryClosed,
                Circuit.Seasons.Values.Any(s => s.LoanVictory), Circuit.Seasons.Values.Any(s => s.OwnedVictory));
    }

    // 比赛参数在签发时冻结。比赛中途热载不能改变这一局的奖励和时长。
    public CircuitBout? PrepareCircuitBout(string stamp)
    {
        lock (_sync)
        {
            if (stamp != CircuitStamp || !Circuit.Seasons.TryGetValue(Quarter, out var entry) ||
                !entry.Registered || !Window(entry).Playable) return null;
            int minutes = CircuitNumber("circuit_cup", "minutes");
            int award = CircuitNumber("circuit_points", entry.Wins);
            string loan = LoanId(entry);
            string rival = OpponentDeck(entry);
            string opponent = CupDeckName(rival);
            if (minutes is < 1 or > 240 || award is < 0 or > 1000 ||
                CupDeckName(loan).Length == 0 || opponent.Length == 0) return null;
            return new(stamp, Quarter, entry.Wins, loan, rival, opponent, award, minutes);
        }
    }

    internal ExplorationActionOutcome ResolveCircuitBout(WorldDuelReturn result)
    {
        lock (_sync)
        {
            if (result.Context.Circuit is not { } bout || bout.Stamp != CircuitStamp || bout.Season != Quarter ||
                !Circuit.Seasons.TryGetValue(Quarter, out var entry) || !entry.Registered || entry.Wins != bout.Wins)
                return FailCommand(CircuitText("changed"));
            entry.Matches++;
            _state.TotalDuelsPlayed++;
            if (result.Won)
            {
                if (bout.Owned) entry.OwnedVictory = true;
                else entry.LoanVictory = true;
                entry.Wins++;
                entry.Score += bout.Award;
                _state.TotalDuelsWon++;
            }
            entry.LastResult = result.Draw ? "draw" : result.Won ? "win" : "loss";
            _state.ScriptFlags["circuit.wc.result"] = entry.LastResult;
            _state.ScriptFlags["circuit.wc.wins"] = entry.Wins.ToString();
            return CommitCircuit(SeasonTitle() + CircuitText("result." + entry.LastResult), bout.Minutes);
        }
    }
}
