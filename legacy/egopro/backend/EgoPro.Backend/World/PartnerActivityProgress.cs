namespace EgoPro.Backend;

/// <summary>角色按活动 ID 分开存档。跨日保留经验、珠和已学能力。</summary>
public sealed record PartnerActivityProgress(
    int Day, int Turns = 0, int Trust = 0, int Strain = 0, int Experience = 0,
    int Jewels = 0, int Rapport = 0, int Technique = 0, string Last = "")
{
    internal PartnerActivityProgress OnDay(int day) =>
        Day == day ? this : new(day, Experience: Experience, Jewels: Jewels, Rapport: Rapport, Technique: Technique);
}

internal sealed record PartnerActivityStep(int Minutes, int Stamina, int Spirit, int Mood, int Favor, int Drive,
    int Trust, int Strain, int Experience, int Jewels, int Rapport, int Technique, int Block)
{
    internal static PartnerActivityStep? Parse(Dictionary<string, int>? values)
    {
        if (values is null || !values.ContainsKey("minutes")) return null;
        int Read(string key) => values.GetValueOrDefault(key);
        var step = new PartnerActivityStep(Read("minutes"), Read("stamina"), Read("spirit"),
            Read("mood"), Read("favor"), Read("drive"), Read("trust"), Read("strain"),
            Read("experience"), Read("jewels"), Read("rapport"), Read("technique"), Read("block"));
        return step is
        {
            Minutes: >= 1 and <= 180, Stamina: >= 0 and <= 100, Spirit: >= 0 and <= 100,
            Mood: >= -100 and <= 100, Favor: >= -100 and <= 100, Drive: >= -100 and <= 100,
            Trust: >= -100 and <= 100, Strain: >= -100 and <= 100,
            Experience: >= -1000 and <= 1000, Jewels: >= -1000 and <= 1000,
            Rapport: >= 0 and <= 1, Technique: >= 0 and <= 1, Block: >= 0 and <= 99
        } ? step : null;
    }
}
