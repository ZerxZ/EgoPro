using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Markup;
using EgoGui.Widgets;

namespace EgoGui.Designer;

/// <summary>
/// Full 4-pane WYSIWYG Visual UI Designer built 100% with EgoGui itself (Dogfooding!):
/// • Left: Component Palette + Interactive Hierarchy Tree
/// • Center: Live Interactive Preview Canvas (powered by EgoBlueprintRunner)
/// • Right: CSS/Style/Binding Inspector + Live Multi-Language Code Preview (C# / ImGui / EraScript / Lua / Luau / .egox)
/// Embeddable inside Godot 4.7 (EgoGuiCanvasHost), Dear ImGui (EgoImGuiBridge), or Standalone desktop apps!
/// </summary>
public sealed class EgoDesignerView
{
    private readonly EgoDockSpace _dock;

    public EgoDesignerDocument Document { get; }
    public Action<EgoCodegenTarget, string>? OnExportRequested { get; set; }
    public string LastStatusMessage { get; private set; } = "就绪 — 点击左侧组件箱拼装界面";

    public EgoDesignerView(EgoDesignerDocument? document = null)
    {
        Document = document ?? new EgoDesignerDocument();

        var leftTree = EgoDockNode.Split(
            EgoDockNodeKind.SplitVertical,
            0.38f,
            EgoDockNode.CreateTabs(new EgoDockPane("palette", "组件箱", canClose: false)),
            EgoDockNode.CreateTabs(new EgoDockPane("hierarchy", "层级树", canClose: false)));

        var centerCanvas = EgoDockNode.CreateTabs(
            new EgoDockPane("canvas", "实时画布", canClose: false));

        var rightPanel = EgoDockNode.CreateTabs(
            new EgoDockPane("inspector", "样式与绑定", canClose: false),
            new EgoDockPane("code", "实时生成代码", canClose: false));

        var midRight = EgoDockNode.Split(EgoDockNodeKind.SplitHorizontal, 0.58f, centerCanvas, rightPanel);
        _dock = new EgoDockSpace(EgoDockNode.Split(EgoDockNodeKind.SplitHorizontal, 0.24f, leftTree, midRight));
    }

    public void Render(EgoUi ui)
    {
        using (ui.Column("designer_root").Grow(1f)
            .Bg(ui.Theme.GetColor("--bg-canvas", EgoColor.FromHex("#0F131C"))))
        {
            RenderToolbar(ui);
            _dock.Render(ui, "designer_dock", RenderDockPane);
            RenderStatusBar(ui);
        }
    }

    private void RenderToolbar(EgoUi ui)
    {
        using (ui.Row("toolbar").Height(42f).Shrink(0f).Pad(6f, 10f).Gap(6f).Align(EgoAlign.Center)
            .Bg(ui.Theme.GetColor("--bg-surface", EgoColor.FromHex("#182030")))
            .Border(1f, ui.Theme.GetColor("--border-subtle", EgoColor.FromHex("#314263"))))
        {
            ui.Label("brand", $"EgoGui Designer · {Document.Blueprint.Name}").Bold().FontSize(16f);

            if (ui.Button("undo", "撤销").Clicked() && Document.Undo())
                LastStatusMessage = "已撤销上一步操作";

            if (ui.Button("redo", "重做").Clicked() && Document.Redo())
                LastStatusMessage = "已重做操作";

            // Viewport preset switcher
            for (var i = 0; i < EgoDesignerDocument.ViewportPresets.Length; i++)
            {
                var preset = EgoDesignerDocument.ViewportPresets[i];
                using (ui.Key(i))
                {
                    var btn = ui.Button("vp", preset.Label).Pad(4f);
                    if (Document.ActivePresetIndex == i)
                        btn.Bg(ui.Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE")));
                    if (btn.Clicked())
                        Document.ActivePresetIndex = i;
                }
            }

            ui.Div("spacer").Grow(1f).Dispose();

            // Target language selector
            RenderLangButton(ui, "C#", EgoCodegenTarget.CSharpPartial);
            RenderLangButton(ui, "ImGui", EgoCodegenTarget.CSharpImGui);
            RenderLangButton(ui, "EraScript", EgoCodegenTarget.EraScript);
            RenderLangButton(ui, "Lua", EgoCodegenTarget.Lua);
            RenderLangButton(ui, "Luau", EgoCodegenTarget.Luau);
            RenderLangButton(ui, ".egox", EgoCodegenTarget.Egox);

            if (ui.Button("export", "导出代码").Bg(ui.Theme.GetColor("--accent-gold", EgoColor.FromHex("#E9C46A"))).Clicked())
            {
                var code = Document.GetGeneratedCode();
                OnExportRequested?.Invoke(Document.PreviewTarget, code);
                LastStatusMessage = $"已生成 {Document.PreviewTarget} ({code.Length} 字符)";
            }
        }
    }

    private void RenderLangButton(EgoUi ui, string label, EgoCodegenTarget target)
    {
        var btn = ui.Button(label, label).Pad(4f);
        if (Document.PreviewTarget == target)
            btn.Bg(ui.Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE")));
        if (btn.Clicked())
            Document.PreviewTarget = target;
    }

    private void RenderDockPane(EgoUi ui, string paneId)
    {
        switch (paneId)
        {
            case "palette": RenderPalettePane(ui); break;
            case "hierarchy": RenderHierarchyPane(ui); break;
            case "canvas": RenderCanvasPane(ui); break;
            case "inspector": RenderInspectorPane(ui); break;
            case "code": RenderCodePreviewPane(ui); break;
        }
    }

    private void RenderPalettePane(EgoUi ui)
    {
        using (ui.Grid("palette_grid", EgoGridTemplate.RepeatFr(2)).Gap(6f))
        {
            PaletteItem(ui, "+ Row", "row");
            PaletteItem(ui, "+ Col", "column");
            PaletteItem(ui, "+ Grid", "grid");
            PaletteItem(ui, "+ Scroll", "scroll");
            PaletteItem(ui, "+ Label", "span");
            PaletteItem(ui, "+ Button", "button");
            PaletteItem(ui, "+ Progress", "progress");
            PaletteItem(ui, "+ Image", "img");
        }
    }

    private void PaletteItem(EgoUi ui, string label, string tag)
    {
        if (ui.Button(tag, label).Pad(6f).Clicked())
        {
            var added = Document.AddFromPalette(tag);
            LastStatusMessage = $"已添加 <{added.Tag} id=\"{added.Id}\">";
        }
    }

    private void RenderHierarchyPane(EgoUi ui)
    {
        using (ui.Row("hier_ops").Gap(4f))
        {
            if (ui.Button("up", "上移").Pad(4f).Clicked()) Document.MoveSelected(-1);
            if (ui.Button("down", "下移").Pad(4f).Clicked()) Document.MoveSelected(1);
            if (ui.Button("dup", "复制").Pad(4f).Clicked()) Document.DuplicateSelected();
            if (ui.Button("del", "删除").Pad(4f).Clicked()) Document.DeleteSelected();
        }

        using (ui.Scroll("hier_scroll").Grow(1f).Gap(2f))
        {
            RenderHierarchyNode(ui, Document.Blueprint.Root, depth: 0);
        }
    }

    private void RenderHierarchyNode(EgoUi ui, EgoBlueprintNode node, int depth)
    {
        using (ui.Key(node.Id))
        {
            var isSel = ReferenceEquals(node, Document.SelectedNode);
            var prefix = depth > 0 ? new string(' ', depth * 2) + "└ " : string.Empty;
            var btn = ui.Button("node", $"{prefix}<{node.Tag}> #{node.Id}").Pad(4f);
            if (isSel)
                btn.Bg(ui.Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE")));
            if (btn.Clicked())
                Document.SelectNode(node);

            for (var i = 0; i < node.Children.Count; i++)
                RenderHierarchyNode(ui, node.Children[i], depth + 1);
        }
    }

    private void RenderCanvasPane(EgoUi ui)
    {
        var preset = Document.ActivePreset;
        ui.Label("vp_info", $"画布预览 · {preset.Label} · 选中: #{Document.SelectedNode.Id}").FontSize(13f);

        using (ui.Div("canvas_stage").Grow(1f).Pad(12f)
            .Bg(EgoColor.FromHex("#0B0E15"))
            .Border(1f, EgoColor.FromHex("#24314A"))
            .Overflow(EgoOverflow.Hidden))
        {
            using (ui.Div("viewport_frame")
                .Width(MathF.Min(preset.Width, 640f))
                .Height(MathF.Min(preset.Height, 440f))
                .Border(1f, ui.Theme.GetColor("--accent-gold", EgoColor.FromHex("#E9C46A")))
                .Overflow(EgoOverflow.Hidden))
            {
                EgoBlueprintRunner.Render(ui, Document.Blueprint, Document.MockBindings, ev =>
                {
                    LastStatusMessage = $"画布预览触发事件: {ev}()";
                });
            }
        }
    }

    private void RenderInspectorPane(EgoUi ui)
    {
        var sel = Document.SelectedNode;
        ui.Label("sel_hdr", $"选中节点: <{sel.Tag}> #{sel.Id}").Bold();

        ui.Label("lbl_layout", "布局方向 / Display").FontSize(13f);
        using (ui.Row("dir_row").Gap(6f))
        {
            if (ui.Button("dir_row_btn", "Row").Pad(4f).Clicked()) { Document.SetSelectedStyle("display", "flex"); Document.SetSelectedStyle("flex-direction", "row"); }
            if (ui.Button("dir_col_btn", "Column").Pad(4f).Clicked()) { Document.SetSelectedStyle("display", "flex"); Document.SetSelectedStyle("flex-direction", "column"); }
            if (ui.Button("dir_grid_btn", "Grid 2").Pad(4f).Clicked()) { Document.SetSelectedStyle("display", "grid"); Document.SetSelectedStyle("grid-template-columns", "repeat(2, 1fr)"); }
        }

        ui.Label("lbl_space", "间距 Gap & 内边距 Padding").FontSize(13f);
        using (ui.Row("gap_row").Gap(4f))
        {
            if (ui.Button("g0", "Gap 0").Pad(4f).Clicked()) Document.SetSelectedStyle("gap", "0px");
            if (ui.Button("g8", "Gap 8").Pad(4f).Clicked()) Document.SetSelectedStyle("gap", "8px");
            if (ui.Button("g14", "Gap 14").Pad(4f).Clicked()) Document.SetSelectedStyle("gap", "14px");
            if (ui.Button("p12", "Pad 12").Pad(4f).Clicked()) Document.SetSelectedStyle("padding", "12px");
        }

        ui.Label("lbl_shape", "圆角 Radius & HD-2D 斜切 Chamfer").FontSize(13f);
        using (ui.Row("shape_row").Gap(4f))
        {
            if (ui.Button("r0", "直角").Pad(4f).Clicked()) { Document.SetSelectedStyle("border-radius", "0px"); Document.SetSelectedStyle("chamfer", ""); }
            if (ui.Button("r8", "圆角8").Pad(4f).Clicked()) Document.SetSelectedStyle("border-radius", "8px");
            if (ui.Button("ch_tr", "右上斜切12").Pad(4f).Clicked()) Document.SetSelectedStyle("chamfer", "0 12 0 0");
            if (ui.Button("ch_all", "八角斜切8").Pad(4f).Clicked()) Document.SetSelectedStyle("chamfer", "8 8 8 8");
        }

        ui.Label("lbl_bg", "背景色预设").FontSize(13f);
        using (ui.Row("bg_row").Gap(4f))
        {
            if (ui.Button("bg_surf", "深蓝").Pad(4f).Bg(EgoColor.FromHex("#182030")).Clicked()) Document.SetSelectedStyle("background", "#182030");
            if (ui.Button("bg_card", "卡片").Pad(4f).Bg(EgoColor.FromHex("#1F2A3F")).Clicked()) Document.SetSelectedStyle("background", "#1F2A3F");
            if (ui.Button("bg_acc", "星蓝").Pad(4f).Bg(EgoColor.FromHex("#2B6CB0")).Clicked()) Document.SetSelectedStyle("background", "#2B6CB0");
            if (ui.Button("bg_gold", "金边").Pad(4f).Bg(EgoColor.FromHex("#B7791F")).Clicked()) Document.SetSelectedStyle("border", "2px #E9C46A");
        }
    }

    private void RenderCodePreviewPane(EgoUi ui)
    {
        var lines = Document.GetGeneratedCodeLines();
        ui.Label("code_hdr", $"实时生成 ({Document.PreviewTarget} · {lines.Length} 行)").Bold().FontSize(13f);

        EgoVirtualList.Render(ui, "code_vlist", lines.Length, rowHeight: 20f, viewportHeight: 420f, lines, static (u, idx, arr) =>
        {
            u.Label("ln", $"{idx + 1,3} | ").Width(44f).FontSize(13f).Color(EgoColor.FromHex("#6B7D9E"));
            u.Label("src", arr[idx]).FontSize(13f).Grow(1f);
        });
    }

    private void RenderStatusBar(EgoUi ui)
    {
        using (ui.Row("statusbar").Height(26f).Pad(4f, 10f)
            .Bg(ui.Theme.GetColor("--bg-surface", EgoColor.FromHex("#182030"))))
        {
            ui.Label("status_msg", LastStatusMessage).FontSize(12f).Grow(1f);
            ui.Label("status_ver", $"v{Document.Version} · 节点: {ui.Arena.Count}").FontSize(12f);
        }
    }
}
