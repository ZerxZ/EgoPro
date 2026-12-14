using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("field_visitor", Description = "按角色 ID 绑定地图偏好，或用 match 提供未指定角色的匹配规则。")]
public sealed partial class FieldVisitorConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Accent { get; set; } = "";
    public bool Guest { get; set; }
    public List<string> Match { get; set; } = [];
    public List<string> Tags { get; set; } = [];
    public List<string> Attributes { get; set; } = [];
    public List<string> TimeSlots { get; set; } = [];
    public string Note { get; set; } = "";
    public string Deck { get; set; } = "";

    public EraFieldVisitor ToDef() => new(Key, Name, Title, Accent, Guest, Match.ToArray(), Tags.ToArray(),
        Attributes.ToArray(), TimeSlots.ToArray(), Note, Deck);
}

public sealed record EraFieldVisitor(string Id, string Name, string Title, string Accent, bool Guest,
    IReadOnlyList<string> Match, IReadOnlyList<string> Tags, IReadOnlyList<string> Attributes,
    IReadOnlyList<string> TimeSlots, string Note, string Deck);

public sealed partial class EraGameContentSnapshot
{
    public IReadOnlyList<EraFieldVisitor> FieldVisitors { get; init; } = [];
}
