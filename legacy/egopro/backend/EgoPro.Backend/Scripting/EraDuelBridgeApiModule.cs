using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>决斗联动桥脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraDuelBridgeScriptHost
{
    string PlayerName { get; }
    string CardName { get; }
    int CardCode { get; }
    int CardAtk { get; }
    int CalloutPick { get; }
    int DamageAmount { get; }
    int RemainingLp { get; }
    bool IsSelfSide { get; }
    string Archetype { get; }
}

/// <summary>EraScript <c>DuelBridge.*</c> 决斗召唤/战损特写上下文模块（Roslyn 零反射源生成）。</summary>
[EraModule("DuelBridge")]
public sealed partial class EraDuelBridgeApiModule
{
    private readonly IEraDuelBridgeScriptHost? _host;
    public EraDuelBridgeApiModule(IEraDuelBridgeScriptHost? host = null) => _host = host;

    public string GetPlayerName() => _host?.PlayerName ?? EraGenderRules.DefaultPlayerName;
    public string GetCardName() => _host?.CardName ?? "";
    public int GetCardCode() => _host?.CardCode ?? 0;
    public int GetCardAtk() => _host?.CardAtk ?? 0;
    public int GetCalloutPick() => _host?.CalloutPick ?? 0;
    public int GetDamageAmount() => _host?.DamageAmount ?? 0;
    public int GetRemainingLp() => _host?.RemainingLp ?? 8000;
    public bool IsSelfSide() => _host?.IsSelfSide ?? true;
    public string GetArchetype() => _host?.Archetype ?? "energetic";
}
