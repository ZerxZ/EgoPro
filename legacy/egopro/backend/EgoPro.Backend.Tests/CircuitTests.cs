using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class CircuitTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("egopro-circuit-");
    private readonly DuelBackendService _service;
    private EraRpgWorldService World => _service.RpgWorld;

    public CircuitTests()
    {
        _service = new DuelBackendService(allowAutoDetectExternal: false,
            workspace: EgoProWorkspaceLocator.CreateExternalProjectScaffold(_temp.FullName));
    }

    private CircuitView Read(string page) => World.GetCircuitView(page);

    private CircuitView Act(string page, string action)
    {
        var before = Read(page);
        var outcome = World.PerformCircuitAction(page, action, before.Stamp);
        Assert.True(outcome.Success, $"{action} / {before.Body} / {outcome.Message}");
        return Read(page);
    }

    [Fact]
    public void RemoteLesson_ResumesAndLicensesBothBikes()
    {
        var saved = World.ExportSaveDataCopy();
        saved.Circuit = null!;
        World.ImportSaveData(saved);
        var offer = Read("hayate");
        Assert.DoesNotContain("circuit.", offer.Body);
        Assert.False(World.PerformCircuitAction("garage", "night", offer.Stamp).Success);
        Act("hayate", "defer");
        Assert.False(World.PerformCircuitAction("hayate", "accept", offer.Stamp).Success);
        Act("hayate", "accept");
        Act("hayate", "rush");
        Act("hayate", "read");
        Assert.Equal(2, Act("garage", "night").Value);
        Assert.Equal(3, Act("garage", "trace").Value);
        var midway = World.ExportSaveDataCopy();
        Assert.False(World.PerformCircuitAction("garage", "ex_night", Read("garage").Stamp).Success);
        World.ImportSaveData(midway);
        Assert.Equal(5, Act("garage", "lap").Value);
        Assert.Equal(6, Act("garage", "lap").Value);
        Act("garage", "ex_night");
        Act("garage", "return");
        Act("garage", "sun");
        Act("garage", "trace");
        Act("garage", "ex_sun");
        var end = World.ExportSaveDataCopy();
        Assert.Equal(2, end.Circuit.Licenses.Count);
        Assert.Equal(saved.MinuteOfDay + 40, end.MinuteOfDay);
        Assert.Equal("learned", end.ScriptFlags["circuit.hayate"]);
    }

    [Theory]
    [InlineData("seal", "sealed")]
    [InlineData("record", "archive")]
    public void ArchiveChoice_IsPersonalAndFinal(string action, string choice)
    {
        Act("shiori", "ask");
        Assert.Equal("harbor", Act("shiori", "inspect").Art);
        Act("shiori", "owner");
        Act("shiori", "keeper");
        var ending = Act("shiori", action);
        Assert.False(World.PerformCircuitAction("shiori", "keeper", ending.Stamp).Success);
        Assert.Equal(choice, World.ExportSaveDataCopy().ScriptFlags["circuit.shiori"]);
    }

    [Theory]
    [InlineData("seminar", "submit", "shared")]
    [InlineData("report", "redact", "anonymous")]
    [InlineData("deposit", "submit", "shared")]
    public void Inquiry_ThreeIndependentRoutes_RequireConsent(string source, string action, string final)
    {
        Assert.False(World.PerformCircuitAction("academy", "report", Read("academy").Stamp).Success);
        Assert.False(World.PerformCircuitAction("academy", "deposit", Read("academy").Stamp).Success);
        if (source == "report")
        {
            Act("cup", "join");
            Finish(false);
        }
        if (source == "deposit")
        {
            Act("shiori", "inspect");
            Act("shiori", "keeper");
            Act("shiori", "seal");
        }
        Act("academy", source);
        Act("academy", "compare");
        Act("academy", "extra_turn");
        var witness = Act("academy", "exit_log");
        Assert.False(World.PerformCircuitAction("academy", "submit", witness.Stamp).Success);
        Act("academy", "consent");
        Act("academy", "hold");
        World.ImportSaveData(World.ExportSaveDataCopy());
        var end = Act("academy", action);
        var saved = World.ExportSaveDataCopy();
        Assert.Equal(source, saved.ScriptFlags["circuit.source"]);
        Assert.Equal(final, saved.ScriptFlags["circuit.case"]);
        Assert.False(World.PerformCircuitAction("academy", action, end.Stamp).Success);
        Assert.Equal(source == "report" ? 1 : 0, saved.TotalDuelsPlayed);
    }

    private void Day(int day)
    {
        var save = World.ExportSaveDataCopy();
        save.Day = day;
        World.ImportSaveData(save);
    }

    private string TakeSeat()
    {
        var seat = _service.ReserveCircuitSeat(Read("cup").Stamp);
        Assert.NotNull(seat);
        Assert.True(_service.WorldDuels.Attach(seat.Value.Ticket, "session"));
        return seat.Value.Ticket;
    }

    private void Finish(bool win, bool draw = false)
    {
        var ticket = TakeSeat();
        _service.WorldDuels.Complete("session", win, draw, 6, 2150);
        Assert.True(_service.TakeWorldResult(ticket).Circuit?.Success);
        Assert.Null(_service.TakeWorldResult(ticket).Circuit);
    }

    [Fact]
    public void Season_UsesVerifiedResultOnceAndRejectsLateOrForeignResult()
    {
        Assert.Null(_service.ReserveCircuitSeat(Read("cup").Stamp));
        Act("cup", "rotate");
        Act("cup", "join");
        string aborted = TakeSeat();
        _service.WorldDuels.Abort("session");
        Assert.Null(_service.TakeWorldResult(aborted).Circuit);
        string stale = TakeSeat();
        Day(1);
        _service.WorldDuels.Complete("session", true, false, 5, 8000);
        Assert.False(_service.TakeWorldResult(stale).Circuit?.Success);
        Finish(false);
        Finish(true, true);
        Finish(true);
        Finish(true);
        Assert.Null(_service.ReserveCircuitSeat(Read("cup").Stamp));
        Day(61);
        Finish(true);
        Day(75);
        Assert.Null(_service.ReserveCircuitSeat(Read("cup").Stamp));
        Day(76);
        Finish(true);
        Finish(true);
        Assert.Null(_service.ReserveCircuitSeat(Read("cup").Stamp));
        var record = World.ExportSaveDataCopy().Circuit.Seasons[0];
        Assert.Equal((7, 5, 120), (record.Matches, record.Wins, record.Score));
        Day(91);
        Act("cup", "join");
        Assert.Equal(2, World.ExportSaveDataCopy().Circuit.Seasons.Count);
        Assert.Equal(0, Read("cup").Value);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    [InlineData(360)]
    public void NewQuarterProvidesFreshRegistration(int day)
    {
        Day(day);
        Assert.Empty(Read("cup").Options);
        Day(day + 1);
        Assert.Contains(Read("cup").Options, o => o.Id == "join");
    }

    [Fact]
    public void UnknownSaveOrScriptNode_DoesNotTrapOrSkipConsent()
    {
        var save = World.ExportSaveDataCopy();
        save.Circuit.Inquiry = "classrom";
        save.Circuit.Licenses = null!;
        save.Circuit.Replies = null!;
        save.Circuit.Seasons[0] = null!;
        World.ImportSaveData(save);
        Assert.Contains(Read("academy").Options, x => x.Id == "seminar");
        Assert.NotEmpty(Read("garage").Body);
        Assert.NotEmpty(_service.RpgWorld.GetCircuitHistory());
        Assert.False(CircuitValidation.AllowsInquiry("opening", "seminar", "shared"));
        Assert.False(CircuitValidation.AllowsInquiry("witness", "consent", "anonymous"));
    }

    [Fact]
    public void SeparateWinRewards_AttachToCharacterAndClaimExactlyOnce()
    {
        Assert.True(_service.WorldSaves.StartNewGame(new(StarterDeckId: "builtin:astral_mecha",
            CreateNewCharacter: true)).Success);
        Assert.True(World.CompleteTushanDuelistRegistration());
        string owner = _service.WorldSaves.ActiveCharacterId;
        Act("cup", "join");
        string stamp = Read("cup").Stamp;
        Assert.Null(_service.ReserveCircuitSeat(stamp, "story:other"));
        var offer = _service.CircuitDeckOffer();
        Assert.NotEmpty(offer.Id);
        var seat = _service.ReserveCircuitSeat(stamp, offer.Id);
        Assert.NotNull(seat);
        Assert.True(seat.Value.Bout.Owned);
        Assert.True(_service.WorldDuels.Attach(seat.Value.Ticket, "custom"));
        _service.WorldDuels.Complete("custom", true, false, 4, 1400);
        Assert.True(_service.TakeWorldResult(seat.Value.Ticket).Circuit?.Success);
        _service.GetStoryMissions("story", recordVisit: true);
        Assert.False(_service.ClaimStoryMissions(owner, "circuit_loan", false).Success);
        Assert.Equal(240, _service.ClaimStoryMissions(owner, "circuit_owned", false).TotalCoinsGained);
        Finish(true);
        _service.GetStoryMissions("story", recordVisit: true);
        Assert.Equal(1, _service.ClaimStoryMissions(owner, "circuit_loan", false).TotalPacksGranted);
        Assert.False(_service.ClaimStoryMissions(owner, "circuit_owned", false).Success);
        Assert.False(_service.ClaimStoryMissions(owner, "circuit_loan", false).Success);
    }

    [Fact]
    public void ReenteringCup_CannotReplaceUnclaimedResult()
    {
        var stamp = Act("cup", "join").Stamp;
        var seat = _service.ReserveCircuitSeat(stamp);
        Assert.NotNull(seat);
        Assert.Null(_service.ReserveCircuitSeat(stamp));
        Assert.True(_service.WorldDuels.Attach(seat.Value.Ticket, "a"));
        Assert.Null(_service.ReserveCircuitSeat(stamp));
        _service.WorldDuels.Complete("a", true, false, 5, 8000);
        Assert.Null(_service.ReserveCircuitSeat(stamp));
        Assert.Empty(_service.WorldDuels.Prepare(new("other")));
        Assert.True(_service.TakeWorldResult(seat.Value.Ticket).Circuit?.Success);
        Assert.Equal(1, Read("cup").Value);
    }

    [Fact]
    public void CircuitPreview_UsesReadOnlyActivitySandbox()
    {
        string path = Path.Combine(_temp.FullName, "unexpected.activity.ers");
        File.WriteAllText(path, """
            export function circuit_contact(channel: string) {
                World.add_dp(999)
                return "rival_hayate"
            }
            """);
        using var sandbox = Scripting.EraGameplayRulesEngine.CreateActivitySandbox([path]);
        Assert.False(sandbox.TryInvokeString("circuit_contact", out _, "hayate"));
    }

    public void Dispose()
    {
        _service.Dispose();
        _temp.Delete(true);
    }
}
