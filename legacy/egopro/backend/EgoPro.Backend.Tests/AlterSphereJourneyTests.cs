using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class AlterSphereJourneyTests
{
    private static void Build(AlterSphereService map, int x, int y)
    {
        var card = map.GrantTileCardToHand(AlterSphereCatalog.TileLightSanctum);
        Assert.True(map.PlaceFromHand(card.InstanceId, x, y).Success);
    }

    [Fact]
    public void ClockNotificationsAreMonotonicAndDoNotDuplicateManualCycleYield()
    {
        using var map = new AlterSphereService(seedDefaultBoard: false);
        int wallet = 0;
        map.BindWorldCallbacks(addWorldDp: (dp, _) => wallet += dp);
        var (ok, error) = map.RulesEngine.ExecuteSource("""
            export function field_cycle(key: string) { return key == "empty_dp" ? 11 : 0 }
            """, "cycle.ers");
        Assert.True(ok, error);
        map.AdvanceCycle(newDay: 3);
        Assert.Equal(3, map.GetSnapshot().Day);
        var now = map.AdvanceCycle().Snapshot;
        Assert.Equal(22, wallet);
        map.SyncWorldClock(3, now.TimeSlot);
        map.AdvanceCycle(3, AlterSphereTimeSlot.Morning);
        map.SyncWorldClock(2, AlterSphereTimeSlot.Night);
        Assert.False(map.AdvanceCycle(3, (AlterSphereTimeSlot)77).Success);
        Assert.Equal(now.CycleIndex, map.GetSnapshot().CycleIndex);
        Assert.Equal(now.TimeSlot, map.GetSnapshot().TimeSlot);
        Assert.Equal(22, wallet);
        map.SyncWorldClock(4, AlterSphereTimeSlot.Morning);
        Assert.Equal(33, wallet);
    }

    [Fact]
    public void BillsCannotBeSettledEarlyTwiceOrWithoutPayment()
    {
        using var map = new AlterSphereService(seedDefaultBoard: false);
        const AlterSphereDebtReliefKind pay = AlterSphereDebtReliefKind.PayFromWallet;
        Assert.False(map.ResolveMonthlyCollection(AlterSphereDebtReliefKind.InterestRolloverExtend).Success);
        Assert.False(map.RepayDebtFromWallet(100).Success);
        var due = map.AdvanceCycle(30, AlterSphereTimeSlot.Morning).Snapshot.DebtLedger!;
        Assert.True(due.MonthlyBillDuePending);
        int wallet = 150;
        map.BindWorldCallbacks(getWorldDp: () => wallet, trySpendWorldDp: (_, _) => false);
        Assert.False(map.ResolveMonthlyCollection(pay).Success);
        Assert.Equal(due, map.GetSnapshot().DebtLedger);
        map.BindWorldCallbacks(getWorldDp: () => wallet, trySpendWorldDp: (v, _) => { wallet -= v; return true; });
        var result = map.ResolveMonthlyCollection(pay);
        Assert.True(result.Success);
        Assert.Equal(150, result.DebtPaidDp);
        Assert.Equal(0, wallet);
        Assert.False(map.ResolveMonthlyCollection(AlterSphereDebtReliefKind.InterestRolloverExtend).Success);
        Assert.Equal(result.Snapshot.DebtLedger, map.GetSnapshot().DebtLedger);
        Assert.Equal(1, result.Snapshot.DebtLedger!.InterestRolloverCount);
    }

    [Fact]
    public void VisitsRequireConnectedBuildingsAndKnownCharactersAndCommissionResetsNextDay()
    {
        using var map = new AlterSphereService(seedDefaultBoard: false);
        string visitor = map.Catalog.Attractions.Keys.First();
        Build(map, 0, 0);
        Assert.False(map.ExploreTileNode(0, 0, visitor).Success);
        Assert.False(map.CompleteBondCommission(0, 0, visitor).Success);
        Build(map, 1, 0);
        Build(map, 1, 1);
        Assert.True(map.ExploreTileNode(0, 0, visitor).Success);
        Assert.False(map.CompleteBondCommission(0, 0, "missing").Success);
        Assert.False(map.ExploreTileNode(0, 0, "missing").Success);
        Assert.False(map.InteractWithCharacterOnTile(0, 0, visitor, AlterSphereGalActionKind.Gift).Success);
        var (ok, error) = map.RulesEngine.ExecuteSource("""
            export function field_commission(key: string, attracted: bool, empathy: int, level: int) {
                return key == "dp" ? 88 : 1
            }
            """, "commission.ers");
        Assert.True(ok, error);
        Assert.Equal(88, map.CompleteBondCommission(0, 0, visitor).GrantedDp);
        map.ImportSaveData(map.ExportSaveData());
        Assert.False(map.CompleteBondCommission(1, 0, visitor.ToUpperInvariant()).Success);
        map.AdvanceCycle(newDay: 2);
        Assert.True(map.CompleteBondCommission(1, 0, visitor).Success);
    }

    [Fact]
    public void ReforgeRequiresADifferentTileAndPreservesDailyRewardHistory()
    {
        var content = new EraGameContentSnapshot
        {
            FieldTiles = EraGameContentRegistry.GetOrLoadDefault().FieldTiles.Take(1).ToArray()
        };
        using var map = new AlterSphereService(initialContent: content, seedDefaultBoard: false);
        int wallet = 100;
        map.BindWorldCallbacks(getWorldDp: () => wallet, trySpendWorldDp: (v, _) => { wallet -= v; return true; });
        var card = map.GrantTileCardToHand(map.Catalog.GetOrderedTiles()[0].Id);
        Assert.False(map.LowCostReforgeTile(card.InstanceId).Success);
        Assert.Equal(100, wallet);
        map.ReloadFromContent(EraGameContentRegistry.GetOrLoadDefault());
        Assert.True(map.PlaceFromHand(card.InstanceId, 1, 1).GrantedDp > 0);
        Assert.True(map.RetrieveToStash(1, 1).Success);
        Assert.True(map.LowCostReforgeTile(card.InstanceId).Success);
        Assert.Equal(60, wallet);
        var second = map.PlaceFromHand(card.InstanceId, 1, 1);
        Assert.True(second.Success);
        Assert.Equal(0, second.GrantedDp);
    }

    [Fact]
    public void OpeningPlacesOnlyConfiguredTilesWithinTheGrid()
    {
        using var map = new AlterSphereService(width: 2, height: 2);
        var board = map.ExportSaveData();
        Assert.Equal(3, board.PlacedTiles.Count);
        Assert.All(board.PlacedTiles, t => Assert.True(t.X is 0 or 1 && t.Y is 0 or 1));
        Assert.Equal(6, board.HandCards.Count);
        using var blank = new AlterSphereService(initialContent: new EraGameContentSnapshot());
        Assert.Empty(blank.ExportSaveData().PlacedTiles);
    }
}
