using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("district_route", Description = "街区公开行程，按人物 ID 分文件。地点为 shop、street 或 away")]
public sealed partial class DistrictRouteConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Description = "同地时可以发起的活动 ID，与 scene 互斥")]
    public string Activity { get; set; } = "";
    [EraConfigField(Description = "本人在场时的独立 ERK 对话，不结算活动奖励，与 activity 互斥")]
    public string Scene { get; set; } = "";
    [EraConfigField(Description = "每周约练的另一名宿敌 ID，仅由发起人配置")]
    public string PairPartner { get; set; } = "";
    [EraConfigField(Description = "双方在店练牌时的独立 ERK 场景")]
    public string PairScene { get; set; } = "";
    [EraConfigField(Description = "每周约练日，1 至 7 对应周一至周日")]
    [EraRange(1, 7)]
    public int PairWeekday { get; set; }
    [EraConfigField(Description = "闲逛重新考虑的频率，1 最勤，9 仅事件唤醒。与 idle_place、idle_scene 一起设置")]
    [EraRange(1, 9)]
    public int IdleLevel { get; set; }
    [EraConfigField(Description = "空档可去的公共地点 harbor 或 cafe")]
    public string IdlePlace { get; set; } = "";
    [EraConfigField(Description = "偶遇本人时的短对白，不产生交易或线索")]
    public string IdleScene { get; set; } = "";
    [EraConfigField(Description = "首次建立住户钱包时的现金（DP），省略时取每日消费上限")]
    [EraRange(0, 999999)]
    public int WalletDp { get; set; }
    [EraConfigField(Description = "每天清晨到账的店外收入（DP），省略为 0")]
    [EraRange(0, 999999)]
    public int DailyIncome { get; set; }
    [EraConfigField(Description = "周末店外收入，省略沿用平日收入")]
    [EraRange(0, 999999)]
    public int WeekendIncome { get; set; }
    [EraConfigField(Description = "每晚结算后扣除的生活支出，最多扣至余额为零")]
    [EraRange(0, 999999)]
    public int LivingCost { get; set; }
    [EraConfigField(IsArray = true, Description = "同住者空闲时早午晚所在的公共房间")]
    public List<string> Indoor { get; set; } = [];
    [EraConfigField(Description = "每日店内消费上限（DP），与 preference 同时设置或省略")]
    [EraRange(1, 999999)]
    public int Budget { get; set; }
    [EraConfigField(Description = "可负担的散卡中优先选此稀有度。宿敌可填 deck，优先自己本档卡组中的卡")]
    [EraAllowedValues("N", "R", "SR", "UR", "deck")]
    public string Preference { get; set; } = "";
    [EraConfigField(Description = "申请入住公寓的居民年龄。仅限成年申请人，未申请时省略")]
    [EraRange(18, 120)]
    public int ApplicantAge { get; set; }
    [EraConfigField(Description = "空闲时可在卡店值班，每班工资（DP）。不接班时省略")]
    [EraRange(1, 9999)]
    public int ShiftWage { get; set; }
    [EraConfigField(IsArray = true, Description = "周一至周五 09:00、14:00、18:00 的地点")]
    public List<string> Weekdays { get; set; } = [];
    [EraConfigField(IsArray = true, Description = "周六与周日三个时段的地点")]
    public List<string> Weekends { get; set; } = [];

    internal static DistrictRoute Read(string path, ConfigDecl source)
    {
        if (path.Split('/') is not ["data", "schedules", _] || source.Key == null ||
            !ContentIds.Valid(source.Key) || Path.GetFileNameWithoutExtension(path) != source.Key)
            throw new InvalidDataException($"{path} 街区行程应放在 data/schedules/<人物 ID>.erc");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in source.Entries)
        {
            if (!seen.Add(field.Key)) throw new InvalidDataException($"{path} 重复行程字段 {field.Key}");
            if (field.Key == "idle_level" && EraConfigAstReader.TryReadInt(field.Value, out int level)
                && level is >= 1 and <= 9) continue;
            if (field.Key == "idle_place" && field.Value is StringLiteralExpr { Value: "cafe" or "harbor" }) continue;
            if (field.Key == "idle_scene" && EraConfigAstReader.TryReadString(field.Value, out var idle)
                && ContentIds.Valid(idle)) continue;
            if (field.Key is "activity" or "scene" or "pair_scene" or "pair_partner" && EraConfigAstReader.TryReadString(field.Value, out string id) &&
                ContentIds.Valid(id)) continue;
            if (field.Key == "pair_weekday" && EraConfigAstReader.TryReadInt(field.Value, out int weekday)
                && weekday is >= 1 and <= 7) continue;
            if (field.Key == "indoor")
            {
                if (field.Value is not ArrayLiteralExpr rooms || rooms.Elements.Count != 3 ||
                    rooms.Elements.Any(e => e.IsSpread || !EraConfigAstReader.TryReadString(e.Expression, out var room) ||
                        room is not ("kitchen" or "lounge" or "cards" or "entry" or "corridor")))
                    throw new InvalidDataException($"{path} indoor 须为早午晚三个公共房间");
                continue;
            }
            if (field.Key is "wallet_dp" or "daily_income" or "living_cost" or "weekend_income")
            {
                if (!EraConfigAstReader.TryReadLong(field.Value, out long amount) || amount is < 0 or > 999999)
                    throw new InvalidDataException($"{path} {field.Key} 须为 0 至 999999 的整数 DP");
                continue;
            }
            if (field.Key == "budget")
            {
                if (!EraConfigAstReader.TryReadLong(field.Value, out var budget) || budget is < 1 or > 999999)
                    throw new InvalidDataException($"{path} budget 须为 1 至 999999 的整数 DP");
                continue;
            }
            if (field.Key == "preference")
            {
                if (field.Value is not StringLiteralExpr { Value: "N" or "R" or "SR" or "UR" or "deck" })
                    throw new InvalidDataException($"{path} preference 须为 N、R、SR、UR 或 deck 字符串");
                continue;
            }
            if (field.Key == "applicant_age")
            {
                if (!EraConfigAstReader.TryReadInt(field.Value, out var age) || age is < 18 or > 120)
                    throw new InvalidDataException($"{path} applicant_age 须为 18 至 120 的整数");
                continue;
            }
            if (field.Key == "shift_wage")
            {
                if (!EraConfigAstReader.TryReadInt(field.Value, out var wage) || wage is < 1 or > 9999)
                    throw new InvalidDataException($"{path} shift_wage 须为 1 至 9999 的整数 DP");
                continue;
            }
            if (field.Key is not ("weekdays" or "weekends") || field.Value is not ArrayLiteralExpr array ||
                array.Elements.Count != 3 || array.Elements.Any(item => item.IsSpread ||
                    !EraConfigAstReader.TryReadString(item.Expression, out var place) || place is not ("shop" or "street" or "away")))
                throw new InvalidDataException($"{path} 无效的行程字段 {field.Key}，每组须按早午晚给出三个地点");
        }
        if (seen.Contains("budget") != seen.Contains("preference"))
            throw new InvalidDataException($"{path} budget 和 preference 须同时设置或同时省略");
        var route = FromConfigDecl(source, null);
        if (seen.Overlaps(["idle_level", "idle_place", "idle_scene"]) &&
            (route.IdleLevel == 0 || route.IdlePlace == "" || route.IdleScene == ""))
            throw new InvalidDataException($"{path} 闲逛须同时指定等级、地点和独立场景");
        if (route.Weekdays.Count != 3 || route.Weekends.Count != 3)
            throw new InvalidDataException($"{path} 请提供 weekdays 和 weekends 两组行程");
        if (route.Activity != "" && route.Scene != "")
            throw new InvalidDataException($"{path} activity 和 scene 只能选择一种");
        if ((route.ApplicantAge > 0 || route.ShiftWage > 0) && (route.Activity == "" && route.Scene == "" ||
            !route.Weekdays.Contains("away") && !route.Weekends.Contains("away")))
            throw new InvalidDataException($"{path} 申请入住或值班须包含相遇活动或对话，且至少有一个 away 时段");
        if (seen.Overlaps(["pair_partner", "pair_scene", "pair_weekday"]) &&
            (route.PairWeekday == 0 || route.PairScene == "" || route.PairPartner == "" || route.PairPartner == route.Key))
            throw new InvalidDataException($"{path} 每周约练须同时指定另一名宿敌、星期和独立场景");
        return new DistrictRoute(route.Key, route.Activity == "" ? null : route.Activity,
            [.. route.Weekdays], [.. route.Weekends], route.Scene == "" ? null : route.Scene,
            route.Budget, route.Preference, route.ApplicantAge, route.ShiftWage,
            seen.Contains("wallet_dp") ? route.WalletDp : route.Budget, route.DailyIncome)
        {
            PracticeWith = route.PairWeekday == 0 ? null : new(route.PairPartner, route.PairWeekday, route.PairScene),
            Leisure = route.IdleLevel == 0 ? null : new(route.IdleLevel, route.IdlePlace, route.IdleScene),
            LivingCost = route.LivingCost,
            WeekendIncome = seen.Contains("weekend_income") ? route.WeekendIncome : null,
            Indoor = seen.Contains("indoor") ? [.. route.Indoor] : ["kitchen", "cards", "lounge"]
        };
    }
}
