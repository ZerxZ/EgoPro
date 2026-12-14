using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private static int? RetryTime(NpcScheduleRule rule, int minute, NpcVisit? prior) =>
        rule.FallbackStarts.Any(t => t > minute) ? prior?.RequestedAt ?? minute : null;

    // 热载、读档、同行和店员变更都在现有时钟入口核对。一旦来源失效，取消预约并撤下改约请求。
    private void ReconcileAttendance(NpcScheduleRule[] rules, long at)
    {
        var calendar = _state.NpcCalendar;
        int minute = (int)(at % 1440);
        foreach (var (id, visit) in calendar.Visits)
        {
            bool attending = visit.Status == NpcVisitStatus.Attending;
            bool reserved = visit.Status == NpcVisitStatus.Rescheduled;
            if (!attending && !reserved && visit.RequestedAt == null) continue;
            var rule = Array.Find(rules, r => r.Id == id);
            bool valid = rule != null && visit.Day == at / 1440 + 1 &&
                visit.Matches(rule) && rule.OccursOn(visit.Day, _state.OverworldSeed);
            if (valid && attending && minute >= visit.Start && minute < visit.End &&
                visit.Members.All(member => Resident(member)?.CurrentRoomId == visit.Room) &&
                CanAttend(rule!, visit.Day))
            {
                foreach (string member in visit.Members)
                    Attend(Resident(member)!, rule!, log: false);
                continue;
            }
            if (valid && reserved && minute <= visit.Start &&
                CanAttend(rule!.AtStart(visit.Start), visit.Day, preview: true)) continue;
            int? requested = valid ? RetryTime(rule!, minute, visit) : null;
            if (attending) ReleaseVisit(id, visit with { RequestedAt = requested }, NpcVisitStatus.Interrupted);
            else calendar.Visits[id] = visit with
            {
                Status = reserved ? NpcVisitStatus.Interrupted : visit.Status,
                RequestedAt = requested,
            };
        }
    }

    // 缺席者先释放占用。全部成员都有空才同时锁定，按原申请时刻、稳定 ID 排队。
    private void ArrangeRetries(NpcScheduleRule[] rules, int day, int minute)
    {
        var calendar = _state.NpcCalendar;
        var queue = calendar.Visits.Where(x => x.Value.Day == day && x.Value.RequestedAt != null &&
                x.Value.Status is NpcVisitStatus.Busy or NpcVisitStatus.Interrupted)
            .OrderBy(x => x.Value.RequestedAt).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
        if (queue.Length == 0) return;
        var held = calendar.PlanDay(rules, day, _state.OverworldSeed);
        foreach (var (id, visit) in queue)
        {
            var rule = Array.Find(rules, r => r.Id == id);
            if (rule == null || !visit.Matches(rule) || RetryTime(rule, minute, visit) == null)
            {
                calendar.Visits[id] = visit with { RequestedAt = null };
                continue;
            }
            foreach (int start in rule.FallbackStarts)
            {
                if (start <= minute) continue;
                var slot = rule.AtStart(start);
                if (held.Any(slot.ConflictsWith) || !CanAttend(slot, day, preview: true)) continue;
                calendar.Visits[id] = visit with
                {
                    Status = NpcVisitStatus.Rescheduled,
                    Start = slot.Start,
                    End = slot.End,
                    OriginalStart = rule.Start,
                    Seat = rule.Seat,
                };
                held.Add(slot);
                if (day == _state.Day && start > _state.MinuteOfDay)
                    AppendSystemEntry(_worldContent.FormatText("world.schedule.rebooked",
                        ("activity", ScheduleTitle(rule)), ("start", FormatMinute(start)),
                        ("end", FormatMinute(slot.End)), ("room", _roomsById[rule.Room].Name)));
                break;
            }
        }
    }
}
