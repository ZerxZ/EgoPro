using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("retail_product", Description = "店铺整盒预组，ID 引用本体开局预组或本体自由预组")]
public sealed partial class RetailProductConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Description = "每盒进货成本，正整数 DP")]
    public int Cost { get; set; }
    [EraConfigField(Description = "常规标价，须高于进货成本")]
    public int Standard { get; set; }
    [EraConfigField(Description = "溢价标价，须高于常规标价")]
    public int Premium { get; set; }

    internal static RetailProduct Read(string path, ConfigDecl cfg, IReadOnlySet<string> recipes)
    {
        if (path.Split('/') is not ["data", "retail", _])
            throw new InvalidDataException($"{path} 预组商品须在 data/retail/ 下单独声明");
        if (cfg.Key == null || !ContentIds.Valid(cfg.Key) || !recipes.Contains(cfg.Key))
            throw new InvalidDataException($"{path} 找不到可售的本体预组 {cfg.Key}，请核对配方来源和卡号");
        foreach (var field in cfg.Entries)
        {
            if (field.Key is not ("cost" or "standard" or "premium"))
                throw new InvalidDataException($"{path} 不支持预组商品字段 {field.Key}");
            if (!EraConfigAstReader.TryReadLong(field.Value, out long price) || price is <= 0 or > int.MaxValue)
                throw new InvalidDataException($"{path} {field.Key} 须为正整数 DP，不能超出整数范围");
        }

        var product = FromConfigDecl(cfg, null);
        if (product.Cost <= 0 || product.Standard <= product.Cost || product.Premium <= product.Standard)
            throw new InvalidDataException($"{path} 须依次递增设置进货成本 cost、常规标价 standard 和溢价标价 premium");
        return new RetailProduct(product.Key, product.Cost, product.Standard, product.Premium);
    }
}
