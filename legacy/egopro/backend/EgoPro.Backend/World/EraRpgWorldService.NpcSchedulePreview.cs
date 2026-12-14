using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    /// <summary>星讯显示正在进行或未来 30 个游戏日内最近的公开安排。预览不预约，也不推进模拟。</summary>
    public string GetNpcScheduleSummary(string npcId)
    {
        lock (_sync)
        {
            if (Resident(npcId) is not { IsFollowingPlayer: false, AssignedToShop: false } npc) return "";
            var rules = PublicSchedules().ToArray();
            if (!rules.Any(r => r.Members.Contains(npcId))) return "";
            for (int offset = 0; offset < 30; offset++)
            {
                int day = _state.Day + offset;
                foreach (var rule in _state.NpcCalendar.PlanDay(rules, day, _state.OverworldSeed))
                {
                    if (!rule.Members.Contains(npcId)) continue;
                    var visit = _state.NpcCalendar.CurrentVisit(rule.Id, day);
                    if (offset == 0 && rule.Start <= _state.MinuteOfDay)
                    {
                        if (visit?.Status != NpcVisitStatus.Attending) continue;
                    }
                    else if (!CanAttend(rule, day, preview: true)) continue;
                    string title = ScheduleTitle(rule);
                    if (visit?.OriginalStart != null && visit.Start != visit.OriginalStart)
                        title = _worldContent.FormatText("world.schedule.changed", ("activity", title));
                    return _worldContent.FormatText("world.schedule.summary",
                        ("name", CharacterShortName(npc)), ("day", day),
                        ("weekday", _worldContent.UiText(s_weekdays[(day - 1) % 7])),
                        ("start", FormatMinute(rule.Start)), ("end", FormatMinute(rule.End)),
                        ("room", _roomsById[rule.Room].Name), ("activity", title));
                }
            }
            return "";
        }
    }

    private string ScheduleTitle(NpcScheduleRule rule) =>
        _worldContent.UiText(rule.Label, _worldContent.UiText("world.schedule.fallback", _roomsById[rule.Room].Name));

    private static string FormatMinute(int minute) => $"{minute / 60:D2}:{minute % 60:D2}";
}
