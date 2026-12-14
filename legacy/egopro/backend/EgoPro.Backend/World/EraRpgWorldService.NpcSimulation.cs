namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private bool FocusedResident(string id) =>
        _state.SelectedTargetNpcId == id ||
        (_state.IsGroupInteractionMode && _state.InteractionMemberIds?.Contains(id) == true);

    private void SyncIdleCheckpoints()
    {
        var idle = _state.NpcCalendar.Idle ??= [];
        foreach (string id in idle.Keys.Where(id => !_worldContent.NpcSimulationLevels.ContainsKey(id) ||
                     Resident(id) == null || _openWorld.FindCharacter(id) == null).ToArray())
            idle.Remove(id);
        foreach (string id in _worldContent.NpcSimulationLevels.Keys)
        {
            if (idle.ContainsKey(id) || Resident(id) == null || _openWorld.FindCharacter(id) == null) continue;
            idle[id] = new() { StayUntil = ScheduleNow + _npcStayMinutes.GetValueOrDefault(id, 120) };
        }
    }

    private void WakeIdleResident(string id)
    {
        if (_state.NpcCalendar.Idle.TryGetValue(id, out var idle)) idle.NextAt = 0;
    }

    private void SetNpcStay(string id, int minutes)
    {
        _npcStayMinutes[id] = minutes;
        if (_state.NpcCalendar.Idle.TryGetValue(id, out var idle)) idle.StayUntil = ScheduleNow + minutes;
    }

    private HashSet<string>? UpcomingParticipants()
    {
        if (_state.NpcCalendar.Idle.Count == 0) return null;
        const int lead = 30;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var rules = PublicSchedules().ToArray();
        int lastDay = _state.Day + (_state.MinuteOfDay + lead) / 1440;
        for (int day = _state.Day; day <= lastDay; day++)
            foreach (var slot in _state.NpcCalendar.PlanDay(rules, day, _state.OverworldSeed))
                if (NpcCalendar.At(day, slot.Start) - ScheduleNow is > 0 and <= lead)
                    ids.UnionWith(slot.Members);
        return ids;
    }

    private bool ConsiderIdleAction(RpgNpcState npc, HashSet<string>? upcoming, out Random movement)
    {
        movement = _rng;
        if (!_state.NpcCalendar.Idle.TryGetValue(npc.Id, out var idle)) return true;
        int level = _worldContent.NpcSimulationLevels[npc.Id];
        if (npc.CurrentRoomId == _state.CurrentRoomId)
            level = Math.Min(level, FocusedResident(npc.Id) ? 1 : 3);
        if (upcoming?.Contains(npc.Id) == true) level = Math.Min(level, 2);
        if (!idle.Due(level, ScheduleNow, FieldPeriod().End)) return false;
        movement = NpcIdleCheckpoint.MovementRandom(npc.Id, _state.OverworldSeed, ScheduleNow);
        return true;
    }
}
