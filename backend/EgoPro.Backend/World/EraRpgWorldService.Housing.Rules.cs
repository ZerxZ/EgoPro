using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    // 逻辑上限可由脚本调低。存档安全边界单列，热更新不回收已付费的楼宇、等级或租约。
    private const int SavedAnnexLimit = 512;
    private const int SavedLevelLimit = 100;
    private const int SavedUnitLimit = 4096;

    private int HousingRule(string rule, int fallback, int min, int max, params object?[] args) =>
        _cardShop.RulesEngine.TryInvokeDouble(rule, out double value, args) && double.IsFinite(value) && value >= 0
            ? (int)Math.Clamp(Math.Round(value), min, max)
            : fallback;

    private int UnitsPerFloor => HousingRule("housing_units_per_floor", 8, 1, 98);
    private int FirstFloor => HousingRule("housing_first_floor", 2, 1, 100);
    private int MaxBuildingLevel => HousingRule("housing_level_limit", 1, 1, SavedLevelLimit);
    private int MaxAnnexes => HousingRule("housing_annex_limit", 0, 0, SavedAnnexLimit);

    private string DoorLabel(int slot) => DoorLabel(slot, UnitsPerFloor, FirstFloor);

    private string DoorLabel(int slot, int perFloor, int firstFloor)
    {
        int number = (slot / perFloor + firstFloor) * 100 + 2 + slot % perFloor;
        return _worldContent.UiText("housing.building.door", "").Length == 0 ? number.ToString()
            : _worldContent.FormatText("housing.building.door", ("number", number));
    }

    private int PropertyValue(string kind, int level, int count = 0)
    {
        bool expense = kind is "upgrade" or "apartment" or "outlet" or "finish";
        return HousingRule("property_value", expense ? -1 : 0, 0, 1_000_000, kind, level, count);
    }

    private int VenueValue(string id, string operation, int level, int visitors) =>
        HousingRule("public_venue_value", operation == "build" ? -1 : 0, 0, 1_000_000, id, operation, level, visitors);

    private int Capacity(PlayerBuilding b) => b.Store || b.Venue != "" ? 0 :
        Math.Max(b.Residents.Keys.DefaultIfEmpty(-1).Max() + 1,
            Math.Clamp(PropertyValue("capacity", b.Level), 0, SavedUnitLimit));

    private int PropertyIncome(PlayerBuilding b)
    {
        int furnished = b.Finish.Length == 0 ? 0 : 1;
        if (b.Venue != "")
        {
            if (!_venues.ContainsKey(b.Venue)) return 0;
            int demand = _state.Buildings.Sum(p => p.Residents.Count) + _state.Npcs.Count(n => n.IsUnlocked && n.CurrentRoomId == b.Id);
            return VenueValue(b.Venue, "daily", b.Level + furnished, demand);
        }
        if (!b.Store) return (int)Math.Min(int.MaxValue, (long)b.Residents.Count * PropertyValue("rent", b.Level, furnished));
        // 总店本身的营业额已入账。只有装修、升级或开设分店才产生零售加成。
        int bonus = b.Level - 1 + furnished + (IsAnnex(b) ? 1 : 0);
        return bonus == 0 ? 0 : PropertyValue("retail", bonus, _cardShop.TodayRevenue);
    }

    private void SettleProperties()
    {
        if (_state.LastPropertyDay >= _state.Day) return;
        _state.LastPropertyDay = _state.Day;
        int income = (int)Math.Min(Math.Max(0L, (long)int.MaxValue - _cardShop.GetEconomySummary().Coins),
            _state.Buildings.Sum(b => (long)PropertyIncome(b)));
        _state.LastPropertyIncome = income;
        if (income <= 0) return;
        _cardShop.GrantStorytellerReward(income, 0, reason: _worldContent.UiText("housing.building.income_title"));
        AppendSystemEntry(_worldContent.FormatText("housing.building.income", ("amount", income)));
    }

    private int ConstructionCost(bool store) =>
        PropertyValue(store ? "outlet" : "apartment", 1, _state.Buildings.Count(b => b.Venue == "" && b.Store == store && IsAnnex(b)));
}
