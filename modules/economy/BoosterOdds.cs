using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>概率说明和实际抽取共用应用保底后的分布。末位只把 N 提升到 R。</summary>
public static class BoosterOdds
{
    internal static int CommonRate(Booster pack)
    {
        long higher = (long)pack.RareRate + pack.SuperRate + pack.UltraRate;
        if (pack.RareRate <= 0 || pack.SuperRate <= 0 || pack.UltraRate <= 0 || higher >= 100)
            throw new CampaignException("error.pack");
        return 100 - (int)higher;
    }

    public static IEnumerable<(string Rarity, int Percent)> For(Booster pack, bool guaranteed)
    {
        int common = CommonRate(pack);
        yield return ("N", guaranteed ? 0 : common);
        yield return ("R", guaranteed ? pack.RareRate + common : pack.RareRate);
        yield return ("SR", pack.SuperRate);
        yield return ("UR", pack.UltraRate);
    }

    internal static string Draw(Booster pack, bool guaranteed)
    {
        int roll = Random.Shared.Next(100);
        foreach (var (rarity, percent) in For(pack, guaranteed))
        {
            if (roll < percent) return rarity;
            roll -= percent;
        }
        throw new CampaignException("error.pack");
    }
}
