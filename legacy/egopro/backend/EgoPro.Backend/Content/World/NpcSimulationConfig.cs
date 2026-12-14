using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("npc_simulation", Description = "指定角色的空闲模拟等级。未配置的角色沿用原有行为。")]
public sealed partial class NpcSimulationConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public bool Enabled { get; set; } = true;
    public int Level { get; set; }
    internal string SourcePath = "";

    internal bool IsValid(List<string> diagnostics)
    {
        if (!Enabled) return false;
        if (Level is >= 1 and <= 9 && !string.IsNullOrWhiteSpace(Key)) return true;
        diagnostics.Add($"{SourcePath} npc_simulation({Key}) 需要角色 ID 和 1–9 的 level");
        return false;
    }
}

public sealed partial class EraGameContentSnapshot
{
    public IReadOnlyDictionary<string, int> NpcSimulationLevels { get; init; } = new Dictionary<string, int>();
}
