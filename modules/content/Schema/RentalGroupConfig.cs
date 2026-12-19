using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("rental_group", Description = "普通街坊的职业作息。成员使用稳定 ID，姓名与职业由界面文字表提供。")]
public sealed partial class RentalGroupConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(IsArray = true, Description = "申请人 ID 列表")]
    public List<string> Members { get; set; } = [];
    [EraConfigField(Description = "工作日返家时刻（小时）"), EraRange(9, 18)]
    public int Home { get; set; }
    [EraConfigField(Description = "周末返家时刻（小时）"), EraRange(9, 18)]
    public int Weekend { get; set; }
    [EraConfigField(Description = "首次签约时个人现金"), EraRange(1, 999999)]
    public int Cash { get; set; }
    [EraConfigField(Description = "工作日收入"), EraRange(1, 999999)]
    public int Income { get; set; }
    [EraConfigField(Description = "生活费"), EraRange(1, 999999)]
    public int Expense { get; set; }

    internal static RentalGroupConfig Read(string path, ConfigDecl source)
    {
        if (source.Key == null || !ContentIds.Valid(source.Key) || path != $"data/neighbors/{source.Key}.erc")
            throw new InvalidDataException($"{path} 街坊分组须放在对应的 data/neighbors/ 文件中");
        foreach (var field in source.Entries)
            if (field.Key != "members" && (field.Key is not ("home" or "weekend" or "cash" or "income" or "expense")
                || !EraConfigAstReader.TryReadInt(field.Value, out int n) || n is < 1 or > 999999))
                throw new InvalidDataException($"{path} 街坊作息或收支字段无效");
        var group = FromConfigDecl(source, null);
        if (group.Home is not (9 or 14 or 18) || group.Weekend is not (9 or 14 or 18) ||
            group.Cash <= 0 || group.Income <= 0 || group.Expense <= 0 || group.Members.Count == 0)
            throw new InvalidDataException($"{path} 缺少街坊成员、收支或返家时段无效");
        return group;
    }

    internal void Register(Dictionary<string, LocalApplicant> registry, IReadOnlyDictionary<string, string> texts)
    {
        string Label(string key) => texts.TryGetValue("neighbor." + key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value : throw new InvalidDataException($"data/neighbors/{Key}.erc 缺少文字 neighbor.{key}");
        var job = Label(Key);
        foreach (var id in Members)
        {
            if (!ContentIds.Valid(id) || !id.StartsWith("local_", StringComparison.Ordinal) ||
                registry.Count >= 1024 || registry.ContainsKey(id))
                throw new InvalidDataException($"data/neighbors/{Key}.erc 街坊 ID {id} 无效、重复或超出人数上限");
            var route = new DistrictRoute(id, null, Schedule(Home), Schedule(Weekend), WalletDp: Cash, DailyIncome: Income)
            {
                LivingCost = Expense, WeekendIncome = 0, Indoor = []
            };
            registry.Add(id, new(Label(id), job, route));
        }
    }

    // away 是日历中的自由时段，已入住时落在本人租住的套房。
    private static System.Collections.Immutable.ImmutableArray<string> Schedule(int hour) =>
        [.. DistrictClock.Periods.Select(minute => minute >= hour * 60 ? "away" : "work")];
}
