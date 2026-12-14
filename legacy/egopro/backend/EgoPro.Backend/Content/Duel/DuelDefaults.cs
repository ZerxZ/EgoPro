using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("duel_defaults", Description = "单打、双打与试手的默认开局参数。场次请求可单独指定。")]
public sealed partial class DuelDefaultsConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public int StartLp { get; set; } = 8000;
    public int TagLp { get; set; } = 16000;
    public int StartHand { get; set; } = 5;
    public int PracticeHand { get; set; }
    public int PracticeLp { get; set; }

    public DuelDefaults ToDef() => new(StartLp, TagLp, StartHand, PracticeHand, PracticeLp);
}

public sealed record DuelDefaults(int StartLp, int TagLp, int StartHand, int PracticeHand, int PracticeLp)
{
    public (int Lp, int Hand) Resolve(bool tag, bool practice = false, int requestedLp = 0, int requestedHand = 0,
        int bonusLp = 0, int bonusHand = 0)
    {
        int lp = requestedLp > 0 ? requestedLp : practice && PracticeLp > 0 ? PracticeLp : tag && !practice ? TagLp : StartLp;
        int hand = requestedHand > 0 ? requestedHand : practice && PracticeHand > 0 ? PracticeHand : StartHand;
        return ((int)Math.Clamp((long)Math.Clamp(lp, 500, 99999) + bonusLp, 500, 99999),
            (int)Math.Clamp((long)Math.Clamp(hand, 1, 15) + bonusHand, 1, 15));
    }
}

public sealed partial class EraGameContentSnapshot
{
    public DuelDefaults DuelDefaults { get; init; } = new DuelDefaultsConfig().ToDef();
}
