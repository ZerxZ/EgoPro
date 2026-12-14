using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class NpcScheduleWorldTests
{
    [Fact]
    public void ReleasingAnUnexpectedShiftRebooksTheFullPracticeInsteadOfPayingForAPartialVisit()
    {
        var state = State;
        state.Npcs.Single(n => n.Id == Hayate).Favorability = 999;
        _world.ImportSaveData(state);
        Clock.AdvanceTime(31);
        Assert.True(_world.ToggleShopStaffTyped(Hayate).Success);
        Assert.Equal(NpcVisitStatus.Interrupted, Visit.Status);
        Assert.Empty(State.NpcCalendar.Recent);
        Assert.Empty(_world.GetNpcScheduleSummary(Hayate));
        Clock.AdvanceTime(15);
        Assert.True(_world.ToggleShopStaffTyped(Hayate).Success);
        Assert.Equal(NpcVisitStatus.Rescheduled, Visit.Status);
        Assert.Equal(1170, Visit.Start);
        Assert.Equal(0, Visit.CompletedCount);
        Clock.AdvanceTime(105);
        Assert.Equal(NpcVisitStatus.Completed, Visit.Status);
        Assert.Equal(1, Visit.CompletedCount);
        Assert.Single(State.NpcCalendar.Recent);
    }

    [Fact]
    public void BusyPairFindsSecondBackupAfterFixedBookingAndNeverReplaysTheFirst()
    {
        ApplyPatch("""
            npc_schedule("fixed")
                extends("rivals.practice")
                set_members("rival_hayate")
                set_start("19:30")
                set_end("20:30")
                set_room("comm_cafe")
                set_label("world.schedule.review")
                set_fallback_starts("")
            """);
        var state = State;
        state.NpcCalendar.ProtectedUntil[Hayate] = NpcCalendar.At(5, 1085);
        _world.ImportSaveData(state);
        Clock.AdvanceTime(1);
        Assert.Equal(1260, Visit.Start);
        Assert.Contains("19:30", _world.GetNpcScheduleSummary(Hayate));
        Assert.Contains("21:00", _world.GetNpcScheduleSummary(Shiori));
        Clock.AdvanceTime(240);
        Assert.Equal(1, Visit.CompletedCount);
        Assert.Equal(1, State.NpcCalendar.Visits["fixed"].CompletedCount);
        _world.ImportSaveData(state);
        Clock.AdvanceNextMorning(1, 50, 0);
        Assert.Equal(1, Visit.CompletedCount);
        Assert.Equal(1, State.NpcCalendar.Visits["fixed"].CompletedCount);
        Assert.Equal(1260, Visit.Start);
    }

    [Fact]
    public void ConfirmedBackupSurvivesNewPriorityButDisablingRuleReleasesTheSeat()
    {
        const string intruder = """
            npc_schedule("intruder")
                extends("rivals.practice")
                set_members("aria")
                set_start("19:30")
                set_end("20:30")
                set_priority(100)
                set_fallback_starts("")
            """;
        var state = State;
        state.NpcCalendar.ProtectedUntil[Hayate] = NpcCalendar.At(5, 1081);
        _world.ImportSaveData(state);
        Clock.AdvanceTime(5);
        var before = State;
        Assert.Equal(NpcVisitStatus.Rescheduled, Visit.Status);
        ApplyPatch(intruder);
        Clock.AdvanceTime(86);
        Assert.Equal(NpcVisitStatus.Attending, Visit.Status);
        Assert.NotEqual("home_duel_table", Resident("aria").CurrentRoomId);
        _world.ImportSaveData(before);
        ApplyPatch(intruder + "\nnpc_schedule(\"rivals.practice\")\n    set_enabled(false)");
        Assert.Equal(NpcVisitStatus.Interrupted, Visit.Status);
        Assert.Null(Visit.RequestedAt);
        Clock.AdvanceTime(86);
        Assert.Equal("home_duel_table", Resident("aria").CurrentRoomId);
        Assert.Equal(NpcVisitStatus.Attending, State.NpcCalendar.Visits["intruder"].Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualTimeApplicantsUseIdRegardlessOfSimulationLevelOrTraversalOrder(bool reverse)
    {
        const string first = """
            npc_schedule("a.request")
                extends("rivals.practice")
                set_members("rival_shiori")
                set_priority(1)
            """;
        const string second = """
            npc_schedule("b.request")
                extends("rivals.practice")
                set_members("rival_hayate")
                set_priority(5)
            """;
        string source = (reverse ? second + "\n" + first : first + "\n" + second) + "\n" + """
            npc_schedule("rivals.practice")
                set_enabled(false)
            npc_schedule("original.table")
                set_members("aria")
                set_room("home_duel_table")
                set_seat("window")
                set_start("18:00")
                set_end("19:00")
                set_label("world.schedule.review")
                set_priority(100)
            npc_simulation("rival_shiori")
                set_level(9)
            npc_simulation("rival_hayate")
                set_level(1)
            """;
        var content = ApplyPatch(source);
        var state = State;
        if (reverse) state.Npcs.Reverse();
        _world.ImportSaveData(state);
        Clock.AdvanceTime(1);
        var visits = State.NpcCalendar.Visits;
        Assert.Equal(NpcVisitStatus.Attending, visits["original.table"].Status);
        Assert.Equal(1170, visits["a.request"].Start);
        Assert.Equal(1260, visits["b.request"].Start);
        _world.SaveNow();
        _world = LoadWorld(content);
        Clock.AdvanceTime(240);
        Assert.Equal(3, State.NpcCalendar.Recent.Count);
        Assert.Equal(1, State.NpcCalendar.Visits["b.request"].CompletedCount);
    }

    [Fact]
    public void RejectedOverlapCannotJoinMidwayByReloadingAfterTheWinnerEnds()
    {
        var content = ApplyPatch("""
            npc_schedule("later")
                extends("rivals.practice")
                set_members("aria")
                set_start("18:30")
                set_end("19:30")
                set_priority(1)
                set_fallback_starts("")
            """);
        Clock.AdvanceTime(62);
        Assert.Equal(NpcVisitStatus.Completed, Visit.Status);
        Assert.Equal(NpcVisitStatus.Busy, State.NpcCalendar.Visits["later"].Status);
        _world.SaveNow();
        _world = LoadWorld(content);
        Clock.AdvanceTime(29);
        Assert.Equal(0, State.NpcCalendar.Visits["later"].CompletedCount);
    }

    [Fact]
    public void EmptyAlternativesRetainLegacyOneShotBehaviour()
    {
        ApplyPatch("npc_schedule(\"rivals.practice\")\n    set_fallback_starts(\"\")");
        var state = State;
        state.NpcCalendar.ProtectedUntil[Hayate] = NpcCalendar.At(5, 1081);
        _world.ImportSaveData(state);
        Clock.AdvanceTime(241);
        Assert.Equal(NpcVisitStatus.Busy, Visit.Status);
        Assert.Equal(0, Visit.CompletedCount);
        Assert.Null(Visit.RequestedAt);
    }
}
