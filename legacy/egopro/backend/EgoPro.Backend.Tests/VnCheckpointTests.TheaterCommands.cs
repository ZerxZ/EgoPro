using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class VnCheckpointTests
{
    [Fact]
    public async Task StageCommandsRestorePersistentStateAndSkipTransientCues()
    {
        const string script = """
            @EVENT("stage_directives")
            @KOJO opening
                @CAST "outside"
                @CUE "bell"
                @WAIT 0.01
                @SHOW_CG "unknown"
                @HIDE_CG
                @DO stage_cast("workshop")
                aria.smile: Welcome
                @RETURN true
            """;
        var cues = new List<EraVnStageCue>();
        var marks = new List<string>();
        var waits = new List<double>();
        _vn.StageCueEmitted += cues.Add;
        _vn.CuePassed += marks.Add;
        _vn.BlockingWaitStarted += waits.Add;

        var first = await _vn.StartEventAsync(script, "stage_directives", isFilePath: false);
        Assert.True(first != null, _vn.LastError);
        Assert.Equal(["stage_cast", "show_cg", "hide_cg", "stage_cast"], cues.Select(c => c.Kind));
        Assert.Equal("outside", cues[0].Value);
        cues.Clear();
        _vn.Stop(keepCheckpoint: true);
        Assert.NotNull(await _vn.ResumeAsync(script, isFilePath: false));
        Assert.Equal(["stage_directives", "bell"], marks);
        Assert.Equal(0.01, Assert.Single(waits));
        Assert.Equal(2, cues.Count);
        Assert.Contains(cues, cue => cue.Kind == "stage_cast" && cue.Value == "workshop");
        Assert.Contains(cues, cue => cue.Kind == "hide_cg");
    }

    [Fact]
    public async Task ResourceHintsKeepOriginalIdsAndDoNotSpendOnSelectionOrResume()
    {
        const string script = """
            @EVENT("street")
            @KOJO street
                aria.smile: Choose
                @CHOICE "too_much" Wait [MIN_DP: dp + 1]
                    @RETURN false
                @CHOICE "rest" Rest [MIN_STAMINA: stamina + 1]
                    @RETURN false
                @CHOICE "late" Closed [MIN_DP: 1, LOCK: true, REASON: "Closed"]
                    @RETURN false
                @CHOICE "enter" Enter [MIN_DP: dp, MIN_STAMINA: stamina]
                    aria.smile: Entered
                @CHOICE "leave" Leave
                    @RETURN true
            """;
        int dp = Host.PlayerDp, stamina = Host.PlayerStamina;
        var prompt = await _vn.StartEventAsync(script, "street", isFilePath: false);
        Assert.True(prompt != null, _vn.LastError);
        var next = await _vn.AdvanceAsync();
        Assert.True(next != null, _vn.LastError);
        Assert.Equal([false, false, false, true, true], next.Choices.Select(c => c.IsAllowed));
        Assert.Equal("Closed", next.Choices[2].LockReason);
        Assert.NotEmpty(next.Choices[0].LockReason);
        Assert.StartsWith("Enter · ", next.Choices[3].Label);
        Assert.Equal("Leave", next.Choices[4].Label);
        Assert.Same(next, await _vn.SelectChoiceAsync("too_much"));
        Assert.Equal("Entered", (await _vn.SelectChoiceAsync("enter"))?.RawText);
        _vn.Stop(keepCheckpoint: true);
        Assert.Equal("Entered", (await _vn.ResumeAsync(script, isFilePath: false))?.RawText);
        Assert.Equal(dp, Host.PlayerDp);
        Assert.Equal(stamina, Host.PlayerStamina);
    }

    [Fact]
    public async Task ResourceChangeWhileReadingDoesNotAcceptAStaleChoice()
    {
        const string script = """
            @EVENT("late")
            @KOJO arrival
                @CHOICE "ride" Ride [MIN_DP: 1]
                    @RETURN true
                @CHOICE "walk" Walk
                    aria.smile: Walk
            """;
        Host.AddDp(10, "setup");
        var menu = await _vn.StartEventAsync(script, "late", isFilePath: false);
        Assert.True(menu?.Choices[0].IsAllowed == true, _vn.LastError);
        Assert.True(Host.TrySpendDp(Host.PlayerDp, "setup"));
        var changed = await _vn.SelectChoiceAsync("ride");
        Assert.False(changed!.Choices[0].IsAllowed);
        Assert.Equal("Walk", (await _vn.SelectChoiceAsync("walk"))?.RawText);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0.5")]
    [InlineData("true")]
    public async Task MalformedThresholdStopsBeforeEnteringBranch(string value)
    {
        var script = $$"""
            @EVENT("invalid")
            @KOJO test
                @CHOICE "enter" Enter [MIN_DP: {{value}}]
                    @DO World.set_flag("bad_choice", "yes")
            """;
        Assert.Null(await _vn.StartEventAsync(script, "invalid", isFilePath: false));
        Assert.NotEmpty(_vn.LastError);
        Assert.False(Host.HasFlag("bad_choice"));
    }
}
