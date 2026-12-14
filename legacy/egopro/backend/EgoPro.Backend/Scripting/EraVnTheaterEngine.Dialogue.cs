using EraScript;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

public sealed partial class EraVnTheaterEngine
{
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

    private async ValueTask<bool> HandleWaitAsync(ActiveSession session, double seconds, CancellationToken ct)
    {
        seconds = double.IsFinite(seconds) ? Math.Clamp(seconds, 0.0, 30.0) : 0.0;
        if (session.Playback.Replaying || seconds <= 0.0)
            return true;

        BlockingWaitStarted?.Invoke(seconds);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct).ConfigureAwait(false);
        }
        finally
        {
            BlockingWaitCompleted?.Invoke();
        }
        return true;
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

    private void StoreCheckpoint(ActiveSession session, EraVnLineState current)
    {
        if (Progress is not { } store) return;
        lock (_sessionLock)
        {
            if (!ReferenceEquals(_activeSession, session) || session.Cts.IsCancellationRequested)
                throw new OperationCanceledException();
            store.SetVnCheckpoint(session.Playback.Save(session.ResolvedEventName, current));
        }

        foreach (var cue in session.RestoredStage.Values)
            StageCueEmitted?.Invoke(cue);
        session.RestoredStage.Clear();
    }

    // 会话停止时 StepReady 可能已从 session 取出。即使检查点或渲染回调失败，也要唤醒等待者。
    private void PublishStep(ActiveSession session, EraVnLineState current, TaskCompletionSource<EraVnLineState?>? ready)
    {
        try
        {
            StoreCheckpoint(session, current);
            StateChanged?.Invoke(current);
            ready?.TrySetResult(current);
        }
        catch
        {
            ready?.TrySetResult(null);
            throw;
        }
    }

    private async ValueTask SuspendOnLineAsync(ActiveSession session, EraVnLineState lineState, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (session.Playback.TryReplay(lineState, out _))
        {
            session.CurrentLine = lineState;
            return;
        }
        TaskCompletionSource<bool> advTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<EraVnLineState?>? stepReady;

        lock (session.Sync)
        {
            session.CurrentLine = lineState;
            session.PendingAdvance = advTcs;
            stepReady = session.StepReady;
            session.StepReady = null;
        }

        PublishStep(session, lineState, stepReady);

        using CancellationTokenRegistration cancelReg = ct.Register(() => advTcs.TrySetCanceled(ct));
        await advTcs.Task.ConfigureAwait(false);
    }

    private async ValueTask<int> HandleAskChoiceAsync(ActiveSession session, LuaFunctionExecutionContext ctx, CancellationToken ct)
    {
        var choices = new List<EraVnChoiceOption>();
        var visible = new HashSet<string>(StringComparer.Ordinal);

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
                string choiceKey = $"vn.{session.ResolvedEventName}.choice.{id}";
                label = _localization.LookupCurrentLanguage(choiceKey) ?? label;
                if (session.Runtime is not null)
                    label = EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, label);
                bool locked = item["lock"].TryRead<bool>(out bool lockVal) && lockVal;
                string reason = item["reason"].TryRead<string>(out string? reasonStr) ? reasonStr : "";
                if (!string.IsNullOrEmpty(reason))
                    reason = _localization.LookupCurrentLanguage(choiceKey + ".reason") ?? reason;
                if (session.Runtime is not null && !string.IsNullOrEmpty(reason))
                    reason = EraScriptCatalogRegistrar.ExpandNamedPlaceholders(session.Runtime, reason);
                string accent = item["accent"].TryRead<string>(out string? accStr) ? accStr : "";

                if (!visible.Add(id))
                    throw new InvalidDataException($"Duplicate @CHOICE id: {id}");
                bool visited = Progress?.HasChosenVnOption(session.Playback.ScriptKey, session.ResolvedEventName, id) == true;
                var requirements = EraChoiceRequirements.Read(item);
                if (requirements != default)
                {
                    label += " · " + requirements.Describe(ChoiceText);
                    if (!locked && !requirements.SatisfiedBy(session.Playback.Host))
                    {
                        locked = true;
                        if (string.IsNullOrWhiteSpace(reason)) reason = ChoiceText("world.dialogue.resources_missing");
                    }
                }
                choices.Add(new EraVnChoiceOption(id, label, !locked, reason, accent, visited)
                    { Requirements = requirements });
            }
        }

        if (choices.Count == 0)
            return ctx.Return("");

        TaskCompletionSource<string> choiceTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<EraVnLineState?>? stepReady;
        EraVnLineState nextState;

        ct.ThrowIfCancellationRequested();
        string replayChoice;
        bool replaying;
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
                    RawText: _localization.LookupCurrentLanguage("world.dialogue.choose") ?? _host.ResolveStoryText("world.dialogue.choose"),
                    AccentHex: "#38E1FF",
                    Timestamp: session.CurrentClockText,
                    ThoughtText: "",
                    Choices: choices,
                    IsChoicePromptUpdate: false);

            session.CurrentLine = nextState;
            replaying = session.Playback.TryReplay(nextState, out replayChoice);
            if (replaying)
            {
                if (session.Runtime is not null) SyncWorldGlobalsToLua(session.Runtime, session);
                return ctx.Return(replayChoice);
            }
            session.PendingChoice = choiceTcs;
            stepReady = session.StepReady;
            session.StepReady = null;
        }

        PublishStep(session, nextState, stepReady);

        using CancellationTokenRegistration cancelReg = ct.Register(() => choiceTcs.TrySetCanceled(ct));
        string picked = await choiceTcs.Task.ConfigureAwait(false);

        if (session.Runtime is not null)
            SyncWorldGlobalsToLua(session.Runtime, session);

        return ctx.Return(picked);
    }

    private string ChoiceText(string key) =>
        _localization.LookupCurrentLanguage(key) ?? _host.ResolveStoryText(key);
}
