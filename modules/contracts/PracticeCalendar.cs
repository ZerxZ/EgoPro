using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace EgoPro.Domain;

public sealed record PracticeMemory(int Day, int Minute, string Scene, bool Witnessed);

// 日历按人改动，按时间展示。档案中的首项和其余项始终由同一个方法拆分保存。
public sealed partial record Duelist
{
    public PracticeMemory? LastPracticeScene { get; init; }
    // 每项公开活动只保留最近一次实际发生的记录，读完旁听对白才算亲历。
    public ImmutableDictionary<string, PracticeMemory> OutingMemories { get; init; } =
        ImmutableDictionary<string, PracticeMemory>.Empty;
    public ImmutableArray<PracticeBooking> MorePractice { get; init; } = [];
    public ImmutableArray<PracticeBooking> MoreYesterday { get; init; } = [];
    public ImmutableArray<PracticeBooking> MoreTomorrow { get; init; } = [];

    [JsonIgnore] public IEnumerable<PracticeBooking> Appointments => Entries(Practice, MorePractice);
    [JsonIgnore] public IEnumerable<PracticeBooking> Previous => Entries(YesterdayPractice, MoreYesterday);
    [JsonIgnore] public IEnumerable<PracticeBooking> Upcoming => Entries(TomorrowPractice, MoreTomorrow);

    private static IEnumerable<PracticeBooking> Entries(PracticeBooking? first, ImmutableArray<PracticeBooking> rest) =>
        first == null ? rest : rest.Prepend(first);

    public bool Reserved(string id, int minute) => Appointments.Any(b => b.Reserves(id, minute));

    public Duelist Reschedule(string id, PracticeBooking? today, PracticeBooking? tomorrow)
    {
        static PracticeBooking[] Replace(IEnumerable<PracticeBooking> source, string rival, PracticeBooking? value) =>
            [.. source.Where(b => b.RivalId != rival).Concat(value == null ? [] : [value]).OrderBy(b => b.Minute)];
        var current = Replace(Appointments, id, today);
        var next = Replace(Upcoming, id, tomorrow);
        return this with
        {
            Practice = current.FirstOrDefault(), MorePractice = [.. current.Skip(1)],
            TomorrowPractice = next.FirstOrDefault(), MoreTomorrow = [.. next.Skip(1)]
        };
    }

    public Duelist ClosePracticePeriod() =>
        Appointments.FirstOrDefault(b => b.State == PracticeState.Booked && b.Minute == Clock.Minute) is { } pending
            ? Reschedule(pending.RivalId, pending.Close(), null) : this;

    public Duelist AdvancePracticeDay() => this with
    {
        YesterdayPractice = Practice?.Close(), MoreYesterday = [.. MorePractice.Select(b => b.Close())],
        Practice = TomorrowPractice, MorePractice = MoreTomorrow, TomorrowPractice = null, MoreTomorrow = []
    };
}
