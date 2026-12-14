using static EgoPro.Simulation.WorldMoment;

namespace EgoPro.Simulation;

internal static class PlanRequirements
{
    internal static Dictionary<string, Resident> Validate(DistrictPlan plan)
    {
        if (plan.Residents.IsDefault || plan.Schedules.IsDefault || plan.Leases.IsDefault)
            throw new InvalidDataException("未提供居民、日程或租约集合");
        var residents = new Dictionary<string, Resident>(StringComparer.Ordinal);
        foreach (var person in plan.Residents)
            if (string.IsNullOrWhiteSpace(person?.Id) || string.IsNullOrWhiteSpace(person.BaseRoom) ||
                person.ProtectedUntil < 0 || !residents.TryAdd(person.Id, person))
                throw new InvalidDataException($"重复或无效的居民 {person?.Id}");

        var rules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in plan.Schedules)
        {
            if (string.IsNullOrWhiteSpace(rule?.Id) || !rules.Add(rule.Id) || !ValidSlot(rule) ||
                rule.Members.IsDefaultOrEmpty || rule.Members.Distinct().Count() != rule.Members.Length ||
                rule.Members.Any(id => id is null || !residents.ContainsKey(id)))
                throw new InvalidDataException($"重复或无效的日程 {rule?.Id}");
        }
        return residents;
    }

    private static bool ValidSlot(Schedule rule)
    {
        if (rule.Repeat is null || !rule.Repeat.IsValid() || string.IsNullOrWhiteSpace(rule.Room) ||
            rule.Seat is null || rule.Priority is < 0 or > 100 || rule.Chance is < 0 or > 100 ||
            rule.Start is < 0 or >= MinutesPerDay || rule.Duration is <= 0 or > MinutesPerDay)
            return false;
        if (rule.Shift) return rule.Alternatives.IsDefaultOrEmpty && rule.Chance == 100;
        if (rule.Start + rule.Duration > MinutesPerDay) return false;
        if (rule.Alternatives.IsDefaultOrEmpty) return true;
        int previous = rule.Start;
        foreach (int minute in rule.Alternatives)
        {
            if (minute <= previous || minute > MinutesPerDay - rule.Duration) return false;
            previous = minute;
        }
        return true;
    }
}
