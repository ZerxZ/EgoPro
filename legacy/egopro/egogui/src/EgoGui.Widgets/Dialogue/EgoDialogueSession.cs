using System.Collections.Concurrent;

namespace EgoGui.Widgets;

/// <summary>
/// Engine-neutral dialogue backend contract implemented by EraScript (<c>.erk</c>/<c>.ers</c>) hosts
/// such as <c>EraVnTheaterEngine</c>. Keeps <see cref="EgoDialogueSessionController"/> 100% pure C# with zero VM or Godot coupling.
/// </summary>
public interface IEgoDialogueBackend
{
    bool IsActive { get; }
    Task AdvanceAsync(CancellationToken ct = default);
    Task SelectChoiceAsync(string choiceId, CancellationToken ct = default);
    ValueTask ExecuteInlineDirectiveAsync(EgoDialogueInlineMutation directive, CancellationToken ct = default)
        => ValueTask.CompletedTask;
    void Stop();
}

/// <summary>
/// Categorized state group inspected in <see cref="EgoDialogueDebuggerView"/>
/// (e.g. <c>MASTER · 玩家</c>, <c>TARGET · 焦点角色</c>, <c>WORLD · 世界全局</c>, <c>CAST · 角色环境</c>).
/// </summary>
public sealed record EgoDialogueStateGroup(
    string GroupId,
    string Label,
    IReadOnlyList<(string Key, string Value, string TypeHint)> Entries);

public enum EgoDialogueLogEntryKind : byte
{
    Cue = 0,
    Dialogue = 1,
    Choice = 2,
    Mutation = 3,
}

/// <summary>
/// Single timestamped execution entry recorded for <see cref="EgoDialogueDebuggerView"/>.
/// </summary>
public sealed record EgoDialogueDebuggerLogEntry(
    EgoDialogueLogEntryKind Kind,
    string Timestamp,
    string ScriptName,
    string LineOrCueId,
    string Speaker,
    string Summary);

/// <summary>
/// Immutable live snapshot of an EraScript dialogue session for <see cref="EgoDialogueDebuggerView"/>
/// (absorbs Dialogue Manager's <c>DMDebuggerView</c> design into pure C# for EraScript <c>.erk</c>/<c>.ers</c>).
/// </summary>
public sealed record EgoDialogueDebuggerSnapshot(
    bool IsRunning,
    string ActiveScriptPath,
    string ActiveCueName,
    string CurrentLineId,
    bool IsBalloonHiddenForMutation,
    IReadOnlyList<string> RecentCueTrail,
    IReadOnlyList<EgoDialogueStateGroup> StateGroups,
    IReadOnlyList<EgoDialogueDebuggerLogEntry> HistoryLog);

/// <summary>
/// Pure C# Dialogue Session &amp; Lifecycle Orchestrator for EgoGui, designed specifically to pair with EraScript (<c>.erk</c>/<c>.ers</c>).
/// <para>
/// Absorbs the best runtime UX patterns from Godot Dialogue Manager (<c>DialogueManager</c> + <c>ExampleBalloon</c>):
/// <list type="bullet">
///   <item>7 canonical lifecycle events (<see cref="DialogueStarted"/>, <see cref="PassedCue"/>, <see cref="GotDialogue"/>,
///     <see cref="Mutated"/>, <see cref="WaitingForInput"/>, <see cref="WaitedForInput"/>, <see cref="DialogueEnded"/>);</item>
///   <item>Thread-safe worker-to-UI main-thread queue so background <c>EraRuntime</c> coroutines never touch UI state off-thread;</item>
///   <item>Anti-flicker blocking mutation cooldown (<see cref="EgoDialogueConfig.MutationHideCooldownSeconds"/> / <see cref="IsBalloonTemporarilyHidden"/>):
///     hides the dialogue box smoothly ONLY when a blocking <c>@DO wait(...)</c> or cutscene transition exceeds the cooldown;</item>
///   <item>Async inline <c>[do ...]</c> vs non-blocking <c>[do! ...]</c> typewriter suspension via <see cref="EgoDialogueState.BeginAsyncMutation"/>;</item>
///   <item>Built-in live <see cref="EgoDialogueDebuggerSnapshot"/> feed for <see cref="EgoDialogueDebuggerView"/>.</item>
/// </list>
/// </para>
/// </summary>
public sealed class EgoDialogueSessionController : IDisposable
{
    public const int MaxDebuggerHistory = 160;
    public const int MaxCueTrail = 16;

    private readonly ConcurrentQueue<Action> _mainThreadQueue = new();
    private readonly List<string> _cueTrail = [];
    private readonly List<EgoDialogueDebuggerLogEntry> _historyLog = [];
    private IReadOnlyList<EgoDialogueStateGroup> _stateGroups = [];

    private bool _pendingMutationHide;
    private float _mutationHideTimer;
    private bool _disposed;

    public EgoDialogueState State { get; }
    public IEgoDialogueBackend? Backend { get; set; }
    public EgoDialogueMutationBehaviour MutationBehaviour { get; set; } = EgoDialogueMutationBehaviour.Wait;

    public bool IsSessionActive { get; private set; }
    public string ActiveScriptPath { get; private set; } = "";
    public string ActiveCueName { get; private set; } = "";

    /// <summary>
    /// True when a blocking <c>@DO</c> / cutscene wait between lines has lasted longer than
    /// <see cref="EgoDialogueConfig.MutationHideCooldownSeconds"/> so <see cref="EgoDialogueBalloon"/> hides cleanly without 1-frame flicker.
    /// </summary>
    public bool IsBalloonTemporarilyHidden { get; private set; }

    public int DebuggerHistoryScrollOffset { get; set; }
    public int SelectedStateGroupIndex { get; set; }

    // Canonical Dialogue Manager-inspired lifecycle events (driven by EraScript!)
    public event Action<string, string>? DialogueStarted;
    public event Action<string>? PassedCue;
    public event Action<EgoDialogueLine>? GotDialogue;
    public event Action<EgoDialogueMutationInfo>? Mutated;
    public event Action? WaitingForInput;
    public event Action? WaitedForInput;
    public event Action<string>? DialogueEnded;

    public EgoDialogueSessionController(EgoDialogueState? state = null, IEgoDialogueBackend? backend = null)
    {
        State = state ?? new EgoDialogueState();
        Backend = backend;

        State.WaitingForInput += OnStateWaitingForInput;
        State.WaitedForInput += OnStateWaitedForInput;
        State.AdvanceRequested += OnStateAdvanceRequested;
        State.ResponseSelected += OnStateResponseSelected;
        State.InlineMutationTriggered += OnStateInlineMutationTriggered;
    }

    public void EnqueueOnMainThread(Action action)
    {
        if (!_disposed && action is not null)
            _mainThreadQueue.Enqueue(action);
    }

    public void NotifyStarted(string scriptPath, string entryEventOrKojo)
    {
        EnqueueOnMainThread(() =>
        {
            IsSessionActive = true;
            ActiveScriptPath = scriptPath ?? "";
            ActiveCueName = entryEventOrKojo ?? "";
            _pendingMutationHide = false;
            _mutationHideTimer = 0f;
            IsBalloonTemporarilyHidden = false;
            _cueTrail.Clear();
            if (!string.IsNullOrEmpty(ActiveCueName))
                PushCueInternal(ActiveCueName);
            DialogueStarted?.Invoke(ActiveScriptPath, ActiveCueName);
        });
    }

    public void NotifyPassedCue(string cueOrKojoName)
    {
        if (string.IsNullOrWhiteSpace(cueOrKojoName))
            return;
        EnqueueOnMainThread(() =>
        {
            ActiveCueName = cueOrKojoName.Trim();
            PushCueInternal(ActiveCueName);
            AddHistoryEntry(EgoDialogueLogEntryKind.Cue, ActiveCueName, "", $"@KOJO / @EVENT → {ActiveCueName}");
            PassedCue?.Invoke(ActiveCueName);
        });
    }

    public void NotifyLine(EgoDialogueLine line, bool instant = false)
    {
        ArgumentNullException.ThrowIfNull(line);
        EnqueueOnMainThread(() =>
        {
            _pendingMutationHide = false;
            _mutationHideTimer = 0f;
            IsBalloonTemporarilyHidden = false;
            State.SetLine(line, instant);
            AddHistoryEntry(
                line.Responses.Count > 0 && string.IsNullOrEmpty(line.PlainText) ? EgoDialogueLogEntryKind.Choice : EgoDialogueLogEntryKind.Dialogue,
                line.Id,
                line.Character,
                line.PlainText);
            GotDialogue?.Invoke(line);
        });
    }

    public void NotifyBlockingMutationStarted(string lineId, string kind, string expression)
    {
        EnqueueOnMainThread(() =>
        {
            if (MutationBehaviour == EgoDialogueMutationBehaviour.Skip)
                return;
            _pendingMutationHide = true;
            _mutationHideTimer = 0f;
            var info = new EgoDialogueMutationInfo(lineId, kind, expression, IsInline: false, IsBlocking: true);
            AddHistoryEntry(EgoDialogueLogEntryKind.Mutation, lineId, "", $"@{kind.ToUpperInvariant()} {expression}");
            Mutated?.Invoke(info);
        });
    }

    public void NotifyBlockingMutationCompleted()
    {
        EnqueueOnMainThread(() =>
        {
            _pendingMutationHide = false;
            _mutationHideTimer = 0f;
            IsBalloonTemporarilyHidden = false;
        });
    }

    public void NotifyMutationExecuted(string lineId, string kind, string expression, bool isInline = false, bool isBlocking = true)
    {
        EnqueueOnMainThread(() =>
        {
            var info = new EgoDialogueMutationInfo(lineId, kind, expression, isInline, isBlocking);
            AddHistoryEntry(EgoDialogueLogEntryKind.Mutation, lineId, "", $"{(isInline ? $"[{kind}]" : $"@{kind.ToUpperInvariant()}")} {expression}");
            Mutated?.Invoke(info);
        });
    }

    public void NotifyEnded()
    {
        EnqueueOnMainThread(() =>
        {
            string endedScript = ActiveScriptPath;
            IsSessionActive = false;
            _pendingMutationHide = false;
            _mutationHideTimer = 0f;
            IsBalloonTemporarilyHidden = false;
            DialogueEnded?.Invoke(endedScript);
        });
    }

    public void UpdateStateGroups(IReadOnlyList<EgoDialogueStateGroup> groups)
    {
        EnqueueOnMainThread(() => _stateGroups = groups ?? []);
    }

    public void ClearDebuggerHistory()
    {
        _historyLog.Clear();
        DebuggerHistoryScrollOffset = 0;
    }

    /// <summary>
    /// Drains all queued worker-thread EraScript notifications on the main UI thread, updates the anti-flicker
    /// blocking-mutation hide cooldown, and ticks the underlying <see cref="EgoDialogueState"/> typewriter.
    /// Returns <c>true</c> if any queued event was processed during this frame.
    /// </summary>
    public bool Tick(float deltaSeconds, bool ctrlHeldForSkip = false)
    {
        bool drainedAny = DrainMainThreadQueue();

        float dt = Math.Clamp(deltaSeconds, 0f, 0.25f);
        if (_pendingMutationHide && !IsBalloonTemporarilyHidden)
        {
            _mutationHideTimer += dt;
            if (_mutationHideTimer >= MathF.Max(0f, State.Config.MutationHideCooldownSeconds))
                IsBalloonTemporarilyHidden = true;
        }

        State.Tick(deltaSeconds, ctrlHeldForSkip);
        return drainedAny;
    }

    public bool DrainMainThreadQueue()
    {
        bool any = false;
        while (_mainThreadQueue.TryDequeue(out Action? action))
        {
            action();
            any = true;
        }
        return any;
    }

    public EgoDialogueDebuggerSnapshot GetDebuggerSnapshot() => new(
        IsRunning: IsSessionActive || (Backend?.IsActive ?? false),
        ActiveScriptPath: ActiveScriptPath,
        ActiveCueName: ActiveCueName,
        CurrentLineId: State.CurrentLine?.Id ?? "",
        IsBalloonHiddenForMutation: IsBalloonTemporarilyHidden,
        RecentCueTrail: [.. _cueTrail],
        StateGroups: _stateGroups,
        HistoryLog: [.. _historyLog]);

    private void PushCueInternal(string cue)
    {
        _cueTrail.Add(cue);
        if (_cueTrail.Count > MaxCueTrail)
            _cueTrail.RemoveAt(0);
    }

    private void AddHistoryEntry(EgoDialogueLogEntryKind kind, string id, string speaker, string summary)
    {
        string scriptShort = string.IsNullOrEmpty(ActiveScriptPath)
            ? "inline.erk"
            : Path.GetFileName(ActiveScriptPath);
        string ts = DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        _historyLog.Add(new EgoDialogueDebuggerLogEntry(kind, ts, scriptShort, id, speaker, summary));
        if (_historyLog.Count > MaxDebuggerHistory)
            _historyLog.RemoveAt(0);
    }

    private void OnStateWaitingForInput() => WaitingForInput?.Invoke();
    private void OnStateWaitedForInput() => WaitedForInput?.Invoke();

    private void OnStateAdvanceRequested(string nextId)
    {
        if (IsSessionActive && Backend is { IsActive: true })
            _ = Backend.AdvanceAsync();
    }

    private void OnStateResponseSelected(EgoDialogueResponse response)
    {
        if (IsSessionActive && Backend is { IsActive: true })
        {
            AddHistoryEntry(EgoDialogueLogEntryKind.Choice, response.Id, "决斗者", $"选择分支: {response.Text} ({response.Id})");
            _ = Backend.SelectChoiceAsync(response.Id);
        }
    }

    private void OnStateInlineMutationTriggered(EgoDialogueInlineMutation directive)
    {
        if (MutationBehaviour == EgoDialogueMutationBehaviour.Skip)
            return;

        string lineId = State.CurrentLine?.Id ?? "";
        var info = new EgoDialogueMutationInfo(lineId, directive.Kind, directive.Expression, IsInline: true, IsBlocking: directive.IsBlocking);
        AddHistoryEntry(EgoDialogueLogEntryKind.Mutation, lineId, "", $"[{directive.Kind} {directive.Expression}]");
        Mutated?.Invoke(info);

        if (Backend is null)
            return;

        ValueTask vt = Backend.ExecuteInlineDirectiveAsync(directive);
        if (!vt.IsCompleted && directive.IsBlocking && MutationBehaviour == EgoDialogueMutationBehaviour.Wait && State.IsTyping)
        {
            State.BeginAsyncMutation();
            _ = CompleteInlineMutationWhenDoneAsync(vt);
        }
    }

    private async Task CompleteInlineMutationWhenDoneAsync(ValueTask pending)
    {
        try
        {
            await pending.ConfigureAwait(false);
        }
        catch
        {
            // Keep UI typewriter unblocked even if a script action throws
        }
        finally
        {
            EnqueueOnMainThread(() => State.CompleteAsyncMutation());
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        State.WaitingForInput -= OnStateWaitingForInput;
        State.WaitedForInput -= OnStateWaitedForInput;
        State.AdvanceRequested -= OnStateAdvanceRequested;
        State.ResponseSelected -= OnStateResponseSelected;
        State.InlineMutationTriggered -= OnStateInlineMutationTriggered;
    }
}
