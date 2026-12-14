using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoDialogueVnTests
{
    [Fact]
    public void Parser_ExtractsEraScriptPacingTags_StageFx_BBCodeSpans_And_Speeds()
    {
        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "欢迎来到[color=#F5C451][ruby=Starlight]星辉城[/ruby][/color]，[b]玩家[/b]！[-][speed=0.5][>]准备决斗了吗？[/speed][br][wave]星轨共鸣[/wave] [flash][shake][clear] [next=auto]",
            id: "erk_vn_1",
            character: "星辉导师·艾莉亚",
            extraTags: ["mood=smile"]);

        Assert.Equal("欢迎来到星辉城，玩家！准备决斗了吗？\n星轨共鸣", line.PlainText);
        Assert.Equal("auto", line.Time);
        Assert.Equal("smile", line.ExpressionTag);
        Assert.True(line.HasTag("flash"));
        Assert.True(line.HasTag("shake"));
        Assert.True(line.HasTag("nvl_clear"));
        Assert.Contains(line.Spans, s => s.Text == "星辉城" && s.RubyAnnotation == "Starlight" && s.Color is not null);
        Assert.Contains(line.Spans, s => s.Text == "玩家" && s.Bold);
        Assert.Contains(line.Spans, s => s.Text == "星轨共鸣" && s.Effect == EgoDialogueTextEffect.Wave);
        // EraScript [-] -> 0.18s wait, [>] -> 0.32s wait
        Assert.Contains(line.InlineMutations, m => m.Kind == "wait" && MathF.Abs(m.WaitSeconds - 0.18f) < 0.001f);
        Assert.Contains(line.InlineMutations, m => m.Kind == "wait" && MathF.Abs(m.WaitSeconds - 0.32f) < 0.001f);
        Assert.Contains(line.Speeds.Values, v => MathF.Abs(v - 0.5f) < 0.001f);
    }

    [Fact]
    public void Parser_DistinguishesPairedShakeSpan_FromStandaloneEraScriptStageShake()
    {
        EgoDialogueLine paired = EgoDialogueParser.ParseLine("触发[shake]震动文本[/shake]特效！");
        Assert.Equal("触发震动文本特效！", paired.PlainText);
        Assert.False(paired.HasTag("shake"));
        Assert.Contains(paired.Spans, s => s.Text == "震动文本" && s.Effect == EgoDialogueTextEffect.Shake);

        EgoDialogueLine standalone = EgoDialogueParser.ParseLine("[shake]整座决斗大厅都在震颤！");
        Assert.Equal("整座决斗大厅都在震颤！", standalone.PlainText);
        Assert.True(standalone.HasTag("shake"));
        Assert.DoesNotContain(standalone.Spans, s => s.Effect == EgoDialogueTextEffect.Shake);
    }

    [Fact]
    public void TypewriterState_HandlesCjkPunctuationPause_EraScriptPauses_StageFx_And_ChoiceDispatch()
    {
        var state = new EgoDialogueState();
        state.Config.SecondsPerStep = 0.02f;
        state.Config.SecondsPerPauseStep = 0.20f;

        var firedMutations = new List<string>();
        string? advancedTo = null;
        string? pickedChoiceId = null;
        int advanceCount = 0;
        state.InlineMutationTriggered += m => firedMutations.Add(m.Expression);
        state.AdvanceRequested += next => { advanceCount++; advancedTo = next; };
        state.ResponseSelected += resp => pickedChoiceId = resp.Id;

        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "[flash]星辉。[-]出发！[do fx_flash()][next=0.1]",
            id: "erk_vn_1",
            nextId: "l2",
            character: "艾莉亚",
            staticId: "s_l1");

        state.SetLine(line);
        Assert.True(state.IsTyping);
        Assert.True(state.StageFlashAlpha > 0.5f);
        Assert.Single(state.Backlog);
        Assert.Single(state.NvlPageLines);

        // Advance slightly — still typing, not finished yet
        state.Tick(0.05f);
        Assert.True(state.VisibleCharacters > 0 && state.VisibleCharacters < line.PlainText.Length);

        // SkipTyping must reveal all characters AND flush every pending inline cue deterministically!
        state.SkipTyping();
        Assert.False(state.IsTyping);
        Assert.Equal(line.PlainText.Length, state.VisibleCharacters);
        Assert.Contains("fx_flash()", firedMutations);
        Assert.Contains("s_l1", state.SeenStaticIds);

        // Auto-advance [next=0.1] fires after 0.12s
        state.Tick(0.12f);
        Assert.Equal("l2", advancedTo);
        Assert.Equal(1, advanceCount);

        // EraScript @CHOICE with empty NextId triggers ONLY ResponseSelected (zero double-advance!)
        var choiceResp = new EgoDialogueResponse { Id = "coffee", NextId = "", IsAllowed = true, Text = "喝星轨咖啡" };
        state.SelectResponse(choiceResp);
        Assert.Equal("coffee", pickedChoiceId);
        Assert.Equal(1, advanceCount);
    }

    [Fact]
    public void ResponsePages_GamepadSkipsLockedAndAcceptsOnlyTheVisibleChoice()
    {
        var ui = new EgoUi();
        var state = new EgoDialogueState();
        state.SetLine(EgoDialogueParser.ParseLine("选择行动", id: "route", character: "玩家",
            responses: Enumerable.Range(0, 7).Select(i => new EgoDialogueResponse
            {
                Id = i.ToString(), Text = $"路线 {i}", IsAllowed = i != 1, Tags = ["show_if=true"]
            }).ToArray()), instant: true);
        string? selected = null;
        state.ResponseSelected += r => selected = r.Id;
        var area = new EgoRect(0, 0, 420, 160);
        var input = new EgoInputFrame { ViewportSize = new EgoVec2(960, 540), NavDir = EgoNavDir.Down };
        ui.BeginFrame(input);
        EgoDialogueResponsesMenu.Render(ui, state, area);
        Assert.Equal(2, state.FocusedResponseIndex);
        Assert.Null(selected);
        input.NavDir = EgoNavDir.None;
        input.NavAccept = true;
        ui.BeginFrame(input);
        EgoDialogueResponsesMenu.Render(ui, state, area, inputBlocked: true);
        Assert.Null(selected);
        ui.BeginFrame(input);
        EgoDialogueResponsesMenu.Render(ui, state, area);
        Assert.Equal("2", selected);
    }

    [Fact]
    public void VnWidgets_RenderGalgameClassic_NvlFullscreen_ResponsesMenu_And_Backlog_Headlessly()
    {
        var ui = new EgoUi();
        var state = new EgoDialogueState();
        var line = EgoDialogueParser.ParseLine(
            rawText: "欢迎进入[color=#F5C451][ruby=Starlight]星辉城[/ruby][/color]剧场！",
            id: "erk_vn_1",
            character: "星辉导师·艾莉亚",
            accentHex: "#F5C451",
            timestamp: "09:00",
            thoughtText: "（今晚的星轨格外明亮。）",
            extraTags: ["mood=smile"],
            responses:
            [
                new EgoDialogueResponse { Id = "deck", NextId = "", IsAllowed = true, Text = "与艾莉亚探讨星辉卡组", Tags = ["accent=#38E1FF"] },
                new EgoDialogueResponse { Id = "legend", NextId = "", IsAllowed = false, ConditionAsText = "需口碑 ≥ 500", Text = "传奇挑战", Tags = ["show_if=true"] },
            ]);
        state.SetLine(line, instant: true);

        var vp = new EgoRect(0f, 0f, 1600f, 900f);
        var input = new EgoInputFrame { ViewportSize = new EgoVec2(1600f, 900f), DeltaTime = 1f / 60f };
        int avatarCalls = 0;
        ulong FakeAvatarResolver(string key, string name) { avatarCalls++; return 777UL; }
        var actions = new EgoDialogueBalloonActions { ResolveSpeakerAvatar = FakeAvatarResolver };

        // 1. GalgameClassic Balloon (big accented first char + original-size white rest, NO avatar in ADV bottom box) + ResponsesMenu
        ui.BeginFrame(input);
        EgoDialogueBalloon.Render(ui, state, new EgoRect(170f, 590f, 1260f, 104f), vp, actions: actions);
        EgoDialogueResponsesMenu.Render(ui, state, new EgoRect(160f, 100f, 1280f, 440f));
        Assert.True(ui.DrawBuffer.Commands.Length > 10);
        Assert.Equal(0, avatarCalls);
        Assert.DoesNotContain(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Image && c.TextureId == 777UL);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Text && c.FontSize >= 20f && c.Bold);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Text && MathF.Abs(c.FontSize - 15.0f) < 0.05f && c.FillColor == EgoColor.White);

        // 2. NVL Fullscreen Mode (avatar + drop-cap white speaker name)
        state.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
        ui.BeginFrame(input);
        EgoDialogueBalloon.Render(ui, state, default, vp, actions: actions);
        Assert.True(ui.DrawBuffer.Commands.Length > 5);
        Assert.True(avatarCalls >= 1);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Image && c.TextureId == 777UL);

        // 3. VN Backlog Modal (avatar + drop-cap white speaker name)
        state.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
        state.BacklogOpen = true;
        ui.BeginFrame(input);
        EgoDialogueBacklogView.Render(ui, state, vp, resolveSpeakerAvatar: FakeAvatarResolver);
        Assert.True(ui.DrawBuffer.Commands.Length > 5);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Image && c.TextureId == 777UL);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Text && MathF.Abs(c.FontSize - 12.6f) < 0.05f && c.FillColor == EgoColor.White);
    }

    [Fact]
    public void EgoUi_TryConsumePointerRelease_PreventsSameFrameModalSelfDismissal()
    {
        var ui = new EgoUi();
        var state = new EgoDialogueState();
        state.SetLine(EgoDialogueParser.ParseLine("星辉决斗场灯火通明。", id: "l1", character: "艾莉亚"), instant: true);

        var vp = new EgoRect(0f, 0f, 1600f, 900f);
        var input = new EgoInputFrame
        {
            ViewportSize = new EgoVec2(1600f, 900f),
            DeltaTime = 1f / 60f,
            PointerPos = new EgoVec2(1200f, 24f), // Outside centered backlog modal!
            PointerReleased = true,
        };

        ui.BeginFrame(input);
        Assert.False(ui.PointerReleaseConsumedThisFrame);

        // Simulate clicking a top-bar button at (1200, 24) that opens the Backlog modal in this frame
        Assert.True(ui.TryConsumePointerRelease());
        Assert.True(ui.PointerReleaseConsumedThisFrame);
        Assert.False(ui.Input.PointerReleased);
        state.BacklogOpen = true;

        // Render modal later in the SAME frame: must NOT self-dismiss from the already-consumed release!
        EgoDialogueBacklogView.Render(ui, state, vp);
        Assert.True(state.BacklogOpen);

        // Next frame: an unconsumed release OUTSIDE the modal closes it cleanly!
        ui.BeginFrame(input);
        Assert.False(ui.PointerReleaseConsumedThisFrame);
        EgoDialogueBacklogView.Render(ui, state, vp);
        Assert.False(state.BacklogOpen);
    }

    [Fact]
    public void Parser_ResolvesEraScriptDollarInterpolation_NestedInlineIf_And_StaticIdTag()
    {
        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "你好，${player_name}！[if has_pass][if vip]欢迎莅临星辉贵宾席！[else]请进决斗席！[/if][else]请先登记通行证。[/if] [ID:kojo_greet_01] [#mood=smile #pos=center]",
            id: "erk_10",
            character: "艾莉亚",
            variableResolver: k => k == "player_name" ? "玩家" : null,
            conditionEvaluator: expr => expr is "has_pass" or "vip");

        Assert.Equal("你好，玩家！欢迎莅临星辉贵宾席！", line.PlainText);
        Assert.Equal("kojo_greet_01", line.StaticId);
        Assert.Equal("smile", line.ExpressionTag);
        Assert.Equal("center", line.PortraitSlotTag);
    }

    [Fact]
    public async Task SessionController_HandlesLifecycle_AntiFlickerMutationHideCooldown_And_AsyncInlineDirectiveGate()
    {
        var tcsInline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fakeBackend = new FakeEraDialogueBackend(tcsInline.Task);
        using var session = new EgoDialogueSessionController(backend: fakeBackend);
        session.State.Config.SecondsPerStep = 0.01f;
        session.State.Config.MutationHideCooldownSeconds = 0.10f;

        var passedCues = new List<string>();
        var mutations = new List<EgoDialogueMutationInfo>();
        bool started = false;
        bool ended = false;

        session.DialogueStarted += (_, _) => started = true;
        session.PassedCue += cue => passedCues.Add(cue);
        session.Mutated += m => mutations.Add(m);
        session.DialogueEnded += _ => ended = true;

        session.NotifyStarted("scripts/kojo/starlight_vn_theater.erk", "vn_theater");
        session.NotifyPassedCue("route_coffee");
        session.Tick(0.01f);

        Assert.True(started);
        Assert.Contains("route_coffee", passedCues);

        // 1. Blocking @DO wait(...) hide cooldown: stays visible for brief <0.10s mutations (zero flicker), hides at >=0.10s
        session.NotifyBlockingMutationStarted("erk_1", "wait", "0.5");
        session.Tick(0.04f);
        Assert.False(session.IsBalloonTemporarilyHidden);
        session.Tick(0.08f);
        Assert.True(session.IsBalloonTemporarilyHidden);

        // 2. Receiving next EraScript line immediately unhides balloon; inline blocking [do async_fx()] pauses typewriter!
        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            rawText: "准备[do async_fx()]抽卡！",
            id: "erk_2",
            character: "艾莉亚");
        session.NotifyLine(line);
        session.Tick(0.05f); // Reaches char index 2 -> triggers [do async_fx()] -> suspends typewriter!

        Assert.False(session.IsBalloonTemporarilyHidden);
        Assert.True(session.State.IsTyping);
        Assert.True(session.State.IsAwaitingMutation);
        Assert.Equal(2, session.State.VisibleCharacters);
        Assert.Contains(mutations, m => m.IsInline && m.Expression == "async_fx()");

        // Complete async host task -> main-thread pump resumes typewriter to completion!
        tcsInline.SetResult();
        await Task.Delay(25);
        session.Tick(0.08f);
        Assert.False(session.State.IsAwaitingMutation);
        Assert.False(session.State.IsTyping);
        Assert.Equal(line.PlainText.Length, session.State.VisibleCharacters);

        session.NotifyEnded();
        session.Tick(0.01f);
        Assert.True(ended);
    }

    [Fact]
    public void SpatialBubbles_ConcurrentChorus_ActionPrompts_ResponsesFocus_And_DebuggerView_RenderCleanly()
    {
        var ui = new EgoUi();
        using var session = new EgoDialogueSessionController();
        session.NotifyStarted("scripts/kojo/starlight_vn_theater.erk", "vn_theater_start");
        session.UpdateStateGroups(
        [
            new EgoDialogueStateGroup("master", "MASTER", [("player_name", "玩家", "string"), ("dp", "540", "int")]),
            new EgoDialogueStateGroup("target", "TARGET", [("aria.favor", "85", "int")]),
        ]);

        var coLine = EgoDialogueParser.ParseLine("算我一个，一起迎战吧！", id: "co_1", character: "星辉前锋·雷欧", accentHex: "#38BDF8", speakerKey: "leon");
        var mainLine = EgoDialogueParser.ParseLine(
            rawText: "星辉同调，全员列阵！",
            id: "main_1",
            character: "星辉导师·艾莉亚",
            accentHex: "#F5C451",
            speakerKey: "aria",
            concurrentLines: [coLine],
            responses:
            [
                new EgoDialogueResponse { Id = "hidden_opt", IsAllowed = false, Text = "隐藏分支", Tags = ["hide_if=true"] },
                new EgoDialogueResponse { Id = "locked_opt", IsAllowed = false, ConditionAsText = "需口碑 ≥ 500", Text = "锁定分支", Tags = ["show_if=true"] },
                new EgoDialogueResponse { Id = "go_duel", IsAllowed = true, Text = "立刻展开决斗！" },
            ]);

        var focusedIds = new List<string>();
        session.State.ResponseFocused += r => focusedIds.Add(r.Id);

        session.NotifyLine(mainLine, instant: true);
        session.Tick(0.016f);

        var markers = new EgoDialogueMarkerRegistry();
        markers.SetMarker("aria", new EgoVec2(520f, 360f));
        markers.SetMarker("leon", new EgoVec2(980f, 340f));

        var actionables = new EgoDialogueActionableRegistry();
        actionables.SetTarget(new EgoDialogueActionableTarget(
            Id: "npc_aria",
            EventOrKojoName: "vn_theater",
            SpeakerName: "星辉导师·艾莉亚",
            PromptLabel: "交谈",
            WorldPosition: new EgoVec2(100f, 100f),
            ScreenPosition: new EgoVec2(520f, 300f),
            InteractionRadius: 80f,
            AccentHex: "#F5C451"));

        Assert.True(actionables.TryFindNearest(new EgoVec2(130f, 120f), out EgoDialogueActionableTarget nearest));
        Assert.Equal("npc_aria", nearest.Id);
        Assert.False(actionables.TryFindNearest(new EgoVec2(500f, 500f), out _));

        var vp = new EgoRect(0f, 0f, 1600f, 900f);
        ui.BeginFrame(new EgoInputFrame { ViewportSize = new EgoVec2(1600f, 900f), DeltaTime = 1f / 60f });

        // 1. Classic ADV Balloon with ConcurrentLines subline + ResponsesMenu auto-focusing first allowed option!
        EgoDialogueBalloon.Render(ui, session.State, new EgoRect(170f, 600f, 1260f, 140f), vp);
        EgoDialogueResponsesMenu.Render(ui, session.State, new EgoRect(160f, 140f, 1280f, 380f));
        Assert.Equal(1, session.State.FocusedResponseIndex); // index 0 in visible is locked_opt, index 1 is go_duel!
        Assert.Contains("go_duel", focusedIds);

        // 2. Multi-speaker 2D/3D spatial bubbles + proximity action prompt + EraScript live debugger view
        EgoRect primaryBubble = EgoDialogueSpatialBubble.RenderAllForActiveLine(ui, session.State, markers, vp, new EgoVec2(600f, 400f));
        Assert.True(primaryBubble.Width >= 168f && primaryBubble.Height >= 54f);
        Assert.False(EgoDialogueActionPrompt.Render(ui, in nearest, vp));
        EgoDialogueDebuggerView.Render(ui, session, new EgoRect(80f, 80f, 820f, 360f));
        Assert.True(ui.DrawBuffer.Commands.Length > 35);
    }

    [Fact]
    public void EraScriptHighlighter_TokenizesInlineKojoTags_Placeholders_And_ShorthandExpressions()
    {
        IEgoSyntaxHighlighter hl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.EraScript);
        var tokens = new List<EgoSyntaxToken>();

        hl.TokenizeLine("    aria.smile: 欢迎来到[color=#F5C451]星辉城[/color]，${player_name}！[-]{greeting} [ID:k_01] [#mood=smile]", 0, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Speaker);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Property);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Interpolation);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Directive);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Comment); // [ID:k_01]
    }

    private sealed class FakeEraDialogueBackend(Task pendingInlineTask) : IEgoDialogueBackend
    {
        public bool IsActive => true;
        public Task AdvanceAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SelectChoiceAsync(string choiceId, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask ExecuteInlineDirectiveAsync(EgoDialogueInlineMutation directive, CancellationToken ct = default)
            => new(pendingInlineTask);
        public void Stop() { }
    }
}
