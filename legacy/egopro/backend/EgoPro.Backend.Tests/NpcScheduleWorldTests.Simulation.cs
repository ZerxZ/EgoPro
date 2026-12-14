using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class NpcScheduleWorldTests
{
    [Theory]
    [InlineData(1, 481)]
    [InlineData(2, 485)]
    [InlineData(3, 495)]
    [InlineData(4, 510)]
    [InlineData(5, 540)]
    [InlineData(6, 540)]
    [InlineData(7, 720)]
    [InlineData(8, 1440)]
    [InlineData(9, long.MaxValue)]
    public void NineLevelsSkipOnlyOptionalDecisions(int level, long next)
    {
        var checkpoint = new NpcIdleCheckpoint();
        Assert.True(checkpoint.Due(level, 480, 720));
        Assert.Equal(next, checkpoint.NextAt);
        Assert.False(checkpoint.Due(level, next - 1, 720));
        if (level != 9) Assert.True(checkpoint.Due(level, next, 1080));
        checkpoint.NextAt = 0;
        Assert.True(checkpoint.Due(level, 600, 720));
        if (level == 6) Assert.Equal(720, checkpoint.NextAt);
    }

    [Fact]
    public void DistantIdleResidentDoesNotRerollOnLoadAndCanSwitchBackToUnconfiguredBehaviour()
    {
        SetClock(1, 500);
        var content = ApplyPatch("npc_simulation(\"rival_hayate\")\n    set_level(8)");
        Clock.AdvanceTime(1);
        var state = State;
        Assert.DoesNotContain("aria", state.NpcCalendar.Idle.Keys);
        var idle = state.NpcCalendar.Idle[Hayate];
        Assert.Equal(8, idle.Level);
        Assert.Equal(1440, idle.NextAt);
        var resident = state.Npcs.Single(n => n.Id == Hayate);
        resident.ThoughtTag = "保留旧决定";
        resident.Rest = 0;
        _world.ImportSaveData(state);
        _world = LoadWorld(content);
        Assert.Equal(idle.StayUntil, State.NpcCalendar.Idle[Hayate].StayUntil);
        Clock.AdvanceTime(100);
        Assert.Equal("保留旧决定", Resident(Hayate).ThoughtTag);
        ApplyPatch("npc_simulation(\"rival_hayate\")\n    set_enabled(false)");
        Assert.DoesNotContain(Hayate, State.NpcCalendar.Idle.Keys);
        Clock.AdvanceTime(1);
        Assert.NotEqual("保留旧决定", Resident(Hayate).ThoughtTag);
    }

    [Fact]
    public void DayAndEventOnlyPartnersNeverMissFourteenOClockWithOneStepOrSeveralAndReload()
    {
        SetClock(6, 12 * 60);
        var content = ApplyPatch("""
            npc_simulation("rival_hayate")
                set_level(8)
            npc_simulation("rival_shiori")
                set_level(9)
            """);
        const string weekly = "rivals.weekly";
        Clock.AdvanceTime(1);
        var before = State;
        Assert.Equal(8, before.NpcCalendar.Idle[Hayate].Level);
        Assert.Equal(9, before.NpcCalendar.Idle[Shiori].Level);
        Clock.AdvanceTime(6 * 60 - 1);
        Assert.Equal(1, State.NpcCalendar.Visits[weekly].CompletedCount);
        _world.ImportSaveData(before);
        Clock.AdvanceTime(89);
        Assert.Equal(2, State.NpcCalendar.Idle[Hayate].Level);
        Assert.Equal(2, State.NpcCalendar.Idle[Shiori].Level);
        _world.SaveNow();
        _world = LoadWorld(content);
        Clock.AdvanceTime(30);
        Assert.Equal(NpcVisitStatus.Attending, State.NpcCalendar.Visits[weekly].Status);
        Assert.Equal("comm_street_duel", Resident(Hayate).CurrentRoomId);
        Assert.Equal("comm_street_duel", Resident(Shiori).CurrentRoomId);
        Clock.AdvanceTime(180);
        Assert.Equal(1, State.NpcCalendar.Visits[weekly].CompletedCount);
        Assert.Equal(8, State.NpcCalendar.Idle[Hayate].Level);
        Assert.Equal(9, State.NpcCalendar.Idle[Shiori].Level);
        Assert.Single(State.NpcCalendar.Recent);
    }

    [Fact]
    public void RoomAndFocusTemporarilyRaiseCadenceWithoutChangingTheBaseProfile()
    {
        SetClock(1, 500);
        ApplyPatch("npc_simulation(\"rival_hayate\")\n    set_level(9)");
        var state = State;
        foreach (var resident in state.Npcs.Where(n => n.Id is Hayate or Shiori))
            resident.CurrentRoomId = state.CurrentRoomId;
        state.SelectedTargetNpcId = Shiori;
        _world.ImportSaveData(state);
        Clock.AdvanceTime(1);
        Assert.Equal(3, State.NpcCalendar.Idle[Hayate].Level);
        Assert.True(_world.SetInteractionGroup([Shiori, Hayate]).Success);
        Clock.AdvanceTime(1);
        Assert.Equal(1, State.NpcCalendar.Idle[Hayate].Level);
        Clock.AdvanceTime(300);
        Assert.Equal(state.CurrentRoomId, Resident(Hayate).CurrentRoomId);
        state = State;
        state.CurrentRoomId = "comm_cafe";
        _world.ImportSaveData(state);
        Clock.AdvanceTime(1);
        Assert.Equal(9, State.NpcCalendar.Idle[Hayate].Level);
    }
}
