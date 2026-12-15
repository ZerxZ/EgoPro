using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("rival")]
public sealed partial class RivalConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Localized = true)] public string Name { get; set; } = "";
    public string Portrait { get; set; } = "";
}
