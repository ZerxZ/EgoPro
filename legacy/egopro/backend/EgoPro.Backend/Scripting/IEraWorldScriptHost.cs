using EgoPro.Backend.Content;
namespace EgoPro.Backend.Scripting;

/// <summary>
/// 抽象、解耦的 EraScript 宿主世界接口：
/// 外部 Mod 与剧情脚本（<c>.ers</c> / <c>.erk</c>）绝不直接依赖 UI 或底层持久化，
/// 一切世界读写、角色互动、剧情演出与卡库联动均通过本抽象契约与 Roslyn <c>[EraModule]</c> 模块完成。
/// </summary>
public interface IEraWorldScriptHost
{
    string CurrentCityId { get; }
    string CurrentDistrictId { get; }
    string CurrentRoomId { get; }
    string CurrentRoomName { get; }
    string CurrentRoomPoi { get; }
    bool CanSleepInCurrentRoom { get; }
    int CurrentDay { get; }
    string CurrentTimeSlot { get; }
    int PlayerDp { get; }
    int PlayerReputation { get; }
    string PlayerName { get; }
    string PlayerGenderKey { get; }
    int PlayerStamina { get; }
    int PlayerMaxStamina { get; }
    int PlayerSpirit { get; }
    int PlayerMaxSpirit { get; }
    int PlayerMood { get; }
    int PartyCount { get; }
    bool IsGroupMode { get; }
    int ShopStaffCount { get; }
    int TotalDuelsWon { get; }
    int OpenWorldCityCount { get; }
    string GameModeKey { get; }

    int AddDp(int delta, string reason);
    bool TrySpendDp(int amount, string reason);
    int AddReputation(int delta, string reason);
    void GrantReward(int dp, int rep, int cardCode, string rarity, string reason);
    int AddStamina(int delta);
    int AddSpirit(int delta);
    int AddMood(int delta);
    int SetMood(int value);
    void AdvanceTime(int minutes);
    void EnsureSleepBedroom();
    int AdvanceNextMorning(int moodGain, int minMorningMood, int staffFavorBonus);
    int IncrementExplorations();
    int RecordDuelStats(bool playerWon);
    string RevealDistrictIntel(string districtId);
    string TriggerStorytellerNow(string districtId);
    int RollRandomEgoCard();
    int NextRand(int maxExclusive);

    bool TravelCity(string cityId);
    bool TravelDistrict(string districtId);
    bool MoveToRoom(string roomId);

    string GetFlag(string key);
    void SetFlag(string key, string value);
    bool HasFlag(string key);
    bool AttendedYesterday(string ruleId, string npcId) => false;

    string GetOnboardingStage() => "completed";
    bool CompleteDuelistRegistration() => false;
    string AdoptCrisisStarterDeck(string deckId) => "";
    bool HasPendingMonthlyBill() => false;
    string ResolveMonthlyDebtBill(string reliefKey) => "";

    bool RegisterDynamicCity(EraCityDef city);
    bool RegisterDynamicDistrict(EraDistrictDef district);
    bool RegisterDynamicRoom(EraRoomDef room);
    bool ConnectCities(string cityA, string cityB);
    bool ConnectDistricts(string districtA, string districtB);
    bool ConnectRooms(string roomA, string roomB);

    bool RegisterCommandCategory(EraCommandCategoryDef category);
    bool RegisterCommand(EraCommandDef command);
    bool RegisterStoryteller(EraStorytellerDef storyteller);
    bool RegisterIncidentTemplate(EraIncidentTemplateDef template);
    bool SetStoryteller(string storytellerId);
    bool PushIncidentTemplate(string templateId);

    string FocusedCharacterId => GetInteractionIdAt(0);
    string DefaultBotDeckId => "";
    string ResolveStoryText(string key) => key;
    bool CharaExists(string charaId);
    IReadOnlyList<EraCharaDef> GetAllCharacters();
    string GetCharaName(string charaId);
    string GetCharaShortName(string charaId);
    string GetCharaArchetype(string charaId);
    int GetCharaFavor(string charaId);
    int AddCharaFavor(string charaId, int delta);
    int GetCharaMood(string charaId);
    int AddCharaMood(string charaId, int delta);
    int GetCharaTalkStage(string charaId);
    int AdvanceCharaTalkStage(string charaId);
    int GetCharaDuelDrive(string charaId);
    int AddCharaDuelDrive(string charaId, int delta);
    int IncrementCharaDuelsFought(string charaId);
    string GetCharaRoom(string charaId);
    bool MoveCharaToRoom(string charaId, string roomId);
    bool SummonCharaSpirit(string charaId);
    bool UnlockCharaSpirit(string charaId);
    string AwakenNextLockedSpirit(string reason);
    bool IsCharaFollowing(string charaId);
    bool InviteCharaCompanion(string charaId) => false;
    int GetInteractionCount();
    string GetInteractionIdAt(int index);
    string GetInteractionNames();
    int GetRoomNpcCount(string roomId);
    string GetRoomNpcIdAt(int index, string roomId);
    string GetRoomNpcNamesSummary(string roomId);
    bool TryCompanionInterject(string targetId, string roomId);

    void EmitStorySay(string speakerId, string text);
    void EmitStoryPlayerSay(string text);
    void EmitStoryNarration(string text);
    void EmitStoryNarrationQuote(string text, string highlightQuote);
    void EmitStoryThought(string text);
    void EmitStoryIncidentLog(string title, string text, string accentHex);
    void EmitStorySystemLog(string text);
    void EmitStoryToast(string text);
    void SetStatusMessage(string statusMessage);
    bool QueueStoryDuel(string npcId, string deckId, string wagerKind);
    bool ShowStoryCg(string cgId, string caption);
    void HideStoryCg();
    bool UnlockStoryCg(string cgId);
    bool HasStoryCg(string cgId);

    bool GrantCardToPlayer(int cardCode, string rarity);
    string GetCardName(int cardCode);
    string GetMonsterGenderKey(int cardCode);
    bool SetMonsterGenderKey(int cardCode, string genderKey);
}
