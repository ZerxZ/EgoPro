using EraScript;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// 100% 原生 EraScript (<c>.erk</c> / <c>.ers</c>) 驱动的 Visual Novel / Galgame 互动剧场引擎（纯 C# 14 / .NET 10，零 Godot 依赖、零第三方对话库）。
/// <para>
/// 直接复用上游 <see cref="EraRuntime"/> 零内置库 LuaCSharp 沙箱与原生协程挂起（无需脚本写 <c>await</c>），
/// 将 <c>aria.smile: ...</c>、旁白 <c>nar(...)</c>、<c>@CHOICE [WHEN/LOCK/REASON]</c>、<c>@JUMP</c>、<c>@DO</c>、
/// <c>@TOAST</c> / <c>@BG</c> / <c>@BGM</c> / <c>@SFX</c> 与 Roslyn <c>[EraModule]</c>（<c>World.*</c> / <c>Chara.*</c> / <c>Story.*</c> / <c>Cards.*</c>）
/// 实时连接至 <see cref="IEraWorldScriptHost"/>。
/// </para>
/// </summary>
public sealed partial class EraVnTheaterEngine : IDisposable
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
    private readonly string _projectId;
    private readonly object _sessionLock = new();

    private IEraVnProgressStore? Progress => _host as IEraVnProgressStore;
    public EraVnCheckpoint? SavedCheckpoint => Progress?.VnCheckpoint;
    private ActiveSession? _activeSession;
    private long _generation;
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
        ExternalLocalizationManager? localization = null,
        string? projectId = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _snapshotProvider = snapshotProvider;
        _localization = localization ?? new ExternalLocalizationManager();
        _projectId = projectId ?? "";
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

    private PendingExplorationDuelLaunch? _completedDuel;

    public PendingExplorationDuelLaunch? TakeCompletedDuel()
    {
        lock (_sessionLock)
        {
            var launch = _completedDuel;
            _completedDuel = null;
            return launch;
        }
    }

    /// <summary>
    /// 编译并启动一份 EraScript <c>.erk</c> / <c>.ers</c> 剧场脚本，运行至首个台词/选项挂起点或结束。
    /// </summary>
    public Task<EraVnLineState?> StartEventAsync(
        string erkSourceOrPath,
        string eventName = "vn_theater",
        bool isFilePath = true,
        CancellationToken ct = default) =>
        StartCoreAsync(erkSourceOrPath, eventName, isFilePath, null, ct);

    /// <summary>由当前项目或已启用的 Mod 提供脚本，校验摘要后恢复已保存的挂起点。</summary>
    public Task<EraVnLineState?> ResumeAsync(
        string erkSourceOrPath, bool isFilePath = true, CancellationToken ct = default) =>
        SavedCheckpoint is { } saved
            ? StartCoreAsync(erkSourceOrPath, saved.EventName, isFilePath, saved, ct)
            : Task.FromResult<EraVnLineState?>(null);

    internal Task<EraVnLineState?> ResumeProjectDialogueAsync(string path, EraVnCheckpoint saved,
        Func<bool> canRestartOpening, CancellationToken ct) =>
        StartCoreAsync(path, saved.EventName, true, saved, ct, canRestartOpening);

    private async Task<EraVnLineState?> StartCoreAsync(
        string erkSourceOrPath, string eventName, bool isFilePath, EraVnCheckpoint? restore, CancellationToken ct,
        Func<bool>? canRestartOpening = null)
    {
        if (_disposed)
            return null;

        Stop(keepCheckpoint: restore is not null);
        long generation = Volatile.Read(ref _generation);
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

        if (generation != Volatile.Read(ref _generation)) return null;
        var session = new ActiveSession(this, virtualPath, eventName);
        EraRuntime rt;
        try
        {
            session.Playback = new EraVnPlayback(virtualPath, source, _host, restore, session.Cts.Token,
                _projectId, canRestartOpening);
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
            if (_disposed || generation != _generation)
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
            Progress?.SetVnCheckpoint(null);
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
        TaskCompletionSource<string>? choiceTcs = null;
        TaskCompletionSource<EraVnLineState?>? nextStepTcs = null;
        EraVnLineState? refreshed = null;

        lock (_sessionLock)
        {
            session = _activeSession;
            if (session is null || session.IsFinished)
                return null;

            lock (session.Sync)
            {
                if (session.PendingChoice is null || string.IsNullOrWhiteSpace(choiceId)
                    || session.CurrentLine is not { } current
                    || current.Choices.FirstOrDefault(c => c.Id == choiceId && c.IsAllowed) is not { } selected)
                    return session.CurrentLine;

                if (!selected.Requirements.SatisfiedBy(_host))
                {
                    // 打开选项后资源可能已变化。保持原挂起点，不写入已选记录。
                    string reason = ChoiceText("world.dialogue.resources_missing");
                    var choices = current.Choices.Select(c => c.Id == choiceId
                        ? c with { IsAllowed = false, LockReason = reason } : c).ToArray();
                    session.CurrentLine = refreshed = current with { Choices = choices };
                }
                else
                {
                    choiceTcs = session.PendingChoice;
                    session.PendingChoice = null;
                    session.StepReady = nextStepTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }
            if (refreshed is null)
            {
                Progress?.SetVnCheckpoint(null);
                session.Playback.Select(choiceId);
                Progress?.RecordVnOption(session.Playback.ScriptKey, session.ResolvedEventName, choiceId);
            }
        }

        if (refreshed is not null)
        {
            StateChanged?.Invoke(refreshed);
            return refreshed;
        }
        choiceTcs!.TrySetResult(choiceId);
        using CancellationTokenRegistration cancelReg = ct.Register(() => nextStepTcs!.TrySetCanceled(ct));
        return await nextStepTcs!.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// 安全中止当前正在运行的 EraScript VN 协程并清理挂起等待句柄。
    /// </summary>
    public void Stop(bool keepCheckpoint = false)
    {
        ActiveSession? prev;
        lock (_sessionLock)
        {
            Interlocked.Increment(ref _generation);
            prev = _activeSession;
            _activeSession = null;
            _completedDuel = null;
        }
        prev?.Cancel();
        if (!keepCheckpoint) Progress?.SetVnCheckpoint(null);
    }

    private async Task RunSessionCoroutineAsync(ActiveSession session)
    {
        EraRuntime rt = session.Runtime!;
        CancellationToken ct = session.Cts.Token;
        bool completed = false;
        try
        {
            string[] candidates = (session.EventName ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (candidates.Length == 0)
                candidates = ["vn_theater"];

            int invoked = 0;
            foreach (string candEvent in candidates)
            {
                session.ResolvedEventName = candEvent;
                bool announced = false;
                invoked = await rt.Hooks.InvokeAsync(
                    rt.State,
                    "Event",
                    args: [],
                    predicate: entry =>
                    {
                        if (entry.PositionalArgs.Count == 0 || !entry.PositionalArgs[0].TryRead<string>(out string? ev)
                            || !string.Equals(ev, candEvent, StringComparison.OrdinalIgnoreCase)) return false;
                        session.ResolvedEventName = ev;
                        if (!announced && !session.Playback.Replaying) CuePassed?.Invoke(ev);
                        announced = true;
                        return true;
                    },
                    stopOnHandled: true,
                    ct: ct).ConfigureAwait(false);
                if (invoked > 0)
                    break;
            }

            // Fallback 1: direct @KOJO function name match (e.g. "vn_theater_start" or "start")
            if (invoked == 0 && !session.Playback.RestartedOpening)
            {
                foreach (string candEvent in candidates)
                {
                    if (rt.State.Environment.TryGetValue(candEvent, out LuaValue fnVal) &&
                        fnVal.TryRead<LuaFunction>(out LuaFunction? directFn) && directFn is not null)
                    {
                        session.ResolvedEventName = candEvent;
                        if (!session.Playback.Replaying) CuePassed?.Invoke(candEvent);
                        await rt.State.CallAsync(directFn, [], ct).ConfigureAwait(false);
                        invoked = 1;
                        break;
                    }
                }
            }

            // Fallback 2: invoke first registered @EVENT hook if caller passed generic "start" or a custom character script
            if (invoked == 0 && !session.Playback.RestartedOpening &&
                candidates.Any(static c => string.Equals(c, "start", StringComparison.OrdinalIgnoreCase)))
            {
                string? first = null;
                invoked = await rt.Hooks.InvokeAsync(
                    rt.State,
                    "Event",
                    args: [],
                    predicate: entry =>
                    {
                        if (entry.PositionalArgs.Count == 0 || !entry.PositionalArgs[0].TryRead<string>(out string? ev)
                            || string.IsNullOrWhiteSpace(ev)) return false;
                        if (first is null)
                        {
                            first = ev;
                            session.ResolvedEventName = ev;
                            if (!session.Playback.Replaying) CuePassed?.Invoke(ev);
                        }
                        return first == ev;
                    },
                    stopOnHandled: true,
                    ct: ct).ConfigureAwait(false);
            }
            if (session.Playback.Replaying)
                LastError = _host.ResolveStoryText("world.dialogue.changed");
            else if (invoked == 0)
                LastError = _host.ResolveStoryText("world.dialogue.event_missing");
            else
                completed = true;
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation via Stop() or Dispose()
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                LastError = session.Playback.Replaying ? _host.ResolveStoryText("world.dialogue.changed") : ex.Message;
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
                {
                    if (completed && !ct.IsCancellationRequested)
                        _completedDuel = session.Playback.Host.Duel;
                    _activeSession = null;
                }
            }

            pendingStep?.TrySetResult(null);
            session.Dispose();

            if (wasCurrent && !_disposed)
                SessionEnded?.Invoke();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Stop(keepCheckpoint: true);
    }

    private sealed class ActiveSession(EraVnTheaterEngine owner, string virtualPath, string eventName) : IDisposable
    {
        private int _seq;
        public EraVnTheaterEngine Owner { get; } = owner;
        public string VirtualPath { get; } = virtualPath;
        public string EventName { get; } = eventName;
        public string ResolvedEventName { get; set; } = eventName;
        public EraVnPlayback Playback { get; set; } = null!;
        public object Sync { get; } = new();
        public CancellationTokenSource Cts { get; } = new();
        public Dictionary<string, string> SpeakerAccents { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EraVnStageCue> RestoredStage { get; } = new(StringComparer.Ordinal);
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
