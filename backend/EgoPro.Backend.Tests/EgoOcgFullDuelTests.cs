using System.Text;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Abstractions;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed class EgoOcgFullDuelTests(ITestOutputHelper output)
{
    private sealed class XunitLoggerFactory(ITestOutputHelper output) : ILoggerFactory
    {
        public void AddProvider(ILoggerProvider provider) { }
        public ILogger CreateLogger(string categoryName) => new XunitLogger(output, categoryName);
        public void Dispose() { }
    }

    private sealed class XunitLogger(ITestOutputHelper output, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            try
            {
                string msg = $"[{logLevel}][{category}] {formatter(state, exception)}";
                if (exception is not null) msg += $" | EX={exception.GetType().Name}: {exception.Message}";
                output.WriteLine(msg);
            }
            catch { }
        }
    }

    private void WireTestLogs()
    {
        AppLog.Configure(new XunitLoggerFactory(output));
    }
    private sealed record DuelRunReport(
        bool ReachedDuelEnded,
        bool SawSessionCreated,
        string OcgEngine,
        int MaxTurn,
        int StartLp,
        int FinalSelfLp,
        int FinalOppLp,
        int TotalSummons,
        int TotalChains,
        int TotalAttacks,
        int TotalDamageSteps,
        int TotalPromptsHandled,
        int RejectedActions,
        int RuntimeErrors,
        HashSet<int> SeenTagSeats,
        HashSet<string> SeenTurnRelations,
        string ResultText,
        List<string> Anomalies);

    private async Task<DuelRunReport> RunFullDuelAsync(
        DuelBackendService service,
        StartDuelRequest request,
        TimeSpan timeout,
        string label)
    {
        WireTestLogs();
        var anomalies = new List<string>();
        var seenSeats = new HashSet<int>();
        var seenRelations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool sawSessionCreated = false;
        string actualEngine = "";
        bool duelEnded = false;
        string resultText = "";
        int maxTurn = 0;
        int startLp = request.IsTag ? 16000 : 8000;
        int lastSelfLp = startLp;
        int lastOppLp = startLp;
        int summons = 0;
        int chains = 0;
        int attacks = 0;
        int damages = 0;
        int promptsHandled = 0;
        int rejected = 0;
        int runtimeErrors = 0;

        await service.StartDuelAsync(request);

        long lastPromptId = -1;
        int samePromptRetries = 0;
        DateTime lastProgressUtc = DateTime.UtcNow;
        int lastProgressCounter = 0;

        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline && !duelEnded)
        {
            while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
            {
                if (ev is null)
                    continue;

                if (ev.Channel == BackendEventChannel.System)
                {
                    if (ev.EventType == "duel_session_created")
                    {
                        sawSessionCreated = true;
                        actualEngine = ev.Payload.TryGetValue("ocg_engine", out object? e) ? e?.ToString() ?? "" : "";
                        output.WriteLine($"[{label}] session_created engine={actualEngine} is_tag={ev.Payload.GetValueOrDefault("is_tag")} start_lp={ev.Payload.GetValueOrDefault("start_lp")}");
                    }
                    else if (ev.EventType == "duel_action_rejected")
                    {
                        rejected++;
                        string msg = ev.Payload.GetValueOrDefault("message")?.ToString() ?? "";
                        anomalies.Add($"duel_action_rejected: {msg}");
                        output.WriteLine($"[{label}] REJECTED: {msg}");
                    }
                    else if (ev.EventType is "duel_runtime_error" or "duel_start_failed")
                    {
                        runtimeErrors++;
                        string msg = ev.Payload.GetValueOrDefault("message")?.ToString() ?? "";
                        anomalies.Add($"{ev.EventType}: {msg}");
                        output.WriteLine($"[{label}] ERROR ({ev.EventType}): {msg}");
                    }
                }
                else if (ev.Channel == BackendEventChannel.DuelPresentation)
                {
                    if (ev.EventType == "board_updated")
                    {
                        int tc = Convert.ToInt32(ev.Payload.GetValueOrDefault("turn_count") ?? 0);
                        if (tc > maxTurn) maxTurn = tc;

                        if (ev.Payload.TryGetValue("self", out object? sObj) && sObj is IReadOnlyDictionary<string, object?> sd)
                            lastSelfLp = Convert.ToInt32(sd.GetValueOrDefault("lp") ?? lastSelfLp);
                        if (ev.Payload.TryGetValue("opponent", out object? oObj) && oObj is IReadOnlyDictionary<string, object?> od)
                            lastOppLp = Convert.ToInt32(od.GetValueOrDefault("lp") ?? lastOppLp);

                        if (ev.Payload.TryGetValue("current_active_seat", out object? seatObj))
                            seenSeats.Add(Convert.ToInt32(seatObj));
                        if (ev.Payload.TryGetValue("current_turn_relation", out object? relObj) && relObj is string rel && !string.IsNullOrWhiteSpace(rel))
                            seenRelations.Add(rel);
                    }
                    else if (ev.EventType == "duel_step")
                    {
                        string skind = ev.Payload.GetValueOrDefault("step_kind")?.ToString() ?? "";
                        switch (skind)
                        {
                            case "turn_start":
                            {
                                int tc = Convert.ToInt32(ev.Payload.GetValueOrDefault("turn_count") ?? 0);
                                if (tc > maxTurn) maxTurn = tc;
                                string side = ev.Payload.GetValueOrDefault("side")?.ToString() ?? "";
                                string actor = ev.Payload.GetValueOrDefault("actor_name")?.ToString() ?? "";
                                bool isMate = Convert.ToBoolean(ev.Payload.GetValueOrDefault("is_teammate") ?? false);
                                if (request.IsTag)
                                {
                                    int seat = Convert.ToInt32(ev.Payload["current_active_seat"]);
                                    string[] roster = [request.PlayerName, request.PartnerName, request.OpponentName, request.Opponent2Name];
                                    Assert.Equal((side == "self" ? 0 : 2) + ((tc - 1) / 2 % 2), seat);
                                    Assert.Equal(roster[seat], actor);
                                    Assert.Equal(seat == 1, isMate);
                                    Assert.True(Convert.ToBoolean(ev.Payload["is_tag"]));
                                }
                                output.WriteLine($"[{label}] T{tc} side={side} mate={isMate} actor={actor} LP={lastSelfLp}/{lastOppLp}");
                                break;
                            }
                            case "summon":
                                summons++;
                                break;
                            case "chain_activate":
                                chains++;
                                break;
                            case "attack":
                                attacks++;
                                break;
                            case "damage":
                                damages++;
                                break;
                            case "lp_change":
                                if (string.Equals(ev.Payload.GetValueOrDefault("lp_kind")?.ToString(), "damage", StringComparison.OrdinalIgnoreCase))
                                    damages++;
                                break;
                        }
                    }
                    else if (ev.EventType == "duel_ended")
                    {
                        duelEnded = true;
                        resultText = ev.Payload.GetValueOrDefault("result")?.ToString() ?? "ended";
                        lastSelfLp = Convert.ToInt32(ev.Payload.GetValueOrDefault("self_lp") ?? lastSelfLp);
                        lastOppLp = Convert.ToInt32(ev.Payload.GetValueOrDefault("oppo_lp") ?? lastOppLp);
                        maxTurn = Math.Max(maxTurn, Convert.ToInt32(ev.Payload.GetValueOrDefault("turn_count") ?? maxTurn));
                        output.WriteLine($"[{label}] DUEL_ENDED: {resultText} | T{maxTurn} | LP={lastSelfLp}/{lastOppLp} | summons={summons} chains={chains} attacks={attacks} damages={damages}");
                    }
                }
            }

            AgentObservation? obs = service.GetCurrentObservation();
            if (obs?.State is AgentSessionState.DuelEnded)
            {
                if (!duelEnded)
                {
                    await Task.Delay(80);
                    continue;
                }
                break;
            }

            if (!request.AiVsAiSpectate && obs is { HasPendingAction: true, PendingPrompt: not null })
            {
                long pid = obs.PendingPrompt.PromptId;
                if (pid != lastPromptId)
                {
                    lastPromptId = pid;
                    samePromptRetries = 0;
                    promptsHandled++;
                    await service.AutoStepCurrentPromptAsync();
                }
                else
                {
                    samePromptRetries++;
                    if (samePromptRetries >= 20)
                    {
                        // 防止同一提示重复卡死：退回提交最后一个合法选项（通常是取消/过阶段）
                        var fallback = obs.PendingPrompt.Choices.LastOrDefault();
                        anomalies.Add($"Prompt #{pid} ({obs.PendingPrompt.PromptType}) retried {samePromptRetries}x; fallback={fallback?.Kind}");
                        output.WriteLine($"[{label}] STUCK PROMPT #{pid} ({obs.PendingPrompt.PromptType}), trying fallback {fallback?.Kind}");
                        if (fallback is not null)
                            await service.SubmitPromptResponseAsync(pid, fallback.ActionIndex);
                        samePromptRetries = 0;
                    }
                    else
                    {
                        await Task.Delay(25);
                    }
                }
            }
            else
            {
                await Task.Delay(20);
            }

            int progressCounter = maxTurn * 1000 + summons * 10 + attacks * 10 + chains * 10 + promptsHandled + damages;
            if (progressCounter != lastProgressCounter)
            {
                lastProgressCounter = progressCounter;
                lastProgressUtc = DateTime.UtcNow;
            }
            else if (DateTime.UtcNow - lastProgressUtc > TimeSpan.FromSeconds(12))
            {
                string stateDesc = obs is null
                    ? "obs=null"
                    : $"state={obs.State} T{obs.TurnCount} phase={obs.CurrentPhase} pending={obs.HasPendingAction} ({obs.PendingPrompt?.PromptType}) selfLP={obs.SelfSide.LifePoints} oppLP={obs.OpponentSide.LifePoints}";
                anomalies.Add($"STALL > 12s: {stateDesc}");
                output.WriteLine($"[{label}] STALL > 12s: {stateDesc}");
                break;
            }
        }

        // 排空剩余战后事件
        await Task.Delay(80);
        while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
        {
            if (ev?.EventType == "duel_ended")
            {
                duelEnded = true;
                resultText = ev.Payload.GetValueOrDefault("result")?.ToString() ?? resultText;
            }
        }

        return new DuelRunReport(
            ReachedDuelEnded: duelEnded,
            SawSessionCreated: sawSessionCreated,
            OcgEngine: actualEngine,
            MaxTurn: maxTurn,
            StartLp: startLp,
            FinalSelfLp: lastSelfLp,
            FinalOppLp: lastOppLp,
            TotalSummons: summons,
            TotalChains: chains,
            TotalAttacks: attacks,
            TotalDamageSteps: damages,
            TotalPromptsHandled: promptsHandled,
            RejectedActions: rejected,
            RuntimeErrors: runtimeErrors,
            SeenTagSeats: seenSeats,
            SeenTurnRelations: seenRelations,
            ResultText: resultText,
            Anomalies: anomalies);
    }

    [Fact]
    public async Task EgoOcg_Full1v1SinglePlayerDuel_CompletesCleanlyToWinOrLoss()
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(true);
        service.SetOcgEngine("ego_ocg");
        Assert.Equal("ego_ocg", service.OcgEngine);
        Assert.Equal("ego_ocg", service.GetCatalogSnapshot()["ocg_engine"]);

        DuelRunReport report = await RunFullDuelAsync(
            service,
            new StartDuelRequest(
                PlayerName: "玩家",
                PlayerDeckId: "builtin:starlight_aria",
                BotDeckId: "builtin:vanguard_leon",
                OpponentName: "雷欧 (WindBot)",
                ChainMode: "auto",
                AiVsAiSpectate: false,
                EnableInteractiveVn: false,
                IsTag: false,
                OcgEngine: "ego_ocg"),
            timeout: TimeSpan.FromSeconds(45),
            label: "EgoOcg-1v1");

        output.WriteLine($"[SUMMARY 1v1] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} prompts={report.TotalPromptsHandled} rej={report.RejectedActions} err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated, "Expected duel_session_created event.");
        Assert.Equal("ego_ocg", report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.True(report.ReachedDuelEnded, $"Expected EgoOcg 1v1 duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.MaxTurn >= 2, $"Expected multi-turn duel, got MaxTurn={report.MaxTurn}");
        Assert.True(report.TotalSummons > 0, "Expected monsters to be summoned during 1v1 EgoOcg duel.");
        Assert.True(report.TotalAttacks > 0, "Expected battle attacks during 1v1 EgoOcg duel.");
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate win/loss LP termination, got {report.FinalSelfLp}/{report.FinalOppLp}");
    }

    [Fact]
    public async Task EgoOcg_Full2v2TagAiVsAiDuel_CompletesCleanlyWithTagSwaps()
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(true);
        service.SetOcgEngine("ego_ocg");

        DuelRunReport report = await RunFullDuelAsync(
            service,
            new StartDuelRequest(
                PlayerName: "AI-1 星光",
                PlayerDeckId: "builtin:starlight_aria",
                PartnerName: "AI-2 搭档",
                PartnerDeckId: "builtin:vanguard_leon",
                OpponentName: "AI-3 雷欧",
                BotDeckId: "builtin:vanguard_leon",
                Opponent2Name: "AI-4 凯尔",
                Opponent2DeckId: "builtin:starlight_aria",
                ChainMode: "auto",
                AiVsAiSpectate: true,
                EnableInteractiveVn: false,
                IsTag: true,
                OcgEngine: "ego_ocg"),
            timeout: TimeSpan.FromSeconds(60),
            label: "EgoOcg-2v2-AI");

        output.WriteLine($"[SUMMARY 2v2 AI] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} seats=[{string.Join(",", report.SeenTagSeats.Order())}] rels=[{string.Join(",", report.SeenTurnRelations)}] err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated, "Expected duel_session_created event.");
        Assert.Equal("ego_ocg", report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.True(report.ReachedDuelEnded, $"Expected EgoOcg 2v2 AI duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.MaxTurn >= 4, $"Expected >=4 turns so all 4 Tag seats play, got MaxTurn={report.MaxTurn}");
        Assert.True(report.TotalSummons > 0, "Expected summons in 2v2 Tag EgoOcg duel.");
        Assert.True(report.TotalAttacks > 0, "Expected attacks in 2v2 Tag EgoOcg duel.");
        Assert.DoesNotContain("断", report.ResultText);
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate 2v2 AI win/loss termination, got {report.FinalSelfLp}/{report.FinalOppLp} ({report.ResultText})");
    }

    [Fact]
    public async Task EgoOcg_Full2v2TagHumanAndPartnerVsTwoBots_CompletesCleanly()
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(true);
        service.SetOcgEngine("ego_ocg");

        DuelRunReport report = await RunFullDuelAsync(
            service,
            new StartDuelRequest(
                PlayerName: "玩家",
                PlayerDeckId: "builtin:starlight_aria",
                PartnerName: "搭档 · 艾莉娅",
                PartnerDeckId: "builtin:vanguard_leon",
                OpponentName: "雷欧 (WindBot)",
                BotDeckId: "builtin:vanguard_leon",
                Opponent2Name: "凯尔 (WindBot)",
                Opponent2DeckId: "builtin:starlight_aria",
                ChainMode: "auto",
                AiVsAiSpectate: false,
                EnableInteractiveVn: false,
                IsTag: true,
                OcgEngine: "ego_ocg"),
            timeout: TimeSpan.FromSeconds(60),
            label: "EgoOcg-2v2-Human");

        output.WriteLine($"[SUMMARY 2v2 Human] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} prompts={report.TotalPromptsHandled} seats=[{string.Join(",", report.SeenTagSeats.Order())}] rels=[{string.Join(",", report.SeenTurnRelations)}] rej={report.RejectedActions} err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated);
        Assert.Equal("ego_ocg", report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.True(report.ReachedDuelEnded, $"Expected EgoOcg 2v2 Human+AI duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.TotalPromptsHandled > 0, "Expected human player to receive interactive prompts in 2v2 Tag duel.");
        Assert.True(report.SeenTurnRelations.Contains("self") || report.SeenTurnRelations.Contains("teammate"),
            "Expected Tag turn relations to track player and partner.");
        Assert.DoesNotContain("断", report.ResultText);
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate 2v2 Human+Partner win/loss termination, got {report.FinalSelfLp}/{report.FinalOppLp} ({report.ResultText})");
    }
}
