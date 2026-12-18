using System.Globalization;
using EgoPro.Domain;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;

namespace EgoPro.Content.Schema;

[EraConfig("apartment_unit", Description = "涂山公寓出租房源，每间一份文件，ID 为房号，201 为店主自住")]
public sealed partial class ApartmentUnitConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Description = "每晚租金（DP）")]
    [EraRange(1, ApartmentUnit.MaxRent)]
    public int Rent { get; set; }
    [EraConfigField(Description = "一期租约的晚数")]
    [EraRange(1, ApartmentUnit.MaxNights)]
    public int Nights { get; set; }

    internal static ApartmentUnit Read(string path, ConfigDecl source)
    {
        if (!int.TryParse(source.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int suite)
            || !ApartmentUnit.IsValidSuite(suite)
            || source.Key != suite.ToString(CultureInfo.InvariantCulture))
            throw new InvalidDataException($"{path} 201 为店主自住，出租房号须为每层 1 至 {ApartmentUnit.RoomsPerFloor} 号（{ApartmentUnit.BaseFloor} 至 {ApartmentUnit.MaxFloor} 楼）");
        if (path != $"data/apartments/{source.Key}.erc")
            throw new InvalidDataException($"{path} 房源须放在 data/apartments/{source.Key}.erc");

        foreach (var field in source.Entries)
        {
            int limit = field.Key switch
            {
                "rent" => ApartmentUnit.MaxRent,
                "nights" => ApartmentUnit.MaxNights,
                _ => throw new InvalidDataException($"{path} 不支持房源字段 {field.Key}")
            };
            if (!EraConfigAstReader.TryReadInt(field.Value, out int value) || value < 1 || value > limit)
                throw new InvalidDataException($"{path} {field.Key} 须为 1 至 {limit} 的整数");
        }
        var unit = FromConfigDecl(source, null);
        if (unit.Rent == 0 || unit.Nights == 0)
            throw new InvalidDataException($"{path} 请提供每晚租金 rent 和租期 nights");
        return new ApartmentUnit(suite, unit.Rent, unit.Nights);
    }
}
