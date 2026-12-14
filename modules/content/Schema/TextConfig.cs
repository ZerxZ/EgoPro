using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("ui_text")]
public sealed partial class TextConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Text { get; set; } = "";
}
