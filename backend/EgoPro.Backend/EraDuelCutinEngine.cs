using EgoPro.Backend.Scripting;
using EraScript;
using EraScript.CodeGen;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend;

public sealed record EraCutinMessage(
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string Text,
    int AriaFavor,
    int FavorDelta);

public sealed record DuelEraContext(
    int Turn = 1,
    int SelfLp = 8000,
    int OppLp = 8000,
    string Phase = "Main1",
    int HandCount = 5,
    int TalkCount = 0);

/// <summary>
/// 封装独立上游库 <see cref="EraRuntime"/>（零内置库 LuaCSharp 沙箱 + <see cref="EraSandboxLimits"/>），
/// 同时支持两类决斗内 Gal 演出：
/// <list type="bullet">
///   <item><b>轻量侧边特写（Side Cut-in）</b>：无阻塞立刻返回台词列表，不打断出牌节奏；</item>
///   <item><b>完整交互式 Gal 剧情舞台（Interactive VN）</b>：利用 EraScript 原生异步挂起，逐句推送立绘与台词，并支持 <c>@CHOICE</c> 分支选项与好感状态实时写回。</item>
/// </list>
/// </summary>
public sealed class EraDuelCutinEngine : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _waitLock = new();
    private EraRuntime _runtime;
    private EraCompileResult _guardResetChunk;
    private LuaTable _playerTable;
    private LuaTable _ariaTable;
    private LuaTable _leonTable;
    private LuaTable _duelTable;
    private readonly EraMonsterGenderRegistry _monsterGenders;
    private readonly ExternalLocalizationManager _localization;
    private readonly List<(string SpeakerKey, string SpeakerName, string Expr, string Text)> _stagedSays = new();

    private bool _hasExternalScriptLoaded;
    private int _loadedScriptCount;
    private bool _isInteractiveVnMode;
    private volatile bool _vnSkipRequested;
    private int _vnFavorAtLastEmit;
    private TaskCompletionSource<bool>? _pendingAdvanceTcs;
    private TaskCompletionSource<string>? _pendingChoiceTcs;
    private bool _disposed;

    public event Action<string, IReadOnlyDictionary<string, object?>>? VnEventEmitted;

    public EraDuelCutinEngine(
        string? kojoFilePath = null,
        EraMonsterGenderRegistry? monsterGenders = null,
        EraPlayerProfile? playerProfile = null,
        IReadOnlyList<string>? externalScriptPaths = null,
        ExternalLocalizationManager? localization = null)
    {
        _monsterGenders = monsterGenders ?? new EraMonsterGenderRegistry();
        _localization = localization ?? new ExternalLocalizationManager();
        EraPlayerProfile profile = playerProfile ?? new EraPlayerProfile();

        (_runtime, _guardResetChunk, _playerTable, _ariaTable, _leonTable, _duelTable) =
            BuildFreshRuntime(profile, ariaFavor: 50, leonFavor: 20, ctx: new DuelEraContext());

        // 严格区分启动器壳子与外部 EraScript 项目：仅在外部项目提供脚本文件时加载执行，不强行内置固定剧情
        List<string> initialScripts = [];
        if (externalScriptPaths is { Count: > 0 })
            initialScripts.AddRange(externalScriptPaths.Where(File.Exists));
        else if (!string.IsNullOrWhiteSpace(kojoFilePath) && File.Exists(kojoFilePath))
            initialScripts.Add(kojoFilePath);

        if (initialScripts.Count > 0)
        {
            foreach (string path in initialScripts)
            {
                string source = File.ReadAllText(path);
                _runtime.ExecuteAsync(source, path).GetAwaiter().GetResult();
                _loadedScriptCount++;
            }
            _hasExternalScriptLoaded = _loadedScriptCount > 0;
        }
    }

    public bool HasExternalScriptLoaded => _hasExternalScriptLoaded;
    public int LoadedScriptCount => _loadedScriptCount;
    public int CurrentAriaFavor => ReadIntField(_ariaTable, "favor", 50);
    public bool IsVnActive => _isInteractiveVnMode;
    public EraPlayerProfile CurrentPlayerProfile => new(
        ReadStringField(_playerTable, "name", EraGenderRules.DefaultPlayerName),
        EraGenderRules.Parse(ReadStringField(_playerTable, "gender", EraGenderRules.DefaultPlayerGender.ToKey()), EraGenderRules.DefaultPlayerGender));

    /// <summary>
    /// 原子热重载外部项目 <c>scripts/</c> 与 <c>mods/*/scripts/</c> 中的全部 <c>.ers</c>/<c>.erk</c> 脚本：
    /// 保留玩家身份、性别、好感与当前决斗上下文；若新脚本存在语法错误则安全回滚，保持旧运行时继续工作。
    /// </summary>
    public (bool Success, int LoadedCount, string ErrorMessage) ReloadExternalScripts(IReadOnlyList<string> scriptPaths)
    {
        if (_disposed)
            return (false, 0, "Runtime disposed.");

        _gate.Wait();
        try
        {
            EraPlayerProfile profile = CurrentPlayerProfile;
            int ariaFavor = ReadIntField(_ariaTable, "favor", 50);
            int leonFavor = ReadIntField(_leonTable, "favor", 20);
            var ctx = new DuelEraContext(
                Turn: ReadIntField(_duelTable, "turn", 1),
                SelfLp: ReadIntField(_duelTable, "self_lp", 8000),
                OppLp: ReadIntField(_duelTable, "opp_lp", 8000),
                Phase: ReadStringField(_duelTable, "phase", "Main1"),
                HandCount: ReadIntField(_duelTable, "hand_count", 5),
                TalkCount: ReadIntField(_duelTable, "talk_count", 0));

            var (nextRt, nextReset, nextPlayer, nextAria, nextLeon, nextDuel) =
                BuildFreshRuntime(profile, ariaFavor, leonFavor, ctx);

            int loaded = 0;
            try
            {
                foreach (string path in scriptPaths)
                {
                    if (!File.Exists(path))
                        continue;
                    string src = File.ReadAllText(path);
                    nextRt.ExecuteAsync(src, path).GetAwaiter().GetResult();
                    loaded++;
                }
            }
            catch (Exception ex)
            {
                nextRt.Dispose();
                return (false, _loadedScriptCount, ex.Message);
            }

            EraRuntime oldRt = _runtime;
            _runtime = nextRt;
            _guardResetChunk = nextReset;
            _playerTable = nextPlayer;
            _ariaTable = nextAria;
            _leonTable = nextLeon;
            _duelTable = nextDuel;
            _loadedScriptCount = loaded;
            _hasExternalScriptLoaded = loaded > 0;
            oldRt.Dispose();
            return (true, loaded, "");
        }
        finally
        {
            _gate.Release();
        }
    }

    private (EraRuntime Runtime, EraCompileResult GuardReset, LuaTable Player, LuaTable Aria, LuaTable Leon, LuaTable Duel)
        BuildFreshRuntime(EraPlayerProfile profile, int ariaFavor, int leonFavor, DuelEraContext ctx)
    {
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 50_000, ExecutionTimeout: TimeSpan.FromMilliseconds(300)));

        // 在 EgoPro 宿主侧扩展 Chara 类型与四性别素質白名单，并注册 World/Chara/Story/Cards 开放世界模块类型（不修改上游 EraScript 仓库）
        rt.Compiler.Catalog.AddTalents("male", "female", "futanari", "genderless");
        EraBuiltInKojo.RegisterCommonStageGlobalsIfMissing(rt.Compiler.Catalog);
        EraWorldApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraCharaApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraStoryApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraCardsApiModule.RegisterToCatalog(rt.Compiler.Catalog);
        EraVnTheaterEngine.RegisterWorldGlobalsCatalog(rt.Compiler.Catalog);
        if (rt.Compiler.Catalog.NamedTypes.TryGetValue("Chara", out EraType? existingChara) &&
            existingChara is HostObjectType hostChara)
        {
            var extendedMembers = new Dictionary<string, EraType>(hostChara.Members, StringComparer.Ordinal)
            {
                ["gender"] = EraType.String,
                ["gender_label"] = EraType.String,
                ["accent"] = EraType.String,
            };
            var expressions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (hostChara.AllowedExpressions is not null)
                expressions.UnionWith(hostChara.AllowedExpressions);
            foreach (string expr in EraVnTheaterEngine.ExtendedVnExpressions)
                expressions.Add(expr);

            var extendedChara = new HostObjectType(
                "Chara",
                extendedMembers,
                IsCharacter: true,
                AllowedExpressions: expressions);
            rt.Compiler.Catalog.RegisterType("Chara", extendedChara);
            rt.Compiler.Catalog.RegisterGlobal("player", extendedChara);
            rt.Compiler.Catalog.RegisterGlobal("self", extendedChara);
            rt.Compiler.Catalog.RegisterGlobal("target", extendedChara);
        }

        string cleanName = string.IsNullOrWhiteSpace(profile.Name) ? EraGenderRules.DefaultPlayerName : profile.Name.Trim();
        var playerTable = new LuaTable
        {
            ["key"] = "player",
            ["name"] = cleanName,
            ["call_name"] = cleanName,
            ["gender"] = profile.Gender.ToKey(),
            ["gender_label"] = profile.Gender.ToDisplayName(),
        };
        var ariaTable = new LuaTable
        {
            ["key"] = "aria",
            ["name"] = "艾莉娅",
            ["call_name"] = "艾莉娅",
            ["gender"] = EraGender.Female.ToKey(),
            ["gender_label"] = EraGender.Female.ToDisplayName(),
            ["favor"] = ariaFavor,
        };
        var leonTable = new LuaTable
        {
            ["key"] = "leon",
            ["name"] = "雷欧",
            ["call_name"] = "雷欧",
            ["gender"] = EraGender.Male.ToKey(),
            ["gender_label"] = EraGender.Male.ToDisplayName(),
            ["favor"] = leonFavor,
        };
        var duelTable = new LuaTable
        {
            ["turn"] = ctx.Turn,
            ["self_lp"] = ctx.SelfLp,
            ["opp_lp"] = ctx.OppLp,
            ["phase"] = ctx.Phase,
            ["hand_count"] = ctx.HandCount,
            ["talk_count"] = ctx.TalkCount,
        };

        rt.SetCharacter("player", playerTable);
        rt.SetCharacter("self", playerTable);
        rt.SetCharacter("aria", ariaTable);
        rt.SetCharacter("leon", leonTable);
        rt.SetGlobal("player_name", cleanName);
        rt.SetGlobal("player_gender", profile.Gender.ToKey());
        rt.SetGlobal("dp", 0);
        rt.SetGlobal("rep", 0);
        rt.SetGlobal("reputation", 0);
        rt.SetGlobal("stamina", 100);
        rt.SetGlobal("spirit", 100);
        rt.SetGlobal("day", 1);
        rt.SetGlobal("room", "");
        rt.SetGlobal("district", "");
        rt.SetGlobal("city", "");
        rt.SetGlobal("time_slot", "morning");
        rt.SetGlobal("favor", ariaFavor);
        rt.SetGlobal("duel", duelTable);
        rt.Compiler.Catalog.RegisterGlobal("duel", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("monster_gender", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("player_gender", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("tr", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("t", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("current_locale", EraType.Any);
        rt.Compiler.Catalog.RegisterGlobal("vn_spine_cue", EraType.Any);
        rt.RegisterFunction("ask", HandleAskChoiceAsync);
        rt.RegisterFunction("monster_gender", HandleMonsterGenderLookup);
        rt.RegisterFunction("player_gender", HandlePlayerGenderLookup);
        rt.RegisterFunction("tr", HandleTranslateLookup);
        rt.RegisterFunction("t", HandleTranslateLookup);
        rt.RegisterFunction("current_locale", HandleCurrentLocaleLookup);
        rt.RegisterFunction("vn_spine_cue", HandleVnSpineCue);
        rt.UseSayHandler(HandleSayAsync);

        EraCompileResult resetChunk = rt.Compiler.Compile(
            "return nil",
            "<hook_guard_reset>.ers",
            emitOptions: EraEmitOptions.ForTarget(LuaTarget.Lua52, emitSandboxGuard: false));

        return (rt, resetChunk, playerTable, ariaTable, leonTable, duelTable);
    }

    public void SetPlayerProfile(string? name, EraGender gender)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? EraGenderRules.DefaultPlayerName : name.Trim();
        _playerTable["name"] = cleanName;
        _playerTable["call_name"] = cleanName;
        _playerTable["gender"] = gender.ToKey();
        _playerTable["gender_label"] = gender.ToDisplayName();
    }

    private ValueTask<int> HandleMonsterGenderLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        int code = context.HasArgument(0) && context.GetArgument(0).TryRead<double>(out double d) ? (int)d : 0;
        return ValueTask.FromResult(context.Return(_monsterGenders.GetMonsterGender(code).ToKey()));
    }

    private ValueTask<int> HandlePlayerGenderLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        return ValueTask.FromResult(context.Return(ReadStringField(_playerTable, "gender", EraGenderRules.DefaultPlayerGender.ToKey())));
    }

    /// <summary>
    /// 允许外部 EraScript 剧本显式发送多轨 Spine 动态立绘指令：
    /// <c>vn_spine_cue(side, spine_key, base_anim, expression, gesture, skin, mix)</c>
    /// </summary>
    private ValueTask<int> HandleVnSpineCue(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        string side = context.HasArgument(0) && context.GetArgument(0).TryRead<string>(out string? s0) && !string.IsNullOrWhiteSpace(s0) ? s0 : "left";
        string spineKey = context.HasArgument(1) && context.GetArgument(1).TryRead<string>(out string? s1) ? s1 : "";
        string baseAnim = context.HasArgument(2) && context.GetArgument(2).TryRead<string>(out string? s2) ? s2 : "";
        string expression = context.HasArgument(3) && context.GetArgument(3).TryRead<string>(out string? s3) ? s3 : "";
        string gesture = context.HasArgument(4) && context.GetArgument(4).TryRead<string>(out string? s4) ? s4 : "";
        string skin = context.HasArgument(5) && context.GetArgument(5).TryRead<string>(out string? s5) ? s5 : "";
        double mix = context.HasArgument(6) && context.GetArgument(6).TryRead<double>(out double d6) ? d6 : 0.22;

        EmitVn("era_vn_spine_cue", new Dictionary<string, object?>
        {
            ["side"] = side,
            ["spine_key"] = spineKey,
            ["base_anim"] = baseAnim,
            ["expression"] = expression,
            ["gesture"] = gesture,
            ["skin"] = skin,
            ["mix"] = mix,
        });

        return ValueTask.FromResult(context.Return(true));
    }

    private ValueTask<int> HandleTranslateLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        string key = context.HasArgument(0) && context.GetArgument(0).TryRead<string>(out string k) ? k : "";
        string? fallback = context.HasArgument(1) && context.GetArgument(1).TryRead<string>(out string fb) ? fb : null;
        return ValueTask.FromResult(context.Return(_localization.Translate(key, fallback)));
    }

    private ValueTask<int> HandleCurrentLocaleLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        return ValueTask.FromResult(context.Return(_localization.ActiveLocale));
    }

    public void UpdateDuelContext(DuelEraContext ctx)
    {
        _duelTable["turn"] = ctx.Turn;
        _duelTable["self_lp"] = ctx.SelfLp;
        _duelTable["opp_lp"] = ctx.OppLp;
        _duelTable["phase"] = ctx.Phase;
        _duelTable["hand_count"] = ctx.HandCount;
        _duelTable["talk_count"] = ctx.TalkCount;
    }

    /// <summary>
    /// 轻量侧边特写模式：不等待玩家点击，立刻返回该事件产出的台词集合。
    /// </summary>
    public async Task<IReadOnlyList<EraCutinMessage>> TriggerEventAsync(
        string eventName,
        DuelEraContext? ctx = null,
        CancellationToken ct = default)
    {
        if (_disposed || !_hasExternalScriptLoaded)
            return [];

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (ctx is not null)
                UpdateDuelContext(ctx);

            _isInteractiveVnMode = false;
            _vnSkipRequested = false;
            _stagedSays.Clear();
            await _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers", ct).ConfigureAwait(false);
            int beforeFavor = CurrentAriaFavor;
            await _runtime.Hooks.InvokeAsync(
                _runtime.State,
                "Event",
                args: [],
                predicate: entry => entry.PositionalArgs.Count > 0 &&
                                    entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                    string.Equals(ev, eventName, StringComparison.Ordinal),
                stopOnHandled: true,
                ct: ct).ConfigureAwait(false);
            int afterFavor = CurrentAriaFavor;
            int delta = afterFavor - beforeFavor;

            if (_stagedSays.Count == 0)
                return [];

            List<EraCutinMessage> list = new(_stagedSays.Count);
            for (int i = 0; i < _stagedSays.Count; i++)
            {
                var item = _stagedSays[i];
                int itemDelta = (i == _stagedSays.Count - 1) ? delta : 0;
                list.Add(new EraCutinMessage(item.SpeakerKey, item.SpeakerName, item.Expr, item.Text, afterFavor, itemDelta));
            }

            return list;
        }
        catch
        {
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 完整交互式 Gal 演出模式：逐句推送立绘与台词并在 <c>@CHOICE</c> 处挂起等待玩家选择。
    /// </summary>
    public async Task<bool> RunInteractiveVnEventAsync(
        string eventName,
        DuelEraContext? ctx = null,
        CancellationToken ct = default)
    {
        if (_disposed || !_hasExternalScriptLoaded)
            return false;

        if (!await _gate.WaitAsync(0, ct).ConfigureAwait(false))
            return false;

        int beforeFavor = CurrentAriaFavor;
        bool opened = false;
        try
        {
            if (ctx is not null)
                UpdateDuelContext(ctx);

            _isInteractiveVnMode = true;
            _vnSkipRequested = false;
            _vnFavorAtLastEmit = beforeFavor;

            // 交互阅读阶段仅保留步数上限防死循环，关闭墙钟超时避免玩家慢慢看剧情被误杀
            _runtime.UseSandboxLimits(new EraSandboxLimits(MaxSteps: 50_000, ExecutionTimeout: null));
            await _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers", ct).ConfigureAwait(false);

            opened = true;
            EmitVn("era_vn_open", new Dictionary<string, object?>
            {
                ["event"] = eventName,
                ["aria_favor"] = beforeFavor,
                ["turn"] = ReadIntField(_duelTable, "turn", 1),
                ["self_lp"] = ReadIntField(_duelTable, "self_lp", 8000),
                ["opp_lp"] = ReadIntField(_duelTable, "opp_lp", 8000),
            });

            int invoked = await _runtime.Hooks.InvokeAsync(
                _runtime.State,
                "Event",
                args: [],
                predicate: entry => entry.PositionalArgs.Count > 0 &&
                                    entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                    string.Equals(ev, eventName, StringComparison.Ordinal),
                stopOnHandled: true,
                ct: ct).ConfigureAwait(false);

            return invoked > 0;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            _isInteractiveVnMode = false;
            _vnSkipRequested = false;
            ClearPendingWaiters();
            _runtime.UseSandboxLimits(new EraSandboxLimits(MaxSteps: 50_000, ExecutionTimeout: TimeSpan.FromMilliseconds(300)));

            if (opened)
            {
                int afterFavor = CurrentAriaFavor;
                EmitVn("era_vn_close", new Dictionary<string, object?>
                {
                    ["event"] = eventName,
                    ["aria_favor"] = afterFavor,
                    ["favor_delta"] = afterFavor - beforeFavor,
                });
            }

            _gate.Release();
        }
    }

    public void AdvanceVn()
    {
        TaskCompletionSource<bool>? tcs;
        lock (_waitLock)
        {
            tcs = _pendingAdvanceTcs;
            _pendingAdvanceTcs = null;
        }
        tcs?.TrySetResult(true);
    }

    public void SubmitVnChoice(string choiceId)
    {
        TaskCompletionSource<string>? tcs;
        lock (_waitLock)
        {
            tcs = _pendingChoiceTcs;
            _pendingChoiceTcs = null;
        }
        tcs?.TrySetResult(choiceId ?? string.Empty);
    }

    public void SkipVn()
    {
        _vnSkipRequested = true;
        TaskCompletionSource<bool>? adv;
        TaskCompletionSource<string>? ch;
        lock (_waitLock)
        {
            adv = _pendingAdvanceTcs;
            _pendingAdvanceTcs = null;
            ch = _pendingChoiceTcs;
            _pendingChoiceTcs = null;
        }
        adv?.TrySetResult(true);
        ch?.TrySetResult(string.Empty);
    }

    private async ValueTask HandleSayAsync(EraSayRequest req, CancellationToken ct)
    {
        (string speakerKey, string speakerName) = ResolveSpeaker(req.Speaker);

        if (!_isInteractiveVnMode)
        {
            _stagedSays.Add((speakerKey, speakerName, req.Expression, req.Text));
            return;
        }

        if (_vnSkipRequested)
            return;

        int nowFavor = CurrentAriaFavor;
        int delta = nowFavor - _vnFavorAtLastEmit;
        _vnFavorAtLastEmit = nowFavor;

        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_waitLock)
        {
            _pendingAdvanceTcs = tcs;
        }

        EmitVn("era_vn_line", new Dictionary<string, object?>
        {
            ["speaker_key"] = speakerKey,
            ["speaker_name"] = speakerName,
            ["expression"] = string.IsNullOrWhiteSpace(req.Expression) ? "normal" : req.Expression,
            ["text"] = req.Text,
            ["side"] = string.Equals(speakerKey, "leon", StringComparison.OrdinalIgnoreCase) ? "right" : "left",
            ["aria_favor"] = nowFavor,
            ["favor_delta"] = delta,
        });

        using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));
        await tcs.Task.ConfigureAwait(false);
    }

    private async ValueTask<int> HandleAskChoiceAsync(LuaFunctionExecutionContext ctx, CancellationToken ct)
    {
        List<Dictionary<string, object?>> options = [];
        string firstUnlockedId = "choice_1";

        if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<LuaTable>(out LuaTable? arr))
        {
            int len = arr.ArrayLength;
            for (int i = 1; i <= len; i++)
            {
                if (!arr[i].TryRead<LuaTable>(out LuaTable? item))
                    continue;

                if (item["when"].TryRead<bool>(out bool whenVal) && !whenVal)
                    continue;

                string id = item["id"].TryRead<string>(out string? idStr) && !string.IsNullOrWhiteSpace(idStr)
                    ? idStr
                    : $"choice_{i}";
                string label = item["label"].TryRead<string>(out string? lblStr) ? lblStr : id;
                bool locked = item["lock"].TryRead<bool>(out bool lockVal) && lockVal;
                string reason = item["reason"].TryRead<string>(out string? rStr) ? rStr : "";

                if (!locked && options.All(static o => (bool)(o["locked"] ?? false)))
                    firstUnlockedId = id;

                options.Add(new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["label"] = label,
                    ["locked"] = locked,
                    ["reason"] = reason,
                });
            }
        }

        if (!_isInteractiveVnMode || _vnSkipRequested || options.Count == 0)
            return ctx.Return(firstUnlockedId);

        TaskCompletionSource<string> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_waitLock)
        {
            _pendingChoiceTcs = tcs;
        }

        EmitVn("era_vn_choice", new Dictionary<string, object?>
        {
            ["options"] = options.Cast<object?>().ToList(),
            ["aria_favor"] = CurrentAriaFavor,
        });

        using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));
        string picked = await tcs.Task.ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(picked))
            picked = firstUnlockedId;

        return ctx.Return(picked);
    }

    private static (string Key, string Name) ResolveSpeaker(LuaValue speaker)
    {
        string speakerKey = "player";
        string speakerName = EraGenderRules.DefaultPlayerName;
        if (speaker.TryRead<LuaTable>(out LuaTable? tbl))
        {
            if (tbl["key"].TryRead<string>(out string? k) && !string.IsNullOrWhiteSpace(k))
                speakerKey = k;
            if (tbl["name"].TryRead<string>(out string? n) && !string.IsNullOrWhiteSpace(n))
                speakerName = n;
        }
        else if (speaker.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
        {
            speakerKey = s;
            speakerName = s switch
            {
                "player" or "self" => EraGenderRules.DefaultPlayerName,
                "leon" => "雷欧",
                _ => s,
            };
        }
        return (speakerKey, speakerName);
    }

    private void EmitVn(string eventType, IReadOnlyDictionary<string, object?> payload)
    {
        VnEventEmitted?.Invoke(eventType, payload);
    }

    private void ClearPendingWaiters()
    {
        TaskCompletionSource<bool>? adv;
        TaskCompletionSource<string>? ch;
        lock (_waitLock)
        {
            adv = _pendingAdvanceTcs;
            _pendingAdvanceTcs = null;
            ch = _pendingChoiceTcs;
            _pendingChoiceTcs = null;
        }
        adv?.TrySetCanceled();
        ch?.TrySetCanceled();
    }

    private static int ReadIntField(LuaTable tbl, string key, int fallback)
    {
        LuaValue v = tbl[key];
        if (v.TryRead<double>(out double d))
            return (int)Math.Round(d);
        return fallback;
    }

    private static string ReadStringField(LuaTable tbl, string key, string fallback)
    {
        LuaValue v = tbl[key];
        if (v.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
            return s;
        return fallback;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ClearPendingWaiters();
        _runtime.Dispose();
        _gate.Dispose();
    }
}
