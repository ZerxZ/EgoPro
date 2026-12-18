using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("activity")]
public sealed partial class ActivityConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Localized = true)] public string Title { get; set; } = "";
    [EraConfigField(Localized = true)] public string Description { get; set; } = "";
    [EraConfigField(Localized = true)] public string Clue { get; set; } = "";
    [EraConfigField(Localized = true)] public string RepeatDescription { get; set; } = "";
    public string RepeatScene { get; set; } = "";
    public string Place { get; set; } = "";
    public string Duration { get; set; } = "";
    public string Accepts { get; set; } = "";
    public string Scene { get; set; } = "";
    public int DpChange { get; set; }
}
