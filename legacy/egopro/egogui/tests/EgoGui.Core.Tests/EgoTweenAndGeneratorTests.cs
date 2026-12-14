using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

[EgoTweenTarget]
public partial struct TestCardPose
{
    public float X;
    public float Y;
    public float Scale;
    public EgoVec2 Tilt;
    public EgoColor Tint;
    public EgoRect Bounds;
}

public enum TestAiLevel
{
    Normal,
    Tactical,
    Ace,
}

[EgoAutoForm(Title = "Duelist Inspector", Gap = 8f)]
public partial class TestInspectorModel
{
    [EgoField(Group = "基础设置", Label = "角色名称", Placeholder = "输入名称")]
    public string Name = "Aria";

    [EgoField(Group = "基础设置", Label = "启用热重载")]
    public bool HotReload = true;

    [EgoField(Group = "基础设置", Label = "AI 难度")]
    public TestAiLevel AiLevel = TestAiLevel.Tactical;

    [EgoField(Group = "数值与旋钮", Label = "初始 LP", Min = 1000, Max = 16000, Step = 500)]
    public int StartingLp = 8000;

    [EgoField(Group = "数值与旋钮", Label = "镜头阻尼", Min = 0f, Max = 100f, Suffix = "%", Widget = EgoFieldWidget.Knob)]
    public float CameraDamping = 65f;

    [EgoField(Group = "数值与旋钮", Label = "星级评分", Max = 5f, Widget = EgoFieldWidget.Rating)]
    public float StarRating = 4f;

    [EgoField(Group = "外观与脚本", Label = "主题代表色")]
    public EgoColor AccentColor = EgoColor.FromHex("#38BDF8");

    [EgoField(Group = "外观与脚本", Label = "标签列表")]
    public List<string> Tags = ["starlight", "duelist"];

    [EgoField(Group = "外观与脚本", Label = "触发脚本", Language = "EraScript", Widget = EgoFieldWidget.Code)]
    public string ScriptSnippet = "@EVENT(\"hello\")\naria.smile: Hi!";

    [EgoIgnoreField]
    public string InternalSecret = "ignored";
}

public sealed class EgoTweenAndGeneratorTests
{
    [Fact]
    public void Easing_AllStandardCurves_EndpointsAndOvershootAccurate()
    {
        foreach (EgoEase ease in Enum.GetValues<EgoEase>())
        {
            Assert.Equal(0f, EgoEasing.Evaluate(ease, 0f), 4);
            Assert.Equal(1f, EgoEasing.Evaluate(ease, 1f), 4);
            float mid = EgoEasing.Evaluate(ease, 0.5f);
            Assert.True(float.IsFinite(mid), $"Ease {ease} returned non-finite value at t=0.5");
        }

        // OutBack should overshoot above 1.0 around t=0.7
        Assert.True(EgoEasing.Evaluate(EgoEase.OutBack, 0.7f) > 1f);
        // OutCubic starts faster than Linear
        Assert.True(EgoEasing.Evaluate(EgoEase.OutCubic, 0.25f) > 0.25f);
        // InCubic starts slower than Linear
        Assert.True(EgoEasing.Evaluate(EgoEase.InCubic, 0.25f) < 0.25f);
        // CSS CubicBezier Material Standard (0.2, 0, 0, 1)
        Assert.Equal(0f, EgoEasing.CubicBezier(0.2f, 0f, 0f, 1f, 0f), 4);
        Assert.Equal(1f, EgoEasing.CubicBezier(0.2f, 0f, 0f, 1f, 1f), 4);
        Assert.True(EgoEasing.CubicBezier(0.2f, 0f, 0f, 1f, 0.3f) > 0.5f);
    }

    [Fact]
    public void UseTween_FloatVec2ColorRect_SmoothlyInterpolatesAndSettlesToIdle()
    {
        var ui = new EgoUi();
        float targetF = 0f;
        var targetV = new EgoVec2(0f, 0f);
        var targetC = EgoColor.FromRgba(20, 40, 60, 255);
        var targetR = new EgoRect(0f, 0f, 100f, 50f);

        float lastF = 0f;
        EgoVec2 lastV = default;
        EgoColor lastC = default;
        EgoRect lastR = default;

        void Frame(float dt)
        {
            var inp = EgoInputFrame.Create(640f, 480f, dt);
            ui.BeginFrame(inp);
            using (ui.Div("box").Size(200f, 100f))
            {
                lastF = ui.UseTween(targetF, 0.20f, EgoEase.OutCubic);
                lastV = ui.UseTween(targetV, 0.20f, EgoEase.OutCubic);
                lastC = ui.UseTween(targetC, 0.20f, EgoEase.OutCubic);
                lastR = ui.UseTween(targetR, 0.20f, EgoEase.OutCubic);
            }
            ui.EndFrame();
        }

        // Frame 1: snaps immediately to initial target (first-mount hooks mark frame dirty; Frame 2 is Idle)
        Frame(0.016f);
        Assert.Equal(0f, lastF, 3);
        Frame(0.016f);
        Assert.Equal(EgoFrameStatus.Idle, ui.LastFrameStatus);

        // Retarget!
        targetF = 100f;
        targetV = new EgoVec2(200f, -80f);
        targetC = EgoColor.FromRgba(220, 180, 100, 255);
        targetR = new EgoRect(40f, 20f, 300f, 150f);

        // Halfway through 0.20s -> must be between start and target, and frame status must be Active
        Frame(0.05f);
        Assert.Equal(EgoFrameStatus.Active, ui.LastFrameStatus);
        Assert.InRange(lastF, 20f, 95f);
        Assert.InRange(lastV.X, 40f, 190f);
        Assert.InRange(lastC.R, 40, 215);
        Assert.InRange(lastR.Width, 120f, 295f);

        // Advance past duration -> reaches exact target and returns to Idle
        for (int i = 0; i < 6; i++)
            Frame(0.05f);

        Assert.Equal(100f, lastF, 3);
        Assert.Equal(200f, lastV.X, 2);
        Assert.Equal(-80f, lastV.Y, 2);
        Assert.Equal(220, lastC.R);
        Assert.Equal(300f, lastR.Width, 2);
        Assert.Equal(EgoFrameStatus.Idle, ui.LastFrameStatus);
    }

    [Fact]
    public void UseMountTween_And_UseLoopTween_AnimateProperly()
    {
        var ui = new EgoUi();
        float mountVal = 0f;
        float pingPongVal = 0f;

        void Frame(float dt)
        {
            ui.BeginFrame(EgoInputFrame.Create(400f, 300f, dt));
            using (ui.Div("anim_box").Size(120f, 80f))
            {
                mountVal = ui.UseMountTween(0f, 1f, 0.20f, EgoEase.Linear);
                pingPongVal = ui.UseLoopTween(0f, 10f, 0.20f, EgoEase.Linear, EgoTweenLoopMode.PingPong);
            }
            ui.EndFrame();
        }

        Frame(0.05f); // t=0.05 => mount=0.25, pingPong=2.5
        Assert.InRange(mountVal, 0.2f, 0.3f);
        Assert.InRange(pingPongVal, 2.0f, 3.0f);
        Assert.Equal(EgoFrameStatus.Active, ui.LastFrameStatus);

        Frame(0.10f); // t=0.15 => mount=0.75, pingPong=7.5
        Assert.InRange(mountVal, 0.7f, 0.8f);
        Assert.InRange(pingPongVal, 7.0f, 8.0f);

        Frame(0.10f); // t=0.25 => mount=1.0, pingPong bounces back to 7.5!
        Assert.Equal(1f, mountVal, 3);
        Assert.InRange(pingPongVal, 7.0f, 8.0f);
    }

    [Fact]
    public void TweenTimeline_MultiStep_Delay_And_PingPong_WorkCorrectly()
    {
        var tl = new EgoTweenTimeline(0f)
            .To(100f, 0.10f, EgoEase.Linear)
            .Delay(0.10f)
            .To(0f, 0.10f, EgoEase.Linear);

        Assert.Equal(0.30f, tl.TotalDuration, 3);
        Assert.InRange(tl.Update(0.05f), 49f, 51f);
        Assert.InRange(tl.Update(0.10f), 99f, 101f); // inside delay
        Assert.InRange(tl.Update(0.10f), 49f, 51f);  // coming back down
        Assert.Equal(0f, tl.Update(0.10f), 3);
        Assert.True(tl.IsCompleted);

        tl.SetLoop(EgoTweenLoopMode.PingPong).Restart();
        Assert.False(tl.IsCompleted);
        tl.Pause();
        float pausedVal = tl.Update(0.05f);
        Assert.Equal(0f, pausedVal, 3);
    }

    [Fact]
    public void NodeTransition_SmoothlyInterpolatesHoverColorAndScale()
    {
        var ui = new EgoUi();

        void Frame(float px, float py, float dt)
        {
            var inp = EgoInputFrame.Create(400f, 300f, dt);
            inp.PointerPos = new EgoVec2(px, py);
            ui.BeginFrame(inp);
            using (ui.Div("btn").Size(160f, 50f)
                .Bg(EgoColor.FromRgba(20, 20, 30, 255))
                .HoverBg(EgoColor.FromRgba(220, 220, 240, 255))
                .HoverScale(1.10f)
                .Transition(0.20f, EgoEase.OutCubic)
                .Interactive())
            {
            }
            ui.EndFrame();
        }

        // Initial idle frame outside button
        Frame(350f, 250f, 0.016f);
        // Move pointer over button -> transition starts smoothly
        Frame(40f, 25f, 0.04f);
        Assert.Equal(EgoFrameStatus.Active, ui.LastFrameStatus);

        // Find the rect draw command for the button
        EgoDrawCmd? rectCmd = null;
        for (int i = 0; i < ui.DrawBuffer.Commands.Length; i++)
        {
            if (ui.DrawBuffer.Commands[i].Kind == EgoDrawCmdKind.SdfRect)
            {
                rectCmd = ui.DrawBuffer.Commands[i];
                break;
            }
        }
        Assert.NotNull(rectCmd);
        // Mid-transition color must be smoothly between 20 and 220 (not stiff instant jump!)
        Assert.InRange(rectCmd!.Value.FillColor.R, 30, 210);
        // Mid-transition scale must widen rect beyond 160px
        Assert.True(rectCmd.Value.Rect.Width > 160.5f && rectCmd.Value.Rect.Width < 176f);
    }

    [Fact]
    public void SourceGenerated_EgoTweenTarget_LerpsAndAllocatesZeroBytesSteadyState()
    {
        var ui = new EgoUi();
        var startPose = new TestCardPose
        {
            X = 0f,
            Y = 0f,
            Scale = 1f,
            Tilt = EgoVec2.Zero,
            Tint = EgoColor.FromRgba(0, 0, 0, 255),
            Bounds = new EgoRect(0f, 0f, 100f, 140f),
        };
        var endPose = new TestCardPose
        {
            X = 200f,
            Y = 100f,
            Scale = 1.5f,
            Tilt = new EgoVec2(10f, -10f),
            Tint = EgoColor.FromRgba(200, 100, 50, 255),
            Bounds = new EgoRect(20f, 10f, 200f, 280f),
        };

        // Direct generated Lerp & ApproximatelyEquals
        var mid = TestCardPose.Lerp(in startPose, in endPose, 0.5f);
        Assert.Equal(100f, mid.X, 2);
        Assert.Equal(1.25f, mid.Scale, 2);
        Assert.Equal(5f, mid.Tilt.X, 2);
        Assert.Equal(150f, mid.Bounds.Width, 2);
        Assert.True(TestCardPose.ApproximatelyEquals(in endPose, in endPose));
        Assert.False(TestCardPose.ApproximatelyEquals(in startPose, in endPose));

        // Generated ui.UseTween(in TestCardPose)
        TestCardPose target = startPose;
        TestCardPose current = default;

        void Frame(float dt)
        {
            ui.BeginFrame(EgoInputFrame.Create(600f, 400f, dt));
            using (ui.Div("card").Size(100f, 140f))
            {
                current = ui.UseTween(in target, 0.20f, EgoEase.OutCubic);
            }
            ui.EndFrame();
        }

        // Warmup & animate
        Frame(0.016f);
        target = endPose;
        Frame(0.05f);
        Assert.InRange(current.X, 40f, 190f);
        Assert.Equal(EgoFrameStatus.Active, ui.LastFrameStatus);

        for (int i = 0; i < 6; i++)
            Frame(0.05f);

        Assert.Equal(200f, current.X, 2);
        Assert.Equal(EgoFrameStatus.Idle, ui.LastFrameStatus);

        // Warmup past .NET Tiered PGO 30-call promotion threshold, then verify strict 0-byte steady-state GC allocation
        for (int i = 0; i < 40; i++)
            Frame(0.016f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++)
            Frame(0.016f);
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
    }

    [Fact]
    public void SourceGenerated_EgoAutoForm_RendersAllFieldGroupsAndWidgetsWithoutErrors()
    {
        var ui = new EgoUi();
        var model = new TestInspectorModel();

        ui.BeginFrame(EgoInputFrame.Create(800f, 900f, 0.016f));
        bool changed = model.RenderEgoForm(ui, "test_insp", width: 520f);
        ui.EndFrame();

        Assert.False(changed);
        Assert.True(ui.Arena.Count > 20, $"Expected generated form to emit rich node tree, got {ui.Arena.Count}");
        Assert.True(ui.DrawBuffer.Commands.Length > 20);
    }
}
