namespace EgoGui.Widgets;

/// <summary>
/// Frame-rate independent Visual Novel &amp; Galgame Typewriter, Playback &amp; Stage Controller for EgoGui
/// (100% native pure C#, zero third-party libraries, designed to be driven by EraScript <c>.erk</c> / <c>.ers</c> or <see cref="EgoDialogueRunner"/>).
/// <para>
/// Features:
/// • Smart Latin + CJK punctuation auto-pauses with abbreviation (<c>Mr./Dr./etc.</c>) and decimal (<c>3.14</c>) guards;<br/>
/// • Native EraScript <c>[-]</c>/<c>[&gt;]</c>/<c>[br]</c>/<c>[clear]</c>/<c>[shake]</c>/<c>[flash]</c>, mid-line <c>[speed=N]</c>/<c>[/speed]</c>, and <c>[wait=N]</c>;<br/>
/// • Blocking async inline mutation gate (<see cref="IsAwaitingMutation"/> / <see cref="BeginAsyncMutation"/> / <see cref="CompleteAsyncMutation"/>);<br/>
/// • Skip-safe mutation flush (<see cref="SkipTyping"/> executes every remaining inline cue exactly once);<br/>
/// • First-class VN playback modes: <b>Auto</b> (live progress ratio), <b>Skip / Ctrl-Hold</b> (optional seen-only gate),
///   <b>Hide UI</b>, <b>NVL page accumulation</b>, <b>Backlog history</b>, and <b>Stage FX</b> (shake / flash / mood / pos).
/// </para>
/// </summary>
public sealed class EgoDialogueState
{
    public const int MaxBacklogEntries = 200;
    public const int MaxNvlPageLines = 10;

    public EgoDialogueConfig Config { get; } = new();
    public EgoDialogueBalloonStyle BalloonStyle { get; set; } = EgoDialogueBalloonStyle.GalgameClassic;

    public EgoDialogueLine? CurrentLine { get; private set; }
    public int VisibleCharacters { get; private set; }
    public bool IsTyping { get; private set; }
    public bool IsAwaitingMutation { get; private set; }
    public bool IsWaitingForInput { get; private set; }
    public bool AutoMode { get; set; }
    public bool SkipMode { get; set; }
    public bool UiHidden { get; set; }
    public bool BacklogOpen { get; set; }
    public float BacklogScrollOffset { get; set; }
    public int FocusedResponseIndex { get; set; }
    internal int ResponsePage { get; set; }

    /// <summary>0..1 progress of the current Auto-Advance / <c>[next=auto]</c> countdown timer (for smooth hairline HUD).</summary>
    public float AutoProgress01 { get; private set; }

    /// <summary>Continuous phase timer driving animated pulsing continue chevron <c>▼</c> and <c>[wave]</c>/<c>[shake]</c> spans.</summary>
    public float ElapsedTime { get; private set; }

    // Galgame / VN Stage Director FX channels driven by #tags or inline cues
    public string ActiveExpressionTag { get; private set; } = "";
    public string ActivePortraitSlot { get; private set; } = "";
    public string ActiveBackgroundTag { get; private set; } = "";
    public float StageShakeTimer { get; private set; }
    public float StageFlashAlpha { get; private set; }

    /// <summary>Set of <c>StaticId</c>s already read by the player (enables true VN "Skip Read Only" mode).</summary>
    public HashSet<string> SeenStaticIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ordered VN Backlog history (oldest -&gt; newest).</summary>
    public List<EgoDialogueBacklogEntry> Backlog { get; } = [];

    /// <summary>Accumulated lines on the current NVL fullscreen novel page.</summary>
    public List<EgoDialogueLine> NvlPageLines { get; } = [];

    // Events emitted to the EraScript VN engine, EgoDialogueRunner & audio/stage bridge
    public event Action<char, int, float>? Spoke;
    public event Action? StartedTyping;
    public event Action? FinishedTyping;
    public event Action? SkippedTyping;
    public event Action<EgoDialogueInlineMutation>? InlineMutationTriggered;
    public event Action<string>? VoiceRequested;
    public event Action? WaitingForInput;
    public event Action? WaitedForInput;
    public event Action<string>? AdvanceRequested;
    public event Action<EgoDialogueResponse>? ResponseFocused;
    public event Action<EgoDialogueResponse>? ResponseSelected;

    private float _stepAccumulator;
    private float _pauseRemaining;
    private float _autoCountdown;
    private float _autoTotalDuration;
    private float _skipCooldown;
    private int _lastAutoPauseIndex = -1;
    private int _lastMutationCheckIndex = -1;
    private readonly HashSet<int> _executedMutationSlots = [];
    private string _lastBacklogLineId = "";
    private string _lastFocusedResponseId = "";
    private bool _voicePlaying;

    public int TotalCharacters => CurrentLine?.PlainText.Length ?? 0;

    public float VisibleRatio => TotalCharacters <= 0 ? 1f : Math.Clamp((float)VisibleCharacters / TotalCharacters, 0f, 1f);

    public bool CanSkipCurrentLine =>
        CurrentLine is not null &&
        (!Config.SkipReadOnly || string.IsNullOrEmpty(CurrentLine.StaticId) || SeenStaticIds.Contains(CurrentLine.StaticId));

    public void NotifyVoiceFinished() => _voicePlaying = false;

    /// <summary>
    /// Pauses typewriter stepping while an async blocking inline <c>[do ...]</c> mutation is executing
    /// (mirrors Godot Dialogue Manager <c>DialogueLabel.is_awaiting_mutation</c>).
    /// </summary>
    public void BeginAsyncMutation()
    {
        if (IsTyping)
            IsAwaitingMutation = true;
    }

    /// <summary>
    /// Resumes typewriter stepping after a blocking async inline mutation finishes.
    /// </summary>
    public void CompleteAsyncMutation()
    {
        if (!IsAwaitingMutation)
            return;
        IsAwaitingMutation = false;
        if (IsTyping && CurrentLine is not null && VisibleCharacters >= CurrentLine.PlainText.Length && _pauseRemaining <= 0f)
        {
            IsTyping = false;
            MarkLineSeenAndEnterPostTyping(CurrentLine);
            FinishedTyping?.Invoke();
        }
    }

    /// <summary>
    /// Updates the focused response index and emits <see cref="ResponseFocused"/> when focus changes.
    /// </summary>
    public void FocusResponse(int visibleIndex, EgoDialogueResponse response)
    {
        FocusedResponseIndex = visibleIndex;
        string focusKey = $"{visibleIndex}:{response.Id}:{response.Text}";
        if (!string.Equals(_lastFocusedResponseId, focusKey, StringComparison.Ordinal))
        {
            _lastFocusedResponseId = focusKey;
            ResponseFocused?.Invoke(response);
        }
    }

    /// <summary>
    /// Binds a new <see cref="EgoDialogueLine"/> and begins typing immediately.
    /// </summary>
    public void SetLine(EgoDialogueLine? line, bool instant = false)
    {
        CurrentLine = line;
        VisibleCharacters = 0;
        _stepAccumulator = 0f;
        _pauseRemaining = 0f;
        _autoCountdown = 0f;
        _autoTotalDuration = 0f;
        AutoProgress01 = 0f;
        _lastAutoPauseIndex = -1;
        _lastMutationCheckIndex = -1;
        _executedMutationSlots.Clear();
        FocusedResponseIndex = 0;
        ResponsePage = 0;
        _lastFocusedResponseId = "";
        IsAwaitingMutation = false;
        IsWaitingForInput = false;
        _voicePlaying = false;

        if (line is null)
        {
            IsTyping = false;
            return;
        }

        // Pre-select the first allowed visible response index (matching DialogueResponsesMenu auto-focus)
        if (line.Responses.Count > 0)
        {
            int visibleIdx = 0;
            for (int i = 0; i < line.Responses.Count; i++)
            {
                EgoDialogueResponse r = line.Responses[i];
                if (string.Equals(r.GetTagValue("hide_if"), "true", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (Config.HideFailedResponses && !r.IsAllowed &&
                    !string.Equals(r.GetTagValue("show_if"), "true", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (r.IsAllowed)
                {
                    FocusedResponseIndex = visibleIdx;
                    break;
                }
                visibleIdx++;
            }
        }

        // Apply VN Stage #tags automatically (#mood, #expr, #pos, #bg, #shake, #flash, #nvl_clear, #voice)
        if (line.ExpressionTag.Length > 0) ActiveExpressionTag = line.ExpressionTag;
        if (line.PortraitSlotTag.Length > 0) ActivePortraitSlot = line.PortraitSlotTag;
        if (line.BackgroundTag.Length > 0) ActiveBackgroundTag = line.BackgroundTag;
        if (line.HasTag("shake")) StageShakeTimer = 0.35f;
        if (line.HasTag("flash")) StageFlashAlpha = 0.85f;
        if (line.HasTag("clear") || line.HasTag("nvl_clear")) NvlPageLines.Clear();

        if (!string.IsNullOrEmpty(line.VoicePath))
        {
            _voicePlaying = true;
            VoiceRequested?.Invoke(line.VoicePath);
        }

        // Append to NVL page buffer (or update latest in-place when EraScript @CHOICE attaches responses to the same line)
        if (NvlPageLines.Count > 0 && string.Equals(NvlPageLines[^1].Id, line.Id, StringComparison.Ordinal))
        {
            NvlPageLines[^1] = line;
        }
        else
        {
            NvlPageLines.Add(line);
            if (NvlPageLines.Count > MaxNvlPageLines)
                NvlPageLines.RemoveAt(0);
        }

        // Append to VN Backlog history (de-duplicated by Id + PlainText)
        string dedupKey = string.IsNullOrEmpty(line.Id) ? $"{line.Character}:{line.PlainText}" : line.Id;
        if (!string.Equals(_lastBacklogLineId, dedupKey, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(line.PlainText))
        {
            _lastBacklogLineId = dedupKey;
            Backlog.Add(new EgoDialogueBacklogEntry(
                line.Id, line.StaticId, line.Character, line.PlainText,
                line.AccentHex, line.Timestamp, line.VoicePath, line.ExpressionTag, line.ThoughtText, line.SpeakerKey));
            if (Backlog.Count > MaxBacklogEntries)
                Backlog.RemoveAt(0);
        }

        if (instant || Config.SecondsPerStep <= 0f || line.PlainText.Length == 0)
        {
            IsTyping = false;
            FlushRemainingMutations();
            VisibleCharacters = line.PlainText.Length;
            MarkLineSeenAndEnterPostTyping(line);
            return;
        }

        IsTyping = true;
        StartedTyping?.Invoke();
        // Run any character-0 mutations immediately (e.g. [do expression("smile")]Hello!)
        RunMutationsAtIndex(0, isSkipping: false);
    }

    /// <summary>
    /// Advances typewriter stepping, punctuation pauses, Stage FX decay, and Auto/Skip playback timers.
    /// </summary>
    public void Tick(float deltaSeconds, bool ctrlHeldForSkip = false)
    {
        float dt = Math.Clamp(deltaSeconds, 0f, 0.10f);
        ElapsedTime += dt;
        if (StageShakeTimer > 0f) StageShakeTimer = MathF.Max(0f, StageShakeTimer - dt);
        if (StageFlashAlpha > 0f) StageFlashAlpha = MathF.Max(0f, StageFlashAlpha - dt * 2.8f);

        if (CurrentLine is null || BacklogOpen || UiHidden)
            return;

        bool activeSkip = (SkipMode || ctrlHeldForSkip) && CanSkipCurrentLine && CurrentLine.Responses.Count == 0;
        if (activeSkip)
        {
            if (IsTyping)
                SkipTyping();

            _skipCooldown -= dt;
            if (_skipCooldown <= 0f)
            {
                _skipCooldown = MathF.Max(0.02f, Config.SkipStepIntervalSeconds);
                if (IsWaitingForInput)
                {
                    IsWaitingForInput = false;
                    WaitedForInput?.Invoke();
                }
                AdvanceRequested?.Invoke(CurrentLine.NextId);
            }
            return;
        }

        if (IsTyping)
        {
            if (!IsAwaitingMutation)
                StepTypewriter(dt);
            return;
        }

        // Post-typing timed advance ([next=auto] / [next=N] OR VN AutoMode)
        if (CurrentLine.Responses.Count == 0 && _autoTotalDuration > 0f && !_voicePlaying)
        {
            _autoCountdown -= dt;
            AutoProgress01 = Math.Clamp(1f - (_autoCountdown / _autoTotalDuration), 0f, 1f);
            if (_autoCountdown <= 0f)
            {
                _autoTotalDuration = 0f;
                AutoProgress01 = 1f;
                if (IsWaitingForInput)
                {
                    IsWaitingForInput = false;
                    WaitedForInput?.Invoke();
                }
                AdvanceRequested?.Invoke(CurrentLine.NextId);
            }
        }
        else if (AutoMode && CurrentLine.Responses.Count == 0 && _autoTotalDuration <= 0f && !_voicePlaying)
        {
            StartAutoAdvanceTimer(CurrentLine, explicitTimeOverride: null);
        }
    }

    /// <summary>
    /// Instantly reveals all remaining characters and fires every pending inline cue in order.
    /// </summary>
    public void SkipTyping()
    {
        if (CurrentLine is null) return;
        bool wasTyping = IsTyping;
        IsAwaitingMutation = false;
        FlushRemainingMutations();
        VisibleCharacters = CurrentLine.PlainText.Length;
        IsTyping = false;
        _pauseRemaining = 0f;
        MarkLineSeenAndEnterPostTyping(CurrentLine);
        if (wasTyping)
        {
            SkippedTyping?.Invoke();
            FinishedTyping?.Invoke();
        }
    }

    /// <summary>
    /// Handles a player primary click / Space / Enter on the dialogue box:
    /// unhides UI if hidden -> skips typing if typing -> advances to <c>NextId</c> if waiting for input (and no responses pending).
    /// </summary>
    public void HandlePrimaryAdvance()
    {
        if (UiHidden)
        {
            UiHidden = false;
            return;
        }
        if (CurrentLine is null)
            return;

        if (IsTyping)
        {
            SkipTyping();
            return;
        }

        if (CurrentLine.Responses.Count > 0)
            return;

        if (IsWaitingForInput || !string.IsNullOrEmpty(CurrentLine.NextId))
        {
            bool wasWaiting = IsWaitingForInput;
            IsWaitingForInput = false;
            if (wasWaiting)
                WaitedForInput?.Invoke();
            AdvanceRequested?.Invoke(CurrentLine.NextId);
        }
    }

    /// <summary>Selects a player response option and notifies listeners.</summary>
    public void SelectResponse(EgoDialogueResponse response)
    {
        if (!response.IsAllowed)
            return;
        bool wasWaiting = IsWaitingForInput;
        IsWaitingForInput = false;
        if (wasWaiting)
            WaitedForInput?.Invoke();
        ResponseSelected?.Invoke(response);
        if (!string.IsNullOrEmpty(response.NextId))
            AdvanceRequested?.Invoke(response.NextId);
    }

    public float GetSpeedAt(int charIndex)
    {
        if (CurrentLine is null || CurrentLine.Speeds.Count == 0)
            return 1.0f;

        float speed = 1.0f;
        int bestIdx = -1;
        foreach (KeyValuePair<int, float> kv in CurrentLine.Speeds)
        {
            if (kv.Key <= charIndex && kv.Key >= bestIdx)
            {
                bestIdx = kv.Key;
                speed = kv.Value;
            }
        }
        return MathF.Max(0.05f, speed);
    }

    private void StepTypewriter(float dt)
    {
        EgoDialogueLine line = CurrentLine!;
        int total = line.PlainText.Length;

        if (_pauseRemaining > 0f)
        {
            _pauseRemaining -= dt;
            if (_pauseRemaining > 0f)
                return;
            dt = -_pauseRemaining;
            _pauseRemaining = 0f;
        }

        _stepAccumulator += dt;
        int safety = 0;
        while (IsTyping && !IsAwaitingMutation && safety++ < 64)
        {
            if (VisibleCharacters >= total)
            {
                RunMutationsAtIndex(total, isSkipping: false);
                if (_pauseRemaining > 0f || IsAwaitingMutation)
                    return;
                IsTyping = false;
                MarkLineSeenAndEnterPostTyping(line);
                FinishedTyping?.Invoke();
                return;
            }

            if (_lastMutationCheckIndex != VisibleCharacters)
            {
                _lastMutationCheckIndex = VisibleCharacters;
                RunMutationsAtIndex(VisibleCharacters, isSkipping: false);
                if (_pauseRemaining > 0f || IsAwaitingMutation)
                {
                    _stepAccumulator = 0f;
                    return;
                }
            }

            // Smart Latin + CJK punctuation auto-pause (exact DialogueLabel::_should_auto_pause() logic!)
            if (_lastAutoPauseIndex != VisibleCharacters && ShouldAutoPauseAt(line.PlainText, VisibleCharacters))
            {
                _lastAutoPauseIndex = VisibleCharacters;
                _pauseRemaining = Config.SecondsPerPauseStep;
                _stepAccumulator = 0f;
                return;
            }

            float speed = GetSpeedAt(VisibleCharacters);
            float needed = Config.SecondsPerStep / speed;
            if (_stepAccumulator < needed)
                return;

            _stepAccumulator -= needed;
            VisibleCharacters++;
            char spoken = line.PlainText[VisibleCharacters - 1];
            Spoke?.Invoke(spoken, VisibleCharacters - 1, speed);
        }
    }

    private void RunMutationsAtIndex(int charIndex, bool isSkipping)
    {
        if (CurrentLine is null || CurrentLine.InlineMutations.Count == 0)
            return;

        for (int i = 0; i < CurrentLine.InlineMutations.Count; i++)
        {
            EgoDialogueInlineMutation m = CurrentLine.InlineMutations[i];
            if (m.CharIndex != charIndex) continue;
            if (!_executedMutationSlots.Add(i)) continue;

            if (string.Equals(m.Kind, "wait", StringComparison.OrdinalIgnoreCase))
            {
                if (!isSkipping && m.WaitSeconds > 0f)
                    _pauseRemaining += m.WaitSeconds;
            }
            else
            {
                InlineMutationTriggered?.Invoke(m);
            }
        }
    }

    private void FlushRemainingMutations()
    {
        if (CurrentLine is null || CurrentLine.InlineMutations.Count == 0)
            return;

        for (int i = 0; i < CurrentLine.InlineMutations.Count; i++)
        {
            if (!_executedMutationSlots.Add(i)) continue;
            EgoDialogueInlineMutation m = CurrentLine.InlineMutations[i];
            if (!string.Equals(m.Kind, "wait", StringComparison.OrdinalIgnoreCase))
                InlineMutationTriggered?.Invoke(m);
        }
    }

    private void MarkLineSeenAndEnterPostTyping(EgoDialogueLine line)
    {
        if (!string.IsNullOrEmpty(line.StaticId))
            SeenStaticIds.Add(line.StaticId);

        if (line.Responses.Count > 0)
        {
            bool becameWaiting = !IsWaitingForInput;
            IsWaitingForInput = true;
            _autoTotalDuration = 0f;
            AutoProgress01 = 0f;
            if (becameWaiting)
                WaitingForInput?.Invoke();
            return;
        }

        if (!string.IsNullOrEmpty(line.Time))
        {
            StartAutoAdvanceTimer(line, line.Time);
            IsWaitingForInput = false;
            return;
        }

        bool enterWait = !IsWaitingForInput;
        IsWaitingForInput = true;
        if (AutoMode)
            StartAutoAdvanceTimer(line, null);
        if (enterWait)
            WaitingForInput?.Invoke();
    }

    private void StartAutoAdvanceTimer(EgoDialogueLine line, string? explicitTimeOverride)
    {
        float sec;
        if (!string.IsNullOrEmpty(explicitTimeOverride))
        {
            if (string.Equals(explicitTimeOverride, "auto", StringComparison.OrdinalIgnoreCase))
                sec = MathF.Max(0.4f, line.PlainText.Length * 0.028f);
            else if (!float.TryParse(explicitTimeOverride, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec))
                sec = 0.5f;
        }
        else
        {
            sec = MathF.Max(Config.AutoMinWaitSeconds, line.PlainText.Length * Config.AutoSecondsPerChar + 0.55f);
        }

        _autoTotalDuration = MathF.Max(0.05f, sec);
        _autoCountdown = _autoTotalDuration;
        AutoProgress01 = 0f;
    }

    /// <summary>
    /// Smart Latin + CJK punctuation micro-pause detector (<c>.</c><c>?</c><c>!</c><c>。</c><c>？</c><c>！</c><c>…</c><c>—</c>)
    /// with abbreviation and decimal-number guards.
    /// </summary>
    public bool ShouldAutoPauseAt(string text, int cursor)
    {
        if (cursor <= 0 || cursor >= text.Length || Config.SecondsPerPauseStep <= 0f || string.IsNullOrEmpty(Config.PauseAtCharacters))
            return false;

        char prev = text[cursor - 1];
        char next = text[cursor];

        // Ignore if next character is a closing quote/bracket
        if (Config.SkipPauseIfFollowedBy.Contains(next))
            return false;

        // Ignore decimal numbers like 3.14
        if (prev == '.' && cursor >= 2 && char.IsDigit(text[cursor - 2]) && char.IsDigit(next))
            return false;

        // Ignore abbreviations like Mr. / Mrs. / Dr. / etc.
        if (prev == '.' && Config.PauseAtCharacters.Contains('.'))
        {
            for (int i = 0; i < Config.SkipPauseAtAbbreviations.Length; i++)
            {
                string abbr = Config.SkipPauseAtAbbreviations[i];
                if (cursor - 1 >= abbr.Length &&
                    text.AsSpan(cursor - 1 - abbr.Length, abbr.Length).Equals(abbr.AsSpan(), StringComparison.Ordinal))
                {
                    // Ensure word boundary before abbreviation
                    int beforeIdx = cursor - 1 - abbr.Length - 1;
                    if (beforeIdx < 0 || !char.IsLetter(text[beforeIdx]))
                        return false;
                }
            }
        }

        // Ignore consecutive identical/non-dot punctuation (e.g. "?!", "……", "——") until the final character!
        if (prev != '.' && Config.PauseAtCharacters.Contains(prev) && Config.PauseAtCharacters.Contains(next))
            return false;

        return Config.PauseAtCharacters.Contains(prev);
    }
}
