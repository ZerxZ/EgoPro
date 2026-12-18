using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("street_challenge")]
public sealed partial class StreetChallengeConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Rival { get; set; } = "";
    public string Deck { get; set; } = "";
    public string ClueActivity { get; set; } = "";
    public int RewardDp { get; set; }
    public int PersonalRewardDp { get; set; }
}
