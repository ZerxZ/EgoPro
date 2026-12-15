using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("resident")]
public sealed partial class ResidentConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Localized = true)] public string Name { get; set; } = "";
    public string Portrait { get; set; } = "";
    [EraConfigField(Localized = true)] public string Family { get; set; } = "";
    [EraConfigField(Localized = true)] public string Role { get; set; } = "";
    public string Scene { get; set; } = "";

    public string Keepsake { get; set; } = "";
    public string Lineage { get; set; } = "";
    public string Motif { get; set; } = "";
    public int Element { get; set; }
    public int Stars { get; set; }
    public string Aura { get; set; } = "";
    public int FocusX { get; set; }
    public int Period { get; set; }
    public string Credit { get; set; } = "";
    public string FullPortrait { get; set; } = "";
    public int Monster { get; set; }
}
