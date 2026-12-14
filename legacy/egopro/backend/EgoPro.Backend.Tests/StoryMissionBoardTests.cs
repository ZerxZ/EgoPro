using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class StoryMissionBoardTests
{
    [Fact]
    public void MissionBoardUsesCurrentCharacterAndReloadedCategoriesWithoutDoublePayment()
    {
        var scratch = Directory.CreateTempSubdirectory("egopro-mission-board-");
        try
        {
            var ws = EgoProWorkspaceLocator.CreateExternalProjectScaffold(scratch.FullName);
            var path = Path.Combine(ws.DataRoot, "board.erc");
            File.WriteAllText(path, """
                mission("read_board")
                    set_category("research")
                    set_title("Catalog")
                    set_target(1)
                    set_initial_progress(1)
                    set_reward_dp(23)
                mission("second_board")
                    set_category("field")
                    set_title("Field")
                    set_target(2)
                    set_reward_dp(37)
                ui_text("rpg.missions.category.research")
                    set_text("Research")
                ui_text("rpg.missions.category_label")
                    set_text("{title} {remaining}")
                """);
            using var svc = new DuelBackendService(workspace: ws, allowAutoDetectExternal: false);
            svc.SetHotReloadEnabled(false);
            Assert.False(svc.ClaimStoryMissions(svc.WorldSaves.ActiveCharacterId, "read_board", false).Success);
            var start = svc.WorldSaves.StartNewGame(new WorldNewGameOptions(CreateNewCharacter: true));
            Assert.True(start.Success);
            var before = svc.GetStoryMissions("research", recordVisit: true);
            Assert.Equal("research", before["category"]);
            var categories = Assert.IsType<Dictionary<string, object?>[]>(before["categories"]);
            Assert.Contains(categories, c => "Research 1".Equals(c["label"]));
            Assert.True((bool)Assert.Single(Assert.IsType<Dictionary<string, object?>[]>(before["entries"]))["ready"]!);
            string character = start.AppliedCharacterId;
            Assert.False(svc.ClaimStoryMissions("previous_player", "read_board", false).Success);
            Assert.False(svc.ClaimStoryMissions(character, "second_board", false).Success);
            Assert.Equal(23, svc.ClaimStoryMissions(character, "read_board", false).TotalCoinsGained);
            Assert.False(svc.ClaimStoryMissions(character, "read_board", false).Success);
            Assert.Equal((int)before["coins"]! + 23, svc.RpgWorld.GetExplorationSnapshot().DpCoins);
            svc.LobbyProgression.RecordMissionProgress("second_board", 2);
            Assert.True(svc.ClaimStoryMissions(character, "", true).Success);
            Assert.False(svc.ClaimStoryMissions(character, "", true).Success);
            Assert.Equal(0, svc.GetStoryMissions("all")["ready"]);

            File.WriteAllText(path, File.ReadAllText(path).Replace("research", "replacement", StringComparison.Ordinal));
            var reload = svc.TriggerHotReloadNow();
            Assert.True(reload.Success, reload.ErrorMessage);
            Assert.Equal("all", svc.GetStoryMissions("research")["category"]);
            var after = svc.GetStoryMissions("replacement");
            Assert.True((bool)Assert.Single(Assert.IsType<Dictionary<string, object?>[]>(after["entries"]))["claimed"]!);
            Assert.True(svc.WorldSaves.StartNewGame(new WorldNewGameOptions(CreateNewCharacter: true)).Success);
            Assert.False(svc.ClaimStoryMissions(character, "read_board", false).Success);
            Assert.True(svc.ClaimStoryMissions(svc.WorldSaves.ActiveCharacterId, "read_board", false).Success);
        }
        finally { scratch.Delete(recursive: true); }
    }
}
