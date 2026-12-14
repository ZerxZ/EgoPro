using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private long ScheduleNow => NpcCalendar.At(_state.Day, _state.MinuteOfDay);

    private RpgNpcState? Resident(string id) =>
        _state.Npcs.Find(n => n.Id == id && n.IsUnlocked && !n.IsCardSpirit);

    private IEnumerable<NpcScheduleRule> PublicSchedules() =>
        _worldContent.NpcSchedules.Where(r => _roomsById.ContainsKey(r.Room) &&
            r.Members.All(id => Resident(id) != null && _openWorld.FindCharacter(id) != null));

    private bool CanAttend(NpcScheduleRule rule, int day, bool preview = false)
    {
        long start = NpcCalendar.At(day, rule.Start);
        foreach (string id in rule.Members)
        {
            if (Resident(id) is not { IsFollowingPlayer: false, AssignedToShop: false } npc) return false;
            if (npc.CurrentRoomId == rule.Room) continue;
            if (_state.NpcCalendar.ProtectedUntil.GetValueOrDefault(id) > start) return false;
            if (!preview && npc.CurrentRoomId == _state.CurrentRoomId && FocusedResident(id)) return false;
        }
        return true;
    }

    private void ProtectScheduleMember(string id, int minutes)
    {
        if (minutes <= 0 || !_worldContent.NpcSchedules.Any(r => r.Members.Contains(id))) return;
        var locks = (_state.NpcCalendar ??= new()).ProtectedUntil ??= [];
        locks[id] = Math.Max(locks.GetValueOrDefault(id), ScheduleNow + minutes);
    }

    // elapsed 为实际跨过的游戏分钟数。读档、重载只恢复当下，绝不回填过去的出席。
    private void AdvanceNpcSchedulesLocked(int elapsed = 0, bool log = false)
    {
        var calendar = _state.NpcCalendar;
        if (_worldContent.NpcSchedules.Count == 0 && calendar.Visits.Count == 0 && calendar.ProtectedUntil.Count == 0) return;
        var rules = PublicSchedules().ToArray();
        long now = ScheduleNow, since = Math.Max(0, now - elapsed);
        ReconcileAttendance(rules, since);
        for (long cursor = since / 1440 + 1; cursor <= _state.Day; cursor++)
        {
            int day = (int)cursor;
            long midnight = NpcCalendar.At(day, 0);
            var today = rules.Where(r => r.OccursOn(day, _state.OverworldSeed)).ToArray();
            int from = (int)Math.Max(-1, since - midnight);
            int until = (int)Math.Min(1440, now - midnight);
            if (from >= 0) ArrangeRetries(today, day, from);

            // 只访问主时刻和备用时刻。读档没有经过时间，仅接回当前尚未结束的活动。
            if (elapsed == 0) BeginVisits(today, day, until, now, log, restoring: true);
            else
            {
                var starts = today.SelectMany(r => r.FallbackStarts.Prepend(r.Start))
                    .Where(t => t > from && t <= until).Distinct().Order();
                foreach (int minute in starts)
                {
                    FinishVisits(day, minute);
                    BeginVisits(today, day, minute, now, log, restoring: false);
                }
            }
            FinishVisits(day, until);
        }
        foreach (var id in calendar.ProtectedUntil.Where(x => x.Value <= now).Select(x => x.Key).ToArray())
            calendar.ProtectedUntil.Remove(id);
        calendar.Recent.RemoveAll(x => x.Day < _state.Day - 1);
    }

    private void BeginVisits(NpcScheduleRule[] rules, int day, int minute, long now, bool log, bool restoring)
    {
        var calendar = _state.NpcCalendar;
        var winners = calendar.PlanDay(rules, day, _state.OverworldSeed).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var original in rules.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            var prior = calendar.CurrentVisit(original.Id, day);
            if (prior != null && prior.Status != NpcVisitStatus.Rescheduled) continue;
            var slot = prior == null ? original : original.AtStart(prior.Start);
            if (restoring ? minute < slot.Start || minute >= slot.End : slot.Start != minute) continue;
            // 即使没有备用时间也要记下错过的原场，读档时不可在竞争者离场后补进半场。
            bool present = winners.Contains(slot.Id) && CanAttend(slot, day);
            var visit = new NpcVisit(day, slot.Start, slot.End, slot.Room, slot.Members.ToArray(),
                present ? NpcVisitStatus.Attending : NpcVisitStatus.Busy,
                calendar.Visits.GetValueOrDefault(slot.Id)?.CompletedCount ?? 0)
            {
                OriginalStart = original.Start,
                Seat = original.Seat,
                RequestedAt = present ? null : RetryTime(original, minute, prior),
            };
            calendar.Visits[slot.Id] = visit;
            if (present)
                foreach (string id in slot.Members)
                    Attend(Resident(id)!, slot, log && NpcCalendar.At(day, slot.End) > now);
        }
        ArrangeRetries(rules, day, minute);
    }

    private void FinishVisits(int day, int minute)
    {
        foreach (var (id, visit) in _state.NpcCalendar.Visits)
            if (visit.Day == day && visit.Status == NpcVisitStatus.Attending && visit.End <= minute)
                ReleaseVisit(id, visit, NpcVisitStatus.Completed);
    }

    private void Attend(RpgNpcState npc, NpcScheduleRule rule, bool log)
    {
        var room = _roomsById[rule.Room];
        string from = npc.CurrentRoomId;
        npc.CurrentRoomId = room.Id;
        npc.ThoughtTag = ScheduleTitle(rule);
        npc.CurrentJob = room.PoiKind switch
        {
            RpgRoomPoiKind.ArenaCourt => RpgNpcJobKind.SeekDuelArena,
            RpgRoomPoiKind.ShopCounter => RpgNpcJobKind.VisitCardShop,
            RpgRoomPoiKind.ShelterRest => RpgNpcJobKind.RestAtShelter,
            _ => RpgNpcJobKind.WanderSocialize,
        };
        if (!log || from == room.Id) return;
        if (_state.CurrentRoomId == room.Id)
            AppendSystemEntry(_worldContent.FormatText("world.routine.enter", ("npc", CharacterName(npc)),
                ("dest", room.Name), ("thoughtTag", npc.ThoughtTag)));
        else if (_state.CurrentRoomId == from)
            AppendSystemEntry(_worldContent.FormatText("world.routine.leave", ("npc", CharacterName(npc)), ("dest", room.Name)));
    }

    private void ReleaseVisit(string ruleId, NpcVisit visit, NpcVisitStatus status)
    {
        if (status == NpcVisitStatus.Completed)
            _state.NpcCalendar.Recent.Add(new(ruleId, visit.Day, visit.Members));
        _state.NpcCalendar.Visits[ruleId] = visit with
        {
            Status = status,
            CompletedCount = visit.CompletedCount + (status == NpcVisitStatus.Completed ? 1 : 0),
        };
        foreach (string id in visit.Members)
        {
            WakeIdleResident(id);
            if (Resident(id) is not { IsFollowingPlayer: false, AssignedToShop: false } npc || npc.CurrentRoomId != visit.Room) continue;
            if (!_roomsById.ContainsKey(npc.CurrentRoomId))
                npc.CurrentRoomId = ResolveCanonicalHomeRoomLocked(npc) ?? StartRoomId();
            npc.CurrentJob = RpgNpcJobKind.WanderSocialize;
            npc.ThoughtTag = _worldContent.UiText("world.routine.social");
        }
    }
}
