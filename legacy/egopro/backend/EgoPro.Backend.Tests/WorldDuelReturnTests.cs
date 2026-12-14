using Xunit;
using EgoPro.Backend.AlterSphere;

namespace EgoPro.Backend.Tests;

public sealed class WorldDuelReturnTests
{
    [Fact]
    public async Task ReopeningStoryDeckCannotReplaceSoldCardsOrStartAWagerWithMissingStock()
    {
        var scratch = Directory.CreateTempSubdirectory("egopro-world-pool-");
        try
        {
            var workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(scratch.FullName);
            await using var service = new DuelBackendService(workspace: workspace, allowAutoDetectExternal: false);
            foreach (string starter in new[] { "builtin:ego_resonance", EgoOriginalTriadCatalog.DeckIdAstralMecha,
                         EgoOriginalTriadCatalog.DeckIdLyraMagica, EgoOriginalTriadCatalog.DeckIdChronoDragon })
            {
                var start = service.WorldSaves.StartNewGame(new WorldNewGameOptions(StarterDeckId: starter,
                    CreateNewCharacter: true));
                Assert.True(start.Success);
                Assert.Empty(service.GetWorldDuelDeckWarning());
            }
            string id = service.ActiveStoryDeckId;
            int sold = service.ResolveAnyDeckData(id).Main[0];
            var inventory = service.CardShop.ExportSaveDataCopy();
            Assert.True(inventory.Inventory.RemoveAll(item => item.CardCode == sold) > 0);
            service.CardShop.ImportSaveData(inventory);
            Assert.Equal(id, service.EnsureStoryStarterDeckMaterialized());
            string warning = service.GetWorldDuelDeckWarning();
            Assert.NotEmpty(warning);
            string ticket = service.WorldDuels.Prepare(new("rival", Wager: "dp_high_stakes"));
            await service.StartDuelAsync(new StartDuelRequest(WorldDuelTicket: ticket));
            Assert.Null(service.GetCurrentObservation());
            Assert.Null(service.WorldDuels.Take(ticket));
            Assert.DoesNotContain(sold, service.GetOwnedCardPoolCounts().Keys);
            var events = new List<BackendOutboundEvent>();
            while (service.TryDequeueEvent(out var e)) events.Add(e!);
            var failure = Assert.Single(events, e => e.EventType == "duel_start_failed");
            Assert.Equal(warning, failure.Payload["message"]);
            Assert.Equal(ticket, failure.Payload["world_duel_ticket"]);
            Assert.True(service.WorldSaves.StartNewGame(new WorldNewGameOptions(
                GameMode: EraWorldGameMode.Free, CreateNewCharacter: true)).Success);
            Assert.Empty(service.GetWorldDuelDeckWarning());
        }
        finally { scratch.Delete(recursive: true); }
    }

    [Fact]
    public void MissingSessionOrRuntimeFailureNeverCountsAsForfeit()
    {
        var tracker = new WorldDuelTracker();
        foreach (var invitation in new WorldDuelContext[]
                 {
                     new(Wager: "dp_high_stakes"), new(IncidentId: "incident"), new(CustomerId: "sale"),
                     new(DungeonNodeId: "node"), new(IsTag: true, PartnerNpcId: "partner"),
                 })
        {
            string ticket = tracker.Prepare(invitation);
            Assert.Null(tracker.Take(ticket));
            Assert.False(tracker.Attach(ticket, "late"));
            ticket = tracker.Prepare(invitation);
            Assert.True(tracker.Attach(ticket, "match"));
            tracker.Abort("match");
            tracker.Complete("match", true, false, 8, 3200);
            Assert.Null(tracker.Take(ticket));
        }
    }

    [Fact]
    public void RealResultSurvivesDelayedAnimationAndCannotBeTakenTwice()
    {
        var tracker = new WorldDuelTracker();
        string old = tracker.Prepare(new("other"));
        Assert.True(tracker.Attach(old, "older"));
        var invitation = new WorldDuelContext("rival", "partner", true, Wager: "dp_high_stakes");
        string current = tracker.Prepare(invitation);
        Assert.False(tracker.Attach(old, "older"));
        Assert.True(tracker.Attach(current, "now"));
        Assert.False(tracker.Attach(current, "duplicate"));
        tracker.Complete("older", true, false, 9, 500);
        tracker.Abort("older");
        Assert.Null(tracker.Take(old));
        tracker.Complete("now", false, false, 5, 0);
        tracker.Complete("now", true, false, 6, 100);
        tracker.Abort("now");
        Assert.Equal(new WorldDuelReturn(invitation, false, false, 5, 0), tracker.Take(current));
        Assert.Null(tracker.Take(current));
    }

    [Fact]
    public void CancellingAnActiveFriendlyDuelAndForfeitingStakesAreDifferent()
    {
        var tracker = new WorldDuelTracker();
        string friendly = tracker.Prepare(new("rival"));
        Assert.True(tracker.Attach(friendly, "friendly"));
        Assert.Null(tracker.Take(friendly));
        string stakes = tracker.Prepare(new("rival", Wager: "dp_double"));
        Assert.True(tracker.Attach(stakes, "stakes"));
        Assert.True(tracker.Take(stakes) is { Won: false, Draw: false, Turns: 0, RemainingLp: -1 });
        Assert.Null(tracker.Take(stakes));
    }

    [Fact]
    public void WagerForfeitAwardsNothingAndDrawReturnsToTheSameRival()
    {
        var scratch = Directory.CreateTempSubdirectory("egopro-world-match-");
        var shop = new PlayerCardShopService(Path.Combine(scratch.FullName, "shop.json"),
            OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 11);
        var world = new EraRpgWorldService(Path.Combine(scratch.FullName, "world.json"), shop,
            new EgoDuelStorytellerService(shop, 11), static () => new EraPlayerProfile("River", EraGender.Genderless), seed: 11);
        try
        {
            var rival = Assert.IsType<PendingExplorationDuelLaunch>(world.ExecuteCommandByCode(101).DuelLaunch);
            var before = world.ExportSaveDataCopy();
            int beforeCoins = shop.GetEconomySummary().Coins;
            const string wager = "dp_high_stakes";
            var terms = EraDuelBridgeService.GetWagerDefinition(wager);
            Assert.True(world.RecordDuelOutcomeTyped(false, false, 0, rival.NpcId, wagerKind: wager).Success);
            var forfeited = world.ExportSaveDataCopy();
            Assert.Equal(Math.Max(0, beforeCoins - terms.LoseDpPenalty), shop.GetEconomySummary().Coins);
            Assert.Equal(before.Npcs.Single(n => n.Id == rival.NpcId).Favorability,
                forfeited.Npcs.Single(n => n.Id == rival.NpcId).Favorability);

            var draw = world.RecordDuelOutcomeTyped(false, true, 6, rival.NpcId, wagerKind: wager);
            Assert.True(draw.Success);
            Assert.Contains("平局", draw.Message);
            Assert.Equal(rival.NpcId, draw.Snapshot.FocusedTarget?.Id);
            var after = world.ExportSaveDataCopy();
            Assert.Equal(forfeited.TotalDuelsWon, after.TotalDuelsWon);
            Assert.Equal(forfeited.TotalDuelsPlayed + 1, after.TotalDuelsPlayed);
            Assert.Equal(forfeited.Mood, after.Mood);
            Assert.True(after.Npcs.Single(n => n.Id == rival.NpcId).Favorability >
                forfeited.Npcs.Single(n => n.Id == rival.NpcId).Favorability);
        }
        finally
        {
            world.WorldScriptEngine?.Dispose();
            shop.RulesEngine.Dispose();
            scratch.Delete(true);
        }
    }
}
