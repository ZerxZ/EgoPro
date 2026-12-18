using EgoPro.Domain;

namespace EgoPro.World;

internal sealed partial class DistrictVisits
{
    // 一次练牌只占用一个公开时段。已约给玩家的座位优先，晚场仍撞期就停一周。
    private sealed record Table(string Host, WeeklyPractice Plan, int Minute)
    {
        public bool Includes(string id) => Host == id || Plan.Partner == id;
    }

    private Table? WeeklyTable(Duelist player, int day)
    {
        int weekday = (day - 1) % 7 + 1;
        var host = _routes.Values.FirstOrDefault(r => r.PracticeWith?.Weekday == weekday);
        if (host?.PracticeWith is not { } pair || !_routes.TryGetValue(pair.Partner, out var partner) ||
            !player.RivalDecks.ContainsKey(host.Id) || !player.RivalDecks.ContainsKey(pair.Partner)) return null;
        var appointments = day == player.Day ? player.Appointments :
            day == (long)player.Day + 1 ? player.Upcoming : [];
        for (int slot = 1; slot < Times.Length; slot++)
        {
            var table = new Table(host.Id, pair, Times[slot]);
            if (appointments.Any(b => b.Minute == table.Minute && table.Includes(b.RivalId))) continue;
            if (day == player.Day && player.Journal.Staff.Today.Any(s => s.Minute == table.Minute && table.Includes(s.Worker))) continue;
            // 居家、外出等非公开时段不挪作牌桌时间。
            if ((weekday >= 6 ? host.Weekends : host.Weekdays)[slot] != "away" &&
                (weekday >= 6 ? partner.Weekends : partner.Weekdays)[slot] != "away") return table;
        }
        return null;
    }

    public bool ValidMemory(Duelist player, PracticeMemory memory) =>
        memory.Day > 0 && memory.Day <= player.Day && Times.IndexOf(memory.Minute) > 0 &&
        (memory.Day < player.Day || memory.Minute <= player.Clock.Minute &&
            WeeklyTable(player, player.Day)?.Minute == memory.Minute) &&
        _routes.Values.Any(r => r.PracticeWith is { } pair &&
            pair.Scene == memory.Scene && pair.Weekday == (memory.Day - 1) % 7 + 1);

    public Duelist RememberTable(Duelist player, string? witnessedScene = null)
    {
        if (WeeklyTable(player, player.Day) is not { } table || table.Minute != player.Clock.Minute ||
            player.LastPracticeScene?.Day == player.Day ||
            witnessedScene != null && (table.Plan.Scene != witnessedScene || player.Clock.Place != "shop"))
            return player;
        return player with { LastPracticeScene = new(player.Day, table.Minute, table.Plan.Scene, witnessedScene != null) };
    }
}
