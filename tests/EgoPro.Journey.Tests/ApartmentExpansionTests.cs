using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ApartmentExpansionTests : StarCityCase
{
    [Fact]
    public void ExpandingThirdFloorRequiresOfficeAndFundsPreservesLeasesAndWritesAtomically()
    {
        var game = StartDay(LivePack);
        int startDp = game.Current!.Dp;

        // 远程预览不能扩建；未扩建前 301 不可邀请或装修。
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_expand", "", 0, 3)).Key);
        Do(game, "district_move", "apartment");
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_invite", "shiori", 301)).Key);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_renovate", "wood", 301)).Key);

        // 先在 2F 签约一户，确认扩建 3F 不动已有租约。
        game.ChangeLease(game.Revision, "housing_invite", "shiori", 204);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_move", "shiori", 204, 301)).Key);

        // 余额不足时拒绝扩建，状态不变。
        var poor = new Campaign(Pack with { StartingDp = ApartmentUnit.ExpandFloorCost - 1 }, ProfileRoot);
        poor.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        poor.MoveTo("apartment");
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() =>
            poor.ChangeLease("housing_expand", "", 0, 3)).Key);
        Assert.Equal(0, poor.Current!.Tenancy.ExpandedFloors);
        Assert.Equal(ApartmentUnit.ExpandFloorCost - 1, poor.Current.Dp);

        // 写盘失败时不扣费也不解锁楼层，重试后只扣一次。
        long ticket = game.Revision;
        string lockPath = Path.Combine(ProfileRoot, $"{game.Current.Id:N}.json.lock");
        using (File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<IOException>(() => game.ChangeLease(ticket, "housing_expand", "", 0, 3));
        Assert.Equal(ticket, game.Revision);
        Assert.Equal(startDp, game.Current.Dp);
        Assert.Equal(0, game.Current.Tenancy.ExpandedFloors);

        game.ChangeLease(ticket, "housing_expand", "", 0, 3);
        Assert.Equal(startDp - ApartmentUnit.ExpandFloorCost, game.Current.Dp);
        Assert.Equal(1, game.Current.Tenancy.ExpandedFloors);
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 8), Assert.Single(game.Current.Tenancy.Leases));
        Assert.Equal(8, game.Current.Tenancy.Vacancies.Count(v => v.Suite is >= 301 and <= 308 && v.Since == 1));

        // 已达楼层上限后不能重复扩建。
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_expand", "", 0, 3)).Key);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_expand", "", 0, 4)).Key);

        // 读档后 3F 房源与空置起算日均保留。
        var resumed = new Prologue(LivePack, Cards, ProfileRoot);
        Do(resumed, "resume", game.Current.Id.ToString("N"));
        Assert.Equal(1, resumed.Current!.Tenancy.ExpandedFloors);
        Assert.Equal(startDp - ApartmentUnit.ExpandFloorCost, resumed.Current.Dp);
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 8), Assert.Single(resumed.Current.Tenancy.Leases));
    }

    [Fact]
    public void VacantSuiteRenovationRaisesFutureDefaultRentWithoutAlteringExistingLeases()
    {
        var game = StartDay(LivePack);
        int startDp = game.Current!.Dp;
        Do(game, "district_move", "apartment");
        game.ChangeLease(game.Revision, "housing_invite", "shiori", 204);
        game.ChangeLease(game.Revision, "housing_expand", "", 0, 3);

        // 已出租房间、201、未知风格和重复同款装修均应被拒绝。
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_renovate", "wood", 204)).Key);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_renovate", "wood", 201)).Key);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_renovate", "gold", 205)).Key);

        // 余额不足不能装修。
        var poor = new Campaign(Pack with { StartingDp = 179 }, ProfileRoot);
        poor.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        poor.MoveTo("apartment");
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() =>
            poor.ChangeLease("housing_renovate", "wood", 205)).Key);
        Assert.Empty(poor.Current!.Tenancy.Renovations);

        // 205 空房先装 wood (+5)，再升级为 glass (+10)；301 装 stars (+16)；302 装 wood (+5)。
        game.ChangeLease(game.Revision, "housing_renovate", "wood", 205);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_renovate", "wood", 205)).Key);
        game.ChangeLease(game.Revision, "housing_renovate", "glass", 205);
        game.ChangeLease(game.Revision, "housing_renovate", "stars", 301);
        game.ChangeLease(game.Revision, "housing_renovate", "wood", 302);

        int spent = ApartmentUnit.ExpandFloorCost + 180 + 360 + 600 + 180;
        Assert.Equal(startDp - spent, game.Current.Dp);
        // 既有 204 租约不受任何影响。
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 8), Assert.Single(game.Current.Tenancy.Leases));

        // 换房至已装修的 302 仍保留白栞原有的 15 DP 锁定租约。
        game.ChangeLease(game.Revision, "housing_move", "shiori", 204, 302);
        Assert.Equal(new ApartmentLease("shiori", 1, 302, 15, 8), Assert.Single(game.Current.Tenancy.Leases));

        // 新签约按基础租金 + 装修加成计价：205 为 15+10=25，301 为 20+16=36。
        game.ChangeLease(game.Revision, "housing_invite", "tushan_feiying", 205);
        game.ChangeLease(game.Revision, "housing_invite", "tushan_qingzhi", 301);
        Assert.Equal(25, game.Current.Tenancy.Leases.Single(l => l.Tenant == "tushan_feiying").Rent);
        Assert.Equal(36, game.Current.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi").Rent);

        // 过夜结算实收 15 + 25 + 36 = 76 DP，读档后装修与收入一致。
        Do(game, "rest");
        Do(game, "confirm");
        var resumed = new Prologue(LivePack, Cards, ProfileRoot);
        Do(resumed, "resume", game.Current.Id.ToString("N"));
        Assert.Equal(76, resumed.Current!.Tenancy.Collected);
        Assert.Equal(startDp - spent + 76, resumed.Current.Dp);
        var cash = ShopStatement.Read(resumed.Current, true)!;
        Assert.Equal(spent, cash.Improvements);
        Assert.Equal(0, cash.Other);
        Assert.Equal(76, cash.Rent);
        Assert.Equal("glass", ApartmentRent.StyleOf(resumed.Current.Tenancy, 205));
        Assert.Equal("stars", ApartmentRent.StyleOf(resumed.Current.Tenancy, 301));
        Assert.Equal("wood", ApartmentRent.StyleOf(resumed.Current.Tenancy, 302));

        // 整栋设为长期免租时，已装修空房默认邀请仍尊重免租；设为 25 DP 时叠加装修加成。
        Do(resumed, "district_move", "apartment");
        resumed.ChangeLease(resumed.Revision, "housing_default", "", 0, 0);
        resumed.ChangeLease(resumed.Revision, "housing_renovate", "wood", 206);
        resumed.ChangeLease(resumed.Revision, "housing_invite", "hayate", 206);
        Assert.True(resumed.Current!.Tenancy.Leases.Single(l => l.Tenant == "hayate").IsFree);
        resumed.ChangeLease(resumed.Revision, "housing_end", "hayate", 206);
        resumed.ChangeLease(resumed.Revision, "housing_default", "", 0, 25);
        resumed.ChangeLease(resumed.Revision, "housing_invite", "hayate", 206);
        Assert.Equal(30, resumed.Current.Tenancy.Leases.Single(l => l.Tenant == "hayate").Rent);
    }

    [Fact]
    public void AdultTushanSistersCanLeaseMeetAtHomeMoveAndSettleArrears()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("apartment");

        var applicants = world.Neighborhood!.Applicants;
        Assert.Contains(applicants, a => a.Id == "tushan_qingzhi" && a.Age == 26);
        Assert.Contains(applicants, a => a.Id == "tushan_feiying" && a.Age == 22);
        Assert.DoesNotContain(applicants, a => a.Id == "tushan_ruotao");
        Assert.DoesNotContain(applicants, a => a.Id == "harbor_collector");

        // 若桃与集卡客仍不可签约。
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite", "tushan_ruotao", 202));
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite", "harbor_collector", 202));

        // 扩建 3F，邀请绯樱住 301（高租以触发欠租对账），清芷免租住 302。
        world.ChangeLease("housing_expand", "", 0, 3);
        world.ChangeLease("housing_invite", "tushan_feiying", 301, 400);
        world.ChangeLease("housing_invite_free", "tushan_qingzhi", 302);

        // 周一 09:00 绯樱空闲直接在家；清芷在店里，下午 14:00 回家。
        Assert.Equal("apartment", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "tushan_feiying").Place);
        Assert.Equal("shop", Assert.Single(world.Neighborhood.Visitors, v => v.Id == "tushan_qingzhi").Place);
        Assert.Equal("error.not_here", Assert.Throws<CampaignException>(() =>
            world.ChangeLease("housing_resume", "tushan_qingzhi", 302, 20)).Key);

        world.WaitUntilNextPeriod();
        Assert.Equal("apartment", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "tushan_qingzhi").Place);
        world.ChangeLease("housing_resume", "tushan_qingzhi", 302, 20);
        Assert.Equal(20, world.Current!.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi").Rent);

        // 跨楼层换房保留租约。
        world.ChangeLease("housing_move", "tushan_qingzhi", 302, 207);
        Assert.Equal(207, world.Current.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi").Suite);

        // 过夜结算：绯樱初始钱包 330 DP，欠租 70 DP，次晨店外收入 +50 DP。
        var morning = world.NextDay();
        Assert.Equal(70, morning.Tenancy.Arrears["tushan_feiying"]);
        Assert.Equal(50, morning.Wallets["tushan_feiying"]);
        Assert.Equal(350, morning.Tenancy.Collected); // 330 + 20

        // 次晨 09:00 绯樱在家，先当面补交 50 DP，退租后免去余下 20 DP。
        world.MoveTo("apartment");
        world.ChangeLease("housing_collect", "tushan_feiying", 0, 50);
        Assert.Equal(20, world.Current!.Tenancy.Arrears["tushan_feiying"]);
        Assert.Equal(400, world.Current.Tenancy.Collected);
        world.ChangeLease("housing_end", "tushan_feiying", 301);
        world.ChangeLease("housing_waive", "tushan_feiying", 0, 20);
        Assert.Empty(world.Current.Tenancy.Arrears);
        var resumed = world.Resume(morning.Id);
        Assert.Equal(400, resumed.Tenancy.Collected);
        Assert.Empty(resumed.Tenancy.Arrears);
    }

    [Fact]
    public void CorruptExpansionAndRenovationSavesAreRejected()
    {
        var game = StartDay(LivePack);
        Do(game, "district_move", "apartment");
        var rent = new ApartmentRent(Pack);
        var player = game.Current!;
        var book = player.Tenancy;

        Assert.False(rent.Valid(player with { Tenancy = book with { ExpandedFloors = -1 } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { ExpandedFloors = 2 } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Leases = [new("shiori", 1, 301, 20, 8)] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Vacancies = [new(301, 1)] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Renovations = [new(301, "wood")] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Renovations = [new(201, "wood")] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Renovations = [new(204, "gold")] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Renovations = [new(204, "")] } }));
        Assert.False(rent.Valid(player with { Tenancy = book with { Renovations = [new(204, "wood"), new(204, "glass")] } }));

        // 篡改存档 JSON 中的楼层或装修同样被读档校验拒绝。
        string id = player.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["Profile"]!["Tenancy"]!["ExpandedFloors"] = 2;
        File.WriteAllText(path, json.ToJsonString());
        Reject(NewGame(), "profile", "resume", id);
    }
}
