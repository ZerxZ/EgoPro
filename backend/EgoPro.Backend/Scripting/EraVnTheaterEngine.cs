using EraScript;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// Single evaluated <c>@CHOICE</c> branch emitted by an EraScript <c>.erk</c> visual novel theater script.
/// Pure C# 14 record with zero Godot or third-party dependencies.
/// </summary>
public sealed record EraVnChoiceOption(
    string Id,
    string Label,
    bool IsAllowed,
    string LockReason,
    string AccentHex = "");

/// <summary>
/// Simultaneous co-speaker line attached to an <see cref="EraVnLineState"/> via EraScript <c>@DO also_say(chara, "expr", "text")</c>.
/// </summary>
public sealed record EraVnConcurrentLine(
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string RawText,
    string AccentHex);

/// <summary>
/// Immutable visual novel beat currently suspended in <see cref="EraVnTheaterEngine"/>.
/// Directly feeds EgoGui's <c>EgoDialogueBalloon</c>, <c>EgoDialogueSpatialBubble</c>, and <c>EgoDialogueResponsesMenu</c>.
/// </summary>
public sealed record EraVnLineState(
    int Seq,
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string RawText,
    string AccentHex,
    string Timestamp,
    string ThoughtText,
    IReadOnlyList<EraVnChoiceOption> Choices,
    bool IsChoicePromptUpdate = false,
    IReadOnlyList<EraVnConcurrentLine>? ConcurrentLines = null);

/// <summary>
/// Stage audiovisual / toast cue emitted by EraScript <c>@TOAST</c>, <c>@BG</c>, <c>@BGM</c>,
/// <c>@SFX</c>, <c>@SE</c>, <c>@TRANS</c>, or <c>@CAMERA_ZOOM</c> directives during VN playback.
/// </summary>
public sealed record EraVnStageCue(
    string Kind,
    string Value,
    double NumericArg = 0);

/// <summary>
/// 100% 原生 EraScript (<c>.erk</c> / <c>.ers</c>) 驱动的 Visual Novel / Galgame 互动剧场引擎（纯 C# 14 / .NET 10，零 Godot 依赖、零第三方对话库）。
/// <para>
/// 直接复用上游 <see cref="EraRuntime"/> 零内置库 LuaCSharp 沙箱与原生协程挂起（无需脚本写 <c>await</c>），
/// 将 <c>aria.smile: ...</c>、旁白 <c>nar(...)</c>、<c>@CHOICE [WHEN/LOCK/REASON]</c>、<c>@JUMP</c>、<c>@DO</c>、
/// <c>@TOAST</c> / <c>@BG</c> / <c>@BGM</c> / <c>@SFX</c> 与 Roslyn <c>[EraModule]</c>（<c>World.*</c> / <c>Chara.*</c> / <c>Story.*</c> / <c>Cards.*</c>）
/// 实时连接至 <see cref="IEraWorldScriptHost"/>。
/// </para>
/// </summary>
public sealed class EraVnTheaterEngine : IDisposable
{
    internal static readonly string[] ExtendedVnExpressions =
    [
        "normal", "default", "smile", "happy", "blush", "shy",
        "angry", "fierce", "surprised", "shock", "sad",
        "confident", "serious", "smug", "thinking", "worry", "calm", "excited",
    ];

    private readonly IEraWorldScriptHost _host;
    private readonly Func<ExplorationUiSnapshot?>? _snapshotProvider;
    private readonly ExternalLocalizationManager _localization;
    private readonly EraWorldApiModule _worldApi;
    private readonly EraCharaApiModule _charaApi;
    private readonly EraStoryApiModule _storyApi;
    private readonly EraCardsApiModule _cardsApi;
    private readonly object _sessionLock = new();

    private ActiveSession? _activeSession;
    private bool _disposed;

    public event Action<EraVnLineState>? StateChanged;
    public event Action<EraVnStageCue>? StageCueEmitted;
    public event Action<string>? CuePassed;
    public event Action<double>? BlockingWaitStarted;
    public event Action? BlockingWaitCompleted;
    public event Action? SessionEnded;

    public EraVnTheaterEngine(
        IEraWorldScriptHost host,
        Func<ExplorationUiSnapshot?>? snapshotProvider = null,
        ExternalLocalizationManager? localization = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _snapshotProvider = snapshotProvider;
        _localization = localization ?? new ExternalLocalizationManager();
        _worldApi = new EraWorldApiModule(host);
        _charaApi = new EraCharaApiModule(host);
        _storyApi = new EraStoryApiModule(host);
        _cardsApi = new EraCardsApiModule(host);
    }

    public bool IsActive
    {
        get
        {
            lock (_sessionLock)
                return _activeSession is { IsFinished: false };
        }
    }

    public EraVnLineState? CurrentLine
    {
        get
        {
            lock (_sessionLock)
                return _activeSession?.CurrentLine;
        }
    }

    public string LastError { get; private set; } = "";

    /// <summary>
    /// 编译并启动一份 EraScript <c>.erk</c> / <c>.ers</c> 剧场脚本，运行至首个台词/选项挂起点或结束。
    /// </summary>
    public async Task<EraVnLineState?> StartEventAsync(
        string erkSourceOrPath,
        string eventName = "vn_theater",
        bool isFilePath = true,
        CancellationToken ct = default)
    {
        if (_disposed)
            return null;

        Stop();
        LastError = "";

        string source;
        string virtualPath;
        if (isFilePath)
        {
            if (string.IsNullOrWhiteSpace(erkSourceOrPath) || !File.Exists(erkSourceOrPath))
            {
                LastError = $"EraScript VN script file not found: {erkSourceOrPath}";
                return null;
            }
            source = await File.ReadAllTextAsync(erkSourceOrPath, ct).ConfigureAwait(false);
            virtualPath = erkSourceOrPath;
        }
        else
        {
            source = erkSourceOrPath ?? "";
            virtualPath = "inline_vn_theater.erk";
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            LastError = "EraScript VN script source is empty.";
            return null;
        }

        var session = new ActiveSession(this, virtualPath, eventName);
        EraRuntime rt;
        try
        {
            rt = BuildSandboxedRuntime(session);
            session.Runtime = rt;
            // Compile and load top-level @EVENT / @KOJO declarations into the sandbox
            await rt.ExecuteAsync(source, virtualPath, throwOnCompileErrors: true, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            session.Dispose();
            return null;
        }

        TaskCompletionSource<EraVnLineState?> firstStepTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sessionLock)
        {
            if (_disposed)
            {
                session.Dispose();
                return null;
            }
            session.StepReady = firstStepTcs;
            _activeSession = session;
        }

        // Launch interactive EraScript coroutine on thread pool (zero blocking on caller / UI thread)
        session.RunnerTask = Task.Run(() => RunSessionCoroutineAsync(session), CancellationToken.None);

        using CancellationTokenRegistration cancelReg = ct.Register(() => firstStepTcs.TrySetCanceled(ct));
        return await firstStepTcs.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// 推进当前挂起的台词/旁白行，并等待 EraScript 协程抵达下一句台词、下一组 <c>@CHOICE</c> 或结束。
    /// </summary>
    public async Task<EraVnLineState?> AdvanceAsync(CancellationToken ct = default)
    {
        ActiveSession? session;
        TaskCompletionSource<bool>? advTcs;
        TaskCompletionSource<EraVnLineState?> nextStepTcs;

        lock (_sessionLock)
        {
            session = _activeSession;
            if (session is null || session.IsFinished)
                return null;

            lock (session.Sync)
            {
                if (session.PendingAdvance is null)
                    return session.CurrentLine;

                advTcs = session.PendingAdvance;
                session.PendingAdvance = null;
                nextStepTcs = new TaskCompletionSource<EraVnLineState?>(TaskCreationOptions.RunContinuationsAsynchronously);
                session.StepReady = nextStepTcs;
            }
        }

        advTcs.TrySetResult(true);
        using CancellationTokenRegistration cancelReg = ct.Register(() => nextStepTcs.TrySetCanceled(ct));
        return await nextStepTcs.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// 向当前挂起的 <c>@CHOICE</c> 节点提交选项 ID，并等待 EraScript 协程执行分支（含 <c>@DO</c>/<c>@JUMP</c>）至下一挂起点或结束。
    /// </summary>
    public async Task<EraVnLineState?> SelectChoiceAsync(string choiceId, CancellationToken ct = default)
    {
        ActiveSession? session;
        TaskCompletionSource<string>? choiceTcs;
        TaskCompletionSource<EraVnLineState?> nextStepTcs;

        lock (_sessionLock)
        {
            session = _activeSession;
            if (session is null || session.IsFinished)
                return null;

            lock (session.Sync)
            {
                if (session.PendingChoice is null)
                    return session.CurrentLine;

                choiceTcs = session.PendingChoice;
                session.PendingChoice = null;
                nextStepTcs = new TaskCompletionSource<EraVnLineState?>(TaskCreationOptions.RunContinuationsAsynchronously);
                session.StepReady = nextStepTcs;
            }
        }

        choiceTcs.TrySetResult(choiceId ?? string.Empty);
        using CancellationTokenRegistration cancelReg = ct.Register(() => nextStepTcs.TrySetCanceled(ct));
        return await nextStepTcs.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// 安全中止当前正在运行的 EraScript VN 协程并清理挂起等待句柄。
    /// </summary>
    public void Stop()
    {
        ActiveSession? prev;
        lock (_sessionLock)
        {
            prev = _activeSession;
            _activeSession = null;
        }
        prev?.Cancel();
    }

    private async Task RunSessionCoroutineAsync(ActiveSession session)
    {
        EraRuntime rt = session.Runtime!;
        CancellationToken ct = session.Cts.Token;
        try
        {
            string[] candidates = (session.EventName ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (candidates.Length == 0)
                candidates = ["vn_theater"];

            if (!string.IsNullOrWhiteSpace(candidates[0]))
                CuePassed?.Invoke(candidates[0]);

            int invoked = 0;
            foreach (string candEvent in candidates)
            {
                invoked = await rt.Hooks.InvokeAsync(
                    rt.State,
                    "Event",
                    args: [],
                    predicate: entry => entry.PositionalArgs.Count > 0 &&
                                        entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                        string.Equals(ev, candEvent, StringComparison.OrdinalIgnoreCase),
                    stopOnHandled: true,
                    ct: ct).ConfigureAwait(false);
                if (invoked > 0)
                    break;
            }

            // Fallback 1: direct @KOJO function name match (e.g. "vn_theater_start" or "start")
            if (invoked == 0)
            {
                foreach (string candEvent in candidates)
                {
                    if (rt.State.Environment.TryGetValue(candEvent, out LuaValue fnVal) &&
                        fnVal.TryRead<LuaFunction>(out LuaFunction? directFn) && directFn is not null)
                    {
                        await rt.State.CallAsync(directFn, [], ct).ConfigureAwait(false);
                        invoked = 1;
                        break;
                    }
                }
            }

            // Fallback 2: invoke first registered @EVENT hook if caller passed generic "start" or a custom character script
            if (invoked == 0 && candidates.Any(static c => string.Equals(c, "start", StringComparison.OrdinalIgnoreCase)))
            {
                await rt.Hooks.InvokeAsync(
                    rt.State,
                    "Event",
                    args: [],
                    predicate: null,
                    stopOnHandled: true,
                    ct: ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation via Stop() or Dispose()
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
        finally
        {
            TaskCompletionSource<EraVnLineState?>? pendingStep;
            lock (session.Sync)
            {
                session.IsFinished = true;
                session.CurrentLine = null;
                pendingStep = session.StepReady;
                session.StepReady = null;
                session.PendingAdvance?.TrySetCanceled();
                session.PendingAdvance = null;
                session.PendingChoice?.TrySetCanceled();
                session.PendingChoice = null;
            }

            bool wasCurrent;
            lock (_sessionLock)
            {
                wasCurrent = ReferenceEquals(_activeSession, session);
                if (wasCurrent)
                    _activeSession = null;
            }

            pendingStep?.TrySetResult(null);
            session.Dispose();

            if (wasCurrent && !_disposed)
                SessionEnded?.Invoke();
        }
    }

    private EraRuntime BuildSandboxedRuntime(ActiveSession session)
    {
        // Keep MaxSteps safety cap against infinite loops while disabling wall-clock ExecutionTimeout
        // so slow VN readers are never terminated mid-dialogue.
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: Environment.TickCount)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 80_000, ExecutionTimeout: null));

        // 1. Register EgoPro's four genders + all Roslyn [EraModule] host modules + EraScript stage commands
        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);

        _worldApi.InstallToLua(rt.State);
        _charaApi.InstallToLua(rt.State);
        _storyApi.InstallToLua(rt.State);
        _cardsApi.InstallToLua(rt.State);

        // 3. Populate live player + world NPC character objects (auto-discovers ALL roster/Mod NPCs!)
        ExplorationUiSnapshot? snap = _snapshotProvider?.Invoke();
        string playerName = string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName.Trim();
        EraGender playerGender = EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender);
        var playerTable = CreateCharaTable(
            key: "player",
            name: playerName,
            genderKey: playerGender.ToKey(),
            genderLabel: playerGender.ToDisplayName(),
            favor: 0,
            mood: 100,
            accentHex: "#67E8F9");
        rt.SetCharacter("player", playerTable);
        rt.SetCharacter("self", playerTable);
        session.SpeakerAccents["player"] = "#67E8F9";
        session.SpeakerAccents[playerName] = "#67E8F9";

        var registeredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "player", "self" };
        if (snap?.AllRosterNpcs is { Count: > 0 } allNpcs)
        {
            foreach (TargetNpcSnapshot npc in allNpcs)
                RegisterNpcChara(rt, session, registeredIds, npc);
        }
        else if (snap?.PresentNpcs is { Count: > 0 } presentNpcs)
        {
            foreach (TargetNpcSnapshot npc in presentNpcs)
                RegisterNpcChara(rt, session, registeredIds, npc);
        }

        // Always ensure full Starlight City & open-world anchor cast identifiers resolve cleanly
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt, new EraPlayerProfile(playerName, playerGender), registeredIds: registeredIds);
        session.SpeakerAccents.TryAdd("aria", "#F5C451");
        session.SpeakerAccents.TryAdd("leon", "#38BDF8");
        session.SpeakerAccents.TryAdd("mira", "#A78BFA");
        session.SpeakerAccents.TryAdd("ren", "#F472B6");

        // Bind `target` to the currently focused NPC if present, else `aria`
        string focusedId = snap?.FocusedTarget?.Id ?? "aria";
        LuaValue focusedVal = rt.GetGlobal(focusedId);
        if (focusedVal.Type == LuaValueType.Table)
            rt.SetCharacter("target", focusedVal);

        // 4. Register live world convenience globals in both Catalog & Lua Environment
        RegisterWorldGlobalsCatalog(rt.Compiler.Catalog);
        SyncWorldGlobalsToLua(rt, session);

        // 5. Bind native EraScript .erk handlers (say / also_say / wait / cue / nar / ask / toast / bg / bgm / sfx / se / trans / camera_zoom / tr)
        rt.UseSayHandler((req, ct) => HandleSayAsync(session, req, ct));
        rt.RegisterFunction("also_say", (ctx, ct) => HandleAlsoSay(session, ctx));
        rt.RegisterFunction("wait", (ctx, ct) => HandleWaitAsync(session, ctx, ct));
        rt.RegisterFunction("cue", (ctx, ct) => HandleCueMarker(session, ctx));
        rt.RegisterFunction("nar", (ctx, ct) => HandleNarAsync(session, ctx, ct));
        rt.RegisterFunction("ask", (ctx, ct) => HandleAskChoiceAsync(session, ctx, ct));
        rt.RegisterFunction("toast", (ctx, ct) => HandleStageCue(session, "toast", ctx, forwardToast: true));
        rt.RegisterFunction("bg", (ctx, ct) => HandleStageCue(session, "bg", ctx));
        rt.RegisterFunction("bgm", (ctx, ct) => HandleStageCue(session, "bgm", ctx));
        rt.RegisterFunction("sfx", (ctx, ct) => HandleStageCue(session, "sfx", ctx));
        rt.RegisterFunction("se", (ctx, ct) => HandleStageCue(session, "se", ctx));
        rt.RegisterFunction("trans", (ctx, ct) => HandleStageCue(session, "trans", ctx));
        rt.RegisterFunction("show_cg", (ctx, ct) => HandleShowCgCue(session, ctx));
        rt.RegisterFunction("hide_cg", (ctx, ct) => HandleHideCgCue(session, ctx));
        rt.RegisterFunction("unlock_cg", (ctx, ct) => HandleUnlockCgCue(ctx));
        rt.RegisterFunction("has_cg", (ctx, ct) => HandleHasCgCue(ctx));
        rt.RegisterFunction("camera_zoom", (ctx, ct) => HandleCameraZoomCue(session, ctx));
        rt.RegisterFunction("tr", HandleTranslateLookup);
        rt.RegisterFunction("t", HandleTranslateLookup);
        rt.RegisterFunction("current_locale", HandleCurrentLocaleLookup);

        return rt;
    }

    private void RegisterNpcChara(
        EraRuntime rt,
        ActiveSession session,
        HashSet<string> registeredIds,
        TargetNpcSnapshot npc)
    {
        if (string.IsNullOrWhiteSpace(npc.Id) || !registeredIds.Add(npc.Id))
            return;

        EraGender g = EraGenderRules.Parse(npc.GenderLabel, EraGender.Genderless);
        var tbl = CreateCharaTable(
            key: npc.Id,
            name: npc.Name,
            genderKey: g.ToKey(),
            genderLabel: string.IsNullOrWhiteSpace(npc.GenderLabel) ? g.ToDisplayName() : npc.GenderLabel,
            favor: npc.Favorability,
            mood: npc.Mood,
            accentHex: npc.AccentHex);
        rt.SetCharacter(npc.Id, tbl);
        session.SpeakerAccents[npc.Id] = npc.AccentHex;
        session.SpeakerAccents[npc.Name] = npc.AccentHex;
        if (!string.IsNullOrWhiteSpace(npc.ShortName))
            session.SpeakerAccents[npc.ShortName] = npc.AccentHex;
    }

    private static LuaTable CreateCharaTable(
        string key,
        string name,
        string genderKey,
        string genderLabel,
        int favor,
        int mood,
        string accentHex) =>
        new()
        {
            ["key"] = key,
            ["name"] = name,
            ["call_name"] = name,
            ["gender"] = genderKey,
            ["gender_label"] = genderLabel,
            ["favor"] = favor,
            ["mood"] = mood,
            ["accent"] = accentHex,
        };

    internal static void RegisterWorldGlobalsCatalog(HostTypeCatalog catalog)
    {
        EraScriptCatalogRegistrar.RegisterSharedGlobals(catalog);
    }

    private void SyncWorldGlobalsToLua(EraRuntime rt, ActiveSession session)
    {
        ExplorationUiSnapshot? snap = _snapshotProvider?.Invoke();
        string playerName = string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName.Trim();
        int dp = _host.PlayerDp;
        int rep = _host.PlayerReputation;
        int stamina = snap?.Stamina ?? 100;
        int spirit = snap?.Spirit ?? 100;
        int day = _host.CurrentDay;
        string room = snap?.RoomId ?? _host.CurrentRoomId;
        string roomName = snap?.RoomName ?? _host.CurrentRoomName;
        string district = snap?.DistrictName ?? _host.CurrentDistrictId;
        string city = snap?.CurrentCityName ?? _host.CurrentCityId;
        string slot = _host.CurrentTimeSlot;
        string targetId = snap?.FocusedTarget?.Id ?? "aria";
        string targetName = snap?.FocusedTarget?.Name ?? (_host.CharaExists(targetId) ? _host.GetCharaName(targetId) : targetId);
        string targetShort = snap?.FocusedTarget?.ShortName ?? (_host.CharaExists(targetId) ? _host.GetCharaShortName(targetId) : targetName);
        int favor = snap?.FocusedTarget?.Favorability ?? _host.GetCharaFavor(targetId);
        int talkStage = _host.GetCharaTalkStage(targetId);

        EraGender pGender = EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender);
        rt.SetGlobal("player_name", playerName);
        EraScriptCatalogRegistrar.SyncPlayerGenderGlobals(rt, pGender);
        rt.SetGlobal("dp", dp);
        rt.SetGlobal("rep", rep);
        rt.SetGlobal("reputation", rep);
        rt.SetGlobal("stamina", stamina);
        rt.SetGlobal("spirit", spirit);
        rt.SetGlobal("day", day);
        rt.SetGlobal("room", room);
        rt.SetGlobal("room_name", roomName);
        rt.SetGlobal("district", district);
        rt.SetGlobal("city", city);
        rt.SetGlobal("time_slot", slot);
        rt.SetGlobal("target_id", targetId);
        rt.SetGlobal("target_name", targetName);
        rt.SetGlobal("target_short_name", targetShort);
        rt.SetGlobal("favor", favor);
        rt.SetGlobal("talk_stage", talkStage);
        session.CurrentClockText = snap?.ClockText ?? "";
    }

    private async ValueTask HandleSayAsync(ActiveSession session, EraSayRequest req, CancellationToken ct)
    {
        (string speakerKey, string speakerName, string accentHex) = ResolveSpeaker(session, req.Speaker);
        string expr = string.IsNullOrWhiteSpace(req.Expression) ? "normal" : req.Expression.Trim();
        string text = session.Runtime is not null
            ? EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, req.Text ?? "")
            : (req.Text ?? "");
        IReadOnlyList<EraVnConcurrentLine>? concurrent = DrainPendingConcurrentLines(session);

        var lineState = new EraVnLineState(
            Seq: session.NextSeq(),
            SpeakerKey: speakerKey,
            SpeakerName: speakerName,
            Expression: expr,
            RawText: text,
            AccentHex: accentHex,
            Timestamp: session.CurrentClockText,
            ThoughtText: "",
            Choices: [],
            IsChoicePromptUpdate: false,
            ConcurrentLines: concurrent);

        await SuspendOnLineAsync(session, lineState, ct).ConfigureAwait(false);
        // Refresh convenience globals after resume so subsequent @CHOICE / @IF sees any live @DO changes
        if (session.Runtime is not null)
            SyncWorldGlobalsToLua(session.Runtime, session);
    }

    private async ValueTask<int> HandleNarAsync(ActiveSession session, LuaFunctionExecutionContext ctx, CancellationToken ct)
    {
        string rawNar = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
        string text = session.Runtime is not null
            ? EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, rawNar)
            : rawNar;
        IReadOnlyList<EraVnConcurrentLine>? concurrent = DrainPendingConcurrentLines(session);
        var lineState = new EraVnLineState(
            Seq: session.NextSeq(),
            SpeakerKey: "",
            SpeakerName: "",
            Expression: "",
            RawText: text,
            AccentHex: "#38E1FF",
            Timestamp: session.CurrentClockText,
            ThoughtText: "",
            Choices: [],
            IsChoicePromptUpdate: false,
            ConcurrentLines: concurrent);

        await SuspendOnLineAsync(session, lineState, ct).ConfigureAwait(false);
        if (session.Runtime is not null)
            SyncWorldGlobalsToLua(session.Runtime, session);
        return ctx.Return();
    }

    private ValueTask<int> HandleAlsoSay(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        LuaValue spkVal = ctx.HasArgument(0) ? ctx.GetArgument(0) : LuaValue.Nil;
        (string speakerKey, string speakerName, string accentHex) = ResolveSpeaker(session, spkVal);

        string expr = "normal";
        string text = "";
        if (ctx.ArgumentCount >= 3)
        {
            expr = ctx.GetArgument(1).TryRead<string>(out string? e) && !string.IsNullOrWhiteSpace(e) ? e.Trim() : "normal";
            text = ctx.GetArgument(2).TryRead<string>(out string? t) ? t : "";
        }
        else if (ctx.ArgumentCount >= 2)
        {
            text = ctx.GetArgument(1).TryRead<string>(out string? t) ? t : "";
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            string resolvedText = session.Runtime is not null
                ? EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, text)
                : text;
            lock (session.Sync)
            {
                session.PendingConcurrentLines.Add(new EraVnConcurrentLine(speakerKey, speakerName, expr, resolvedText, accentHex));
            }
        }
        return ValueTask.FromResult(ctx.Return(true));
    }

    private async ValueTask<int> HandleWaitAsync(ActiveSession session, LuaFunctionExecutionContext ctx, CancellationToken ct)
    {
        double seconds = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<double>(out double d) ? Math.Clamp(d, 0.0, 30.0) : 0.25;
        if (seconds <= 0.0)
            return ctx.Return(true);

        BlockingWaitStarted?.Invoke(seconds);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct).ConfigureAwait(false);
        }
        finally
        {
            BlockingWaitCompleted?.Invoke();
        }
        return ctx.Return(true);
    }

    private ValueTask<int> HandleCueMarker(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        string cueName = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s.Trim() : "";
        if (!string.IsNullOrEmpty(cueName))
            CuePassed?.Invoke(cueName);
        return ValueTask.FromResult(ctx.Return(true));
    }

    private static IReadOnlyList<EraVnConcurrentLine>? DrainPendingConcurrentLines(ActiveSession session)
    {
        lock (session.Sync)
        {
            if (session.PendingConcurrentLines.Count == 0)
                return null;
            EraVnConcurrentLine[] snapshot = [.. session.PendingConcurrentLines];
            session.PendingConcurrentLines.Clear();
            return snapshot;
        }
    }

    private async ValueTask SuspendOnLineAsync(ActiveSession session, EraVnLineState lineState, CancellationToken ct)
    {
        TaskCompletionSource<bool> advTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<EraVnLineState?>? stepReady;

        lock (session.Sync)
        {
            session.CurrentLine = lineState;
            session.PendingAdvance = advTcs;
            stepReady = session.StepReady;
            session.StepReady = null;
        }

        StateChanged?.Invoke(lineState);
        stepReady?.TrySetResult(lineState);

        using CancellationTokenRegistration cancelReg = ct.Register(() => advTcs.TrySetCanceled(ct));
        await advTcs.Task.ConfigureAwait(false);
    }

    private async ValueTask<int> HandleAskChoiceAsync(ActiveSession session, LuaFunctionExecutionContext ctx, CancellationToken ct)
    {
        var choices = new List<EraVnChoiceOption>();
        string firstAllowedId = "choice_1";
        bool foundAllowed = false;

        if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<LuaTable>(out LuaTable? arr) && arr is not null)
        {
            int len = arr.ArrayLength;
            for (int i = 1; i <= len; i++)
            {
                if (!arr[i].TryRead<LuaTable>(out LuaTable? item) || item is null)
                    continue;

                // [WHEN: cond] hides the choice completely when false
                if (item["when"].TryRead<bool>(out bool whenVal) && !whenVal)
                    continue;

                string id = item["id"].TryRead<string>(out string? idStr) && !string.IsNullOrWhiteSpace(idStr)
                    ? idStr
                    : $"choice_{i}";
                string label = item["label"].TryRead<string>(out string? lblStr) ? lblStr : id;
                if (session.Runtime is not null)
                    label = EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, label);
                bool locked = item["lock"].TryRead<bool>(out bool lockVal) && lockVal;
                string reason = item["reason"].TryRead<string>(out string? reasonStr) ? reasonStr : "";
                if (session.Runtime is not null && !string.IsNullOrEmpty(reason))
                    reason = EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, reason);
                string accent = item["accent"].TryRead<string>(out string? accStr) ? accStr : "";

                bool allowed = !locked;
                if (allowed && !foundAllowed)
                {
                    firstAllowedId = id;
                    foundAllowed = true;
                }

                choices.Add(new EraVnChoiceOption(id, label, allowed, reason, accent));
            }
        }

        if (choices.Count == 0)
            return ctx.Return(firstAllowedId);

        TaskCompletionSource<string> choiceTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<EraVnLineState?>? stepReady;
        EraVnLineState nextState;

        lock (session.Sync)
        {
            // Keep the preceding speaker prompt visible while presenting @CHOICE buttons cleanly above the balloon!
            EraVnLineState? prev = session.CurrentLine;
            nextState = prev is not null
                ? prev with
                {
                    Seq = session.NextSeq(),
                    Choices = choices,
                    IsChoicePromptUpdate = true,
                }
                : new EraVnLineState(
                    Seq: session.NextSeq(),
                    SpeakerKey: "",
                    SpeakerName: "",
                    Expression: "",
                    RawText: "请选择接下来的行动：",
                    AccentHex: "#38E1FF",
                    Timestamp: session.CurrentClockText,
                    ThoughtText: "",
                    Choices: choices,
                    IsChoicePromptUpdate: false);

            session.CurrentLine = nextState;
            session.PendingChoice = choiceTcs;
            stepReady = session.StepReady;
            session.StepReady = null;
        }

        StateChanged?.Invoke(nextState);
        stepReady?.TrySetResult(nextState);

        using CancellationTokenRegistration cancelReg = ct.Register(() => choiceTcs.TrySetCanceled(ct));
        string picked = await choiceTcs.Task.ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(picked))
            picked = firstAllowedId;

        if (session.Runtime is not null)
            SyncWorldGlobalsToLua(session.Runtime, session);

        return ctx.Return(picked);
    }

    private ValueTask<int> HandleStageCue(
        ActiveSession session,
        string kind,
        LuaFunctionExecutionContext ctx,
        bool forwardToast = false)
    {
        string value = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
        if (forwardToast && !string.IsNullOrWhiteSpace(value))
            _host.EmitStoryToast(value);

        StageCueEmitted?.Invoke(new EraVnStageCue(kind, value));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleCameraZoomCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        double scale = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<double>(out double d) ? d : 1.0;
        StageCueEmitted?.Invoke(new EraVnStageCue("camera_zoom", "", scale));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleShowCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        string caption = ctx.HasArgument(1) && ctx.GetArgument(1).TryRead<string>(out string? cap) ? cap : "";
        bool ok = _host.ShowStoryCg(cgId, caption);
        StageCueEmitted?.Invoke(new EraVnStageCue("show_cg", cgId));
        return ValueTask.FromResult(ctx.Return(ok));
    }

    private ValueTask<int> HandleHideCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        _host.HideStoryCg();
        StageCueEmitted?.Invoke(new EraVnStageCue("hide_cg", ""));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleUnlockCgCue(LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        bool ok = _host.UnlockStoryCg(cgId);
        return ValueTask.FromResult(ctx.Return(ok));
    }

    private ValueTask<int> HandleHasCgCue(LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        bool has = _host.HasStoryCg(cgId);
        return ValueTask.FromResult(ctx.Return(has));
    }

    private ValueTask<int> HandleTranslateLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        string key = context.HasArgument(0) && context.GetArgument(0).TryRead<string>(out string? k) ? k : "";
        string? fallback = context.HasArgument(1) && context.GetArgument(1).TryRead<string>(out string? fb) ? fb : null;
        return ValueTask.FromResult(context.Return(_localization.Translate(key, fallback)));
    }

    private ValueTask<int> HandleCurrentLocaleLookup(LuaFunctionExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(context.Return(_localization.ActiveLocale));

    private (string Key, string Name, string AccentHex) ResolveSpeaker(ActiveSession session, LuaValue speaker)
    {
        string key = "";
        string name = "";
        string accent = "";

        if (speaker.TryRead<LuaTable>(out LuaTable? tbl) && tbl is not null)
        {
            if (tbl["key"].TryRead<string>(out string? k) && !string.IsNullOrWhiteSpace(k)) key = k;
            if (tbl["name"].TryRead<string>(out string? n) && !string.IsNullOrWhiteSpace(n)) name = n;
            if (tbl["accent"].TryRead<string>(out string? a) && !string.IsNullOrWhiteSpace(a)) accent = a;
        }
        else if (speaker.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
        {
            key = s;
            name = s is "player" or "self"
                ? (string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName)
                : s;
        }

        if (string.IsNullOrWhiteSpace(accent))
        {
            if (!string.IsNullOrWhiteSpace(key) && session.SpeakerAccents.TryGetValue(key, out string? mapped))
                accent = mapped;
            else if (!string.IsNullOrWhiteSpace(name) && session.SpeakerAccents.TryGetValue(name, out string? mappedByName))
                accent = mappedByName;
            else
                accent = "#38E1FF";
        }

        return (key, name, accent);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Stop();
    }

    private sealed class ActiveSession(EraVnTheaterEngine owner, string virtualPath, string eventName) : IDisposable
    {
        private int _seq;
        public EraVnTheaterEngine Owner { get; } = owner;
        public string VirtualPath { get; } = virtualPath;
        public string EventName { get; } = eventName;
        public object Sync { get; } = new();
        public CancellationTokenSource Cts { get; } = new();
        public Dictionary<string, string> SpeakerAccents { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<EraVnConcurrentLine> PendingConcurrentLines { get; } = [];
        public string CurrentClockText { get; set; } = "";
        public EraRuntime? Runtime { get; set; }
        public Task? RunnerTask { get; set; }
        public EraVnLineState? CurrentLine { get; set; }
        public TaskCompletionSource<bool>? PendingAdvance { get; set; }
        public TaskCompletionSource<string>? PendingChoice { get; set; }
        public TaskCompletionSource<EraVnLineState?>? StepReady { get; set; }
        public bool IsFinished { get; set; }

        public int NextSeq() => Interlocked.Increment(ref _seq);

        public void Cancel()
        {
            try { Cts.Cancel(); } catch { }
            lock (Sync)
            {
                PendingAdvance?.TrySetCanceled();
                PendingAdvance = null;
                PendingChoice?.TrySetCanceled();
                PendingChoice = null;
                StepReady?.TrySetResult(null);
                StepReady = null;
            }
        }

        public void Dispose()
        {
            try { Cts.Dispose(); } catch { }
            try { Runtime?.Dispose(); } catch { }
            Runtime = null;
        }
    }
}
