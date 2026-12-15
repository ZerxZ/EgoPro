using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("booster", Description = "卡包的封面、售价、每包张数和四档卡池")]
public sealed partial class BoosterConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Description = "卡店中显示的卡包名称")]
    public string Name { get; set; } = "";
    [EraConfigField(Description = "封面卡的卡号，必须收录在本卡包的四档卡池之一")]
    public int Cover { get; set; }
    [EraConfigField(Description = "单包售价，单位为 DP，须为正整数")]
    public int Price { get; set; }
    [EraConfigField(Description = "每包张数，取值为 1 至 15")]
    public int Size { get; set; }
    [EraConfigField(Description = "R 概率百分比，R、SR、UR 三项均为正整数且总和小于 100")]
    public int RareRate { get; set; }
    [EraConfigField(Description = "SR 概率百分比，R、SR、UR 三项均为正整数且总和小于 100")]
    public int SuperRate { get; set; }
    [EraConfigField(Description = "UR 概率百分比，R、SR、UR 三项均为正整数且总和小于 100")]
    public int UltraRate { get; set; }
    [EraConfigField(Description = "普通卡池的本体卡号列表，四档之间不能重复")]
    public List<int> Common { get; set; } = [];
    [EraConfigField(Description = "R 卡池的本体卡号列表，四档之间不能重复")]
    public List<int> Rare { get; set; } = [];
    [EraConfigField(Description = "SR 卡池的本体卡号列表，四档之间不能重复")]
    public List<int> Super { get; set; } = [];
    [EraConfigField(Description = "UR 卡池的本体卡号列表，四档之间不能重复")]
    public List<int> Ultra { get; set; } = [];

    internal static Booster Read(string path, ConfigDecl cfg, IEnumerable<string> paths)
    {
        var pack = FromConfigDecl(cfg, null);
        if (string.IsNullOrWhiteSpace(pack.Name) || pack.Name.Any(char.IsControl))
            throw new InvalidDataException($"{path} 请提供有效的卡包名称 name");
        if (pack.Price <= 0 || pack.Size is < 1 or > 15)
            throw new InvalidDataException($"{path} 单价 price 须为正整数，每包张数 size 须为 1 至 15");
        if (pack.RareRate <= 0 || pack.SuperRate <= 0 || pack.UltraRate <= 0 ||
            (long)pack.RareRate + pack.SuperRate + pack.UltraRate >= 100)
            throw new InvalidDataException($"{path} R、SR、UR 概率须为正整数且总和小于 100");

        // 仅核对本体卡片源的文件名。卡号与声明是否一致由 CardBook 在建库时校验。
        var originals = paths.Where(p => p.StartsWith("data/cards/", StringComparison.Ordinal)
                && !p.StartsWith("data/cards/mods/", StringComparison.Ordinal) && p.EndsWith(".erc", StringComparison.Ordinal))
            .Select(p => Path.GetFileNameWithoutExtension(p)).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<int>();
        var common = ReadPool("common");
        var rare = ReadPool("rare");
        var super = ReadPool("super");
        var ultra = ReadPool("ultra");
        if (!seen.Contains(pack.Cover))
            throw new InvalidDataException($"{path} 封面卡 cover {pack.Cover} 须在卡池中");
        return new Booster(pack.Key, pack.Name, pack.Cover, pack.Price, pack.Size, common, rare, super, ultra,
            pack.RareRate, pack.SuperRate, pack.UltraRate);

        int[] ReadPool(string key)
        {
            var cards = CardCodes.Read(path, cfg, key);
            if (cards.Count == 0) throw new InvalidDataException($"{path} {key} 卡池不能为空");
            foreach (var id in cards)
            {
                if (!originals.Contains(id.ToString()))
                    throw new InvalidDataException($"{path} {key} 找不到本体卡片 {id}");
                if (!seen.Add(id))
                    throw new InvalidDataException($"{path} {key} 卡号 {id} 重复，每张卡只能收录一次");
            }
            return [.. cards];
        }
    }
}
