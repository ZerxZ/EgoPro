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
    private readonly EraCardsApiModule _cardsApi;

    private EraRuntime _runtime;
    private EraCompileResult _guardResetChunk;
    private readonly Dictionary<string, List<LuaFunction>> _exportedHooks = new(StringComparer.OrdinalIgnoreCase);
    private int _loadedScriptCount;
    private string _lastError = "";
    private bool _disposed;
    internal EraGameplayRulesEngine? ActivityRules { get; private set; }
    private string[] _activityPaths = [];

    public EraWorldScriptEngine(IEraWorldScriptHost host, IReadOnlyList<string>? initialScriptPaths = null)
    {
        _host = host;
        _worldApi = new EraWorldApiModule(host);
        _charaApi = new EraCharaApiModule(host);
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
                if (!File.Exists(path) || !EraScriptFileLocator.IsEraScriptOrKojo(path) || EraScriptFileLocator.IsActivityRule(path))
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

            // 预览不挂载世界写接口。只加载当前项目和已启用 Mod 的独立规则文件。
            var activities = scriptPaths.Where(p => EraScriptFileLocator.IsActivityRule(p) && File.Exists(p)).ToArray();
            if (activities.Length > 0 && ActivityRules is not null && activities.SequenceEqual(_activityPaths))
            {
                // 同一组文件热更失败时保留上次编译结果。停用或换序则不能沿用旧规则。
                var result = ActivityRules.ReloadScripts(activities);
                if (!result.Success) errors.Add(result.Error);
            }
            else
            {
                ActivityRules?.Dispose();
                _activityPaths = activities;
                ActivityRules = activities.Length == 0 ? null : EraGameplayRulesEngine.CreateActivitySandbox(activities);
                if (ActivityRules is { LastError.Length: > 0 }) errors.Add(ActivityRules.LastError);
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

        string resolvedTarget = string.IsNullOrWhiteSpace(targetId) ? _host.FocusedCharacterId : targetId.Trim();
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
        else
        {
            _runtime.SetCharacter("target", EraScriptCatalogRegistrar.CreateCharaLuaTable(
                resolvedTarget, tName, EraGender.Genderless, tFavor, tMood, ""));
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
        new EraStoryApiModule(_host, rt).InstallToLua(rt.State);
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
            ActivityRules?.Dispose();
            _runtime.Dispose();
        }
    }
}
