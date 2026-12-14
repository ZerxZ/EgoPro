using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("activity")]
public sealed partial class ActivityConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Scene { get; set; } = "";
    public int DpChange { get; set; }
}
