using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiHeroWidgetsTests
{
    private sealed class RecordingImeBridge : IEgoImeBridge
    {
        public int BeginCount { get; private set; }
        public int UpdateCount { get; private set; }
        public int EndCount { get; private set; }
        public void BeginTextInput(EgoId ownerId, EgoRect caretRect, bool multiline = false) => BeginCount++;
        public void UpdateCaretRect(EgoId ownerId, EgoRect caretRect) => UpdateCount++;
        public void EndTextInput(EgoId ownerId) => EndCount++;
    }

    private static void ClickAt(EgoUi ui, EgoVec2 pos, Action<EgoUi> render, float width = 1280f, float height = 720f)
    {
        // Frame 1: establish layout rects
        var f1 = EgoInputFrame.Create(width, height);
        f1.PointerPos = pos;
        ui.BeginFrame(f1);
        render(ui);
        ui.EndFrame();

        // Frame 2: press
        var f2 = EgoInputFrame.Create(width, height);
        f2.PointerPos = pos;
        f2.PointerDown = true;
        f2.PointerPressed = true;
        ui.BeginFrame(f2);
        render(ui);
        ui.EndFrame();

        // Frame 3: release -> triggers Clicked()
        var f3 = EgoInputFrame.Create(width, height);
        f3.PointerPos = pos;
        f3.PointerReleased = true;
        ui.BeginFrame(f3);
        render(ui);
        ui.EndFrame();
    }

    [Fact]
    public void ThemePresets_ProvideHeroUiSemanticTokens_And_PairedForegrounds()
    {
        var dark = EgoThemeVars.CreateDefaultDark();
        var light = EgoThemeVars.CreateDefaultLight();
        var cyber = EgoThemeVars.CreateCyberNeon();

        Assert.NotEqual(dark.GetColor("--background"), light.GetColor("--background"));
        Assert.NotEqual(dark.GetColor("--accent"), cyber.GetColor("--accent"));
        Assert.True(dark.ResolveSurfaceColor(EgoSurfaceVariant.Default).A > 0);
        Assert.True(dark.ResolveSurfaceColor(EgoSurfaceVariant.Secondary).A > 0);
        Assert.Equal(EgoColor.Transparent, dark.ResolveSurfaceColor(EgoSurfaceVariant.Transparent));

        dark.ResolveVariantColors(EgoSemanticVariant.Primary, out var bg, out _, out _, out var fg, out _);
        Assert.True(bg.A == 255 && fg.A == 255);

        dark.ResolveIntentColors(EgoStatusIntent.Danger, out var accent, out var soft, out _, out var border);
        Assert.True(accent.A == 255 && soft.A > 0 && border.A > 0);
    }

    [Fact]
    public void CoreStyle_ImageTint_Rotation_Disabled_And_PositiveZOrder_EmitCorrectly()
    {
        var ui = new EgoUi();
        var tint = EgoColor.FromHex("#38BDF8");
        var disabledClicked = false;

        ui.BeginFrame(EgoInputFrame.Create(800f, 600f));
        ui.Image("ico", 42UL).Size(24f, 24f).Tint(tint).Rotation(90f);
        using (ui.Div("z_high").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(50f, 50f).Bg(EgoColor.FromHex("#FF0000")).ZIndex(200)) { }
        using (ui.Div("z_mid").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(50f, 50f).Bg(EgoColor.FromHex("#00FF00")).ZIndex(100)) { }
        if (EgoButton.Clicked(ui, "dis_btn", "Disabled", disabled: true))
            disabledClicked = true;
        ui.EndFrame();

        Assert.False(disabledClicked);

        var imgCmd = default(EgoDrawCmd);
        var foundImg = false;
        var midIdx = -1;
        var highIdx = -1;
        var cmds = ui.DrawBuffer.Commands;
        for (var i = 0; i < cmds.Length; i++)
        {
            if (cmds[i].Kind == EgoDrawCmdKind.Image && cmds[i].TextureId == 42UL)
            {
                imgCmd = cmds[i];
                foundImg = true;
            }
            if (cmds[i].Kind == EgoDrawCmdKind.SdfRect && cmds[i].ZIndex == 100) midIdx = i;
            if (cmds[i].Kind == EgoDrawCmdKind.SdfRect && cmds[i].ZIndex == 200) highIdx = i;
        }

        Assert.True(foundImg);
        Assert.Equal(tint, imgCmd.FillColor);
        Assert.Equal(90f, imgCmd.RotationDeg);
        Assert.True(midIdx >= 0 && highIdx > midIdx, $"Expected ZIndex 100 ({midIdx}) before ZIndex 200 ({highIdx})");
    }

    [Fact]
    public void Surface_Card_Kbd_Badge_Avatar_Alert_Meter_Spinner_Skeleton_RenderCleanly()
    {
        var ui = new EgoUi();
        var queue = new EgoToastQueue();
        queue.Push("Saved", "Deck updated", EgoStatusIntent.Success, 2.0f);

        var avatars = new EgoAvatarItem[]
        {
            new(0UL, "PL", EgoStatusIntent.Success),
            new(0UL, "AI", EgoStatusIntent.Info),
            new(0UL, "OP", EgoStatusIntent.Warning),
            new(0UL, "P4", EgoStatusIntent.Danger),
        };

        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f, 0.016f));
        using (EgoCard.Begin(ui, "hero_card"))
        {
            using (EgoCard.Header(ui))
            {
                EgoCard.Title(ui, "Card Title");
                EgoCard.Description(ui, "Compound card anatomy");
            }
            using (EgoCard.Content(ui))
            {
                EgoAlert.Render(ui, "alert1", "Notice", "Valid banner", EgoStatusIntent.Warning, dismissible: true, actionLabel: "Fix");
                EgoMeter.Render(ui, "meter1", "Readiness", 82f);
                EgoProgressCircle.Render(ui, "pc1", 0.75f);
                EgoSpinner.Render(ui, "sp1");
                EgoSkeleton.TextLines(ui, "sk1", 2);
                EgoKbd.Combo(ui, "kbd1", ["Ctrl", "S"]);
                EgoBadge.Count(ui, "cnt1", 120, 99);
                EgoAvatar.Group(ui, "avgrp", avatars, maxVisible: 2);
                EgoSeparator.WithLabel(ui, "sep1", "OR");
            }
            using (EgoCard.Footer(ui))
            {
                EgoButton.Render(ui, "ok", "Confirm", EgoSemanticVariant.Primary);
            }
        }
        EgoToastHost.Render(ui, queue);
        var status = ui.EndFrame();

        Assert.Equal(EgoFrameStatus.Active, status);
        Assert.True(ui.DrawBuffer.CommandCount > 40);
        Assert.Equal(1, queue.Count);

        // Advance time past toast TTL -> toast auto-expires
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f, 2.5f));
        EgoToastHost.Render(ui, queue);
        ui.EndFrame();
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void ScrollView_ClampsScrollOffset_And_ConsumesWheelIsolation()
    {
        var ui = new EgoUi();
        EgoScrollViewMetrics metrics = default;

        void Draw(EgoUi u)
        {
            metrics = EgoScrollView.Render(u, "sv1", inner =>
            {
                for (var i = 0; i < 30; i++)
                {
                    using (inner.Key(i))
                    using (inner.Div("row").Height(30f).WidthPct(100f))
                        inner.Label("l", $"Item {i}");
                }
            }, height: 200f, showScrollbar: true, showScrollShadow: true);
        }

        // Frame 1: measure content height (30 * 30 = 900px inside 200px viewport)
        ui.BeginFrame(EgoInputFrame.Create(600f, 400f));
        Draw(ui);
        ui.EndFrame();

        // Frame 2: huge wheel down -> must clamp to maxScroll and mark wheel consumed
        var scrollFrame = EgoInputFrame.Create(600f, 400f);
        scrollFrame.PointerPos = new EgoVec2(100f, 100f);
        scrollFrame.ScrollDelta = new EgoVec2(0f, -100f);
        ui.BeginFrame(scrollFrame);
        Draw(ui);
        Assert.True(ui.WheelConsumedThisFrame);
        ui.EndFrame();

        Assert.True(metrics.MaxScrollY > 500f);
        Assert.InRange(metrics.ScrollY, metrics.MaxScrollY - 0.1f, metrics.MaxScrollY + 0.1f);
    }

    [Fact]
    public void VirtualGrid_MaterializesOnlyVisibleWindow_ForTenThousandItems()
    {
        var ui = new EgoUi();
        EgoVirtualGridRange range = default;

        ui.BeginFrame(EgoInputFrame.Create(800f, 400f));
        range = EgoVirtualGrid.Render(
            ui, "vg1", totalItemCount: 10_000, itemWidth: 100f, itemHeight: 120f, viewportHeight: 360f,
            state: 0,
            renderItem: (u, idx, _) => u.Label("i", $"#{idx}"),
            gap: 8f, fixedColumns: 4);
        ui.EndFrame();

        Assert.Equal(4, range.Columns);
        Assert.True(range.VisibleCount is > 0 and < 40, $"Expected O(1) window < 40 items, got {range.VisibleCount}");
        Assert.True(ui.Arena.Count < 160);
    }

    [Fact]
    public void TextInput_Typing_ImeBurst_Selection_Clipboard_And_Submit_WorkEndToEnd()
    {
        var ui = new EgoUi();
        var ime = new RecordingImeBridge();
        ui.ImeBridge = ime;

        var value = "";
        var submitted = false;
        EgoId inputId = default;

        void Draw(EgoUi u)
        {
            using (u.Column("form").Size(320f, 120f).Pad(10f))
            {
                EgoTextInput.Render(u, "name_in", ref value, out submitted, placeholder: "Type here");
                inputId = u.Arena.Get(2).Id; // child of form
            }
        }

        // Frame 1: measure & focus input explicitly
        ui.BeginFrame(EgoInputFrame.Create(600f, 400f));
        Draw(ui);
        ui.EndFrame();

        ui.SetFocus(inputId);

        // Frame 2: feed multi-char IME burst "Hello"
        ui.BeginFrame(EgoInputFrame.Create(600f, 400f));
        ui.FeedTextInput("Hello");
        Draw(ui);
        ui.EndFrame();

        Assert.Equal("Hello", value);
        Assert.Equal(1, ime.BeginCount);

        // Frame 3: Ctrl+A then Ctrl+C then Ctrl+V
        var selAll = EgoInputFrame.Create(600f, 400f);
        selAll.PressedKey = EgoKey.A;
        selAll.Modifiers = EgoKeyModifiers.Ctrl;
        ui.BeginFrame(selAll);
        Draw(ui);
        ui.EndFrame();

        var copy = EgoInputFrame.Create(600f, 400f);
        copy.PressedKey = EgoKey.C;
        copy.Modifiers = EgoKeyModifiers.Ctrl;
        ui.BeginFrame(copy);
        Draw(ui);
        ui.EndFrame();
        Assert.Equal("Hello", ui.Clipboard.GetText());

        // Move to end & paste
        var endKey = EgoInputFrame.Create(600f, 400f);
        endKey.PressedKey = EgoKey.End;
        ui.BeginFrame(endKey);
        Draw(ui);
        ui.EndFrame();

        var paste = EgoInputFrame.Create(600f, 400f);
        paste.PressedKey = EgoKey.V;
        paste.Modifiers = EgoKeyModifiers.Ctrl;
        ui.BeginFrame(paste);
        Draw(ui);
        ui.EndFrame();
        Assert.Equal("HelloHello", value);

        // Backspace removes last char
        var bs = EgoInputFrame.Create(600f, 400f);
        bs.PressedKey = EgoKey.Backspace;
        ui.BeginFrame(bs);
        Draw(ui);
        ui.EndFrame();
        Assert.Equal("HelloHell", value);

        // Enter submits
        var enter = EgoInputFrame.Create(600f, 400f);
        enter.PressedKey = EgoKey.Enter;
        ui.BeginFrame(enter);
        Draw(ui);
        ui.EndFrame();
        Assert.True(submitted);
    }

    [Fact]
    public void OverlayStack_ClampsAndFlipsAnchoredPopup_And_AlertDialogBlocksBackdropClose()
    {
        var vp = new EgoVec2(800f, 600f);
        // Anchor near bottom-right corner -> must flip above anchor and clamp X within viewport
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(
            new EgoRect(720f, 540f, 60f, 30f),
            new EgoVec2(220f, 140f),
            vp,
            EgoPlacement.BottomStart);

        Assert.True(pos.X + 220f <= vp.X - 7.9f, $"Expected clamped X, got {pos.X}");
        Assert.True(pos.Y < 540f, $"Expected flipped above anchor Y=540, got {pos.Y}");

        // AlertDialog must NOT dismiss on backdrop click (strict confirmation)
        var ui = new EgoUi();
        var open = true;
        var outcome = EgoAlertDialogOutcome.Pending;
        ClickAt(ui, new EgoVec2(10f, 10f), u =>
        {
            outcome = EgoAlertDialog.Render(u, "del_dlg", ref open, "Delete?", "Cannot undo.");
        });
        Assert.True(open);
        Assert.Equal(EgoAlertDialogOutcome.Pending, outcome);

        // Pressing Escape cancels cleanly
        var esc = EgoInputFrame.Create(1280f, 720f);
        esc.PressedKey = EgoKey.Escape;
        ui.BeginFrame(esc);
        outcome = EgoAlertDialog.Render(ui, "del_dlg", ref open, "Delete?", "Cannot undo.");
        ui.EndFrame();
        Assert.False(open);
        Assert.Equal(EgoAlertDialogOutcome.Cancelled, outcome);
    }

    [Fact]
    public void ListBox_KeyboardNavigation_SkipsDisabledItems_And_ActivatesOnEnter()
    {
        var ui = new EgoUi();
        var items = new EgoListBoxItem[]
        {
            new("One", SectionHeader: "Group A"),
            new("Two (disabled)", Disabled: true),
            new("Three", Shortcut: "Enter"),
        };
        var selected = 0;
        var activated = -1;

        var down = EgoInputFrame.Create(800f, 600f);
        down.PressedKey = EgoKey.Down;
        ui.BeginFrame(down);
        EgoListBox.RenderSingle(ui, "lb", items, ref selected, out activated);
        ui.EndFrame();
        Assert.Equal(2, selected);
        Assert.Equal(-1, activated);

        var enter = EgoInputFrame.Create(800f, 600f);
        enter.PressedKey = EgoKey.Enter;
        ui.BeginFrame(enter);
        EgoListBox.RenderSingle(ui, "lb", items, ref selected, out activated);
        ui.EndFrame();
        Assert.Equal(2, activated);
    }

    [Fact]
    public void Tabs_Accordion_Breadcrumbs_Pagination_Color_Table_TreeView_RenderWithoutErrors()
    {
        var ui = new EgoUi();
        var tabIdx = 0;
        var accMask = 1UL;
        var page = 5;
        var color = EgoColor.FromHex("#38BDF8");
        var selRow = 1;
        var sortCol = 0;
        var sortAsc = true;
        var selTree = 1;
        var toggleMask = 1UL;
        var switchOn = true;
        var low = 20f;
        var high = 80f;
        var num = 10f;
        var otp = "42";
        var selectIdx = 0;
        var query = "";

        var tabs = new EgoTabItem[] { new("General", 3), new("Audio"), new("Locked", Disabled: true) };
        var opts = new EgoListBoxItem[] { new("Alpha"), new("Beta"), new("Gamma") };
        var cols = new EgoTableColumn[] { new("Name", 140f), new("Value", 0f, 1f) };
        var tree = new EgoTreeNode[]
        {
            new(1, "Root", 0, true, true),
            new(2, "Child A", 1, false, false),
            new(3, "Child B", 1, false, false),
        };

        ui.BeginFrame(EgoInputFrame.Create(1280f, 900f));
        EgoTabs.Render(ui, "tabs", tabs, ref tabIdx, EgoTabsVariant.Underlined);
        EgoButtonGroup.ToggleMulti(ui, "tg", ["M", "S", "T"], ref toggleMask);
        EgoDisclosure.Accordion(ui, "acc", ["Sec 1", "Sec 2"], ref accMask, (u, i) => u.Label("c", $"Body {i}"));
        EgoBreadcrumbs.Render(ui, "bc", ["Home", "Solo", "Gate 1"]);
        EgoPagination.Render(ui, "pg", ref page, 20);
        EgoSelectionControls.Switch(ui, "sw", "VSync", ref switchOn);
        EgoSelectionControls.RangeSlider(ui, "rs", ref low, ref high, 0f, 100f);
        EgoNumberField.Render(ui, "nf", ref num, 0f, 100f, 1f, suffix: "px");
        EgoInputOtp.Render(ui, "otp", ref otp, 6);
        EgoPickers.Select(ui, "sel", opts, ref selectIdx);
        EgoPickers.ComboBox(ui, "cb", opts, ref query, ref selectIdx);
        EgoColorWidgets.Picker(ui, "cp", ref color);
        EgoDataTable.Render(ui, "tbl", cols, 50, 180f, 0, (u, r, c, _) => u.Label("cell", $"{r},{c}"), ref selRow, ref sortCol, ref sortAsc);
        EgoTreeView.Render(ui, "tree", tree, ref selTree, out _);
        ui.EndFrame();

        // Color HSV round-trip accuracy check
        EgoColorWidgets.RgbToHsv(color, out var h, out var s, out var v);
        var roundTrip = EgoColorWidgets.HsvToRgb(h, s, v, color.Af);
        Assert.InRange(Math.Abs(roundTrip.R - color.R), 0, 2);
        Assert.InRange(Math.Abs(roundTrip.G - color.G), 0, 2);
        Assert.InRange(Math.Abs(roundTrip.B - color.B), 0, 2);
        Assert.True(ui.DrawBuffer.CommandCount > 100);
    }
}
