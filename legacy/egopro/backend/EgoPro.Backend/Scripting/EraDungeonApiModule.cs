using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>星轨肉鸽迷宫塔脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraDungeonScriptHost
{
    int CurrentLp { get; }
    int MaxLp { get; }
    int CurrentFloor { get; }
    int BattlesWon { get; }
    int PurgesUsed { get; }
    double TotalDpMultiplier { get; }

    int HealLp(int amount);
    int DamageLp(int amount, int minFloorLp = 500);
    int AddMaxLp(int delta, int healNow = 0);
    int GrantDp(int baseDp, int rep = 3, string rarity = "R", string reason = "");
    string GrantRandomCard(int salt = 0, int baseDp = 0, int rep = 0, string rarity = "SR", string reason = "");
    string PurgeRandomCard();
    string TryGrantRandomRelic();
    void SetOutcomeMessage(string message);
    void SetOutcomeText(string key, string item = "");
}

/// <summary>EraScript <c>Dungeon.*</c> 迷宫塔奇遇与数值状态模块（Roslyn 零反射源生成）。</summary>
[EraModule("Dungeon")]
public sealed partial class EraDungeonApiModule
{
    private readonly IEraDungeonScriptHost? _host;
    public EraDungeonApiModule(IEraDungeonScriptHost? host = null) => _host = host;

    public int GetLp() => _host?.CurrentLp ?? 8000;
    public int GetMaxLp() => _host?.MaxLp ?? 8000;
    public int GetFloor() => _host?.CurrentFloor ?? 0;
    public int GetBattlesWon() => _host?.BattlesWon ?? 0;
    public int GetPurgesUsed() => _host?.PurgesUsed ?? 0;
    public double GetDpMult() => _host?.TotalDpMultiplier ?? 1.0;

    public int HealLp(int amount) => _host?.HealLp(amount) ?? 8000;
    public int DamageLp(int amount, int minFloorLp = 500) => _host?.DamageLp(amount, minFloorLp) ?? 500;
    public int AddMaxLp(int delta, int healNow = 0) => _host?.AddMaxLp(delta, healNow) ?? 8000;
    public int GrantDp(int baseDp, int rep = 3, string rarity = "R", string reason = "") =>
        _host?.GrantDp(baseDp, rep, rarity, reason) ?? baseDp;
    public string GrantRandomCard(int salt = 0, int baseDp = 0, int rep = 0, string rarity = "SR", string reason = "") =>
        _host?.GrantRandomCard(salt, baseDp, rep, rarity, reason) ?? "";
    public string PurgeRandomCard() => _host?.PurgeRandomCard() ?? "";
    public string TryGrantRandomRelic() => _host?.TryGrantRandomRelic() ?? "";
    public void SetOutcomeMessage(string message) => _host?.SetOutcomeMessage(message);
    public void SetOutcomeText(string key, string item = "") => _host?.SetOutcomeText(key, item);
}
