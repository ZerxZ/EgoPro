using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("district_event", Description = "街区公开活动，ID 与独立场景同名。时间为当天分钟")]
public sealed partial class DistrictEventConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(IsArray = true)] public List<string> Members { get; set; } = [];
    [EraConfigField] public string Place { get; set; } = "";
    [EraConfigField] public string Seat { get; set; } = "";
    [EraConfigField] public string Cadence { get; set; } = "";
    [EraConfigField] public int FirstDay { get; set; } = 1;
    [EraConfigField] public int Interval { get; set; } = 1;
    [EraConfigField] public int Weekday { get; set; }
    [EraConfigField(IsArray = true, Description = "月内第几个指定星期，-1 为最后一个")]
    public List<int> Weeks { get; set; } = [];
    [EraConfigField] public int Month { get; set; }
    [EraConfigField] public int Minute { get; set; }
    [EraConfigField] public int Fallback { get; set; }
    [EraConfigField] [EraRange(0, 100)] public int Priority { get; set; }

    internal static DistrictEvent Read(string path, ConfigDecl source)
    {
        if (source.Key is not { } key || !ContentIds.Valid(key) || path != $"data/outings/{key}.erc")
            throw new InvalidDataException($"{path} 街区活动应放在 data/outings/<场景 ID>.erc");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in source.Entries)
        {
            if (!seen.Add(field.Key)) throw new InvalidDataException($"{path} 重复活动字段 {field.Key}");
            if (field.Key is "place" or "seat" or "cadence" &&
                EraConfigAstReader.TryReadString(field.Value, out string id) && ContentIds.Valid(id)) continue;
            if (field.Key is "first_day" or "interval" or "weekday" or "month" or "minute" or "fallback" or "priority" &&
                EraConfigAstReader.TryReadInt(field.Value, out _)) continue;
            if (field.Value is ArrayLiteralExpr array && array.Elements.Count > 0 && array.Elements.All(e => !e.IsSpread &&
                (field.Key == "members" && EraConfigAstReader.TryReadString(e.Expression, out var member) && ContentIds.Valid(member)
                || field.Key == "weeks" && EraConfigAstReader.TryReadInt(e.Expression, out var week) && week is -1 or >= 1 and <= 5)))
                continue;
            throw new InvalidDataException($"{path} 无效的活动字段 {field.Key}");
        }
        var c = FromConfigDecl(source, null);
        bool repeats = c.Cadence is "weekly" or "monthly" or "yearly";
        if (c.FirstDay < 1 || c.Interval < 1 || c.Priority is < 0 or > 100 ||
            !repeats && (c.Cadence != "once" || c.Interval != 1 || c.Weekday != 0) ||
            repeats && c.Weekday is < 1 or > 7 ||
            (c.Cadence == "yearly" ? c.Month is < 1 or > 12 : c.Month != 0) ||
            (c.Cadence is "monthly" or "yearly") != (c.Weeks.Count > 0) ||
            c.Weeks.Distinct().Count() != c.Weeks.Count ||
            c.Weeks.Contains(-1) && c.Weeks.Any(w => w >= 4))
            throw new InvalidDataException($"{path} 请核对首次日期、周期间隔、月份与星期");
        if (c.Members.Count is < 1 or > 2 || c.Members.Distinct().Count() != c.Members.Count ||
            c.Place is not ("harbor" or "cafe" or "shop" or "street") || c.Seat == "" ||
            !DistrictClock.Periods.Contains(c.Minute) || c.Fallback != 0 &&
            (!DistrictClock.Periods.Contains(c.Fallback) || c.Fallback <= c.Minute))
            throw new InvalidDataException($"{path} 需一至两位不同的宿敌、已开放地点、桌位及可抵达的有序时段");
        return new(key, c.Place, [.. c.Members], c.Cadence, c.FirstDay, c.Interval, c.Weekday,
            [.. c.Weeks], c.Month, c.Minute, c.Fallback, c.Priority, c.Seat);
    }
}
