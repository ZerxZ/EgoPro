using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class WorldCommissionTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-commission-");
    private readonly PlayerCardShopService _shop;
    private EraRpgWorldService _world;

    public WorldCommissionTests()
    {
        _shop = new(Path.Combine(_root.FullName, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 11);
        _world = LoadWorld();
    }

    private EraRpgWorldService LoadWorld() => new(Path.Combine(_root.FullName, "world.json"), _shop,
        new EgoDuelStorytellerService(_shop, seed: 11), static () => new EraPlayerProfile("River", EraGender.Genderless), seed: 11);

    private Dictionary<string, object?> Row(string id) =>
        ((Dictionary<string, object?>[])_world.GetCommissionView()["entries"]!).Single(r => r["id"]!.Equals(id));

    private bool Act(string action, string id) => _world.ManageCommission(action, id).Success;

    [Fact]
    public void ScrimTracksOnlyTheContactAndOnlyAfterChatThenPaysExactlyOnceAcrossSaves()
    {
        const string id = "dispatch_scrim";
        string npc = (string)Row(id)["npc"]!;
        string other = _world.GetExplorationSnapshot().PresentNpcs.First(n => n.Id != npc).Id;
        Assert.False(Act("claim", id));
        Assert.True(Act("accept", id));
        Assert.False(Act("accept", id));
        Assert.True(_world.RecordDuelOutcomeTyped(true, false, 2, npc).Success);
        Assert.True((bool)_world.ExecuteAction("talk", other)["success"]!);
        Assert.Equal(0, Row(id)["step"]);
        Assert.True(Act("focus", id));
        Assert.True(_world.ExecuteCommandByCode(100).Success);
        _world = LoadWorld();
        Assert.Equal(1, Row(id)["step"]);
        Assert.False(Act("claim", id));
        Assert.True(_world.RecordDuelOutcomeTyped(true, false, 3, other).Success);
        Assert.True(_world.RecordDuelOutcomeTyped(false, false, 0, npc).Success);
        Assert.Equal("active", Row(id)["status"]);
        Assert.True(_world.RecordDuelOutcomeTyped(false, true, 6, npc).Success);
        Assert.Equal("ready", Row(id)["status"]);
        Assert.False(Act("abandon", id));
        int before = _shop.GetEconomySummary().Coins;
        int payout = (int)Row(id)["reward"]!;
        Assert.True(payout > 0);
        Assert.True(Act("claim", id));
        _world = LoadWorld();
        Assert.Equal("claimed", Row(id)["status"]);
        Assert.False(Act("claim", id));
        Assert.False(Act("abandon", id));
        Assert.False(Act("accept", id));
        Assert.Equal(before + payout, _shop.GetEconomySummary().Coins);
        ((IEraWorldScriptHost)_world).AdvanceNextMorning(1, 50, 0);
        Assert.Equal("open", Row(id)["status"]);
        Assert.True(Act("accept", id));
        Assert.Equal(0, Row(id)["step"]);
    }

    [Fact]
    public void GroupChatOnlyCountsSelectedMembersAndUnclaimedProgressSurvivesMidnight()
    {
        const string id = "dispatch_intro";
        var group = _world.GetExplorationSnapshot().PresentNpcs.Select(n => n.Id).Take(3).ToArray();
        Assert.Equal(3, group.Length);
        Assert.True(_world.SelectTargetNpcTyped(group[2]).Success);
        Assert.True(Act("accept", id));
        Assert.Equal(group[2], Row(id)["npc"]);
        Assert.True(_world.SetInteractionGroup(group[..2]).Success);
        Assert.True(_world.ExecuteCommandByCode(100).Success);
        Assert.Equal(0, Row(id)["step"]);
        Assert.True(_world.SetInteractionGroup(group).Success);
        Assert.True(_world.ExecuteCommandByCode(100).Success);
        Assert.Equal("ready", Row(id)["status"]);
        ((IEraWorldScriptHost)_world).AdvanceNextMorning(1, 50, 0);
        Assert.Equal("ready", Row(id)["status"]);
        Assert.True(Act("claim", id));
        Assert.False(Act("accept", id));
    }

    [Fact]
    public void BlockedTalkAndDisabledOffersNeverCountAndReenableRestoresProgress()
    {
        const string id = "dispatch_scrim";
        Assert.True(Act("accept", id));
        string npc = (string)Row(id)["npc"]!;
        var state = _world.ExportSaveDataCopy();
        state.Spirit = 0;
        _world.ImportSaveData(state);
        Assert.False(_world.ExecuteCommandByCode(100).Success);
        Assert.Equal(0, Row(id)["step"]);
        state.Spirit = state.MaxSpirit;
        _world.ImportSaveData(state);
        Assert.True(_world.ExecuteCommandByCode(100).Success);
        Assert.Equal(1, Row(id)["step"]);
        File.WriteAllText(Path.Combine(_root.FullName, "hidden.erc"), """
            ui_entry("dispatch_scrim")
                set_hidden(true)
            """);
        var hidden = EraGameContentRegistry.LoadFromDirectories([EraGameContentRegistry.ProbeDefaultDataDirectory()!, _root.FullName]);
        _world.ReloadOpenWorldFromContent(hidden);
        Assert.False(Act("focus", id));
        Assert.True(_world.RecordDuelOutcomeTyped(true, false, 4, npc).Success);
        _world.ReloadOpenWorldFromContent(EraGameContentRegistry.GetOrLoadDefault());
        Assert.Equal(1, Row(id)["step"]);
        Assert.False(Act("claim", id));
    }

    [Fact]
    public void ReviewAllowsRetryAndReturnsToMovingNpcWithoutTeleportingOrChangingTheRoster()
    {
        const string id = "dispatch_review";
        Assert.False(Act("accept", "not_found"));
        Assert.True(Act("accept", id));
        string npc = (string)Row(id)["npc"]!;
        Assert.True(_world.RecordDuelOutcomeTyped(false, false, 3, npc).Success);
        Assert.Equal(1, Row(id)["step"]);
        Assert.True(Act("abandon", id));
        Assert.Equal(0, Row(id)["step"]);
        Assert.True(Act("accept", id));
        var data = _world.ExportSaveDataCopy();
        string destination = _world.Rooms.First(x => x.Id != data.CurrentRoomId && x.GridX >= 0).Id;
        data.Npcs.Single(n => n.Id == npc).CurrentRoomId = destination;
        _world.ImportSaveData(data);
        Assert.Equal(false, Row(id)["here"]);
        Assert.True(Act("focus", id));
        var moved = _world.ExportSaveDataCopy();
        Assert.Equal(npc, moved.SelectedTargetNpcId);
        Assert.Equal(destination, moved.CurrentRoomId);
        Assert.True(moved.MinuteOfDay > data.MinuteOfDay);
        Assert.True(_world.RecordDuelOutcomeTyped(false, false, 3, npc).Success);
        Assert.True(_world.ExecuteCommandByCode(100).Success);
        Assert.True(Act("claim", id));
    }

    [Fact]
    public void ReloadOverridesTitleAndNewOffersButPreservesAcceptedPlanAndRejectsBrokenQuotes()
    {
        const string id = "dispatch_scrim";
        Assert.True(Act("accept", id));
        int lockedReward = (int)Row(id)["reward"]!;
        string data = EraGameContentRegistry.ProbeDefaultDataDirectory()!;
        File.WriteAllText(Path.Combine(_root.FullName, "offer.erc"), """
            ui_entry("dispatch_scrim")
                set_label("Tournament")
                set_action("duel")
            ui_entry("bad_offer")
                set_kind("commission")
                set_action("invalid")
            """);
        var modified = EraGameContentRegistry.LoadFromDirectories([data, _root.FullName]);
        _world.ReloadOpenWorldFromContent(modified.WithLocalization(new ExternalLocalizationManager("en-US")));
        string rule = Path.Combine(_root.FullName, "quote.ers");
        File.WriteAllText(rule, "export function world_commission_dp(id: string) { return 1000001 }");
        _world.AttachWorldScripts([rule]);
        Assert.False(Act("accept", "bad_offer"));
        Assert.Equal("Tournament", Row(id)["title"]);
        Assert.Equal(2, Row(id)["total"]);
        Assert.Equal(lockedReward, Row(id)["reward"]);
        Assert.True(Act("abandon", id));
        Assert.Equal(1, Row(id)["total"]);
        Assert.False(Act("accept", id));
        File.WriteAllText(rule, "export function world_commission_dp(id: string) { return 75 }");
        _world.AttachWorldScripts([rule]);
        Assert.True(Act("accept", id));
        Assert.Equal(75, Row(id)["reward"]);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
