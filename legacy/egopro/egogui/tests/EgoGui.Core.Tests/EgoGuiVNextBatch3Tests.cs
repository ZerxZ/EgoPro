using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiVNextBatch3Tests
{
    [Fact]
    public void EgoRect_ExpandForTouch_OnlyExpandsSmallTargetsOnTouch()
    {
        var small = new EgoRect(100f, 50f, 24f, 24f);

        // Desktop pointer leaves geometry untouched
        Assert.Equal(small, small.ExpandForTouch(isTouch: false));

        // Touch expands symmetrically around center to 48x48
        var expanded = small.ExpandForTouch(isTouch: true);
        Assert.Equal(48f, expanded.Width, precision: 3);
        Assert.Equal(48f, expanded.Height, precision: 3);
        Assert.Equal(small.Center.X, expanded.Center.X, precision: 3);
        Assert.Equal(small.Center.Y, expanded.Center.Y, precision: 3);

        // Targets already >= 48x48 stay unchanged
        var large = new EgoRect(10f, 10f, 80f, 52f);
        Assert.Equal(large, large.ExpandForTouch(isTouch: true));
    }

    [Fact]
    public void LayoutSolver_TouchHitSlop_HitsNearSmallButton_WithoutStealingExactVisualHits()
    {
        var ui = new EgoUi();
        EgoId idA = default, idB = default;

        void RenderPair(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);
            using (ui.Div("root").Size(400f, 200f))
            {
                using (var a = ui.Div("btn_a").Position(EgoPosition.Absolute).Inset(60f, 100f).Size(32f, 28f).Interactive())
                    idA = a.Id;
                using (var b = ui.Div("btn_b").Position(EgoPosition.Absolute).Inset(60f, 136f).Size(32f, 28f).Interactive())
                    idB = b.Id;
            }
            ui.EndFrame();
        }

        // 1. Desktop mouse at (116, 52) — 8px above btn_a (y=60..88) — MUST miss
        var mouseMiss = EgoInputFrame.Create(400f, 200f);
        mouseMiss.Modality = EgoInputModality.MouseKeyboard;
        mouseMiss.PointerPos = new EgoVec2(116f, 52f);
        RenderPair(mouseMiss);
        Assert.False(ui.HoveredId.IsValid);

        // 2. Touch at (116, 52) — 8px above btn_a (within 48dp slop: y=50..98) — MUST hit btn_a!
        var touchSlopHit = EgoInputFrame.Create(400f, 200f);
        touchSlopHit.Modality = EgoInputModality.Touch;
        touchSlopHit.PointerPos = new EgoVec2(116f, 52f);
        RenderPair(touchSlopHit);
        Assert.Equal(idA, ui.HoveredId);

        // 3. Touch directly inside btn_a right edge (130, 74) — also inside btn_b's 48dp slop (x=128..176) —
        //    exact visual hit on btn_a MUST win and NEVER be stolen by btn_b!
        var touchExactA = EgoInputFrame.Create(400f, 200f);
        touchExactA.Modality = EgoInputModality.Touch;
        touchExactA.PointerPos = new EgoVec2(130f, 74f);
        RenderPair(touchExactA);
        Assert.Equal(idA, ui.HoveredId);
    }

    [Fact]
    public void LayoutSolver_TouchHitSlop_RespectsBlockingModalLayer()
    {
        var ui = new EgoUi();
        EgoId underId = default;

        void RenderWithModal(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);
            using (ui.Div("root").Size(400f, 200f))
            {
                using (var u = ui.Div("under_btn").Position(EgoPosition.Absolute).Inset(60f, 100f).Size(32f, 24f).Interactive())
                    underId = u.Id;
                using (ui.Div("modal_scrim").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(400f, 200f).ZIndex(100).CapturePointer())
                {
                }
            }
            ui.EndFrame();
        }

        var touch = EgoInputFrame.Create(400f, 200f);
        touch.Modality = EgoInputModality.Touch;
        touch.PointerPos = new EgoVec2(116f, 52f); // Inside under_btn's slop, but underneath modal_scrim!
        RenderWithModal(touch);

        Assert.NotEqual(underId, ui.HoveredId);
        Assert.True(ui.WantCaptureMouse);
    }

    [Fact]
    public void DialogueBalloon_CompactToolbarOnly_HidesFullVnPlaybackControls()
    {
        var ui = new EgoUi();
        var dlg = new EgoDialogueState();
        dlg.SetLine(new EgoDialogueLine
        {
            Id = "l1",
            Character = "星光导师",
            PlainText = "测试渐进式工具栏显示。",
            Tags = ["mood=smile"],
        }, instant: true);

        bool HasTextLabel(string target)
        {
            var cmds = ui.DrawBuffer.Commands;
            for (int i = 0; i < cmds.Length; i++)
            {
                if (cmds[i].Kind == EgoDrawCmdKind.Text && ui.TextArena.GetSpan(cmds[i].Text).SequenceEqual(target.AsSpan()))
                    return true;
            }
            return false;
        }

        var vp = new EgoRect(0f, 0f, 1280f, 720f);
        var box = new EgoRect(40f, 520f, 1200f, 118f);

        // Compact mode (normal SLG exploration): only [VN剧场] + [回顾]
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        EgoDialogueBalloon.Render(ui, dlg, box, vp, actions: new EgoDialogueBalloonActions
        {
            OnToggleStoryTheater = static () => { },
            StoryTheaterLabel = "VN剧场",
            CompactToolbarOnly = true,
        });
        Assert.True(HasTextLabel("VN剧场"));
        Assert.True(HasTextLabel("回顾"));
        Assert.False(HasTextLabel("AUTO"));
        Assert.False(HasTextLabel("SKIP"));
        Assert.False(HasTextLabel("NVL"));
        Assert.False(HasTextLabel("隐藏"));
        ui.EndFrame();

        // Full VN Theater mode: shows all playback controls
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        EgoDialogueBalloon.Render(ui, dlg, box, vp, actions: new EgoDialogueBalloonActions
        {
            OnToggleStoryTheater = static () => { },
            StoryTheaterLabel = "退出剧场",
            StoryTheaterActive = true,
            CompactToolbarOnly = false,
        });
        Assert.True(HasTextLabel("退出剧场"));
        Assert.True(HasTextLabel("回顾"));
        Assert.True(HasTextLabel("AUTO"));
        Assert.True(HasTextLabel("SKIP"));
        Assert.True(HasTextLabel("NVL"));
        Assert.True(HasTextLabel("隐藏"));
        ui.EndFrame();
    }
}
