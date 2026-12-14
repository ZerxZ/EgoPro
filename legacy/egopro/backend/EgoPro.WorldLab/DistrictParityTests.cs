using EgoPro.Backend;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.WorldLab;

public sealed class DistrictParityTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PublicPractice_AgreesWithCurrentWorld(bool staff, bool companion)
    {
        var temp = Directory.CreateTempSubdirectory("egopro-worldlab-");
        try
        {
            using var service = new DuelBackendService(allowAutoDetectExternal: false,
                workspace: EgoProWorkspaceLocator.CreateExternalProjectScaffold(temp.FullName));
            var host = service.RpgWorld;
            var rule = service.EraContent.NpcSchedules.Single(r => r.Id == "rivals.practice");
            var state = host.ExportSaveDataCopy();
            state.CurrentRoomId = "home_bedroom";
            state.Day = 5;
            state.MinuteOfDay = rule.Start - 1;
            var last = state.Npcs.Single(n => n.Id == rule.Members.Last());
            last.AssignedToShop = staff;
            last.IsFollowingPlayer = companion;
            host.ImportSaveData(state);
            var baseline = host.ExportSaveDataCopy();
            using var simulation = DistrictSimulation.From(baseline);
            var before = simulation.Rooms();
            bool arrived = simulation.TryAttend(rule, baseline.Day, baseline.OverworldSeed);
            Assert.Equal(!(staff || companion), arrived);
            ((IEraWorldScriptHost)host).AdvanceTime(1);
            var actual = host.ExportSaveDataCopy();
            Assert.Equal(arrived, actual.NpcCalendar.Visits[rule.Id].Status == NpcVisitStatus.Attending);
            if (!arrived) Assert.Equal(before, simulation.Rooms());
            foreach (var member in rule.Members)
            {
                Assert.Equal(before[member], baseline.Npcs.Single(n => n.Id == member).CurrentRoomId);
                if (arrived) Assert.Equal(actual.Npcs.Single(n => n.Id == member).CurrentRoomId, simulation.Rooms()[member]);
            }
        }
        finally { temp.Delete(true); }
    }

    [Fact]
    public void Apartments_RestoreByStableIdWithoutWritingToInput()
    {
        var save = new EraRpgSaveData();
        for (int tower = 0; tower < 4; tower++)
        {
            var house = new PlayerBuilding { Id = $"T{tower}" };
            save.Buildings.Add(house);
            for (int i = 1; i <= 250; i++)
            {
                string id = $"resident.{tower}.{i}";
                house.Residents[i] = id;
                save.Npcs.Add(new RpgNpcState { Id = id, CurrentRoomId = $"room.{i % 7}" });
            }
        }
        using var original = DistrictSimulation.From(save);
        save.Npcs.Reverse();
        save.Buildings.Reverse();
        using var restored = DistrictSimulation.From(save);
        Assert.Equal(1000, restored.Tenants().Count);
        Assert.Equal(original.Rooms(), restored.Rooms());
        Assert.Equal(original.Tenants(), restored.Tenants());
        save.Buildings[0].Residents[251] = save.Buildings[1].Residents[8];
        Assert.Throws<InvalidDataException>(() => DistrictSimulation.From(save));
        Assert.Equal(1000, restored.Rooms().Count);
    }
}
