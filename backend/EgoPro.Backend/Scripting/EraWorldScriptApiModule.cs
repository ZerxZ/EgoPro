using EraScript;
using EraScript.Attributes;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using EgoPro.Backend.Content;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// 抽象、解耦的 EraScript 宿主世界接口：
/// 外部 Mod 与剧情脚本（<c>.ers</c> / <c>.erk</c>）绝不直接依赖 UI 或底层持久化，
/// 一切世界读写、角色互动、剧情演出与卡库联动均通过本抽象契约与 4 个 Roslyn <c>[EraModule]</c> 模块完成。
/// </summary>
public interface IEraWorldScriptHost
{
    string CurrentCityId { get; }
    string CurrentDistrictId { get; }
    string CurrentRoomId { get; }
    int CurrentDay { get; }
    string CurrentTimeSlot { get; }
    int PlayerDp { get; }
    int PlayerReputation { get; }
    string PlayerName { get; }
    string PlayerGenderKey { get; }

    int AddDp(int delta, string reason);
    int AddReputation(int delta, string reason);
    bool TravelCity(string cityId);
    bool TravelDistrict(string districtId);
    bool MoveToRoom(string roomId);

    string GetFlag(string key);
    void SetFlag(string key, string value);
    bool HasFlag(string key);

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

    int GetCharaFavor(string charaId);
    int AddCharaFavor(string charaId, int delta);
    int GetCharaMood(string charaId);
    int AddCharaMood(string charaId, int delta);
    string GetCharaRoom(string charaId);
    bool MoveCharaToRoom(string charaId, string roomId);
    bool SummonCharaSpirit(string charaId);
    bool UnlockCharaSpirit(string charaId);
    bool IsCharaFollowing(string charaId);

    void EmitStorySay(string speakerId, string text);
    void EmitStoryNarration(string text);
    void EmitStoryThought(string text);
    void EmitStoryToast(string text);
    bool QueueStoryDuel(string npcId, string deckId, string wagerKind);

    bool GrantCardToPlayer(int cardCode, string rarity);
    string GetCardName(int cardCode);
    string GetMonsterGenderKey(int cardCode);
    bool SetMonsterGenderKey(int cardCode, string genderKey);
}

/// <summary>EraScript <c>World.*</c> 开放世界与剧情标志模块（由 Roslyn 源生成器零反射导出）。</summary>
[EraModule("World")]
public sealed partial class EraWorldApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraWorldApiModule(IEraWorldScriptHost host) => _host = host;

    public string GetCity() => _host.CurrentCityId;
    public string GetDistrict() => _host.CurrentDistrictId;
    public string GetRoom() => _host.CurrentRoomId;
    public int GetDay() => _host.CurrentDay;
    public string GetTimeSlot() => _host.CurrentTimeSlot;
    public int GetDp() => _host.PlayerDp;
    public int GetReputation() => _host.PlayerReputation;
    public string GetPlayerName() => _host.PlayerName;
    public string GetPlayerGender() => _host.PlayerGenderKey;

    public int AddDp(int delta, string reason = "script") => _host.AddDp(delta, reason);
    public int AddReputation(int delta, string reason = "script") => _host.AddReputation(delta, reason);
    public bool TravelCity(string cityId) => _host.TravelCity(cityId);
    public bool TravelDistrict(string districtId) => _host.TravelDistrict(districtId);
    public bool MoveRoom(string roomId) => _host.MoveToRoom(roomId);

    public string GetFlag(string key) => _host.GetFlag(key);
    public void SetFlag(string key, string value) => _host.SetFlag(key, value);
    public bool HasFlag(string key) => _host.HasFlag(key);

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

    public bool RegisterCommand(int code, string categoryId, string label, string subtitle, string iconKey, string accentHex, string scriptHook, bool requireNpc = false) =>
        _host.RegisterCommand(new EraCommandDef($"cmd_{code}", code, categoryId, label, subtitle, iconKey, accentHex, false, requireNpc, false, false, 0, 0, scriptHook, 50, "<script>"));
}

/// <summary>EraScript <c>Chara.*</c> 角色关系、调度与卡灵唤醒模块。</summary>
[EraModule("Chara")]
public sealed partial class EraCharaApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraCharaApiModule(IEraWorldScriptHost host) => _host = host;

    public int GetFavor(string charaId) => _host.GetCharaFavor(charaId);
    public int AddFavor(string charaId, int delta) => _host.AddCharaFavor(charaId, delta);
    public int GetMood(string charaId) => _host.GetCharaMood(charaId);
    public int AddMood(string charaId, int delta) => _host.AddCharaMood(charaId, delta);
    public string GetRoom(string charaId) => _host.GetCharaRoom(charaId);
    public bool MoveTo(string charaId, string roomId) => _host.MoveCharaToRoom(charaId, roomId);
    public bool Summon(string charaId) => _host.SummonCharaSpirit(charaId);
    public bool UnlockSpirit(string charaId) => _host.UnlockCharaSpirit(charaId);
    public bool IsFollowing(string charaId) => _host.IsCharaFollowing(charaId);
}

/// <summary>EraScript <c>Story.*</c> 叙事演出、心声与剧情触发决斗模块。</summary>
[EraModule("Story")]
public sealed partial class EraStoryApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraStoryApiModule(IEraWorldScriptHost host) => _host = host;

    public void Say(string speakerId, string text) => _host.EmitStorySay(speakerId, text);
    public void Narrate(string text) => _host.EmitStoryNarration(text);
    public void Thought(string text) => _host.EmitStoryThought(text);
    public void Toast(string text) => _host.EmitStoryToast(text);
    public bool TriggerDuel(string npcId, string deckId = "", string wagerKind = "friendly") =>
        _host.QueueStoryDuel(npcId, deckId, wagerKind);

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
/// 纯 C# 世界剧情与 Mod 脚本沙箱执行器：
/// 将 <see cref="EraWorldApiModule"/>、<see cref="EraCharaApiModule"/>、<see cref="EraStoryApiModule"/>、<see cref="EraCardsApiModule"/>
/// 统一注入零内置库 <see cref="EraRuntime"/>，为开放世界剧情与 Mod 提供安全热重载钩子（<c>on_world_init</c>、<c>on_enter_city</c>、<c>on_enter_room</c>、<c>on_day_start</c> 等）。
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
        _runtime = CreateSandboxedRuntime();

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
            EraRuntime next = CreateSandboxedRuntime();
            var nextHooks = new Dictionary<string, List<LuaFunction>>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            try
            {
                foreach (string path in scriptPaths)
                {
                    if (!File.Exists(path))
                        continue;
                    if (!path.EndsWith(".ers", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string src = File.ReadAllText(path);
                    var (_, retVals) = next.ExecuteAsync(src, path).GetAwaiter().GetResult();
                    CollectExportedFunctions(retVals, nextHooks);
                    count++;
                }
            }
            catch (Exception ex)
            {
                next.Dispose();
                _lastError = ex.Message;
                return (false, _loadedScriptCount, ex.Message);
            }

            EraRuntime old = _runtime;
            _runtime = next;
            _exportedHooks.Clear();
            foreach (var kv in nextHooks)
                _exportedHooks[kv.Key] = kv.Value;
            _loadedScriptCount = count;
            _lastError = "";
            old.Dispose();
            return (true, count, "");
        }
    }

    public (bool Success, string Error) ExecuteSource(string ersSource, string virtualPath = "inline.ers")
    {
        lock (_sync)
        {
            if (_disposed) return (false, "Disposed");
            try
            {
                var (_, retVals) = _runtime.ExecuteAsync(ersSource, virtualPath).GetAwaiter().GetResult();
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
    /// 安全调用已加载脚本中定义的任意顶层/导出钩子函数（支持多 Mod 同名钩子链式依次执行，如 <c>export function on_enter_city(city_id)</c>）。
    /// 若脚本未定义该钩子则静默跳过，零异常开销。
    /// </summary>
    public bool TryInvokeHook(string functionName, params object?[] args)
    {
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            var toCall = new List<LuaFunction>();
            if (_exportedHooks.TryGetValue(functionName, out List<LuaFunction>? exported))
                toCall.AddRange(exported);

            if (toCall.Count == 0 &&
                _runtime.State.Environment.TryGetValue(functionName, out LuaValue fnVal) &&
                fnVal.TryRead<LuaFunction>(out LuaFunction? globalFn) && globalFn is not null)
            {
                toCall.Add(globalFn);
            }

            if (toCall.Count == 0)
                return false;

            try
            {
                var luaArgs = new LuaValue[args.Length];
                for (int i = 0; i < args.Length; i++)
                {
                    luaArgs[i] = args[i] switch
                    {
                        null => LuaValue.Nil,
                        string s => s,
                        int iv => iv,
                        long lv => lv,
                        double dv => dv,
                        bool bv => bv,
                        _ => args[i]!.ToString() ?? "",
                    };
                }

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

    private EraRuntime CreateSandboxedRuntime()
    {
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 120_000, ExecutionTimeout: TimeSpan.FromSeconds(5)));

        rt.Compiler.Catalog.AddTalents("male", "female", "futanari", "genderless");
        EraWorldApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraCharaApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraStoryApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraCardsApiModule.RegisterToCatalog(rt.Compiler.Catalog);

        _worldApi.InstallToLua(rt.State);
        _charaApi.InstallToLua(rt.State);
        _storyApi.InstallToLua(rt.State);
        _cardsApi.InstallToLua(rt.State);
        return rt;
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
