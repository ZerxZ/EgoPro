using EgoPro.Headless;

if (args is ["--help"] or ["-h"])
{
    Console.WriteLine("EgoPro.Headless [--project content/projects/starcity] [--mode single|tag|both] [--rounds 1..100] [--start 卡组ID | --seats A1,B1 或 A1,A2,B1,B2]");
    return 0;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
try
{
    var options = RunOptions.Parse(args);
    var arena = DuelProject.Open(options.Root);
    Console.WriteLine($"engine=native cards={arena.CardCount} decks={arena.DeckIds.Count}");
    var ids = arena.DeckIds.ToArray();
    Console.WriteLine($"roster={string.Join(",", ids)}");
    int first = options.Start == null ? 0 : Array.IndexOf(ids, options.Start);
    if (first < 0) throw new ArgumentException($"未知起始卡组 {options.Start}");
    if (options.Seats is { } fixedSeats && fixedSeats.Any(id => !arena.DeckIds.Contains(id)))
        throw new ArgumentException("指定席位的卡组不存在，请核对 roster。");
    for (int i = 0; i < options.Rounds; i++)
    {
        if (options.Seats != null)
        {
            await Play(options.Seats);
            continue;
        }
        string Deck(int offset) => ids[(first + i + offset) % ids.Length];
        if (options.Mode is "single" or "both") await Play([Deck(0), Deck(1)]);
        if (options.Mode is "tag" or "both") await Play([Deck(0), Deck(2), Deck(1), Deck(3)]);
    }
    return 0;

    async Task Play(string[] decks)
    {
        Console.WriteLine($"lineup={string.Join(",", decks)}");
        var actors = new SortedDictionary<int, int>();
        int lastWait = 0;
        var result = await arena.WatchAsync(decks, stop.Token, frame => actors[frame.Turn] = frame.ActiveSeat,
            progress =>
            {
                int interval = (int)progress.WaitTime.TotalSeconds / 3;
                if (interval > lastWait)
                {
                    string waiting = progress.WaitingSeats.IsEmpty ? "protocol" : "ai:" + string.Join(",", progress.WaitingSeats);
                    Console.WriteLine($"session={progress.Session} waiting={waiting} seconds={(int)progress.WaitTime.TotalSeconds}");
                }
                lastWait = interval;
            });
        Console.WriteLine($"session={result.Session} mode={(decks.Length == 4 ? "tag" : "single")} " +
            $"first={result.FirstTeam} actors={string.Join(",", Enumerable.Range(1, result.Turns).Select(turn => actors.GetValueOrDefault(turn, -1)))} " +
            $"winner={result.Winner} reason={result.Reason} lp={result.TeamALp}/{result.TeamBLp} " +
            $"turns={result.Turns} summons={result.Summons} chains={result.Chains} attacks={result.Attacks} " +
            $"empty={result.EmptyTurns}/{result.CompletedTurns} checkedDraws={result.CheckedDraws} spectatorPrompts={result.SpectatorPrompts}");
        foreach (var seat in result.Seats)
            Console.WriteLine($"  #{seat.Seat} WindBot requests={seat.Requests} replies={seat.Replies} " +
                $"retry={seat.Retries} actions={seat.Actions} pending={seat.Pending}");
    }
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("本场已取消，不计入胜负。");
    return 130;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
