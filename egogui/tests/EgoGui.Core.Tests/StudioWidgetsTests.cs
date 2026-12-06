using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class StudioWidgetsTests
{
    private static void ClickAt(EgoUi ui, EgoVec2 pos, Action<EgoUi> render, float width = 1280f, float height = 720f, EgoKeyModifiers mods = EgoKeyModifiers.None)
    {
        var f1 = EgoInputFrame.Create(width, height);
        f1.PointerPos = pos;
        f1.Modifiers = mods;
        ui.BeginFrame(f1);
        render(ui);
        ui.EndFrame();

        var f2 = EgoInputFrame.Create(width, height);
        f2.PointerPos = pos;
        f2.Modifiers = mods;
        f2.PointerDown = true;
        f2.PointerPressed = true;
        ui.BeginFrame(f2);
        render(ui);
        ui.EndFrame();

        var f3 = EgoInputFrame.Create(width, height);
        f3.PointerPos = pos;
        f3.Modifiers = mods;
        f3.PointerReleased = true;
        ui.BeginFrame(f3);
        render(ui);
        ui.EndFrame();
    }

    private static int CountColoredMeshCmds(EgoDrawBuffer buf)
    {
        var count = 0;
        var cmds = buf.Commands;
        for (var i = 0; i < cmds.Length; i++)
        {
            if (cmds[i].Kind == EgoDrawCmdKind.TexturedMesh &&
                cmds[i].TextureId == 0UL &&
                cmds[i].MeshVertexCount > 0 &&
                cmds[i].MeshIndexCount > 0)
            {
                count++;
            }
        }
        return count;
    }

    [Fact]
    public void ColorWidgets_HexParsingAndHsvRoundtrip_WorkAccurately()
    {
        Assert.True(EgoColorWidgets.TryParseHex("#6AE0FF", out var cyan));
        Assert.Equal(0x6A, cyan.R);
        Assert.Equal(0xE0, cyan.G);
        Assert.Equal(0xFF, cyan.B);
        Assert.Equal(0xFF, cyan.A);
        Assert.Equal("#6AE0FF", EgoColorWidgets.ToHexString(cyan));

        Assert.True(EgoColorWidgets.TryParseHex("FF85B380", out var semiPink));
        Assert.Equal(0x80, semiPink.A);
        Assert.Equal("#FF85B380", EgoColorWidgets.ToHexString(semiPink, includeAlpha: true));

        Assert.False(EgoColorWidgets.TryParseHex("#ZZZZZZ", out _));
        Assert.False(EgoColorWidgets.TryParseHex("", out _));

        EgoColorWidgets.RgbToHsv(cyan, out var h, out var s, out var v);
        var reconstructed = EgoColorWidgets.HsvToRgb(h, s, v, 1f);
        Assert.InRange(Math.Abs(reconstructed.R - cyan.R), 0, 2);
        Assert.InRange(Math.Abs(reconstructed.G - cyan.G), 0, 2);
        Assert.InRange(Math.Abs(reconstructed.B - cyan.B), 0, 2);
    }

    [Fact]
    public void StudioColorPicker_EmitsGpuColoredMeshes_And_RespondsToSvAndHueDrag()
    {
        var ui = new EgoUi();
        var color = EgoColor.FromHex("#38BDF8");

        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        EgoColorWidgets.StudioPicker(ui, "cp_main", ref color, width: 260f, svHeight: 140f, showAlpha: true);
        ui.EndFrame();

        // Checkerboard preview + SV plane + Hue bar + Alpha bar (checkerboard + gradient) => >= 4 colored mesh commands
        Assert.True(CountColoredMeshCmds(ui.DrawBuffer) >= 4);

        // Standalone SvSquare drag test
        float sat = 0.2f, val = 0.2f;
        var changed = false;

        void RenderSv(EgoUi u)
        {
            if (EgoColorWidgets.SvSquare(u, "sv_box", 180f, ref sat, ref val, width: 200f, height: 100f))
                changed = true;
        }

        // Layout frame
        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        RenderSv(ui);
        ui.EndFrame();

        // Press & drag near top-right (high saturation, high value)
        var dragFrame = EgoInputFrame.Create(800f, 600f);
        dragFrame.PointerPos = new EgoVec2(180f, 15f);
        dragFrame.PointerDown = true;
        dragFrame.PointerPressed = true;
        ui.BeginFrame(dragFrame);
        RenderSv(ui);
        ui.EndFrame();

        Assert.True(changed);
        Assert.True(sat > 0.8f, $"Expected sat > 0.8, got {sat}");
        Assert.True(val > 0.75f, $"Expected val > 0.75, got {val}");
    }

    [Fact]
    public void ColorField_ExpandsAndCollapsesInlineStudioPicker_WithoutHookCollision()
    {
        var ui = new EgoUi();
        var col1 = EgoColor.FromHex("#6AE0FF");
        var col2 = EgoColor.FromHex("#F4C95D");

        void RenderTwoFields(EgoUi u)
        {
            using (u.Column("cf_root").Width(300f).Gap(8f))
            {
                EgoColorWidgets.ColorField(u, "cf_1", "主色", ref col1, width: 260f);
                EgoColorWidgets.ColorField(u, "cf_2", "辅色", ref col2, width: 260f);
            }
        }

        // Initially collapsed: no SV / Hue colored meshes emitted
        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        RenderTwoFields(ui);
        ui.EndFrame();
        Assert.Equal(0, CountColoredMeshCmds(ui.DrawBuffer));

        // Click first ColorField trigger row (at y=17, x=100) to expand it
        ClickAt(ui, new EgoVec2(100f, 17f), RenderTwoFields, 800f, 600f);

        // Next frame should emit StudioPicker colored meshes (checkerboard + SV + Hue >= 3)
        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        RenderTwoFields(ui);
        ui.EndFrame();
        Assert.True(CountColoredMeshCmds(ui.DrawBuffer) >= 3);
    }

    [Fact]
    public void RichTextParser_ParsesBbCodeAndMarkdownLiteBlocksAndSpans()
    {
        const string sample = """
            # 角色档案
            ## 背景简介
            这是**加粗文字**与[color=gold]金色台词[/color]以及`CodeSpan`和[tag=cyan]精灵[/tag]。
            [mark]重点标记[/mark] [link=open_card_90000001]查看卡图[/link]
            > 引用一段角色名言。
            ---
            """;

        var blocks = EgoRichTextParser.Parse(sample);
        Assert.Equal(6, blocks.Count);
        Assert.Equal(EgoRichBlockKind.Heading1, blocks[0].Kind);
        Assert.Equal(EgoRichBlockKind.Heading2, blocks[1].Kind);
        Assert.Equal(EgoRichBlockKind.Paragraph, blocks[2].Kind);
        Assert.Contains(blocks[2].Spans, s => s.Bold && s.Text == "加粗文字");
        Assert.Contains(blocks[2].Spans, s => s.Color.HasValue && s.Text == "金色台词");
        Assert.Contains(blocks[2].Spans, s => s.IsCode && s.Text == "CodeSpan");
        Assert.Contains(blocks[2].Spans, s => s.IsTag && s.Text == "精灵");

        Assert.Contains(blocks[3].Spans, s => s.BgColor.HasValue && s.Text == "重点标记");
        Assert.Contains(blocks[3].Spans, s => s.LinkTarget == "open_card_90000001" && s.Text == "查看卡图");

        Assert.Equal(EgoRichBlockKind.Quote, blocks[4].Kind);
        Assert.Equal(EgoRichBlockKind.Divider, blocks[5].Kind);
    }

    [Fact]
    public void RichTextWidget_RendersAllFeatures_And_ToolbarAppendsTags()
    {
        var ui = new EgoUi();
        var markup = "# 标题\n这是**加粗** [color=#5CE1FF]青色[/color] [tag=lime]决斗者[/tag] `erc`\n> 台词\n---\n[link=card_1]点击链接[/link]";
        var showPreview = true;
        string? lastClickedLink = null;

        void RenderRich(EgoUi u)
        {
            using (u.Column("rt_root").Width(460f).Gap(8f))
            {
                EgoRichText.RenderToolbar(u, "rt_tb", ref markup, ref showPreview, 460f, EgoColor.FromHex("#5CE1FF"));
                if (showPreview)
                    EgoRichText.Render(u, "rt_view", markup, 460f, out lastClickedLink);
            }
        }

        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        RenderRich(ui);
        ui.EndFrame();

        Assert.True(ui.DrawBuffer.CommandCount > 15);
        Assert.Null(lastClickedLink);

        // Click first toolbar button ("B 加粗" around x=28, y=12)
        ClickAt(ui, new EgoVec2(28f, 12f), RenderRich, 800f, 600f);
        Assert.Contains("**加粗重点**", markup);
    }

    [Fact]
    public void CurveChart_RadarChart_And_AssetPreviewSlot_EmitColoredMeshesAndLines()
    {
        var ui = new EgoUi();
        Span<float> samples = stackalloc float[12];
        EgoCurveChart.FillGrowthSamples(samples, 0.8f, exponent: 1.2f);

        Assert.True(samples[0] >= 0.04f && samples[^1] <= 1.0f);
        Assert.True(samples[^1] > samples[0]);

        var curveArr = samples.ToArray();
        var radarAxes = new EgoRadarChart.AxisItem[]
        {
            new("决斗", 0.9f),
            new("教养", 0.7f),
            new("技巧", 0.6f),
            new("亲密", 0.8f),
            new("胆识", 0.5f),
            new("魔力", 0.85f),
        };

        ui.BeginFrame(EgoInputFrame.Create(900f, 600f));
        using (ui.Row("charts_row").Width(860f).Gap(12f))
        {
            EgoCurveChart.RenderCard(ui, "cv_hp", "体力曲线", "1800", curveArr, EgoColor.FromHex("#4ADE80"), 160f, 96f, selected: true);
            EgoRadarChart.Render(ui, "rd_ab", radarAxes, EgoColor.FromHex("#5CE1FF"), size: 200f);
            EgoAssetPreviewSlot.Render(ui, "slot_face", "脸图", 0UL, 110f, 110f, emptyGlyph: "☺", badgeText: "EMPTY");
        }
        ui.EndFrame();

        // Curve area + Radar fan + Asset checkerboard => >= 3 untextured colored mesh commands
        Assert.True(CountColoredMeshCmds(ui.DrawBuffer) >= 3);

        var lineCount = 0;
        foreach (var cmd in ui.DrawBuffer.Commands)
        {
            if (cmd.Kind == EgoDrawCmdKind.Line)
                lineCount++;
        }
        // Curve stroke + Radar concentric rings + spokes + outline
        Assert.True(lineCount >= 20, $"Expected >= 20 lines, got {lineCount}");
    }

    [Fact]
    public void SegmentedControl_NumericStepper_KeyValueTable_And_CodeViewer_WorkHeadlessly()
    {
        var ui = new EgoUi();
        var mode = 0;
        var valA = 100;
        var valB = 50;
        var clickedRow = -1;
        string[] segLabels = ["图形", "预览", "源码"];
        var kvRows = new EgoKeyValueTable.RowItem[]
        {
            new("基础特质", "冷静沉着", EgoColor.FromHex("#5CE1FF")),
            new("性格倾向", "好胜心强", EgoColor.FromHex("#F4C95D")),
        };
        const string ercCode = "character starlight {\n  name: \"星光测试\"\n  id: 1001\n}\n";

        void RenderWorkspace(EgoUi u)
        {
            using (u.Column("ed_root").Width(400f).Gap(10f))
            {
                EgoSegmentedControl.Render(u, "seg_mode", segLabels, ref mode, height: 32f);
                EgoNumericStepper.Render(u, "st_a", "体力", ref valA, 0, 500, step: 10, fastStep: 50, width: 200f);
                EgoNumericStepper.Render(u, "st_b", "精力", ref valB, 0, 500, step: 5, fastStep: 25, width: 200f);
                using (EgoPropertyCard.Begin(u, "p_card", "特性摘要", 360f))
                {
                    var r = EgoKeyValueTable.Render(u, "kv_tbl", "类型", "内容", kvRows, 332f, 160f, 4);
                    if (r >= 0) clickedRow = r;
                    EgoCodeViewer.RenderLines(u, "erc_code", ercCode, 332f);
                }
            }
        }

        // Render initial frame
        ui.BeginFrame(EgoInputFrame.Create(800f, 700f));
        RenderWorkspace(ui);
        ui.EndFrame();
        Assert.True(ui.DrawBuffer.CommandCount > 30);

        // Click '+' button of first stepper ("st_a"): width=200 -> '+' button occupies x=[172..200], y~60..90
        // Locate exact '+' button position via two-step click on right side of stepper row
        ClickAt(ui, new EgoVec2(186f, 75f), RenderWorkspace, 800f, 700f);
        Assert.Equal(110, valA);
        Assert.Equal(50, valB); // Sibling stepper unaffected (Fiber isolation verified!)

        // Click '+' button with Shift modifier -> fastStep (+50)
        ClickAt(ui, new EgoVec2(186f, 75f), RenderWorkspace, 800f, 700f, EgoKeyModifiers.Shift);
        Assert.Equal(160, valA);

        // Click '−' button on left side of first stepper (x=14, y=75)
        ClickAt(ui, new EgoVec2(14f, 75f), RenderWorkspace, 800f, 700f);
        Assert.Equal(150, valA);

        // Horizontal drag-scrub on center value box (x=100, y=75 -> drag right +24px = +4 steps = +40)
        var press = EgoInputFrame.Create(800f, 700f);
        press.PointerPos = new EgoVec2(100f, 75f);
        press.PointerDown = true;
        press.PointerPressed = true;
        ui.BeginFrame(press);
        RenderWorkspace(ui);
        ui.EndFrame();

        var drag = EgoInputFrame.Create(800f, 700f);
        drag.PointerPos = new EgoVec2(124f, 75f);
        drag.PointerDown = true;
        ui.BeginFrame(drag);
        RenderWorkspace(ui);
        ui.EndFrame();

        var release = EgoInputFrame.Create(800f, 700f);
        release.PointerPos = new EgoVec2(124f, 75f);
        release.PointerReleased = true;
        ui.BeginFrame(release);
        RenderWorkspace(ui);
        ui.EndFrame();

        Assert.Equal(190, valA);
        Assert.Equal(50, valB);
        Assert.True(clickedRow == -1);
    }
}
