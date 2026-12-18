using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string ChallengePath = "data/challenges/sl_duel_1.erc";

    [Fact]
    public void ChallengeBindsToTheConfiguredRivalAndLoanWithoutChangingTheOpening()
    {
        var files = Sample();
        var original = PackReader.Load(files);
        Assert.Equal(new StreetChallenge("sl_duel_1", "shiori", "starlight_aria", 180) { ClueActivity = "shiori" }, original.Challenge);
        files[ChallengePath] = files[ChallengePath].Replace("shiori", "hayate")
            .Replace("starlight_aria", "vanguard_leon").Replace("set_reward_dp(180)", "set_reward_dp(90)");
        var changed = PackReader.Load(files);
        Assert.Equal(new StreetChallenge("sl_duel_1", "hayate", "vanguard_leon", 90) { PersonalRewardDp = 180, ClueActivity = "hayate" }, changed.Challenge);
        Assert.Equal(original.Decks.Select(d => d.Id), changed.Decks.Select(d => d.Id));
        Assert.Equal(original.Activities, changed.Activities);
    }

    [Theory]
    [InlineData("shiori", "unknown")]
    [InlineData("starlight_aria", "astral_mecha")]
    [InlineData("set_reward_dp(180)", "")]
    [InlineData("set_personal_reward_dp(180)", "")]
    [InlineData("set_personal_reward_dp(180)", "set_personal_reward_dp(0)")]
    [InlineData("180", "-1")]
    [InlineData("180", "4294967297")]
    public void BadChallengeReportsItsOrigin(string before, string after)
    {
        var files = Sample();
        files[ChallengePath] = files[ChallengePath].Replace(before, after);
        Assert.Contains(ChallengePath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void TwoChallengesCannotShareOnePracticeTable()
    {
        var files = Sample();
        const string other = "data/challenges/sl_duel_2.erc";
        files[other] = files[ChallengePath].Replace("sl_duel_1", "sl_duel_2");
        Assert.Contains(other, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
