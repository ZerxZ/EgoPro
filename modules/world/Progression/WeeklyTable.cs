using EgoPro.Domain;
using EgoPro.Simulation;

namespace EgoPro.World;

internal sealed partial class DistrictVisits
{
    private readonly OutingCalendar _outings;

    public bool OpenToVisitors(string place) => place is "home" or "apartment" or "street" or "shop" ||
        _outings.Visits(place);

    public IEnumerable<PublicOuting> Forecast(Duelist player)
    {
        for (int offset = 0; offset < WorldMoment.DaysPerMonth && offset <= int.MaxValue - player.Day; offset++)
            foreach (var item in _outings.OnDay(player, player.Day + offset))
                if (offset > 0 || item.Minute >= player.Clock.Minute) yield return item;
    }

    public bool ValidMemories(Duelist player)
    {
        if (player.LastPracticeScene is { } pair && (!IsPractice(pair.Scene) || !_outings.Valid(player, pair))) return false;
        return player.OutingMemories != null && player.OutingMemories.All(kv => kv.Value != null &&
            kv.Value.Scene == kv.Key && !IsPractice(kv.Key) && _outings.Valid(player, kv.Value));
    }

    private bool IsPractice(string scene) => _routes.Values.Any(route => route.PracticeWith?.Scene == scene);

    public Duelist RememberTable(Duelist player, string? witnessedScene = null)
    {
        foreach (var active in _outings.OnDay(player, player.Day))
        {
            if (active.Minute != player.Clock.Minute ||
                witnessedScene != null && (active.Scene != witnessedScene || active.Place != player.Clock.Place)) continue;
            bool practice = IsPractice(active.Scene);
            var last = practice ? player.LastPracticeScene : player.OutingMemories.GetValueOrDefault(active.Scene);
            if (last?.Day == player.Day && last.Scene == active.Scene) continue;
            var memory = new PracticeMemory(player.Day, active.Minute, active.Scene, witnessedScene != null);
            player = practice ? player with { LastPracticeScene = memory } :
                player with { OutingMemories = player.OutingMemories.SetItem(active.Scene, memory) };
        }
        return player;
    }
}
