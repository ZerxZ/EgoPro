using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiGameUiUxPhase4Tests
{
    private sealed class LargeText : IEgoTextMeasurer
    {
        public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth) =>
            DefaultTextMeasurer.Instance.MeasureText(text, 2 * fontSize, bold, maxWidth);
    }

    [Fact]
    public void Ellipsis_ReservesScaledLineHeight_BeforeTheNextLabel()
    {
        var ui = new EgoUi(new LargeText());
        ui.BeginFrame(EgoInputFrame.Create(800, 600));
        EgoId first, second;
        using (ui.Column("panel").Size(160, 300).Gap(4))
        {
            first = ui.Label("heading", "超长标题应该在一行内显示").FontSize(16).Ellipsis().Id;
            second = ui.Label("detail", "详情").FontSize(16).Id;
        }
        ui.EndFrame();
        float lineHeight = ui.MeasureText("标题", 16).Y;
        Assert.Equal(lineHeight, ui.GetLastRect(first).Height, 2);
        Assert.True(ui.GetLastRect(second).Y >= ui.GetLastRect(first).Y + lineHeight + 4f);
    }

    [Fact]
    public void ConfirmAfterPointerClick_RevealsFocusBeforeActivating()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        EgoId button = default;
        void Frame(EgoInputFrame input)
        {
            ui.BeginFrame(input);
            using (var control = ui.Div("button").Size(160, 60).Interactive())
                button = control.Id;
            ui.EndFrame();
            nav.Update(ui);
        }

        var pointer = EgoInputFrame.Create(800, 600);
        pointer.PointerPos = new EgoVec2(40, 30);
        Frame(pointer);
        pointer.PointerPressed = pointer.PointerDown = true;
        Frame(pointer);
        pointer.PointerPressed = pointer.PointerDown = false;
        pointer.PointerReleased = true;
        Frame(pointer);
        Assert.Equal(button, nav.FocusedId);
        Assert.False(ui.FocusRingVisible);

        var confirm = EgoInputFrame.Create(800, 600);
        confirm.Modality = EgoInputModality.Gamepad;
        confirm.NavAccept = true;
        Frame(confirm);
        Assert.True(ui.FocusRingVisible);
        Assert.False(nav.ActivatedId.IsValid);
        Frame(confirm);
        Assert.Equal(button, nav.ActivatedId);
    }

    private enum NestedModalLayer : byte
    {
        None = 0,
        Settings = 1,
        FontPicker = 2,
    }

    [Fact]
    public void Gamepad_InitialFocusOnOpen_PrefersPrimaryButton_AndNeverStrandsOnCancel()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        EgoId idBack = default, idPrimaryStart = default, idOptions = default;
        bool primaryClicked = false;

        void RenderMenu(EgoInputFrame frame)
        {
            primaryClicked = false;
            ui.BeginFrame(frame);
            using (ui.Column("menu").Size(640f, 480f).Pad(24f).Gap(16f))
            {
                using (var b = ui.Div("btn_back").Size(44f, 44f).Interactive())
                    idBack = b.Id;
                using (var p = ui.Div("btn_primary_start").Size(240f, 52f).Interactive().InitialFocus())
                {
                    idPrimaryStart = p.Id;
                    primaryClicked = p.Clicked();
                }
                using (var o = ui.Div("btn_options").Size(240f, 48f).Interactive())
                    idOptions = o.Id;
            }
            ui.EndFrame();
            nav.Update(ui);
        }

        // Frame 1: Opening screen in Gamepad mode immediately focuses PreferredInitialFocus CTA (NOT top-left back icon!)
        var openFrame = EgoInputFrame.Create(1280f, 720f);
        openFrame.Modality = EgoInputModality.Gamepad;
        RenderMenu(openFrame);

        Assert.NotEqual(idBack, nav.FocusedId);
        Assert.Equal(idPrimaryStart, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);

        // Frame 2: Pressing Gamepad B (NavCancel) or Escape on root menu NEVER wipes FocusedId to default!
        var cancelFrame = EgoInputFrame.Create(1280f, 720f);
        cancelFrame.Modality = EgoInputModality.Gamepad;
        cancelFrame.NavCancel = true;
        RenderMenu(cancelFrame);

        Assert.Equal(idPrimaryStart, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);

        // Frame 3: Down moves to Options, then NavAccept activates primary after Up
        var downFrame = EgoInputFrame.Create(1280f, 720f);
        downFrame.Modality = EgoInputModality.Gamepad;
        downFrame.NavDir = EgoNavDir.Down;
        RenderMenu(downFrame);
        Assert.Equal(idOptions, nav.FocusedId);

        var upFrame = EgoInputFrame.Create(1280f, 720f);
        upFrame.Modality = EgoInputModality.Gamepad;
        upFrame.NavDir = EgoNavDir.Up;
        RenderMenu(upFrame);
        Assert.Equal(idPrimaryStart, nav.FocusedId);

        var acceptFrame = EgoInputFrame.Create(1280f, 720f);
        acceptFrame.Modality = EgoInputModality.Gamepad;
        acceptFrame.NavAccept = true;
        RenderMenu(acceptFrame);

        var settleFrame = EgoInputFrame.Create(1280f, 720f);
        settleFrame.Modality = EgoInputModality.Gamepad;
        RenderMenu(settleFrame);
        Assert.True(primaryClicked);
    }

    [Fact]
    public void NestedModals_ScreenStackAndFocusTrap_PopsOnlyTopLayer_AndRestoresExactOriginFocus()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        var stack = new EgoScreenStack<NestedModalLayer>(baseZIndex: 100, zStep: 20);

        EgoId idPlay = default, idOpenSettings = default;
        EgoId idSetAudio = default, idSetFont = default;
        EgoId idFont100 = default, idFont200 = default;

        void RenderLayeredUi(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);

            // Base Lobby layer
            using (ui.Row("lobby").Size(800f, 80f).Pad(16f).Gap(16f))
            {
                using (var p = ui.Div("lobby_play").Size(160f, 48f).Interactive()) idPlay = p.Id;
                using (var s = ui.Div("lobby_settings").Size(160f, 48f).Interactive()) idOpenSettings = s.Id;
            }

            // Layer 1: Settings Modal
            if (stack.IsOpen(NestedModalLayer.Settings))
            {
                int z = stack.GetZIndex(NestedModalLayer.Settings);
                using (ui.Div("settings_modal").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(1280f, 720f).ZIndex(z).CapturePointer())
                {
                    using (ui.Column("settings_col").Position(EgoPosition.Absolute).Inset(120f, 200f).Gap(14f))
                    {
                        using (var a = ui.Div("opt_audio").Size(320f, 48f).Interactive()) idSetAudio = a.Id;
                        using (var f = ui.Div("opt_font").Size(320f, 48f).Interactive()) idSetFont = f.Id;
                    }
                }
            }

            // Layer 2: Nested Font Scale Picker Modal (on top of Settings!)
            if (stack.IsOpen(NestedModalLayer.FontPicker))
            {
                int z = stack.GetZIndex(NestedModalLayer.FontPicker);
                using (ui.Div("picker_modal").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(1280f, 720f).ZIndex(z).CapturePointer())
                {
                    using (ui.Column("picker_col").Position(EgoPosition.Absolute).Inset(180f, 360f).Gap(12f))
                    {
                        using (var r1 = ui.Div("font_100").Size(280f, 48f).Interactive()) idFont100 = r1.Id;
                        using (var r2 = ui.Div("font_200").Size(280f, 48f).Interactive().InitialFocus()) idFont200 = r2.Id;
                    }
                }
            }

            ui.EndFrame();
            nav.Update(ui);
        }

        EgoInputFrame MakePadFrame(EgoNavDir dir = EgoNavDir.None, bool cancel = false)
        {
            var f = EgoInputFrame.Create(1280f, 720f);
            f.Modality = EgoInputModality.Gamepad;
            f.NavDir = dir;
            f.NavCancel = cancel;
            return f;
        }

        // 1. Focus lobby_settings on base screen
        RenderLayeredUi(MakePadFrame());
        Assert.Equal(idPlay, nav.FocusedId);
        RenderLayeredUi(MakePadFrame(EgoNavDir.Right));
        Assert.Equal(idOpenSettings, nav.FocusedId);

        // 2. Push Settings modal (recording idOpenSettings), navigate down to opt_font
        stack.Push(NestedModalLayer.Settings, nav.FocusedId);
        RenderLayeredUi(MakePadFrame());
        Assert.Equal(idSetAudio, nav.FocusedId);
        RenderLayeredUi(MakePadFrame(EgoNavDir.Down));
        Assert.Equal(idSetFont, nav.FocusedId);

        // 3. Push nested FontPicker modal (recording idSetFont) -> auto-focuses selected 200% option & traps Tab!
        stack.Push(NestedModalLayer.FontPicker, nav.FocusedId);
        RenderLayeredUi(MakePadFrame());
        Assert.Equal(idFont200, nav.FocusedId);

        var tabFrame = MakePadFrame();
        tabFrame.PressedKey = EgoKey.Tab;
        RenderLayeredUi(tabFrame);
        Assert.Equal(idFont100, nav.FocusedId);

        // 4. First Back/Cancel pops ONLY FontPicker (Settings stays open!) and restores focus to opt_font
        Assert.True(stack.Pop(out EgoId restoreToSettings, snap: true));
        nav.RequestFocus(restoreToSettings);
        RenderLayeredUi(MakePadFrame(cancel: true));
        Assert.True(stack.IsOpen(NestedModalLayer.Settings));
        Assert.False(stack.IsOpen(NestedModalLayer.FontPicker));
        Assert.Equal(idSetFont, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);

        // 5. Second Back/Cancel pops Settings and restores focus to lobby_settings on base screen!
        Assert.True(stack.Pop(out EgoId restoreToLobby, snap: true));
        nav.RequestFocus(restoreToLobby);
        RenderLayeredUi(MakePadFrame(cancel: true));
        Assert.False(stack.HasAnyOpen);
        Assert.Equal(idOpenSettings, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);
    }

    [Fact]
    public void Slider_GamepadHorizontalNav_AdjustsValue_WhileVerticalStepsToNeighbor()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        float volume = 0.50f;
        EgoId idSlider = default, idNextBtn = default;

        void RenderSettings(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);
            using (ui.Column("settings").Size(420f, 220f).Pad(16f).Gap(18f))
            {
                ui.Slider("bgm_slider", ref volume, 0f, 1f);
                idSlider = ui.Arena.Nodes[ui.Arena.Count - 1].Id;
                using (var b = ui.Div("btn_apply").Size(180f, 44f).Interactive())
                    idNextBtn = b.Id;
            }
            ui.EndFrame();
            nav.Update(ui);
        }

        var fOpen = EgoInputFrame.Create(800f, 600f);
        fOpen.Modality = EgoInputModality.Gamepad;
        RenderSettings(fOpen);
        Assert.Equal(idSlider, nav.FocusedId);

        // Pressing Right adjusts slider +5% without losing focus
        var fRight = EgoInputFrame.Create(800f, 600f);
        fRight.Modality = EgoInputModality.Gamepad;
        fRight.NavDir = EgoNavDir.Right;
        RenderSettings(fRight);
        Assert.Equal(0.55f, volume, 3);
        Assert.Equal(idSlider, nav.FocusedId);

        // Pressing Shift+Left adjusts slider -10% without losing focus
        var fShiftLeft = EgoInputFrame.Create(800f, 600f);
        fShiftLeft.Modality = EgoInputModality.Gamepad;
        fShiftLeft.NavDir = EgoNavDir.Left;
        fShiftLeft.Modifiers = EgoKeyModifiers.Shift;
        RenderSettings(fShiftLeft);
        Assert.Equal(0.45f, volume, 3);
        Assert.Equal(idSlider, nav.FocusedId);

        // Pressing Down cleanly exits the slider to btn_apply below
        var fDown = EgoInputFrame.Create(800f, 600f);
        fDown.Modality = EgoInputModality.Gamepad;
        fDown.NavDir = EgoNavDir.Down;
        RenderSettings(fDown);
        Assert.Equal(idNextBtn, nav.FocusedId);
    }

    [Fact]
    public void ScrollContainer_FocusWalksBelowFold_AutomaticallyScrollsFocusedRowIntoView()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        var rowIds = new EgoId[16];
        EgoId scrollId = default;

        void RenderList(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);
            using (var sc = ui.Scroll("mission_scroll").Size(360f, 160f).Pad(8f).Gap(8f))
            {
                scrollId = sc.Id;
                for (int i = 0; i < rowIds.Length; i++)
                {
                    using var row = ui.Div($"row_{i}").Size(320f, 40f).Shrink(0f).Interactive();
                    rowIds[i] = row.Id;
                }
            }
            ui.EndFrame();
            nav.Update(ui);
        }

        // Open in Gamepad mode -> row_0 focused at top
        var f0 = EgoInputFrame.Create(800f, 600f);
        f0.Modality = EgoInputModality.Gamepad;
        RenderList(f0);
        Assert.Equal(rowIds[0], nav.FocusedId);

        // Step Down 10 times to row_10 (well past the 160px tall viewport!)
        for (int step = 0; step < 10; step++)
        {
            var fDown = EgoInputFrame.Create(800f, 600f);
            fDown.Modality = EgoInputModality.Gamepad;
            fDown.NavDir = EgoNavDir.Down;
            RenderList(fDown);
        }

        // Run one settle frame so the queued scroll delta applies to layout rects
        var fSettle = EgoInputFrame.Create(800f, 600f);
        fSettle.Modality = EgoInputModality.Gamepad;
        RenderList(fSettle);

        Assert.Equal(rowIds[10], nav.FocusedId);
        EgoRect scrollVp = ui.GetLastRect(scrollId);
        EgoRect focusedRect = ui.GetLastRect(rowIds[10]);
        Assert.True(focusedRect.Y >= scrollVp.Y, $"Expected focused row Y ({focusedRect.Y}) >= scroll top ({scrollVp.Y})");
        Assert.True(focusedRect.Bottom <= scrollVp.Bottom, $"Expected focused row Bottom ({focusedRect.Bottom}) <= scroll bottom ({scrollVp.Bottom})");
    }

    [Theory]
    [InlineData(1280f, 720f, 0f, 0f, 0f, 0f, 1.0f)]     // 720p standard 16:9
    [InlineData(2560f, 1080f, 0f, 0f, 0f, 0f, 1.26f)]   // 21:9 ultrawide desktop
    [InlineData(1080f, 2340f, 52f, 0f, 38f, 0f, 1.58f)] // 9:19.5 notched portrait phone
    [InlineData(1280f, 720f, 24f, 48f, 24f, 56f, 2.0f)] // 200% XAG-101 font scale + landscape cutout safe area
    public void MultiResolutionAndSafeAreaSweep_PreservesSafeHudBounds_AtUpTo200PercentScale_WithZeroSteadyGc(
        float vpW, float vpH, float safeTop, float safeRight, float safeBottom, float safeLeft, float fontScale)
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        var gate = new EgoDirtyFrameGate();
        EgoId topBarId = default, proseShellId = default, bottomBarId = default, primaryCtaId = default;

        void RenderHud(EgoInputFrame frame)
        {
            ui.BeginFrame(frame);
            EgoRect safeVp = frame.SafeViewportRect;
            EgoRect centeredShell = frame.ResolveSafeCenteredShell(maxWidth: 1480f, minHorizontalPad: 12f, minVerticalPad: 8f);
            float scaledFont = 14f * fontScale;
            float barH = MathF.Max(48f, scaledFont * 2.1f);

            // Top HUD bar anchored to SafeViewportRect (corners expand outward on ultrawide, never clip notch)
            using (var top = ui.Row("top_hud")
                .Position(EgoPosition.Fixed)
                .Inset(safeVp.Y, safeVp.X)
                .Size(safeVp.Width, barH)
                .Pad(6f, 12f)
                .Align(EgoAlign.Center))
            {
                topBarId = top.Id;
                ui.Label("lp_lbl", "LP 8000 · 第 1 日").FontSize(scaledFont).Bold().NoWrap();
            }

            // Centered prose / modal shell capped at 1480px on 21:9 ultrawide
            float bodyY = safeVp.Y + barH + 8f;
            float bodyH = MathF.Max(120f, safeVp.Bottom - barH - 8f - bodyY);
            using (var shell = ui.Column("prose_shell")
                .Position(EgoPosition.Fixed)
                .Inset(bodyY, centeredShell.X)
                .Size(centeredShell.Width, bodyH)
                .Pad(12f))
            {
                proseShellId = shell.Id;
                ui.Label("prose_body", "星辉城无障碍与多分辨率排版校验：即使放大到 200% 字号亦不越界裁切。")
                    .Width(MathF.Max(120f, centeredShell.Width - 24f))
                    .FontSize(scaledFont);
            }

            // Bottom action bar inside SafeViewportRect with >= 44px hit target
            using (var bot = ui.Row("bottom_hud")
                .Position(EgoPosition.Fixed)
                .Inset(safeVp.Bottom - barH, safeVp.X)
                .Size(safeVp.Width, barH)
                .Pad(6f, 12f)
                .Justify(EgoJustify.End)
                .Align(EgoAlign.Center))
            {
                bottomBarId = bot.Id;
                using var cta = ui.Row("btn_confirm")
                    .MinHeight(MathF.Max(44f, barH - 8f))
                    .Pad(6f, 18f)
                    .Align(EgoAlign.Center)
                    .Interactive()
                    .InitialFocus();
                primaryCtaId = cta.Id;
                ui.Label("cta_lbl", "确认行动").FontSize(scaledFont).Bold().NoWrap();
            }

            ui.EndFrame();
            nav.Update(ui);
        }

        // Warmup & layout convergence (45 frames clears .NET 10 Tiered PGO 30-call promotion threshold before measuring 0-GC)
        var idleInput = EgoInputFrame.Create(vpW, vpH);
        idleInput.Modality = EgoInputModality.Gamepad;
        idleInput.SafeArea = new EgoEdges(safeTop, safeRight, safeBottom, safeLeft);
        for (int i = 0; i < 45; i++)
            RenderHud(idleInput);

        EgoRect safeRect = idleInput.SafeViewportRect;
        EgoRect topRect = ui.GetLastRect(topBarId);
        EgoRect shellRect = ui.GetLastRect(proseShellId);
        EgoRect botRect = ui.GetLastRect(bottomBarId);
        EgoRect ctaRect = ui.GetLastRect(primaryCtaId);

        // 1. Critical bars stay 100% inside SafeViewportRect (zero notch / home-bar clipping)
        Assert.True(topRect.X >= safeRect.X - 0.5f && topRect.Right <= safeRect.Right + 0.5f);
        Assert.True(topRect.Y >= safeRect.Y - 0.5f);
        Assert.True(botRect.Bottom <= safeRect.Bottom + 0.5f);
        Assert.True(topRect.Bottom <= shellRect.Y + 0.5f);
        Assert.True(shellRect.Bottom <= botRect.Y + 0.5f);

        // 2. Ultrawide prose cap: on 2560x1080, centered shell caps at 1480px and centers horizontally
        if (vpW >= 2000f)
        {
            Assert.Equal(1480f, shellRect.Width, 1);
            Assert.Equal((vpW - 1480f) * 0.5f, shellRect.X, 1);
        }

        // 3. Accessibility minimums: primary CTA focused with dual-layer focus halo and >= 44px hit height
        Assert.Equal(primaryCtaId, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);
        Assert.True(ctaRect.Height >= 44f);
        Assert.True(ui.DrawBuffer.Commands.Length >= 2); // dual-layer moat + outer focus ring emitted

        // 4. Steady-state 0-byte GC allocation & event-driven dirty-frame gating skips idle frames
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            RenderHud(idleInput);
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, allocAfter - allocBefore);

        long skippedBefore = gate.SkippedIdleFrames;
        for (int i = 0; i < 10; i++)
        {
            if (gate.ShouldRenderFrame(hasExternalEvent: false, hasHostAnimation: false, continuousMode: false, lastUiStatus: ui.LastFrameStatus))
                RenderHud(idleInput);
        }
        Assert.True(gate.SkippedIdleFrames > skippedBefore);
    }
}
