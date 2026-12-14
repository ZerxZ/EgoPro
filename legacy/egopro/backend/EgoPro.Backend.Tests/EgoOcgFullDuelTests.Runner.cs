using System.Text;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Abstractions;
using YGOProSharp.Abstractions.Logging;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed partial class EgoOcgFullDuelTests
{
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
                stateDesc += $" {service.GetDuelProgress()?.Describe()}";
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
}
