using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Backend.Tests;

public sealed partial class EgoOcgFullDuelTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("edo")]
    [InlineData("kcg")]
    public async Task Core_Full1v1Spectate_TwoBotsReachAResult(string engine)
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetOcgEngine(engine);
        service.SetDeveloperMode(false);
        var report = await RunFullDuelAsync(service,
            new StartDuelRequest(PlayerName: "决斗者", PlayerDeckId: "builtin:starlight_aria",
                BotDeckId: "builtin:vanguard_leon", AiVsAiSpectate: true, EnableInteractiveVn: false),
            TimeSpan.FromSeconds(60), $"{engine}-1v1-AI");
        Assert.Equal(engine, report.OcgEngine);
        Assert.True(report.ReachedDuelEnded, string.Join(" | ", report.Anomalies));
        Assert.DoesNotContain("断", report.ResultText);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.True(report.TotalAttacks > 0);
        Assert.True(report.MaxTurn >= 2);
    }

    [Theory]
    [InlineData("ego_ocg")]
    [InlineData("edo")]
    [InlineData("kcg")]
    public async Task Core_Full1v1SinglePlayerDuel_CompletesCleanlyToWinOrLoss(string engine)
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(engine == "ego_ocg");
        service.SetOcgEngine(engine);
        Assert.Equal(engine, service.OcgEngine);
        Assert.Equal(engine, service.GetCatalogSnapshot()["ocg_engine"]);

        DuelRunReport report = await RunFullDuelAsync(
            service,
            new StartDuelRequest(
                PlayerName: "决斗者",
                PlayerDeckId: "builtin:starlight_aria",
                BotDeckId: "builtin:vanguard_leon",
                OpponentName: "雷欧 (WindBot)",
                ChainMode: "auto",
                AiVsAiSpectate: false,
                EnableInteractiveVn: false,
                IsTag: false,
                OcgEngine: engine),
            timeout: TimeSpan.FromSeconds(45),
            label: $"{engine}-1v1");

        output.WriteLine($"[SUMMARY 1v1] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} prompts={report.TotalPromptsHandled} rej={report.RejectedActions} err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated, "Expected duel_session_created event.");
        Assert.Equal(engine, report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.DoesNotContain("断", report.ResultText);
        Assert.True(report.ReachedDuelEnded, $"Expected {engine} 1v1 duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.MaxTurn >= 2, $"Expected multi-turn duel, got MaxTurn={report.MaxTurn}");
        Assert.True(report.TotalSummons > 0, "Expected monsters to be summoned during 1v1 duel.");
        Assert.True(report.TotalAttacks > 0, "Expected battle attacks during 1v1 duel.");
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate win/loss LP termination, got {report.FinalSelfLp}/{report.FinalOppLp}");
    }

    [Theory]
    [InlineData("ego_ocg")]
    [InlineData("edo")]
    [InlineData("kcg")]
    public async Task Core_Full2v2TagAiVsAiDuel_CompletesCleanlyWithTagSwaps(string engine)
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(engine == "ego_ocg");
        service.SetOcgEngine(engine);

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
                OcgEngine: engine),
            timeout: TimeSpan.FromSeconds(60),
            label: $"{engine}-2v2-AI");

        output.WriteLine($"[SUMMARY 2v2 AI] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} seats=[{string.Join(",", report.SeenTagSeats.Order())}] rels=[{string.Join(",", report.SeenTurnRelations)}] err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated, "Expected duel_session_created event.");
        Assert.Equal(engine, report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.DoesNotContain("断", report.ResultText);
        Assert.True(report.ReachedDuelEnded, $"Expected {engine} 2v2 AI duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.MaxTurn >= 4, $"Expected >=4 turns so all 4 Tag seats play, got MaxTurn={report.MaxTurn}");
        Assert.True(report.TotalSummons > 0, "Expected summons in 2v2 Tag duel.");
        Assert.True(report.TotalAttacks > 0, "Expected attacks in 2v2 Tag duel.");
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate 2v2 AI win/loss termination, got {report.FinalSelfLp}/{report.FinalOppLp} ({report.ResultText})");
    }

    [Theory]
    [InlineData("ego_ocg")]
    [InlineData("edo")]
    [InlineData("kcg")]
    public async Task Core_Full2v2TagHumanAndPartnerVsTwoBots_CompletesCleanly(string engine)
    {
        await using var service = new DuelBackendService(allowAutoDetectExternal: false);
        service.SetDeveloperMode(engine == "ego_ocg");
        service.SetOcgEngine(engine);

        DuelRunReport report = await RunFullDuelAsync(
            service,
            new StartDuelRequest(
                PlayerName: "决斗者",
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
                OcgEngine: engine),
            timeout: TimeSpan.FromSeconds(60),
            label: $"{engine}-2v2-Human");

        output.WriteLine($"[SUMMARY 2v2 Human] ended={report.ReachedDuelEnded} T{report.MaxTurn} LP={report.FinalSelfLp}/{report.FinalOppLp} sum={report.TotalSummons} ch={report.TotalChains} atk={report.TotalAttacks} dmg={report.TotalDamageSteps} prompts={report.TotalPromptsHandled} seats=[{string.Join(",", report.SeenTagSeats.Order())}] rels=[{string.Join(",", report.SeenTurnRelations)}] rej={report.RejectedActions} err={report.RuntimeErrors} anomalies={string.Join(" | ", report.Anomalies)}");

        Assert.True(report.SawSessionCreated);
        Assert.Equal(engine, report.OcgEngine);
        Assert.Equal(0, report.RuntimeErrors);
        Assert.DoesNotContain("断", report.ResultText);
        Assert.True(report.ReachedDuelEnded, $"Expected {engine} 2v2 Human+AI duel to finish cleanly! Anomalies: {string.Join("; ", report.Anomalies)}");
        Assert.True(report.TotalPromptsHandled > 0, "Expected human player to receive interactive prompts in 2v2 Tag duel.");
        Assert.True(report.SeenTurnRelations.Contains("self") || report.SeenTurnRelations.Contains("teammate"),
            "Expected Tag turn relations to track player and partner.");
        Assert.True(report.FinalSelfLp == 0 || report.FinalOppLp == 0 || report.MaxTurn >= 20,
            $"Expected legitimate 2v2 Human+Partner win/loss termination, got {report.FinalSelfLp}/{report.FinalOppLp} ({report.ResultText})");
    }
}
