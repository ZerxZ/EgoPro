using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>旗舰卡店脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraShopScriptHost
{
    int ShopLevel { get; }
    int Coins { get; }
    int Reputation { get; }
    int StaffCount { get; }
    int GetFacilityLevel(string facilityId);
}

/// <summary>EraScript <c>Shop.*</c> 卡店经营查询模块（Roslyn 零反射源生成）。</summary>
[EraModule("Shop")]
public sealed partial class EraShopApiModule
{
    private readonly IEraShopScriptHost? _host;
    public EraShopApiModule(IEraShopScriptHost? host = null) => _host = host;

    public int GetShopLevel() => _host?.ShopLevel ?? 1;
    public int GetCoins() => _host?.Coins ?? 0;
    public int GetReputation() => _host?.Reputation ?? 0;
    public int GetStaffCount() => _host?.StaffCount ?? 0;
    public int GetFacilityLevel(string facilityId) => _host?.GetFacilityLevel(facilityId) ?? 0;
}
