using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ApartmentRentTests : StarCityCase
{
    private readonly ApartmentRent _rent = new(Pack with
    {
        Apartments = [new(202, 15, 3), new(203, 30, 2), new(204, 20, 7)]
    });

    private static Duelist Owner() => new(Guid.NewGuid(), "店主", EraGender.Genderless, "astral_mecha",
        new Dictionary<string, string> { ["shiori"] = "lyra_magica", ["hayate"] = "chrono_dragon" }, 1, 600, []);

    private Duelist Morning(Duelist player) => _rent.CloseNight(player) with { Day = player.Day + 1 };

    [Fact]
    public void TransferKeepsTermsAndOnlyTheCurrentRoomCanBeClosed()
    {
        var first = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "shiori", 203));
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "hayate", 202));
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "hayate", 201));
        var both = Morning(_rent.Change(first, "housing_invite", "hayate", 203));
        Assert.Throws<CampaignException>(() => _rent.Change(both, "housing_move", "shiori", 202, 203));
        Assert.Throws<CampaignException>(() => _rent.Change(both, "housing_end", "hayate", 202));
        var single = _rent.Change(both, "housing_end", "hayate", 203);
        var moved = _rent.Change(single, "housing_move", "shiori", 202, 203);
        Assert.Throws<CampaignException>(() => _rent.Change(moved, "housing_end", "shiori", 202));
        Assert.Equal(new ApartmentLease("shiori", 1, 203, 15, 4), Assert.Single(moved.Tenancy.Leases));
        Assert.Equal(new ApartmentVacancy(202, 2), Assert.Single(moved.Tenancy.Vacancies));
        var next = Morning(moved);
        Assert.Equal(new RentReceipt(203, "shiori", 15, false), Assert.Single(next.Tenancy.Yesterday));
        Assert.Equal((660, 60L), (next.Dp, next.Tenancy.Collected));
    }

    [Fact]
    public void LastNightPaysOnceAndOnlyTheLatestReceiptsAreKept()
    {
        var first = _rent.Change(Owner(), "housing_invite", "hayate", 203);
        var both = _rent.Change(first, "housing_invite", "shiori", 202);
        var third = Morning(Morning(both));
        Assert.Collection(third.Tenancy.Yesterday,
            row => Assert.Equal(new RentReceipt(202, "shiori", 15, false), row),
            row => Assert.Equal(new RentReceipt(203, "hayate", 30, true), row));
        Assert.Equal(new ApartmentVacancy(203, 3), Assert.Single(third.Tenancy.Vacancies));
        var fourth = Morning(third);
        Assert.Empty(fourth.Tenancy.Leases);
        Assert.True(Assert.Single(fourth.Tenancy.Yesterday).Expired);
        var fifth = Morning(fourth);
        Assert.Empty(fifth.Tenancy.Yesterday);
        Assert.Equal((705, 105L), (fifth.Dp, fifth.Tenancy.Collected));
        Assert.True(_rent.Valid(fifth));
    }

    [Fact]
    public void RenewalAddsOneCurrentTermWithoutRepricingOrResettingTheLease()
    {
        var first = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_renew", "shiori", 202));
        var moved = _rent.Change(Morning(first), "housing_move", "shiori", 202, 204);
        Assert.True(_rent.CanRenew(moved, Assert.Single(moved.Tenancy.Leases)));
        var renewed = _rent.Change(moved, "housing_renew", "shiori", 204);
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 11), Assert.Single(renewed.Tenancy.Leases));
        Assert.False(_rent.CanRenew(renewed, Assert.Single(renewed.Tenancy.Leases)));
        Assert.Equal(630, Morning(renewed).Dp);
    }

    [Fact]
    public void CorruptOccupancyAndReceiptsAreRejectedAndBalanceCannotOverflow()
    {
        var owner = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        var next = Morning(owner);
        var book = next.Tenancy;
        var lease = Assert.Single(book.Leases);
        bool Valid(ApartmentBook candidate) => _rent.Valid(next with { Tenancy = candidate });
        Assert.False(Valid(book with { Leases = [lease, lease with { Suite = 203, StartDay = 2 }] }));
        Assert.False(Valid(book with { Vacancies = [new(202, 1)] }));
        Assert.False(Valid(book with { Vacancies = [new(204, 3)] }));
        Assert.False(Valid(book with { Yesterday = [] }));
        Assert.False(Valid(book with { Collected = 14 }));
        Assert.False(Valid(book with { Leases = [lease with { Rent = 99 }] }));
        var error = Assert.Throws<CampaignException>(() => _rent.CloseNight(owner with { Dp = int.MaxValue }));
        Assert.Equal("error.limit", error.Key);
        Assert.Equal(0, owner.Tenancy.Collected);
    }
}
