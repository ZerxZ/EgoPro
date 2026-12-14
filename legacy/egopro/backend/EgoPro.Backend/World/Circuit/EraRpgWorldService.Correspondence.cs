namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    // 由当前语言包重新排版往来记录，历史选项不再执行脚本。
    public IReadOnlyList<CircuitLine> GetCircuitHistory()
    {
        lock (_sync)
        {
            var rows = new List<CircuitLine>();
            string sender = _playerProfileProvider().Name;
            string rider = ContactName("hayate"), archivist = ContactName("shiori");
            foreach (var item in Circuit.Replies)
            {
                string date = CircuitText("date", ("day", item.Day), ("time", $"{item.Minute / 60:00}:{item.Minute % 60:00}"));
                rows.Add(new(item.Page == "hayate" ? rider : archivist, CircuitText("line." + item.Node), date, false));
                rows.Add(new(sender, CircuitText("action." + item.Action), date, true));
            }
            string current = Circuit.Invitation == "learned" && Circuit.Licenses.Count > 0 ? "licensed" : Circuit.Invitation;
            rows.Add(new(rider, CircuitText("line." + current), CircuitText("latest"), false));
            rows.Add(new(archivist, CircuitText("line." + Circuit.Investigation), CircuitText("latest"), false));
            foreach (var (index, season) in Circuit.Seasons.OrderByDescending(pair => pair.Key))
            {
                if (!season.Registered) continue;
                string series = CircuitText("series", ("year", index / 4 + 1), ("name", CircuitText($"season.{index % 4}")));
                string score = CircuitText("score", ("matches", season.Matches), ("wins", season.Wins), ("score", season.Score));
                rows.Add(new(CircuitText("office"), score, series, false));
            }
            return rows;
        }
    }
}
