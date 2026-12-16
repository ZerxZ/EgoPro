using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("single_price", Description = "散卡报价，ID 为 N、R、SR 或 UR。每个本体卡号只能列入一档")]
public sealed partial class SinglePriceConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(IsArray = true, Description = "本体卡号列表，已有卡包收录的卡按最高稀有度标价")]
    public List<int> Codes { get; set; } = [];
    [EraConfigField(Description = "玩家买入一张所付的 DP，须为高于卖出价的正整数")]
    public int Buy { get; set; }
    [EraConfigField(Description = "玩家卖出一张所得的 DP，限 1 至 4 的整数")]
    public int Sell { get; set; }

    internal static SinglePriceConfig Read(string path, ConfigDecl cfg)
    {
        if (path.Split('/') is not ["data", "singles", _])
            throw new InvalidDataException($"{path} 散卡价目须放在 data/singles/ 下，每档一份文件");
        if (cfg.Key is not ("N" or "R" or "SR" or "UR"))
            throw new InvalidDataException($"{path} 散卡稀有度须为 N、R、SR 或 UR");
        foreach (var field in cfg.Entries)
        {
            if (field.Key == "codes") continue;
            if (field.Key is not ("buy" or "sell"))
                throw new InvalidDataException($"{path} 不支持散卡报价字段 {field.Key}");
            if (!EraConfigAstReader.TryReadLong(field.Value, out long price) || price is <= 0 or > int.MaxValue)
                throw new InvalidDataException($"{path} {field.Key} 须为正整数 DP，不能超出整数范围");
        }
        var codes = CardCodes.Read(path, cfg, "codes");
        if (codes.Count == 0) throw new InvalidDataException($"{path} 请至少填写一个卡号");
        var group = FromConfigDecl(cfg, null);
        group.Codes = codes;
        if (group.Sell is < 1 or > 4 || group.Buy <= group.Sell)
            throw new InvalidDataException($"{path} sell 须为 1 至 4 DP 且 buy 须高于 sell");
        return group;
    }
}
