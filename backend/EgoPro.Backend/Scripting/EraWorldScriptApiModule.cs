using EgoPro.Backend.Content;
using EraScript;
using EraScript.Attributes;
using EraScript.CodeGen;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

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

    string GetOnboardingStage() => "completed";
    bool CompleteDuelistRegistration() => false;
    string AdoptCrisisStarterDeck(string deckId) => "";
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

    public string GetOnboardingStage() => _host.GetOnboardingStage();
    public bool CompleteDuelistRegistration() => _host.CompleteDuelistRegistration();
    public string AdoptCrisisStarterDeck(string deckId) => _host.AdoptCrisisStarterDeck(deckId);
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

/// <summary>EraScript <c>Chara.*</c> 角色关系、调度与卡灵唤醒模块。</summary>
[EraModule("Chara")]
public sealed partial class EraCharaApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraCharaApiModule(IEraWorldScriptHost host) => _host = host;

    public bool Exists(string charaId) => _host.CharaExists(charaId);
    public string GetName(string charaId) => _host.GetCharaName(charaId);
    public string GetShortName(string charaId) => _host.GetCharaShortName(charaId);
    public string GetArchetype(string charaId) => _host.GetCharaArchetype(charaId);
    public int GetFavor(string charaId) => _host.GetCharaFavor(charaId);
    public int AddFavor(string charaId, int delta) => _host.AddCharaFavor(charaId, delta);
    public int GetMood(string charaId) => _host.GetCharaMood(charaId);
    public int AddMood(string charaId, int delta) => _host.AddCharaMood(charaId, delta);
    public int GetTalkStage(string charaId) => _host.GetCharaTalkStage(charaId);
    public int AdvanceTalkStage(string charaId) => _host.AdvanceCharaTalkStage(charaId);
    public int GetDuelDrive(string charaId) => _host.GetCharaDuelDrive(charaId);
    public int AddDuelDrive(string charaId, int delta) => _host.AddCharaDuelDrive(charaId, delta);
    public int IncrementDuelsFought(string charaId) => _host.IncrementCharaDuelsFought(charaId);
    public string GetRoom(string charaId) => _host.GetCharaRoom(charaId);
    public bool MoveTo(string charaId, string roomId) => _host.MoveCharaToRoom(charaId, roomId);
    public bool Summon(string charaId) => _host.SummonCharaSpirit(charaId);
    public bool UnlockSpirit(string charaId) => _host.UnlockCharaSpirit(charaId);
    public string AwakenNextLockedSpirit(string reason = "") => _host.AwakenNextLockedSpirit(reason);
    public bool IsFollowing(string charaId) => _host.IsCharaFollowing(charaId);
    public int GetInteractionCount() => _host.GetInteractionCount();
    public string GetInteractionIdAt(int index) => _host.GetInteractionIdAt(index);
    public string GetInteractionNames() => _host.GetInteractionNames();
    public int GetRoomNpcCount(string roomId = "") => _host.GetRoomNpcCount(roomId);
    public string GetRoomNpcIdAt(int index, string roomId = "") => _host.GetRoomNpcIdAt(index, roomId);
    public string GetRoomNpcNamesSummary(string roomId = "") => _host.GetRoomNpcNamesSummary(roomId);
    public bool TryCompanionInterject(string targetId, string roomId = "") => _host.TryCompanionInterject(targetId, roomId);
}

/// <summary>EraScript <c>Story.*</c> 信笺对话流叙事演出、心声、电报与剧情触发决斗模块。</summary>
[EraModule("Story")]
public sealed partial class EraStoryApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraStoryApiModule(IEraWorldScriptHost host) => _host = host;

    public void Say(string speakerId, string text) => _host.EmitStorySay(speakerId, text);
    public void PlayerSay(string text) => _host.EmitStoryPlayerSay(text);
    public void Narrate(string text) => _host.EmitStoryNarration(text);
    public void NarrateQuote(string text, string highlightQuote) => _host.EmitStoryNarrationQuote(text, highlightQuote);
    public void Thought(string text) => _host.EmitStoryThought(text);
    public void IncidentLog(string title, string text, string accentHex = "#38E1FF") => _host.EmitStoryIncidentLog(title, text, accentHex);
    public void SystemLog(string text) => _host.EmitStorySystemLog(text);
    public void Toast(string text) => _host.EmitStoryToast(text);
    public void SetStatus(string statusMessage) => _host.SetStatusMessage(statusMessage);
    public bool TriggerDuel(string npcId, string deckId = "", string wagerKind = "friendly") =>
        _host.QueueStoryDuel(npcId, deckId, wagerKind);
    public bool ShowCg(string cgId, string caption = "") => _host.ShowStoryCg(cgId, caption);
    public void HideCg() => _host.HideStoryCg();
    public bool UnlockCg(string cgId) => _host.UnlockStoryCg(cgId);
    public bool HasCg(string cgId) => _host.HasStoryCg(cgId);

    public bool RegisterStoryteller(
        string id,
        string name,
        string shortLabel,
        string subtitle,
        string accentHex = "#38E1FF",
        double baseInterval = 46,
        double variance = 10,
        int weightRaid = 20,
        int weightDropPod = 24,
        int weightCaravan = 20,
        int weightBounty = 18,
        int weightMediation = 18,
        int weightResonance = 16) =>
        _host.RegisterStoryteller(new EraStorytellerDef(
            id, name, shortLabel, subtitle, accentHex,
            (float)baseInterval, (float)variance,
            weightRaid, weightDropPod, weightCaravan, weightBounty, weightMediation, weightResonance, "<script>"));

    public bool RegisterIncidentTemplate(
        string id,
        string kind,
        string title,
        string shortLabel,
        string body,
        string accentHex = "#38E1FF",
        int rewardDp = 160,
        int rewardRep = 8,
        bool requiresDuel = false,
        string actionLabel = "前往处理",
        string scriptHook = "") =>
        _host.RegisterIncidentTemplate(new EraIncidentTemplateDef(
            id, kind, title, shortLabel, body, "neutral_gold", accentHex, [shortLabel],
            rewardDp, rewardRep, requiresDuel, "builtin:vanguard_leon", actionLabel, scriptHook, "<script>"));

    public bool SetStoryteller(string storytellerId) => _host.SetStoryteller(storytellerId);
    public bool PushIncident(string templateId) => _host.PushIncidentTemplate(templateId);
}

/// <summary>EraScript <c>Cards.*</c> 卡片发放与怪兽四性别覆写模块。</summary>
[EraModule("Cards")]
public sealed partial class EraCardsApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraCardsApiModule(IEraWorldScriptHost host) => _host = host;

    public bool GrantCard(int cardCode, string rarity = "SR") => _host.GrantCardToPlayer(cardCode, rarity);
    public string GetCardName(int cardCode) => _host.GetCardName(cardCode);
    public string GetMonsterGender(int cardCode) => _host.GetMonsterGenderKey(cardCode);
    public bool SetMonsterGender(int cardCode, string genderKey) => _host.SetMonsterGenderKey(cardCode, genderKey);
}

/// <summary>
/// 纯 C# 世界剧情、日常数值公式与角色 <c>.erk</c> 口上沙箱执行器：
/// 将 <see cref="EraWorldApiModule"/>、<see cref="EraCharaApiModule"/>、<see cref="EraStoryApiModule"/>、<see cref="EraCardsApiModule"/>
/// 统一注入零内置库 <see cref="EraRuntime"/>，同时支持 <c>.ers</c> 导出钩子/数值函数与 <c>.erk</c> <c>@EVENT</c> / <c>@KOJO</c> 信笺对话演出。
/// </summary>
public sealed class EraWorldScriptEngine : IDisposable
{
    private readonly object _sync = new();
    private readonly IEraWorldScriptHost _host;
    private readonly EraWorldApiModule _worldApi;
    private readonly EraCharaApiModule _charaApi;
    private readonly EraStoryApiModule _storyApi;
    private readonly EraCardsApiModule _cardsApi;

    private EraRuntime _runtime;
    private EraCompileResult _guardResetChunk;
    private readonly Dictionary<string, List<LuaFunction>> _exportedHooks = new(StringComparer.OrdinalIgnoreCase);
    private int _loadedScriptCount;
    private string _lastError = "";
    private bool _disposed;

    public EraWorldScriptEngine(IEraWorldScriptHost host, IReadOnlyList<string>? initialScriptPaths = null)
    {
        _host = host;
        _worldApi = new EraWorldApiModule(host);
        _charaApi = new EraCharaApiModule(host);
        _storyApi = new EraStoryApiModule(host);
        _cardsApi = new EraCardsApiModule(host);
        (_runtime, _guardResetChunk) = CreateSandboxedRuntime();

        if (initialScriptPaths is { Count: > 0 })
            ReloadScripts(initialScriptPaths);
    }

    public int LoadedScriptCount { get { lock (_sync) return _loadedScriptCount; } }
    public string LastError { get { lock (_sync) return _lastError; } }

    public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths)
    {
        lock (_sync)
        {
            if (_disposed) return (false, 0, "Disposed");
            var (next, nextReset) = CreateSandboxedRuntime();
            var nextHooks = new Dictionary<string, List<LuaFunction>>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            int count = 0;
            foreach (string path in scriptPaths)
            {
                if (!File.Exists(path) || !EraScriptFileLocator.IsEraScriptOrKojo(path))
                    continue;
                try
                {
                    string src = File.ReadAllText(path);
                    var (_, retVals) = next.ExecuteAsync(src, path, throwOnCompileErrors: true).GetAwaiter().GetResult();
                    CollectExportedFunctions(retVals, nextHooks);
                    count++;
                }
                catch (Exception ex)
                {
                    // Per-file fault isolation: one broken/outdated Mod script never kills core or other Mod kojos!
                    errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
                }
            }

            if (count == 0 && errors.Count > 0)
            {
                next.Dispose();
                _lastError = string.Join(" | ", errors);
                return (false, _loadedScriptCount, _lastError);
            }

            EraRuntime old = _runtime;
            _runtime = next;
            _guardResetChunk = nextReset;
            _exportedHooks.Clear();
            foreach (var kv in nextHooks)
                _exportedHooks[kv.Key] = kv.Value;
            _loadedScriptCount = count;
            _lastError = errors.Count > 0 ? string.Join(" | ", errors) : "";
            old.Dispose();
            return (errors.Count == 0, count, _lastError);
        }
    }

    public (bool Success, string Error) ExecuteSource(string ersOrErkSource, string virtualPath = "inline.ers")
    {
        lock (_sync)
        {
            if (_disposed) return (false, "Disposed");
            try
            {
                var (_, retVals) = _runtime.ExecuteAsync(ersOrErkSource, virtualPath, throwOnCompileErrors: true).GetAwaiter().GetResult();
                CollectExportedFunctions(retVals, _exportedHooks);
                _loadedScriptCount++;
                _lastError = "";
                return (true, "");
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                return (false, ex.Message);
            }
        }
    }

    private static void CollectExportedFunctions(LuaValue[] retVals, Dictionary<string, List<LuaFunction>> target)
    {
        if (retVals.Length == 0 || !retVals[0].TryRead<LuaTable>(out LuaTable? exports) || exports is null)
            return;
        foreach (KeyValuePair<LuaValue, LuaValue> kv in exports)
        {
            if (kv.Key.TryRead<string>(out string? name) && !string.IsNullOrWhiteSpace(name) &&
                kv.Value.TryRead<LuaFunction>(out LuaFunction? fn) && fn is not null)
            {
                if (!target.TryGetValue(name, out List<LuaFunction>? list))
                {
                    list = [];
                    target[name] = list;
                }
                list.Add(fn);
            }
        }
    }

    /// <summary>
    /// 安全调用已加载脚本中定义的任意顶层/导出钩子函数（支持多 Mod 同名生命周期钩子链式依次执行，如 <c>export function on_enter_city(city_id)</c>）。
    /// </summary>
    public bool TryInvokeHook(string functionName, params object?[] args)
    {
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? toCall = ResolveFunctionChainLocked(functionName);
            if (toCall is null || toCall.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                for (int i = 0; i < toCall.Count; i++)
                    _runtime.State.CallAsync(toCall[i], luaArgs).AsTask().GetAwaiter().GetResult();
                return true;
            }
            catch (Exception ex)
            {
                _lastError = $"{functionName}: {ex.Message}";
                return false;
            }
        }
    }

    /// <summary>
    /// 按后加载 Mod 优先顺序（逆序）调用行动/规则处理函数；一旦某脚本返回 <c>true</c> 即停止回退。
    /// </summary>
    public bool TryInvokeBoolRule(string functionName, params object?[] args)
    {
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? toCall = ResolveFunctionChainLocked(functionName);
            if (toCall is null || toCall.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                for (int i = toCall.Count - 1; i >= 0; i--)
                {
                    LuaValue[] ret = _runtime.State.CallAsync(toCall[i], luaArgs).AsTask().GetAwaiter().GetResult();
                    if (ret.Length > 0 && ret[0].TryRead<bool>(out bool handled) && handled)
                        return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _lastError = $"{functionName}: {ex.Message}";
                return false;
            }
        }
    }

    public bool TryInvokeInt(string functionName, out int result, params object?[] args)
    {
        result = 0;
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        if (ret.TryRead<double>(out double d))
        {
            result = (int)Math.Round(d);
            return true;
        }
        return false;
    }

    public bool TryInvokeString(string functionName, out string result, params object?[] args)
    {
        result = "";
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        if (ret.TryRead<string>(out string? s) && s is not null)
        {
            result = s;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 同步最新玩家与角色上下文后，依次尝试触发候选 <c>.erk</c> <c>@EVENT</c> 钩子（如 <c>world_talk_aria</c> → <c>world_talk_arch_elegant</c> → <c>world_talk_default</c>），
    /// 将台词与旁白直接投递至信笺对话流。
    /// </summary>
    public bool TryInvokeKojoEvent(
        IReadOnlyList<string> candidateEventNames,
        string? targetId = null,
        Action<EraRuntime>? configureExtraGlobals = null)
    {
        if (candidateEventNames.Count == 0)
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            try
            {
                SyncLiveWorldGlobalsLocked(targetId);
                configureExtraGlobals?.Invoke(_runtime);

                foreach (string eventName in candidateEventNames)
                {
                    if (string.IsNullOrWhiteSpace(eventName))
                        continue;

                    _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                    int invoked = _runtime.Hooks.InvokeAsync(
                        _runtime.State,
                        "Event",
                        args: [],
                        predicate: entry => entry.PositionalArgs.Count > 0 &&
                                            entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                            string.Equals(ev, eventName, StringComparison.OrdinalIgnoreCase),
                        stopOnHandled: true).GetAwaiter().GetResult();

                    if (invoked > 0)
                        return true;
                }
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
            }
            return false;
        }
    }

    private bool TryInvokeTopFunction(string functionName, out LuaValue result, params object?[] args)
    {
        result = LuaValue.Nil;
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? toCall = ResolveFunctionChainLocked(functionName);
            if (toCall is null || toCall.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                LuaValue[] ret = _runtime.State.CallAsync(toCall[^1], luaArgs).AsTask().GetAwaiter().GetResult();
                if (ret.Length == 0)
                    return false;
                result = ret[0];
                return result.Type != LuaValueType.Nil;
            }
            catch (Exception ex)
            {
                _lastError = $"{functionName}: {ex.Message}";
                return false;
            }
        }
    }

    private List<LuaFunction>? ResolveFunctionChainLocked(string functionName)
    {
        if (_exportedHooks.TryGetValue(functionName, out List<LuaFunction>? exported) && exported.Count > 0)
            return exported;

        if (_runtime.State.Environment.TryGetValue(functionName, out LuaValue fnVal) &&
            fnVal.TryRead<LuaFunction>(out LuaFunction? globalFn) && globalFn is not null)
        {
            return [globalFn];
        }

        return null;
    }

    private void SyncLiveWorldGlobalsLocked(string? targetId)
    {
        string pName = string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName.Trim();
        EraGender pGender = EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender);

        LuaValue pVal = _runtime.GetGlobal("player");
        if (pVal.TryRead<LuaTable>(out LuaTable? pTbl) && pTbl is not null)
        {
            pTbl["name"] = pName;
            pTbl["call_name"] = pName;
            pTbl["gender"] = pGender.ToKey();
            pTbl["gender_label"] = pGender.ToDisplayName();
            pTbl["mood"] = _host.PlayerMood;
        }

        _runtime.SetGlobal("player_name", pName);
        EraScriptCatalogRegistrar.SyncPlayerGenderGlobals(_runtime, pGender);
        _runtime.SetGlobal("dp", _host.PlayerDp);
        _runtime.SetGlobal("rep", _host.PlayerReputation);
        _runtime.SetGlobal("reputation", _host.PlayerReputation);
        _runtime.SetGlobal("stamina", _host.PlayerStamina);
        _runtime.SetGlobal("spirit", _host.PlayerSpirit);
        _runtime.SetGlobal("day", _host.CurrentDay);
        _runtime.SetGlobal("room", _host.CurrentRoomId);
        _runtime.SetGlobal("room_name", _host.CurrentRoomName);
        _runtime.SetGlobal("district", _host.CurrentDistrictId);
        _runtime.SetGlobal("city", _host.CurrentCityId);
        _runtime.SetGlobal("time_slot", _host.CurrentTimeSlot);

        string resolvedTarget = string.IsNullOrWhiteSpace(targetId) ? "aria" : targetId.Trim();
        string tName = _host.CharaExists(resolvedTarget) ? _host.GetCharaName(resolvedTarget) : resolvedTarget;
        string tShort = _host.CharaExists(resolvedTarget) ? _host.GetCharaShortName(resolvedTarget) : tName;
        int tFavor = _host.GetCharaFavor(resolvedTarget);
        int tMood = _host.GetCharaMood(resolvedTarget);
        int tStage = _host.GetCharaTalkStage(resolvedTarget);

        _runtime.SetGlobal("target_id", resolvedTarget);
        _runtime.SetGlobal("target_name", tName);
        _runtime.SetGlobal("target_short_name", tShort);
        _runtime.SetGlobal("favor", tFavor);
        _runtime.SetGlobal("talk_stage", tStage);

        if (EraScriptCatalogRegistrar.IsValidEraIdentifier(resolvedTarget))
        {
            LuaValue charaVal = _runtime.GetGlobal(resolvedTarget);
            LuaTable charaTbl;
            if (charaVal.TryRead<LuaTable>(out LuaTable? existingTbl) && existingTbl is not null)
            {
                charaTbl = existingTbl;
                charaTbl["name"] = tName;
                charaTbl["call_name"] = tShort;
                charaTbl["favor"] = tFavor;
                charaTbl["mood"] = tMood;
            }
            else
            {
                charaTbl = EraScriptCatalogRegistrar.CreateCharaLuaTable(resolvedTarget, tName, EraGender.Genderless, tFavor, tMood, "#38BDF8");
                _runtime.SetCharacter(resolvedTarget, charaTbl);
            }
            _runtime.SetCharacter("target", charaTbl);
        }
    }

    private ValueTask HandleKojoSayAsync(EraSayRequest req, CancellationToken _)
    {
        string speakerKey = "player";
        if (req.Speaker.TryRead<LuaTable>(out LuaTable? tbl) && tbl is not null)
        {
            if (tbl["key"].TryRead<string>(out string? k) && !string.IsNullOrWhiteSpace(k))
                speakerKey = k;
        }
        else if (req.Speaker.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
        {
            speakerKey = s;
        }

        string resolvedText = EraScriptCatalogRegistrar.ExpandNamedPlaceholders(_runtime, req.Text);

        if (string.Equals(speakerKey, "player", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speakerKey, "self", StringComparison.OrdinalIgnoreCase))
        {
            _host.EmitStoryPlayerSay(resolvedText);
        }
        else
        {
            if (string.Equals(speakerKey, "target", StringComparison.OrdinalIgnoreCase))
            {
                LuaValue tId = _runtime.GetGlobal("target_id");
                if (tId.TryRead<string>(out string? actualId) && !string.IsNullOrWhiteSpace(actualId))
                    speakerKey = actualId;
            }
            _host.EmitStorySay(speakerKey, resolvedText);
        }

        return ValueTask.CompletedTask;
    }

    private (EraRuntime Runtime, EraCompileResult GuardReset) CreateSandboxedRuntime()
    {
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 120_000, ExecutionTimeout: TimeSpan.FromSeconds(5)));

        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);
        EraPlayerProfile profile = new(_host.PlayerName, EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender));
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt, profile, extraCharacters: _host.GetAllCharacters());

        _worldApi.InstallToLua(rt.State);
        _charaApi.InstallToLua(rt.State);
        _storyApi.InstallToLua(rt.State);
        _cardsApi.InstallToLua(rt.State);

        rt.UseSayHandler(HandleKojoSayAsync);
        rt.RegisterFunction("nar", (ctx, _) =>
        {
            if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
                _host.EmitStoryNarration(EraScriptCatalogRegistrar.ExpandNamedPlaceholders(rt, s));
            return ValueTask.FromResult(ctx.Return(true));
        });
        rt.RegisterFunction("toast", (ctx, _) =>
        {
            if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
                _host.EmitStoryToast(s);
            return ValueTask.FromResult(ctx.Return(true));
        });
        rt.RegisterFunction("show_cg", (ctx, _) =>
        {
            string id = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
            string cap = ctx.HasArgument(1) && ctx.GetArgument(1).TryRead<string>(out string? c) ? c : "";
            return ValueTask.FromResult(ctx.Return(_host.ShowStoryCg(id, cap)));
        });
        rt.RegisterFunction("hide_cg", (ctx, _) =>
        {
            _host.HideStoryCg();
            return ValueTask.FromResult(ctx.Return(true));
        });
        rt.RegisterFunction("unlock_cg", (ctx, _) =>
        {
            string id = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
            return ValueTask.FromResult(ctx.Return(_host.UnlockStoryCg(id)));
        });
        rt.RegisterFunction("has_cg", (ctx, _) =>
        {
            string id = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
            return ValueTask.FromResult(ctx.Return(_host.HasStoryCg(id)));
        });

        EraCompileResult resetChunk = rt.Compiler.Compile(
            "return nil",
            "<hook_guard_reset>.ers",
            emitOptions: EraEmitOptions.ForTarget(LuaTarget.Lua52, emitSandboxGuard: false));

        return (rt, resetChunk);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _runtime.Dispose();
        }
    }
}
