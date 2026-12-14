using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoOrbitalPrimitivesAndMotionTests
{
    [Fact]
    public void OrbitalMotionPool_SmoothsHoverPressRippleAndStaggerWithoutPoolChurn()
    {
        var pool = new EgoOrbitalMotionPool(64);
        var id0 = EgoId.Hash("pill_100");
        var id1 = EgoId.Hash("pill_101");

        pool.TriggerStaggerWave();

        float spinBefore = 0f;
        for (int f = 0; f < 30; f++)
        {
            pool.BeginFrame(1f / 120f);
            ref var s0 = ref pool.Step(id0, hovered: true, pressedDown: false, justPressed: f == 0, pointerRelX: 0.5f, pointerRelY: 0.5f, staggerIndex: 0, dt: 1f / 120f);
            ref var s1 = ref pool.Step(id1, hovered: false, pressedDown: false, justPressed: false, pointerRelX: 0.5f, pointerRelY: 0.5f, staggerIndex: 4, dt: 1f / 120f);
            if (f == 0)
            {
                spinBefore = s0.RingAngle;
                Assert.True(s0.RippleProgress > 0f, "Press event should initiate concentric starlight ripple.");
            }
            if (f == 4)
            {
                // Stagger index 4 delays 4 * 0.03s = 0.12s, while index 0 enters immediately
                Assert.True(s0.ComputeEnterAlpha() > s1.ComputeEnterAlpha());
            }
        }

        // Hover converges smoothly toward 1.03x and accelerates orbital ring spin
        float hoverScale = 1f;
        float spinAfter = 0f;
        for (int f = 0; f < 90; f++)
        {
            pool.BeginFrame(1f / 120f);
            ref var s0 = ref pool.Step(id0, hovered: true, pressedDown: false, justPressed: false, pointerRelX: 0.5f, pointerRelY: 0.5f, staggerIndex: 0, dt: 1f / 120f);
            hoverScale = s0.ComputeScale();
            spinAfter = s0.RingAngle;
        }
        Assert.InRange(hoverScale, 1.025f, 1.031f);
        Assert.NotEqual(spinBefore, spinAfter);

        // Press converges smoothly toward 0.97x
        float pressScale = 1f;
        for (int f = 0; f < 90; f++)
        {
            pool.BeginFrame(1f / 120f);
            ref var s0 = ref pool.Step(id0, hovered: true, pressedDown: true, justPressed: false, pointerRelX: 0.5f, pointerRelY: 0.5f, staggerIndex: 0, dt: 1f / 120f);
            pressScale = s0.ComputeScale();
        }
        Assert.InRange(pressScale, 0.969f, 0.976f);
    }

    [Fact]
    public void OrbitalPrimitives_EmitOrbitalPanelOrbitalRingAndInteractiveHitResults()
    {
        var ui = new EgoUi();
        var motion = new EgoOrbitalMotionPool(64);
        var input = new EgoInputFrame
        {
            ViewportSize = new EgoVec2(1600f, 900f),
            DeltaTime = 1f / 120f,
            PointerPos = new EgoVec2(150f, 120f),
            PointerDown = false,
            PointerPressed = false,
            PointerReleased = true,
        };

        ui.BeginFrame(input);
        motion.BeginFrame(input.DeltaTime);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui,
            new EgoRect(20f, 20f, 320f, 180f),
            radius: 20f,
            fillTop: EgoOrbitalPalette.ObsidianTop,
            fillBot: EgoOrbitalPalette.ObsidianBot,
            borderColor: EgoOrbitalPalette.BorderCyan,
            glowColor: EgoOrbitalPalette.ElectricCyan);

        EgoOrbitalPrimitives.DrawRingGauge(
            ui,
            new EgoRect(40f, 40f, 72f, 72f),
            fillRatio: 0.85f,
            arcColor: EgoOrbitalPalette.ElectricCyan,
            glowColor: EgoOrbitalPalette.ChampagneGold,
            primaryText: "85%",
            secondaryText: "好感");

        var pillRes = EgoOrbitalPrimitives.DrawPillButton(
            ui,
            motion,
            EgoId.Hash("cmd_101"),
            new EgoRect(60f, 100f, 220f, 46f),
            codeText: "101",
            labelText: "1v1 决斗",
            subLabelText: "单挑对决",
            iconTextureId: 0UL,
            accentColor: EgoOrbitalPalette.ChampagneGold,
            isDuelPrimary: true,
            enabled: true,
            staggerIndex: 1);

        Assert.True(pillRes.Hovered);
        Assert.True(pillRes.Clicked);

        var badgeRes = EgoOrbitalPrimitives.DrawOrbitalBadge(
            ui,
            motion,
            EgoId.Hash("npc_aria"),
            new EgoRect(390f, 90f, 72f, 72f),
            label: "★ 艾莉亚",
            monogram: "艾",
            favorRatio: 0.85f,
            accentColor: EgoOrbitalPalette.ElectricCyan,
            selected: true,
            isCompanion: true,
            isLeadPartner: true,
            avatarTextureId: 0UL,
            fallbackIconId: 0UL,
            staggerIndex: 0);
        Assert.False(badgeRes.Hovered);

        var radarCells = new EgoRadarCell[]
        {
            new(1, 1, exists: true, isVisited: true, isRevealed: true, isCurrent: true, isAdjacent: false,
                npcCount: 3, hasIncident: true, isUrgentIncident: false, markerGlyph: "@", roomName: "星辉决斗大厅", accentColor: EgoOrbitalPalette.ElectricCyan),
            new(2, 1, exists: true, isVisited: false, isRevealed: true, isCurrent: false, isAdjacent: true,
                npcCount: 1, hasIncident: false, isUrgentIncident: false, markerGlyph: "D", roomName: "星辉中庭", accentColor: EgoOrbitalPalette.ChampagneGold),
        };
        int clickedCell = EgoOrbitalPrimitives.DrawRadarMinimap(
            ui, motion, new EgoRect(900f, 80f, 260f, 260f), radarCells, inputBlocked: false, out _);
        Assert.Equal(-1, clickedCell);

        var radialItems = new EgoRadialItem[]
        {
            new(100, "日常对话", "100", 0UL, EgoOrbitalPalette.ElectricCyan, enabled: true),
            new(101, "1v1 决斗", "101", 0UL, EgoOrbitalPalette.ChampagneGold, enabled: true),
            new(102, "2v2 双打", "102", 0UL, EgoOrbitalPalette.ChampagneGold, enabled: true),
        };
        // PointerReleased was already consumed by pillRes in this frame, so DrawRadialMenu does NOT self-dismiss
        int sameFrameRadial = EgoOrbitalPrimitives.DrawRadialMenu(
            ui, motion, new EgoVec2(600f, 450f), outerRadius: 136f, openProgress: 1f, radialItems, closeIconTextureId: 0UL);
        Assert.Equal(-1, sameFrameRadial);

        int orbitalPanels = 0;
        int orbitalRings = 0;
        var cmds = ui.DrawBuffer.Commands;
        for (int i = 0; i < cmds.Length; i++)
        {
            if (cmds[i].Kind == EgoDrawCmdKind.OrbitalPanel) orbitalPanels++;
            if (cmds[i].Kind == EgoDrawCmdKind.OrbitalRing) orbitalRings++;
        }

        Assert.True(orbitalPanels >= 3, $"Expected >=3 OrbitalPanel commands, got {orbitalPanels}.");
        Assert.True(orbitalRings >= 8, $"Expected >=8 OrbitalRing commands, got {orbitalRings}.");

        // Fresh frame: unconsumed PointerReleased at (150, 120) outside the radial menu cleanly returns -2 (dismiss signal)
        ui.BeginFrame(input);
        int pickedRadial = EgoOrbitalPrimitives.DrawRadialMenu(
            ui, motion, new EgoVec2(600f, 450f), outerRadius: 136f, openProgress: 1f, radialItems, closeIconTextureId: 0UL);
        Assert.Equal(-2, pickedRadial);
    }
}
