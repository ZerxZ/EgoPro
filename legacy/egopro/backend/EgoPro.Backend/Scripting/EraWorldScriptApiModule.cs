using EgoPro.Backend.Content;
using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>EraScript <c>World.*</c> 开放世界、体力气力时间流转与剧情标志模块（由 Roslyn 源生成器零反射导出）。</summary>
[EraModule("World")]
public sealed partial class EraWorldApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraWorldApiModule(IEraWorldScriptHost host) => _host = host;

    public string GetCity() => _host.CurrentCityId;
    public string GetDistrict() => _host.CurrentDistrictId;
    public string GetRoom() => _host.CurrentRoomId;
    public string GetRoomName() => _host.CurrentRoomName;
    public string GetRoomPoi() => _host.CurrentRoomPoi;
    public bool CanSleepHere() => _host.CanSleepInCurrentRoom;
    public int GetDay() => _host.CurrentDay;
    public string GetTimeSlot() => _host.CurrentTimeSlot;
    public int GetDp() => _host.PlayerDp;
    public int GetReputation() => _host.PlayerReputation;
    public string GetPlayerName() => _host.PlayerName;
    public string GetPlayerGender() => _host.PlayerGenderKey;

    public int GetStamina() => _host.PlayerStamina;
    public int GetMaxStamina() => _host.PlayerMaxStamina;
    public int AddStamina(int delta) => _host.AddStamina(delta);
    public int GetSpirit() => _host.PlayerSpirit;
    public int GetMaxSpirit() => _host.PlayerMaxSpirit;
    public int AddSpirit(int delta) => _host.AddSpirit(delta);
    public int GetMood() => _host.PlayerMood;
    public int AddMood(int delta) => _host.AddMood(delta);
    public int SetMood(int value) => _host.SetMood(value);

    public int GetPartyCount() => _host.PartyCount;
    public bool IsGroupMode() => _host.IsGroupMode;
    public int GetShopStaffCount() => _host.ShopStaffCount;
    public int GetDuelsWon() => _host.TotalDuelsWon;
    public int GetCityCount() => _host.OpenWorldCityCount;
    public string GetGameMode() => _host.GameModeKey;

    public int AddDp(int delta, string reason = "script") => _host.AddDp(delta, reason);
    public bool TrySpendDp(int amount, string reason = "script") => _host.TrySpendDp(amount, reason);
    public int AddReputation(int delta, string reason = "script") => _host.AddReputation(delta, reason);
    public void GrantReward(int dp, int rep, int cardCode = 0, string rarity = "N", string reason = "") =>
        _host.GrantReward(dp, rep, cardCode, rarity, reason);

    public void AdvanceTime(int minutes) => _host.AdvanceTime(minutes);
    public void EnsureSleepBedroom() => _host.EnsureSleepBedroom();
    public int AdvanceNextMorning(int moodGain = 18, int minMorningMood = 65, int staffFavorBonus = 6) =>
        _host.AdvanceNextMorning(moodGain, minMorningMood, staffFavorBonus);
    public int IncrementExplorations() => _host.IncrementExplorations();
    public int RecordDuelStats(bool playerWon) => _host.RecordDuelStats(playerWon);
    public string RevealDistrictIntel(string districtId = "") => _host.RevealDistrictIntel(districtId);
    public string TriggerStorytellerNow(string districtId = "") => _host.TriggerStorytellerNow(districtId);
    public int RollRandomEgoCard() => _host.RollRandomEgoCard();
    public int NextRand(int maxExclusive) => _host.NextRand(maxExclusive);

    public bool TravelCity(string cityId) => _host.TravelCity(cityId);
    public bool TravelDistrict(string districtId) => _host.TravelDistrict(districtId);
    public bool MoveRoom(string roomId) => _host.MoveToRoom(roomId);

    public string GetFlag(string key) => _host.GetFlag(key);
    public void SetFlag(string key, string value) => _host.SetFlag(key, value);
    public bool HasFlag(string key) => _host.HasFlag(key);
    public bool AttendedYesterday(string ruleId, string npcId) => _host.AttendedYesterday(ruleId, npcId);

    public string GetOnboardingStage() => _host.GetOnboardingStage();
    public bool CompleteDuelistRegistration() => _host.CompleteDuelistRegistration();
    public string AdoptCrisisStarterDeck(string deckId) => _host.AdoptCrisisStarterDeck(deckId);
    public bool HasPendingMonthlyBill() => _host.HasPendingMonthlyBill();
    public string ResolveMonthlyDebtBill(string reliefKey = "rollover") => _host.ResolveMonthlyDebtBill(reliefKey);

    public bool RegisterCity(string id, string name, string subtitle, string region, string accentHex, int travelMinutes, string description) =>
        _host.RegisterDynamicCity(new EraCityDef(id, name, subtitle, region, accentHex, "compass", travelMinutes, description, 99, "<script>", 0.5f, 0.5f, []));

    public bool RegisterCityNode(string id, string name, string subtitle, string region, string accentHex, int travelMinutes, double x, double y, string description = "") =>
        _host.RegisterDynamicCity(new EraCityDef(id, name, subtitle, region, accentHex, "compass", travelMinutes, description, 99, "<script>", (float)x, (float)y, [], (int)Math.Round(x * 4.0), (int)Math.Round(y * 3.0)));

    public bool RegisterDistrict(string id, string cityId, string name, string subtitle, string accentHex, int gridX, int gridY, string entryRoomId) =>
        _host.RegisterDynamicDistrict(new EraDistrictDef(id, cityId, name, subtitle, accentHex, id, gridX, gridY, entryRoomId, 99, "<script>"));

    public bool RegisterDistrictNode(string id, string cityId, string name, string subtitle, string accentHex, double x, double y, string entryRoomId = "") =>
        _host.RegisterDynamicDistrict(new EraDistrictDef(id, cityId, name, subtitle, accentHex, id, (int)Math.Round(x * 4.0), (int)Math.Round(y * 3.0), entryRoomId, 99, "<script>", (float)x, (float)y, []));

    public bool RegisterRoom(string id, string districtId, string name, string description, int gridX, int gridY, string markerGlyph = ".") =>
        _host.RegisterDynamicRoom(new EraRoomDef(id, districtId, name, description, gridX, gridY, markerGlyph, false, false, false, "<script>"));

    public bool RegisterRoomNode(string id, string districtId, string name, string description, double x, double y, string markerGlyph = ".") =>
        _host.RegisterDynamicRoom(new EraRoomDef(id, districtId, name, description, (int)Math.Round(x * 4.0), (int)Math.Round(y * 3.0), markerGlyph, false, false, false, "<script>", (float)x, (float)y, []));

    public bool ConnectCities(string cityA, string cityB) => _host.ConnectCities(cityA, cityB);
    public bool ConnectDistricts(string districtA, string districtB) => _host.ConnectDistricts(districtA, districtB);
    public bool ConnectRooms(string roomA, string roomB) => _host.ConnectRooms(roomA, roomB);

    public bool RegisterCommandCategory(string id, string label, string iconKey = "star", string accentHex = "#38E1FF", int order = 10) =>
        _host.RegisterCommandCategory(new EraCommandCategoryDef(id, label, iconKey, accentHex, order, "<script>"));

    public bool RegisterCommand(
        int code,
        string categoryId,
        string label,
        string subtitle,
        string iconKey,
        string accentHex,
        string scriptHook,
        bool requireNpc = false,
        bool requireShop = false,
        bool requireSleep = false,
        int minStamina = 0,
        int minDp = 0,
        bool showInRadial = false) =>
        _host.RegisterCommand(new EraCommandDef(
            $"cmd_{code}", code, categoryId, label, subtitle, iconKey, accentHex,
            false, requireNpc, requireShop, requireSleep, minStamina, minDp, scriptHook, 50, "<script>", ShowInRadial: showInRadial));
}
