using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoDialogueVnTests
{
    [Fact]
    public void Parser_ExtractsDialogueManagerInlineTags_BBCodeSpans_Speeds_Waits_And_Mutations()
    {
        var vars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["player_name"] = "玩家" };

        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "欢迎来到[color=#F5C451][ruby=Starlight]星辉城[/ruby][/color]，[b]{{player_name}}[/b]！[wait=0.3][speed=0.5][do greet(\"aria\")]准备决斗了吗？[/speed] [#mood=smile] [#shake] [next=auto]",
            id: "line_1",
            character: "星辉导师·艾莉亚",
            variableResolver: key => vars.TryGetValue(key, out string? v) ? v : null);

        Assert.Equal("欢迎来到星辉城，玩家！准备决斗了吗？", line.PlainText);
        Assert.Equal("auto", line.Time);
        Assert.Equal("smile", line.ExpressionTag);
        Assert.True(line.HasTag("shake"));
        Assert.Contains(line.Spans, s => s.Text == "星辉城" && s.RubyAnnotation == "Starlight" && s.Color is not null);
        Assert.Contains(line.Spans, s => s.Text == "玩家" && s.Bold);
        Assert.Contains(line.InlineMutations, m => m.Kind == "wait" && MathF.Abs(m.WaitSeconds - 0.3f) < 0.001f);
        Assert.Contains(line.InlineMutations, m => m.Kind == "do" && m.Expression == "greet(\"aria\")");
        Assert.Contains(line.Speeds.Values, v => MathF.Abs(v - 0.5f) < 0.001f);
    }

    [Fact]
    public void ScriptEngine_CompilesBranchingDialogue_Conditions_Mutations_And_Tags()
    {
        const string scriptSrc = """
~ start
set score = 10
艾莉亚: 你好，{{player}}！ [if score >= 10]状态极佳[else]稍显疲惫[/if]。 [#mood=smile]
- 接受挑战 [#accent=#38E1FF]
	do grant_reward(50)
	艾莉亚: 漂亮！ [#mood=confident]
	=> END
- 隐藏路线 [if score >= 999] [#show_if=true]
	=> END
""";

        EgoDialogueScript compiled = EgoDialogueScript.Compile(scriptSrc);
        var host = new EgoDialogueMemoryState();
        host.Set("player", "测试玩家");
        host.SetSpeakerAccent("艾莉亚", "#F5C451");

        var runner = new EgoDialogueScriptRunner(compiled, host, seed: 42);
        EgoDialogueLine? first = runner.GetNextDialogueLine("start");

        Assert.NotNull(first);
        Assert.Equal("艾莉亚", first!.Character);
        Assert.Equal("#F5C451", first.AccentHex);
        Assert.Equal("你好，测试玩家！ 状态极佳。", first.PlainText);
        Assert.Equal(2, first.Responses.Count);
        Assert.True(first.Responses[0].IsAllowed);
        Assert.False(first.Responses[1].IsAllowed);
        Assert.Equal("true", first.Responses[1].GetTagValue("show_if"));

        EgoDialogueLine? second = runner.GetNextDialogueLine(first.Responses[0].NextId);
        Assert.NotNull(second);
        Assert.Equal("漂亮！", second!.PlainText);
        Assert.Contains("grant_reward(50)", host.ExecutedActions);

        EgoDialogueLine? end = runner.GetNextDialogueLine(second.NextId);
        Assert.Null(end);
    }

    [Fact]
    public void TypewriterState_HandlesCjkPunctuationPause_SkipMutationFlush_And_AutoAdvance()
    {
        var state = new EgoDialogueState();
        state.Config.SecondsPerStep = 0.02f;
        state.Config.SecondsPerPauseStep = 0.20f;

        var firedMutations = new List<string>();
        string? advancedTo = null;
        state.InlineMutationTriggered += m => firedMutations.Add(m.Expression);
        state.AdvanceRequested += next => advancedTo = next;

        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "星辉。出发！[do fx_flash()][next=0.1]",
            id: "l1",
            nextId: "l2",
            character: "艾莉亚",
            staticId: "s_l1");

        state.SetLine(line);
        Assert.True(state.IsTyping);
        Assert.Single(state.Backlog);
        Assert.Single(state.NvlPageLines);

        // Advance slightly — still typing, not finished yet
        state.Tick(0.05f);
        Assert.True(state.VisibleCharacters > 0 && state.VisibleCharacters < line.PlainText.Length);

        // SkipTyping must reveal all characters AND flush every pending inline mutation deterministically!
        state.SkipTyping();
        Assert.False(state.IsTyping);
        Assert.Equal(line.PlainText.Length, state.VisibleCharacters);
        Assert.Contains("fx_flash()", firedMutations);
        Assert.Contains("s_l1", state.SeenStaticIds);

        // Auto-advance [next=0.1] fires after 0.12s
        state.Tick(0.12f);
        Assert.Equal("l2", advancedTo);
    }

    [Fact]
    public void VnWidgets_RenderGalgameClassic_NvlFullscreen_ResponsesMenu_And_Backlog_Headlessly()
    {
        var ui = new EgoUi();
        var state = new EgoDialogueState();
        var line = EgoDialogueParser.ParseLine(
            rawText: "欢迎进入[color=#F5C451][ruby=Starlight]星辉城[/ruby][/color]剧场！ [#mood=smile]",
            id: "dlg_1",
            character: "星辉导师·艾莉亚",
            accentHex: "#F5C451",
            timestamp: "09:00",
            thoughtText: "（今晚的星轨格外明亮。）",
            responses:
            [
                new EgoDialogueResponse { Id = "r1", NextId = "n1", IsAllowed = true, Text = "切磋一局", Tags = ["accent=#38E1FF"] },
                new EgoDialogueResponse { Id = "r2", NextId = "n2", IsAllowed = false, ConditionAsText = "rep >= 500", Text = "传奇挑战", Tags = ["show_if=true"] },
            ]);
        state.SetLine(line, instant: true);

        var vp = new EgoRect(0f, 0f, 1600f, 900f);
        var input = new EgoInputFrame { ViewportSize = new EgoVec2(1600f, 900f), DeltaTime = 1f / 60f };

        // 1. GalgameClassic Balloon + ResponsesMenu
        ui.BeginFrame(input);
        EgoDialogueBalloon.Render(ui, state, new EgoRect(170f, 590f, 1260f, 104f), vp);
        EgoDialogueResponsesMenu.Render(ui, state, new EgoRect(160f, 100f, 1280f, 440f));
        Assert.True(ui.DrawBuffer.Commands.Length > 10);

        // 2. NVL Fullscreen Mode
        state.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
        ui.BeginFrame(input);
        EgoDialogueBalloon.Render(ui, state, default, vp);
        Assert.True(ui.DrawBuffer.Commands.Length > 5);

        // 3. VN Backlog Modal
        state.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
        state.BacklogOpen = true;
        ui.BeginFrame(input);
        EgoDialogueBacklogView.Render(ui, state, vp);
        Assert.True(ui.DrawBuffer.Commands.Length > 5);
    }
}
