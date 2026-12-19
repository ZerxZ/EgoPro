using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class BuildingTests : StarCityCase
{
    private Campaign Begin()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        world.Create("店主", EraGender.Female, LivePack.Decks[0].Id);
        return world;
    }

    [Fact]
    public void SameNumberLeasesKeepSeparateDoorsIncomeAndAgreementsAfterReload()
    {
        var world = Begin();
        var owner = world.Current!;
        void Refuse(string action, string id, int suite, int target = 0, int building = 0)
        {
            string path = Path.Combine(ProfileRoot, $"{owner.Id:N}.json");
            var before = File.ReadAllBytes(path);
            Assert.Throws<CampaignException>(() => world.ChangeLease(action, id, suite, target, building));
            Assert.Equal(before, File.ReadAllBytes(path));
        }

        Refuse("housing_annex", "", 0, 1200, 1);
        world.MoveTo("apartment");
        Refuse("housing_invite", "shiori", 201);
        world.ChangeLease("housing_default", "", 0, 27);
        world.ChangeLease("housing_invite", "shiori", 202);
        world.ChangeLease("housing_rate", "shiori", 202, 32);
        var original = Assert.Single(world.Current!.Tenancy.Leases);
        Assert.Equal(27, original.Rent);
        Assert.Contains(world.Neighborhood!.Visitors, v => v.Id == "shiori" && v.Place == "apartment");
        Refuse("housing_annex", "", 0, 1, 1);
        Refuse("housing_annex", "", 0, 1200, 2);
        world.ChangeLease("housing_annex", "", 0, 1200, 1);
        Assert.Equal(owner.Dp - 1200, world.Current!.Dp);
        Assert.Equal(8, world.Current.Tenancy.Vacancies.Length);
        Assert.Equal(1, world.Resume(owner.Id).Clock.Building);
        Assert.DoesNotContain(world.Neighborhood!.Visitors, v => v.Id == "shiori");
        Refuse("housing_expand", "", 0, 3);
        Refuse("housing_invite", "shiori", 202);
        Refuse("housing_annex", "", 0, 1200, 1);
        Refuse("housing_enter", "", 0, 0, 2);
        world.ChangeLease("housing_renovate", "wood", 202);
        world.ChangeLease("housing_default", "", 0, 0);
        world.ChangeLease("housing_invite", "hayate", 202);
        Assert.True(world.Current!.Tenancy.Leases.Single(l => l.Building == 1).IsFree);
        Assert.Empty(ApartmentRent.StyleOf(world.Current.Tenancy, 202));
        Assert.Equal("wood", ApartmentRent.StyleOf(world.Current.Tenancy, 202, 1));
        world.NextDay();
        var morning = world.Resume(owner.Id);
        Assert.Equal(0, morning.Clock.Building);
        Assert.Equal([0, 1], morning.Tenancy.Yesterday.Select(r => r.Building));
        Assert.All(morning.Tenancy.Yesterday, r => Assert.Equal(202, r.Suite));
        Assert.Equal(27, morning.Tenancy.Collected);
        Assert.Equal(0, ShopStatement.Read(morning, true)!.Other);

        world.MoveTo("apartment");
        Refuse("housing_relocate", "shiori", 202, 202, 1);
        Refuse("housing_relocate", "shiori", 202, 203, 0);
        world.ChangeLease("housing_enter", "", 0, 0, 1);
        world.ChangeLease("housing_move", "hayate", 202, 201);
        world.ChangeLease("housing_enter", "", 0);
        world.ChangeLease("housing_relocate", "shiori", 202, 202, 1);
        var moved = world.Resume(owner.Id);
        Assert.Equal(original with { Building = 1 }, moved.Tenancy.Leases.Single(l => l.Tenant == "shiori"));
        Assert.Equal(1, moved.Clock.Building);
        var shiori = LivePack.Activities.Single(a => a.Id == "shiori");
        Assert.Equal(moved.Clock, world.Locate(shiori));
        Assert.True(world.OnSite(shiori));
        Assert.Contains(world.Neighborhood!.Visitors, v => v.Id == "shiori" && v.Place == "apartment");
        Assert.Equal(0, Assert.Single(moved.Tenancy.Vacancies, row => row.Suite == 202).Building);
        Assert.Equal(0, moved.Tenancy.Yesterday.Single(r => r.Tenant == "shiori").Building);
        Refuse("housing_relocate", "hayate", 201, 201, 0);
        world.MoveTo("shop");
        Assert.Equal(moved.Clock, world.Locate(shiori));
        Assert.False(world.OnSite(shiori));
        Assert.Equal(0, world.Resume(owner.Id).Clock.Building);
        world.NextDay();
        Assert.All(world.Resume(owner.Id).Tenancy.Yesterday, r => Assert.Equal(1, r.Building));
    }

    [Fact]
    public void VenueCashSettlesWithTheFinalNightOfPaidAndFreeResidentsOnlyOnce()
    {
        var world = Begin();
        var owner = world.Current!;
        Assert.Equal(5, LivePack.Venues.Length);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_venue", "venue_cafe", 0, 280));
        world.MoveTo("shop");
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_venue", "venue_cafe", 0, 1));
        world.ChangeLease("housing_venue", "venue_cafe", 0, 280);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_venue", "venue_cafe", 0, 280));
        Assert.Equal(owner.Dp - 280, world.Resume(owner.Id).Dp);
        Assert.Equal(0, ShopStatement.Read(world.Current!, false)!.Other);
        world.NextDay();
        Assert.Equal(18, ShopStatement.Read(world.Current!, true)!.Venues);
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "shiori", 202);
        world.ChangeLease("housing_annex", "", 0, 1200, 1);
        world.ChangeLease("housing_invite_free", "hayate", 201);
        world.ChangeLease("housing_venue", "venue_market", 0, 650);
        Assert.Equal(18, ShopStatement.Read(world.Current!, true)!.Venues);
        for (int day = 0; day < 8; day++)
        {
            var next = world.NextDay();
            Assert.Equal(next.Dp, world.Resume(owner.Id).Dp);
            var statement = ShopStatement.Read(next, true)!;
            Assert.Equal(day < 7 ? 48 : 42, statement.Venues);
            Assert.Equal(day < 7 ? 15 : 0, statement.Rent);
            Assert.Equal(0, statement.Other);
            Assert.Equal(0, ShopStatement.Read(next, false)!.Venues);
        }
        var state = world.Current!;
        var book = state.Tenancy;
        var rent = new ApartmentRent(LivePack);
        Assert.False(rent.Valid(state with { Tenancy = book with { Venues = [book.Venues[0] with { Yesterday = 888 }] } }));
        Assert.False(rent.Valid(state with { Tenancy = book with { Annexes = [new(state.Day + 1)] } }));
        Assert.False(rent.Valid(state with { Tenancy = book with { Yesterday = [book.Yesterday[0] with { Building = 0 }] } }));
    }
}
