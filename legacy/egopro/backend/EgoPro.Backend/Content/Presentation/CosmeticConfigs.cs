using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("cosmetic", Description = "声明卡组外观配件（卡盒/卡套/场地/桌宠）配置块。")]
public sealed partial class EgoCosmeticErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public int NumericId { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "case";

    public string Name { get; set; } = "";
    public string Accent { get; set; } = "#56CFE1";
    public string TexturePath { get; set; } = "";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraCosmeticDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraCosmeticDef(
            Id: Key,
            NumericId: NumericId,
            Kind: Kind.Trim().ToLowerInvariant(),
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            AccentHex: Accent,
            TexturePath: TexturePath,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}
