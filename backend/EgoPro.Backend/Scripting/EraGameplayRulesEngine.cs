using EraScript;
using EraScript.CodeGen;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// 纯 C# 通用数值公式与 <c>.erk</c> 决斗特写规则沙箱（供 <see cref="PlayerCardShopService"/>、
/// <see cref="RoguelikeDungeonService"/> 与 <see cref="EraDuelBridgeService"/> 委托执行外置 <c>.ers</c> / <c>.erk</c> 逻辑）。
/// </summary>
public sealed class EraGameplayRulesEngine : IDisposable
{
    private readonly object _sync = new();
    private readonly EraShopApiModule _shopApi;
    private readonly EraDungeonApiModule _dungeonApi;
    private readonly EraDuelBridgeApiModule _duelBridgeApi;
    private readonly EraAlterSphereApiModule _alterSphereApi;
    private readonly List<string> _stagedLines = [];
    private readonly bool _activityOnly;

    private EraRuntime _runtime;
    private EraCompileResult _guardResetChunk;
    private readonly Dictionary<string, List<LuaFunction>> _exportedFunctions = new(StringComparer.OrdinalIgnoreCase);
    private int _loadedScriptCount;
    private string _lastError = "";
    private bool _disposed;

    public EraGameplayRulesEngine(
        IEraShopScriptHost? shopHost = null,
        IEraDungeonScriptHost? dungeonHost = null,
        IEraDuelBridgeScriptHost? duelBridgeHost = null,
        IReadOnlyList<string>? initialScriptPaths = null,
        IEraAlterSphereScriptHost? alterSphereHost = null)
        : this(shopHost, dungeonHost, duelBridgeHost, initialScriptPaths, alterSphereHost, false) { }

    internal static EraGameplayRulesEngine CreateActivitySandbox(IReadOnlyList<string> paths) =>
        new(null, null, null, paths, null, true);

    private EraGameplayRulesEngine(IEraShopScriptHost? shopHost, IEraDungeonScriptHost? dungeonHost,
        IEraDuelBridgeScriptHost? duelBridgeHost, IReadOnlyList<string>? initialScriptPaths,
        IEraAlterSphereScriptHost? alterSphereHost, bool activityOnly)
    {
        _activityOnly = activityOnly;
        _shopApi = new EraShopApiModule(shopHost);
        _dungeonApi = new EraDungeonApiModule(dungeonHost);
        _duelBridgeApi = new EraDuelBridgeApiModule(duelBridgeHost);
        _alterSphereApi = new EraAlterSphereApiModule(alterSphereHost);
        (_runtime, _guardResetChunk) = CreateSandboxedRuntime();

        IReadOnlyList<string> resolvedPaths = initialScriptPaths ?? EraScriptFileLocator.DiscoverScriptFiles();
        if (resolvedPaths.Count > 0)
            ReloadScripts(resolvedPaths);
    }

    public int LoadedScriptCount { get { lock (_sync) return _loadedScriptCount; } }
    public string LastError { get { lock (_sync) return _lastError; } }

    public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths)
    {
        lock (_sync)
        {
            if (_disposed)
                return (false, 0, "Disposed");

            var (next, nextReset) = CreateSandboxedRuntime();
            var nextExports = new Dictionary<string, List<LuaFunction>>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            try
            {
                foreach (string path in scriptPaths)
                {
                    if (!File.Exists(path) || !EraScriptFileLocator.IsEraScriptOrKojo(path) ||
                        EraScriptFileLocator.IsActivityRule(path) != _activityOnly)
                        continue;
                    string src = File.ReadAllText(path);
                    var (_, retVals) = next.ExecuteAsync(src, path, throwOnCompileErrors: true).GetAwaiter().GetResult();
                    CollectExportedFunctions(retVals, nextExports);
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
            _guardResetChunk = nextReset;
            _exportedFunctions.Clear();
            foreach (var kv in nextExports)
                _exportedFunctions[kv.Key] = kv.Value;
            _loadedScriptCount = count;
            _lastError = "";
            old.Dispose();
            return (true, count, "");
        }
    }

    public (bool Success, string Error) ExecuteSource(string source, string virtualPath = "inline_rules.ers")
    {
        lock (_sync)
        {
            if (_disposed)
                return (false, "Disposed");
            try
            {
                var (_, retVals) = _runtime.ExecuteAsync(source, virtualPath, throwOnCompileErrors: true).GetAwaiter().GetResult();
                CollectExportedFunctions(retVals, _exportedFunctions);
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

    // 批量读取数值规则。Lua 表不跨线程、不泄露到世界或桥接层。
    internal Dictionary<string, int>? ReadIntegerMap(string functionName, params object?[] args)
    {
        lock (_sync)
        {
            if (!TryInvokeTopFunction(functionName, out var value, args) ||
                !value.TryRead<LuaTable>(out var table) || table is null) return null;
            Dictionary<string, int> fields = new(StringComparer.Ordinal);
            foreach (var pair in table)
            {
                if (fields.Count >= 32 || !pair.Key.TryRead<string>(out string? key) || key is null ||
                    !pair.Value.TryRead<double>(out double v) || !double.IsFinite(v) ||
                    v != Math.Truncate(v) || v is < int.MinValue or > int.MaxValue) return null;
                fields[key] = (int)v;
            }
            return fields;
        }
    }

    public bool TryInvokeDouble(string functionName, out double result, params object?[] args)
    {
        result = 0;
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        return ret.TryRead<double>(out result);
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
    /// 按后加载 Mod 优先顺序（逆序）调用规则处理函数；一旦某脚本返回 <c>true</c> 即视为已接管处理并停止回退。
    /// </summary>
    public bool TryInvokeBoolRule(string functionName, params object?[] args)
    {
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? list = ResolveFunctionChainLocked(functionName);
            if (list is null || list.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    LuaValue[] ret = _runtime.State.CallAsync(list[i], luaArgs).AsTask().GetAwaiter().GetResult();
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

    /// <summary>
    /// 依次尝试触发候选 <c>.erk</c> <c>@EVENT</c> 钩子并返回捕获的首句台词文本（专供决斗召唤/重创三层口上零硬编码解析）。
    /// </summary>
    public string? TryInvokeKojoSayLine(IReadOnlyList<string> candidateEventNames, Action<EraRuntime>? configureGlobals = null)
    {
        if (candidateEventNames.Count == 0)
            return null;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return null;

            try
            {
                configureGlobals?.Invoke(_runtime);
                foreach (string eventName in candidateEventNames)
                {
                    if (string.IsNullOrWhiteSpace(eventName))
                        continue;

                    _stagedLines.Clear();
                    _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                    int invoked = _runtime.Hooks.InvokeAsync(
                        _runtime.State,
                        "Event",
                        args: [],
                        predicate: entry => entry.PositionalArgs.Count > 0 &&
                                            entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                            string.Equals(ev, eventName, StringComparison.OrdinalIgnoreCase),
                        stopOnHandled: true).GetAwaiter().GetResult();

                    if (invoked > 0 && _stagedLines.Count > 0)
                        return _stagedLines[0];
                }
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
            }
            return null;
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

            List<LuaFunction>? list = ResolveFunctionChainLocked(functionName);
            if (list is null || list.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                LuaValue[] ret = _runtime.State.CallAsync(list[^1], luaArgs).AsTask().GetAwaiter().GetResult();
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
        if (_exportedFunctions.TryGetValue(functionName, out List<LuaFunction>? exported) && exported.Count > 0)
            return exported;

        if (_runtime.State.Environment.TryGetValue(functionName, out LuaValue fnVal) &&
            fnVal.TryRead<LuaFunction>(out LuaFunction? globalFn) && globalFn is not null)
        {
            return [globalFn];
        }

        return null;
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

    private (EraRuntime Runtime, EraCompileResult GuardReset) CreateSandboxedRuntime()
    {
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 120_000, ExecutionTimeout: TimeSpan.FromSeconds(5)));

        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt);

        if (!_activityOnly)
        {
            _shopApi.InstallToLua(rt.State);
            _dungeonApi.InstallToLua(rt.State);
            _duelBridgeApi.InstallToLua(rt.State);
            _alterSphereApi.InstallToLua(rt.State);
        }

        rt.UseSayHandler((req, _) =>
        {
            if (!string.IsNullOrWhiteSpace(req.Text))
                _stagedLines.Add(EraScriptCatalogRegistrar.ExpandNamedPlaceholders(rt, req.Text.Trim()));
            return ValueTask.CompletedTask;
        });
        rt.RegisterFunction("nar", (ctx, _) =>
        {
            if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
                _stagedLines.Add(EraScriptCatalogRegistrar.ExpandNamedPlaceholders(rt, s.Trim()));
            return ValueTask.FromResult(ctx.Return(true));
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
            if (_disposed)
                return;
            _disposed = true;
            _runtime.Dispose();
        }
    }
}
