using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("vn_scene", Description = "剧场入口、指定事件、左右站位和角色专属路由。")]
public sealed partial class DialogueSceneConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public string Script { get; set; } = "";
    public string Entry { get; set; } = "";
    public string Cast { get; set; } = "";

    public DialogueScene ToDef() => new(Script, Entry.Length == 0 ? Key : Entry,
        Cast.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
}

public sealed record DialogueScene(string Script, string Entry, IReadOnlyList<string> Cast);

public sealed partial class EraGameContentSnapshot
{
    public IReadOnlyDictionary<string, DialogueScene> DialogueScenes { get; init; } =
        new Dictionary<string, DialogueScene>(StringComparer.OrdinalIgnoreCase);
}
