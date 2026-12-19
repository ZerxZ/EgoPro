using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("public_venue", Description = "公寓一楼商铺，每间一份文件")]
public sealed partial class PublicVenueConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Description = "一次性开设费用（DP）"), EraRange(1, 999999)]
    public int Cost { get; set; }
    [EraConfigField(Description = "每晚基础净收入（DP）"), EraRange(1, 999999)]
    public int Income { get; set; }
    [EraConfigField(Description = "每户带来的额外净收入（DP）"), EraRange(1, 999999)]
    public int Bonus { get; set; }

    internal static PublicVenue Read(string path, ConfigDecl source)
    {
        if (path != $"data/venues/{source.Key}.erc")
            throw new InvalidDataException($"{path} 商铺 ID 须与 data/venues 下的文件名一致");
        foreach (var field in source.Entries)
            if (field.Key is not ("cost" or "income" or "bonus") ||
                !EraConfigAstReader.TryReadInt(field.Value, out int value) || value is < 1 or > 999999)
                throw new InvalidDataException($"{path} 无效商铺字段 {field.Key}");
        var config = FromConfigDecl(source, null);
        if (config.Cost == 0 || config.Income == 0 || config.Bonus == 0)
            throw new InvalidDataException($"{path} 请提供开设费用、基础收入和每户增收");
        return new(config.Key, config.Cost, config.Income, config.Bonus);
    }
}
