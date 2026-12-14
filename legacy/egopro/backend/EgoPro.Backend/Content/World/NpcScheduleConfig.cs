using System.Globalization;
using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("npc_schedule", Description = "居民公开日程。成员使用逗号分隔的 ID，时刻用 HH:mm。")]
public sealed partial class NpcScheduleConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public bool Enabled { get; set; } = true;
    public string Members { get; set; } = "";
    public string Room { get; set; } = "";
    public string Seat { get; set; } = "";
    public string Label { get; set; } = "";
    public string Period { get; set; } = "daily";
    public int FirstDay { get; set; } = 1;
    public int Interval { get; set; } = 1;
    public int Month { get; set; }
    public int Day { get; set; }
    public int Week { get; set; }
    public int Weekday { get; set; }
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public string FallbackStarts { get; set; } = "";
    public int Priority { get; set; }
    public int Chance { get; set; } = 100;
    internal string SourcePath = "";

    // 验证最终合并结果，允许 Mod 只改一个字段。
    internal NpcScheduleRule? ToDef(List<string> diagnostics)
    {
        if (!Enabled) return null;
        var members = Members.Split(',', StringSplitOptions.TrimEntries);
        if (members.Any(string.IsNullOrEmpty) || members.Distinct(StringComparer.OrdinalIgnoreCase).Count() != members.Length)
            return Invalid("members 必须是互不重复的角色 ID");
        if (string.IsNullOrWhiteSpace(Room) || string.IsNullOrWhiteSpace(Label))
            return Invalid("需要 room 和 label 文本键");
        int start = Minute(Start), end = End == "24:00" ? 1440 : Minute(End);
        if (start < 0 || start >= end)
            return Invalid("需要同日 HH:mm 起止时刻，结束可用 24:00");
        var alternatives = new List<int>();
        if (!string.IsNullOrWhiteSpace(FallbackStarts))
        {
            foreach (var time in FallbackStarts.Split(',', StringSplitOptions.TrimEntries))
            {
                int next = Minute(time);
                if (next <= (alternatives.Count == 0 ? start : alternatives[^1]) || next + end - start > 1440)
                    return Invalid("fallback_starts 需要比原时刻晚、严格递增、整场能在当日完成的 HH:mm 列表");
                alternatives.Add(next);
            }
        }
        if (FirstDay < 1 || Interval < 1 || Priority is < 0 or > 100 || Chance is < 0 or > 100)
            return Invalid("first_day 和 interval 至少为 1，priority 与 chance 范围为 0–100");
        if (!ValidCalendar())
            return Invalid("周期与日期不匹配。月内日为 1–30，星期为 1–7，周次为 1–5 或 -1");

        return new(Key, members, Room.Trim(), Seat.Trim(), Label.Trim(), Period, FirstDay, Interval,
            Month, Day, Week, Weekday, start, end, Priority, Chance) { FallbackStarts = alternatives.ToArray() };

        NpcScheduleRule? Invalid(string message)
        {
            diagnostics.Add($"{SourcePath} npc_schedule({Key}) {message}");
            return null;
        }
    }

    private bool ValidCalendar()
    {
        bool dated = Day is >= 1 and <= 30 && Week == 0 && Weekday == 0;
        bool nth = Day == 0 && Week is -1 or (>= 1 and <= 5) && Weekday is >= 1 and <= 7;
        return Period switch
        {
            "once" or "daily" => Month == 0 && Day == 0 && Week == 0 && Weekday == 0 && (Period != "once" || Interval == 1),
            "weekly" => Month == 0 && Day == 0 && Week == 0 && Weekday is >= 1 and <= 7,
            "monthly" => Month == 0 && (dated || nth),
            "yearly" => Month is >= 1 and <= 12 && (dated || nth),
            _ => false,
        };
    }

    private static int Minute(string value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.Hour * 60 + time.Minute : -1;
}

public sealed partial class EraGameContentSnapshot
{
    public IReadOnlyList<NpcScheduleRule> NpcSchedules { get; init; } = [];
}
