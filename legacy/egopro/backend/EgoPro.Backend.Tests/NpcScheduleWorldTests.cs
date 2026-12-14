using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class NpcScheduleWorldTests : IDisposable
{
    private const string Hayate = "rival_hayate", Shiori = "rival_shiori";
    private const string Practice = "rivals.practice";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-npc-calendar-");
    private readonly PlayerCardShopService _shop;
    private EraRpgWorldService _world;
    private IEraWorldScriptHost Clock => _world;
    private EraRpgSaveData State => _world.ExportSaveDataCopy();

    public NpcScheduleWorldTests()
    {
        _shop = new(Path.Combine(_root.FullName, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(), deterministicSeed: 11);
        _world = LoadWorld();
        SetClock(5, 17 * 60 + 59);
    }

    private EraRpgWorldService LoadWorld(EraGameContentSnapshot? content = null) =>
        new(Path.Combine(_root.FullName, "world.json"), _shop, new EgoDuelStorytellerService(_shop, seed: 11),
            static () => new EraPlayerProfile("River", EraGender.Genderless), seed: 11, initialContent: content);

    private EraGameContentSnapshot ApplyPatch(string source)
    {
        var patch = Path.Combine(_root.FullName, "changes.erc");
        File.WriteAllText(patch, source);
        var original = EraGameContentRegistry.GetOrLoadDefault();
        var content = EraGameContentRegistry.LoadFromFiles(original.LoadedFiles.Append(patch));
        Assert.DoesNotContain(content.Diagnostics, d => d.Contains("changes.erc"));
        _world.ReloadOpenWorldFromContent(content);
        return content;
    }

    private void SetClock(int day, int minute)
    {
        var state = State;
        state.Day = day;
        state.MinuteOfDay = minute;
        state.CurrentRoomId = "home_bedroom";
        state.NpcCalendar = new();
        _world.ImportSaveData(state);
    }

    private RpgNpcState Resident(string id) => State.Npcs.Single(n => n.Id == id);
    private NpcVisit Visit => State.NpcCalendar.Visits[Practice];

    [Fact]
    public void ReadOnlyPreviewThenBothActuallyAttendAndFinishOnceAfterLoading()
    {
        string preview = _world.GetNpcScheduleSummary(Shiori);
        Assert.Contains("白栞", preview);
        Assert.Contains("18:00–19:00", preview);
        Assert.Contains("店内试牌对战桌", preview);
        Assert.Contains("靠窗桌的双人试牌", preview);
        Assert.Equal(preview, _world.GetNpcScheduleSummary(Shiori));
        Assert.Empty(_world.GetNpcScheduleSummary("absent"));
        Assert.Empty(State.NpcCalendar.Visits);
        Assert.NotEqual("home_duel_table", Resident(Shiori).CurrentRoomId);
        Clock.AdvanceTime(1);
        Assert.Equal(NpcVisitStatus.Attending, Visit.Status);
        Assert.Equal("home_duel_table", Resident(Hayate).CurrentRoomId);
        Assert.Equal("home_duel_table", Resident(Shiori).CurrentRoomId);
        Assert.Contains("靠窗桌", Resident(Shiori).ThoughtTag);
        Clock.AdvanceTime(30);
        _world.SaveNow();
        _world = LoadWorld();
        Assert.Equal(preview, _world.GetNpcScheduleSummary(Shiori));
        Assert.Equal(0, Visit.CompletedCount);
        Clock.AdvanceTime(30);
        Assert.Equal(NpcVisitStatus.Completed, Visit.Status);
        Assert.Equal(1, Visit.CompletedCount);
        Assert.DoesNotContain("靠窗桌", Resident(Shiori).ThoughtTag);
        Assert.Contains("周赛热身", _world.GetNpcScheduleSummary(Hayate));
        _world.SaveNow();
        _world = LoadWorld();
        Clock.AdvanceTime(1);
        Assert.Equal(1, Visit.CompletedCount);
    }

    [Fact]
    public void FastForwardAndSleepSettleTheSameEveningAndNeverRetroactivelyAwardOldSaves()
    {
        var before = State;
        Clock.AdvanceTime(61);
        Assert.Equal(1, Visit.CompletedCount);
        _world.ImportSaveData(before);
        Clock.AdvanceNextMorning(1, 50, 0);
        Assert.Equal(1, Visit.CompletedCount);
        Assert.Equal(NpcVisitStatus.Completed, Visit.Status);
        Assert.Equal(6, State.Day);
        SetClock(7, 600);
        Assert.Empty(State.NpcCalendar.Visits);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompanionOrStaffBlocksTheEntirePairWithoutMovingTheOtherPerson(bool staff)
    {
        var state = State;
        var npc = state.Npcs.Single(x => x.Id == Hayate);
        npc.AssignedToShop = staff;
        npc.IsFollowingPlayer = !staff;
        _world.ImportSaveData(state);
        Assert.Empty(_world.GetNpcScheduleSummary(Hayate));
        Clock.AdvanceTime(1);
        Assert.Equal(NpcVisitStatus.Busy, Visit.Status);
        Assert.NotEqual("home_duel_table", Resident(Shiori).CurrentRoomId);
        Assert.Equal(staff ? "home_shop_floor" : state.CurrentRoomId, Resident(Hayate).CurrentRoomId);
        Clock.AdvanceTime(60);
        Assert.Equal(0, Visit.CompletedCount);
    }

    [Fact]
    public void ProtectedArrivalSurvivesSavingAndRetriesOnlyAtDeclaredTimes()
    {
        var state = State;
        state.NpcCalendar.ProtectedUntil[Hayate] = NpcCalendar.At(5, 18 * 60 + 1);
        _world.ImportSaveData(state);
        _world = LoadWorld();
        Clock.AdvanceTime(2);
        Assert.Equal(NpcVisitStatus.Rescheduled, Visit.Status);
        Assert.Equal(19 * 60 + 30, Visit.Start);
        Assert.Empty(State.NpcCalendar.ProtectedUntil);
        _world.SaveNow();
        _world = LoadWorld();
        Assert.NotEqual("home_duel_table", Resident(Shiori).CurrentRoomId);
        Assert.Contains("改约", _world.GetNpcScheduleSummary(Hayate));
        Assert.Contains("19:30–20:30", _world.GetNpcScheduleSummary(Hayate));
        Clock.AdvanceTime(89);
        Assert.Equal(NpcVisitStatus.Attending, Visit.Status);
        _world.SaveNow();
        _world = LoadWorld();
        Assert.Equal("home_duel_table", Resident(Shiori).CurrentRoomId);
        Clock.AdvanceTime(60);
        Assert.Equal(NpcVisitStatus.Completed, Visit.Status);
        Assert.Equal(1, Visit.CompletedCount);
        Clock.AdvanceNextMorning(1, 50, 0);
        Assert.True(Clock.AttendedYesterday(Practice, Hayate));
        Assert.Single(State.NpcCalendar.Recent, a => a.Rule == Practice);
    }

    [Fact]
    public void NextMorningEachRivalRecallsHerOwnSideOfTheSameScrimThroughKojo()
    {
        Clock.AdvanceNextMorning(1, 50, 0);
        _world = LoadWorld();
        Assert.True(Clock.AttendedYesterday(Practice, Hayate));
        Assert.True(Clock.AttendedYesterday(Practice, Shiori));
        Assert.False(Clock.AttendedYesterday(Practice, "other"));
        Assert.True(_world.WorldScriptEngine!.TryInvokeKojoEvent(["world_talk_" + Hayate], Hayate));
        Assert.Contains(State.RecentFeed, e => e.Text.Contains("吸管"));
        Assert.True(_world.WorldScriptEngine.TryInvokeKojoEvent(["world_talk_" + Shiori], Shiori));
        Assert.Contains(State.RecentFeed, e => e.Text.Contains("四次瓶盖"));
        Clock.AdvanceNextMorning(1, 50, 0);
        Assert.False(Clock.AttendedYesterday(Practice, Hayate));
        Assert.DoesNotContain(State.NpcCalendar.Recent, a => a.Rule == Practice);
    }

    [Fact]
    public void ChangingToStaffMidPracticeEndsReservationForBothImmediately()
    {
        var state = State;
        state.Npcs.Single(n => n.Id == Hayate).Favorability = 999;
        _world.ImportSaveData(state);
        Clock.AdvanceTime(1);
        Assert.Equal(NpcVisitStatus.Attending, Visit.Status);
        Assert.True(_world.ToggleShopStaffTyped(Hayate).Success);
        Assert.Equal(NpcVisitStatus.Interrupted, Visit.Status);
        Assert.DoesNotContain("双人试牌", Resident(Shiori).ThoughtTag);
        Clock.AdvanceNextMorning(1, 50, 0);
        Assert.False(Clock.AttendedYesterday(Practice, Shiori));
    }

    [Fact]
    public void HotReloadFallsBackOnMissingTextThenCancelsWithoutRebookingOrPaying()
    {
        var original = EraGameContentRegistry.GetOrLoadDefault();
        EraGameContentSnapshot Reload(string change) => ApplyPatch($"npc_schedule(\"{Practice}\")\n    {change}");
        var modified = Reload("set_label(\"absent.translation\")");
        Assert.Equal("absent.translation", modified.NpcSchedules.Single(r => r.Id == Practice).Label);
        Assert.Contains("公开活动", _world.GetNpcScheduleSummary(Shiori));
        Clock.AdvanceTime(1);
        Assert.Equal("公开活动", Resident(Shiori).ThoughtTag);
        Reload("set_enabled(false)");
        Assert.Equal(NpcVisitStatus.Interrupted, Visit.Status);
        Assert.NotEqual("公开活动", Resident(Shiori).ThoughtTag);
        _world.ReloadOpenWorldFromContent(original);
        Clock.AdvanceTime(60);
        Assert.Equal(0, Visit.CompletedCount);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
