using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("reply")]
public sealed partial class ReplyConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Scene { get; set; } = "";
}
