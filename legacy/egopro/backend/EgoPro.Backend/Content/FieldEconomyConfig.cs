using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("field_economy", Description = "星域建设、还款与互动参数，按键覆盖。")]
public sealed partial class FieldEconomyConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public int? ReforgeCost { get; set; }
    public int? FreeBelow { get; set; }
    public int? GiftCost { get; set; }
    public int? Repayment { get; set; }
    public int? DailyDp { get; set; }
    public int? DailyReputation { get; set; }
    public int? TalkFavor { get; set; }
    public int? GiftFavor { get; set; }
    public int? DutyFavor { get; set; }
    public int? TeamFavor { get; set; }
    public int? AttractionBonus { get; set; }
    public int? TimeBonus { get; set; }

    public FieldEconomy ToDef()
    {
        static int Cost(int? value, int fallback) => Math.Clamp(value ?? fallback, 0, 1_000_000);
        static int Gain(int? value, int fallback) => Math.Clamp(value ?? fallback, 0, 1000);
        return new(Cost(ReforgeCost, 40), Cost(FreeBelow, 50), Cost(GiftCost, 60),
            Math.Max(1, Cost(Repayment, 100)), Gain(DailyDp, 30), Gain(DailyReputation, 3),
            Gain(TalkFavor, 10), Gain(GiftFavor, 22), Gain(DutyFavor, 14), Gain(TeamFavor, 16),
            Gain(AttractionBonus, 6), Gain(TimeBonus, 4));
    }
}

public sealed record FieldEconomy(int ReforgeCost, int FreeBelow, int GiftCost, int Repayment,
    int DailyDp, int DailyReputation, int TalkFavor, int GiftFavor, int DutyFavor, int TeamFavor,
    int AttractionBonus, int TimeBonus);

public sealed partial class EraGameContentSnapshot
{
    public FieldEconomy FieldEconomy { get; init; } = new FieldEconomyConfig().ToDef();
}
