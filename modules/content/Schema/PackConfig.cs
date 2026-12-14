using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("story_pack")]
public sealed partial class PackConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Welcome { get; set; } = "";
    public int StartingDp { get; set; } = -1;
}
