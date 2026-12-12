using System.Text.Json.Nodes;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class WorldProgressionTests : IAsyncLifetime
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-world-progress-");
    private readonly EgoProWorkspaceLocator _workspace;
    private DuelBackendService _backend;
    private WorldSaveSlotService Saves => _backend.WorldSaves;
    private LobbyProgressionService Progress => _backend.LobbyProgression;
    private PlayerCardShopSaveData Shop => _backend.CardShop.ExportSaveDataCopy();

    public WorldProgressionTests()
    {
        _workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(_root.FullName);
        _backend = Open();
    }

    private DuelBackendService Open() => new(workspace: _workspace, allowAutoDetectExternal: false);

    private string Create(string name)
    {
        var result = Saves.StartNewGame(new WorldNewGameOptions(PlayerName: name, CreateNewCharacter: true));
        Assert.True(result.Success, result.Message);
        Assert.True(Progress.HasActiveSave);
        return result.AppliedCharacterId;
    }

    private LobbyMissionView Mission(string id) => Assert.Single(Progress.GetMissions(), m => m.Id == id);
    private bool Completed(string id) =>
        Assert.Single(Progress.GetSoloGates(false).SelectMany(g => g.Nodes), n => n.Id == id).Completed;

    [Fact]
    public async Task GrantsAndClaimFlagsAreSavedTogetherAndStayWithTheSelectedCharacterAndSlot()
    {
        Assert.False(Progress.HasActiveSave);
        Progress.RecordMissionProgress("play_duel");
        Assert.Equal(0, Mission("play_duel").Current);
        Assert.False(Progress.ClaimAllMissions().Success);
        Assert.Null(Progress.RecordSoloNodeLaunched("sl_prac_1"));
        string a = Create("甲");
        var before = Shop;
        var claim = Progress.ClaimMission("visit_mission");
        Assert.True(claim.Success);
        Assert.False(Progress.ClaimMission("visit_mission").Success);
        var practice = Progress.RecordSoloNodeLaunched("sl_prac_1");
        Assert.NotNull(practice);
        Assert.True(practice.Success);
        Assert.Null(Progress.NotifyDuelFinished(true, false, true));
        Assert.Equal(1, Mission("solo_practice").Current);
        var after = Shop;
        Assert.Equal(before.Coins + claim.TotalCoinsGained + practice.TotalCoinsGained, after.Coins);
        Assert.True(after.PacksOpened > before.PacksOpened);

        string b = Create("乙");
        Assert.Equal(before.Coins, Shop.Coins);
        Assert.Equal(before.PacksOpened, Shop.PacksOpened);
        Assert.False(Mission("visit_mission").Claimed);
        Assert.False(Completed("sl_prac_1"));
        Assert.Empty(Progress.LastPlayedSoloGateId);
        Assert.Empty(Progress.ConsumePendingRewardToasts());
        Assert.True(Saves.LoadManualSlot(a, 1).Success);
        Assert.False(Mission("visit_mission").Claimed);
        Assert.Equal(before.Coins, Shop.Coins);

        await _backend.DisposeAsync();
        _backend = Open();
        Assert.False(Progress.HasActiveSave);
        Assert.False(Progress.ClaimMission("visit_mission").Success);
        Assert.True(Saves.LoadAutoSlot(a, WorldSaveSlotService.LatestAutoSlotId).Success);
        Assert.True(Mission("visit_mission").Claimed);
        Assert.True(Completed("sl_prac_1"));
        Assert.Equal("gate_starlight_intro", Progress.LastPlayedSoloGateId);
        Assert.Null(Progress.RecordSoloNodeLaunched("sl_prac_1"));
        Assert.False(Progress.ClaimMission("visit_mission").Success);
        Assert.Equal(after.Coins, Shop.Coins);
        Assert.Equal(after.PacksOpened, Shop.PacksOpened);
        Assert.True(Saves.LoadManualSlot(b, 1).Success);
        Assert.False(Mission("visit_mission").Claimed);
        Assert.Equal(before.Coins, Shop.Coins);
        Assert.False(File.Exists(Path.Combine(_workspace.SavesRoot, "lobby_progression.json")));
    }

    [Fact]
    public void CancelReloadAndSwitchDiscardPendingDuelsButCompletedNodePersists()
    {
        string a = Create("甲");
        const string node = "sl_duel_2";
        Progress.RecordSoloNodeLaunched(node);
        Progress.CancelPendingSoloNode();
        Assert.Null(Progress.NotifyDuelFinished(true, false, false));
        Progress.RecordSoloNodeLaunched(node);
        Assert.True(Saves.SaveManualSlot(2, false).Success);
        Assert.True(Saves.LoadManualSlot(a, 2).Success);
        Assert.Null(Progress.NotifyDuelFinished(true, false, false));
        Progress.RecordSoloNodeLaunched(node);
        string b = Create("乙");
        Assert.Equal(0, Mission("play_duel").Current);
        Assert.Null(Progress.NotifyDuelFinished(true, false, false));
        Assert.False(Completed(node));
        Assert.True(Saves.LoadManualSlot(a, 2).Success);
        Assert.Equal(1, Mission("play_duel").Current);
        Assert.False(Completed(node));
        Progress.RecordSoloNodeLaunched(node);
        Assert.True(Progress.NotifyDuelFinished(true, false, false)?.Success);
        Assert.True(Progress.ClaimAllMissions().Success);
        var after = Shop;
        Assert.True(Saves.LoadAutoSlot(a, WorldSaveSlotService.LatestAutoSlotId).Success);
        Assert.True(Completed(node));
        Assert.True(Mission("clear_solo_duel").Claimed);
        Assert.False(Progress.ClaimAllMissions().Success);
        Assert.Equal(after.Coins, Shop.Coins);
        Assert.Equal(after.PacksOpened, Shop.PacksOpened);
        Assert.True(Saves.DeleteCharacterProfile(a).Success);
        Assert.False(Progress.HasActiveSave);
        Assert.False(Progress.ClaimAllMissions().Success);
        Assert.True(Saves.LoadManualSlot(b, 1).Success);
        Assert.False(Mission("clear_solo_duel").Claimed);
    }

    [Fact]
    public async Task LegacyGlobalFileBelongsOnlyToFirstExplicitlyLoadedOldCharacterAndNeverReplaysGrants()
    {
        string a = Create("甲");
        string b = Create("乙");
        var baseline = Shop;
        await _backend.DisposeAsync();
        foreach (var id in new[] { a, b })
        {
            string path = Path.Combine(_workspace.SavesRoot, "characters", id, "manual", "slot_0001.json");
            var bundle = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.True(bundle.Remove("progressionState"));
            bundle["schemaVersion"] = 2;
            File.WriteAllText(path, bundle.ToJsonString());
        }
        string legacy = Path.Combine(_workspace.SavesRoot, "lobby_progression.json");
        const string state = """
            {"claimedMissionIds":["VISIT_MISSION"],"completedSoloNodeIds":["sl_prac_1"],
             "missionProgress":{"PLAY_DUEL":4},"pendingActiveSoloNodeId":"sl_duel_2","pendingRewardToasts":["old"]}
            """;
        File.WriteAllText(legacy, state);
        _backend = Open();
        Assert.NotNull(Saves.GetCurrentSlot());
        Assert.False(Progress.HasActiveSave);
        Assert.False(File.Exists(Path.Combine(_workspace.SavesRoot, "lobby_progression.owner")));
        Create("丙");
        Assert.False(Mission("visit_mission").Claimed);
        Assert.True(Saves.LoadManualSlot(a, 1).Success);
        Assert.True(Mission("visit_mission").Claimed);
        Assert.True(Completed("sl_prac_1"));
        Assert.Equal(4, Mission("play_duel").Current);
        Assert.Empty(Progress.ConsumePendingRewardToasts());
        Assert.Null(Progress.NotifyDuelFinished(true, false, false));
        Assert.False(Progress.ClaimMission("visit_mission").Success);
        Assert.Equal(baseline.PacksOpened, Shop.PacksOpened);
        Assert.Equal(baseline.Coins, Shop.Coins);
        Assert.True(Saves.SaveManualSlot(2, false).Success);
        await _backend.DisposeAsync();
        _backend = Open();
        Assert.True(Saves.LoadManualSlot(b, 1).Success);
        Assert.False(Mission("visit_mission").Claimed);
        Assert.False(Completed("sl_prac_1"));
        Assert.Equal(0, Mission("play_duel").Current);
        Assert.True(Saves.LoadManualSlot(a, 1).Success);
        Assert.True(Mission("visit_mission").Claimed);
        Assert.Equal(state, File.ReadAllText(legacy));
        File.Delete(legacy);
        Assert.True(Saves.LoadManualSlot(a, 2).Success);
        Assert.True(Mission("visit_mission").Claimed);
        Assert.Equal(5, Mission("play_duel").Current);
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync()
    {
        await _backend.DisposeAsync();
        _root.Delete(recursive: true);
    }
}
