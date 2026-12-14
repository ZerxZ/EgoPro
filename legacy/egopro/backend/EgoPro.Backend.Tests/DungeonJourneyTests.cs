using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.Core;

namespace EgoPro.Backend.Tests;

public sealed class DungeonJourneyTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-journey-");
    private readonly PlayerCardShopService _shop;

    public DungeonJourneyTests()
    {
        _shop = new PlayerCardShopService(Path.Combine(_root.FullName, "shop.json"),
            OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 42);
    }

    private RoguelikeDungeonService Open() => new(Path.Combine(_root.FullName, "tower.json"),
        OriginalStarlightPack.CreateNamedCardRepository(), _shop);

    private static DungeonRunSnapshot Start(RoguelikeDungeonService tower)
    {
        var deck = new YdkDeckData("旅途", Enumerable.Range(0, 24).Select(i => 90000201 + i % 8).ToArray(), [], [], []);
        var result = tower.StartNewRun("fixture", deck, int.MinValue);
        Assert.True(result.Success, result.Message);
        return result.Snapshot;
    }

    // 用存档构造指定首层节点，其余关卡仍由正常生成器创建。
    private static DungeonRunSnapshot Enter(RoguelikeDungeonService tower, DungeonNodeKind kind, int lp = 8000)
    {
        Start(tower);
        var data = tower.ExportSaveDataCopy();
        var run = data.ActiveRun!;
        run.CurrentLp = lp;
        var node = run.Nodes.First(n => n.Floor == 0);
        node.Kind = kind;
        tower.ImportSaveData(data);
        var outcome = tower.EnterNode(node.NodeId);
        Assert.True(outcome.Success, outcome.Message);
        return outcome.Snapshot;
    }

    [Fact]
    public void PendingDuelSurvivesReloadAndCanOnlySettleOnce()
    {
        var tower = Open();
        var before = Start(tower);
        string boss = before.Nodes.Single(n => n.Kind == DungeonNodeKind.BossDuel).NodeId;
        string[] entries = before.Nodes.Where(n => n.IsReachable).Select(n => n.NodeId).ToArray();
        Assert.Null(tower.GetPendingLaunchForNode(boss));
        Assert.False(tower.RecordDuelResult(boss, true, 6000, 1).Success);
        Assert.False(tower.RecordDuelResult(entries[0], true, 6000, 1).Success);
        var start = tower.EnterNode(entries[0]);
        Assert.NotNull(start.DuelLaunch);
        Assert.False(tower.EnterNode(entries[1]).Success);
        Assert.False(tower.RecordDuelResult(boss, true, 6000, 1).Success);
        tower = Open();
        Assert.Equal(entries[0], Assert.Single(tower.GetSnapshot().Nodes, n => n.IsReachable).NodeId);
        Assert.NotNull(tower.GetPendingLaunchForNode(entries[0]));
        Assert.Null(tower.GetPendingLaunchForNode(entries[1]));
        Assert.Equal(start.Snapshot.RunLog.Count, tower.EnterNode(entries[0]).Snapshot.RunLog.Count);
        var win = tower.RecordDuelResult(entries[0], true, 7000, 2);
        Assert.True(win.Success);
        Assert.Equal(before.WalletCoins + 105, win.Snapshot.WalletCoins);
        Assert.False(tower.RecordDuelResult(entries[0], true, 7000, 2).Success);
        Assert.Equal(win.Snapshot.WalletCoins, tower.GetSnapshot().WalletCoins);
        Assert.True(tower.AbandonActiveRun().Success);
        Assert.False(tower.AbandonActiveRun().Success);
    }

    [Fact]
    public void ScriptedRestPreviewMatchesActualGainAndHpCap()
    {
        var tower = Open();
        var (ok, error) = tower.RulesEngine.ExecuteSource("""
            export function calc_dungeon_rest_heal(max_lp: int) { return 810 }
            """, "rest.ers");
        Assert.True(ok, error);
        foreach (var (lp, expected) in new[] { (5000, 810), (7900, 100), (8000, 0) })
        {
            var rest = Enter(tower, DungeonNodeKind.RestSite, lp);
            Assert.Equal(expected, rest.RestHealAmount);
            var paid = tower.ResolveRestHeal();
            Assert.True(paid.Success);
            Assert.Equal(lp + expected, paid.Snapshot.CurrentLp);
            Assert.False(tower.ResolveRestHeal().Success);
            Assert.Contains(paid.Snapshot.Nodes, n => n.IsReachable);
        }
    }

    [Fact]
    public void ScriptHandledMysteryDoesNotNeedOutcomeTextToSuppressFallbackReward()
    {
        var tower = Open();
        tower.ReloadFromContent(new EraGameContentSnapshot
        {
            DungeonMysteries = [new EraDungeonMysteryDef("spring", "泉水", "选择", "饮用", "离开")]
        });
        var (ok, error) = tower.RulesEngine.ExecuteSource("""
            export function on_dungeon_mystery_choice(id: string, title: string, choice: string) {
                Dungeon.grant_dp(17, 0, "R", title)
                return true
            }
            """, "spring.ers");
        Assert.True(ok, error);
        var pending = Enter(tower, DungeonNodeKind.MysteryEvent);
        Assert.False(tower.ResolveMysteryChoice("option_c").Success);
        Assert.False(tower.ResolveMysteryChoice("missing").Success);
        Assert.Equal(pending.WalletCoins, tower.GetSnapshot().WalletCoins);
        var result = tower.ResolveMysteryChoice("option_a");
        Assert.True(result.Success);
        Assert.Equal(pending.WalletCoins + 17, result.Snapshot.WalletCoins);
        Assert.Equal(17, result.Snapshot.EarnedDp);
        Assert.False(tower.ResolveMysteryChoice("option_a").Success);
    }

    [Theory]
    [InlineData("option_a")]
    [InlineData("option_b")]
    [InlineData("option_c")]
    public void MysteryTranslationsDoNotChangeOptionsOrPredictedRewards(string choice)
    {
        var tower = Open();
        tower.ReloadFromContent(new EraGameContentSnapshot
        {
            DungeonMysteries = [new EraDungeonMysteryDef("mys_vending_shrine", "泉水", "选择", "取卡", "饮用", "拆解")],
            Texts = new Dictionary<string, string>
            {
                ["dungeon.mystery.mys_vending_shrine.title"] = "Spring",
                ["dungeon.mystery.mys_vending_shrine.option_b"] = "Drink",
                ["dungeon.outcome.shrine_card"] = "Lost {loss}, earned {dp}",
                ["dungeon.outcome.shrine_heal"] = "Gained {gain}, now {lp}/{max}",
                ["dungeon.outcome.shrine_salvage"] = "Earned {dp}"
            }
        });
        var pending = Enter(tower, DungeonNodeKind.MysteryEvent, choice == "option_a" ? 600 : 7900);
        Assert.Equal("Spring", pending.PendingMystery!.Title);
        Assert.Equal("Drink", pending.PendingMystery.OptionBLabel);
        var result = tower.ResolveMysteryChoice(choice);
        Assert.True(result.Success);
        Assert.Equal(choice switch
        {
            "option_a" => "Lost 100, earned 260",
            "option_b" => "Gained 100, now 8000/8000",
            _ => "Earned 110"
        }, result.Message);
        Assert.Equal(pending.WalletCoins + result.Snapshot.EarnedDp, result.Snapshot.WalletCoins);
    }

    [Theory]
    [InlineData(DungeonNodeKind.Treasure)]
    [InlineData(DungeonNodeKind.MysteryEvent)]
    public void RemovingPendingModContentDoesNotStrandRunOrIssueUnrelatedRewards(DungeonNodeKind kind)
    {
        var tower = Open();
        var pending = Enter(tower, kind);
        Assert.NotEmpty(pending.PendingEventKind);
        var saved = tower.ExportSaveDataCopy();
        tower.ReloadFromContent(new EraGameContentSnapshot());
        Assert.Empty(tower.GetSnapshot().PendingEventKind);
        Assert.Contains(tower.GetSnapshot().Nodes, n => n.IsReachable);
        tower.ImportSaveData(saved);
        var next = tower.GetSnapshot();
        Assert.Empty(next.PendingEventKind);
        Assert.Contains(next.Nodes, n => n.IsReachable);
        Assert.Equal(pending.WalletCoins, next.WalletCoins);
        Assert.Empty(Open().GetSnapshot().PendingEventKind);
        Assert.Empty(Enter(tower, kind).PendingEventKind);
    }

    [Fact]
    public void MerchantUsesEraScriptPriceAndSavesSoldOffersWithoutChargingTwice()
    {
        var tower = Open();
        var (ok, error) = tower.RulesEngine.ExecuteSource("""
            export function dungeon_merchant_cards() { return 2 }
            export function calc_dungeon_card_price(extra: bool, attack: int, level: int, sale: bool, roll: int) {
                return sale ? 7 : 11
            }
            """, "merchant.ers");
        Assert.True(ok, error);
        var market = Enter(tower, DungeonNodeKind.Merchant);
        var offers = market.PendingMerchantCards!;
        Assert.Equal(2, offers.Select(c => c.CardCode).Distinct().Count());
        var sale = Assert.Single(offers, c => c.IsOnSale);
        Assert.Equal(7, sale.PriceDp);
        Assert.Equal(11, Assert.Single(offers, c => !c.IsOnSale).PriceDp);
        Assert.True(tower.ResolveMerchantBuyCard(sale.OfferIndex).Success);
        tower = Open();
        Assert.False(tower.ResolveMerchantBuyCard(sale.OfferIndex).Success);
        Assert.Equal(market.WalletCoins - 7, tower.GetSnapshot().WalletCoins);
        Assert.True(tower.ResolveMerchantLeave().Success);
        Assert.Contains(tower.GetSnapshot().Nodes, n => n.IsReachable);
    }

    public void Dispose() => _root.Delete(true);
}
