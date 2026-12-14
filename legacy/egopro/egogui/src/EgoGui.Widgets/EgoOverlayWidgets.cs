using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Centralized Z-order and dismissal coordinator for stacked Modals, AlertDialogs, Drawers, Popovers, ContextMenus, and Tooltips.
/// </summary>
public sealed class EgoOverlayStack
{
    public const int BaseModalZ = 1000;
    public const int LayerStepZ = 20;

    private int _depth;
    private EgoId _topOverlayId;

    public int ActiveDepth => _depth;
    public EgoId TopOverlayId => _topOverlayId;

    public void BeginFrame()
    {
        _depth = 0;
        _topOverlayId = default;
    }

    public int PushLayer(EgoId overlayId)
    {
        var z = BaseModalZ + _depth * LayerStepZ;
        _depth++;
        _topOverlayId = overlayId;
        return z;
    }

    /// <summary>Computes a viewport-clamped anchor position with automatic flip so popovers/menus/tooltips never clip off-screen.</summary>
    public static EgoVec2 PlaceRelativeToAnchor(
        EgoRect anchor,
        EgoVec2 popupSize,
        EgoVec2 viewport,
        EgoPlacement placement = EgoPlacement.BottomStart,
        float offset = 6f,
        float margin = 8f)
    {
        float x, y;
        switch (placement)
        {
            case EgoPlacement.TopStart:
                x = anchor.X; y = anchor.Y - popupSize.Y - offset; break;
            case EgoPlacement.Top:
                x = anchor.Center.X - popupSize.X * 0.5f; y = anchor.Y - popupSize.Y - offset; break;
            case EgoPlacement.TopEnd:
                x = anchor.Right - popupSize.X; y = anchor.Y - popupSize.Y - offset; break;
            case EgoPlacement.Bottom:
                x = anchor.Center.X - popupSize.X * 0.5f; y = anchor.Bottom + offset; break;
            case EgoPlacement.BottomEnd:
                x = anchor.Right - popupSize.X; y = anchor.Bottom + offset; break;
            case EgoPlacement.Right:
                x = anchor.Right + offset; y = anchor.Center.Y - popupSize.Y * 0.5f; break;
            case EgoPlacement.Left:
                x = anchor.X - popupSize.X - offset; y = anchor.Center.Y - popupSize.Y * 0.5f; break;
            default: // BottomStart
                x = anchor.X; y = anchor.Bottom + offset; break;
        }

        // Auto flip vertically if clipping bottom or top
        if (y + popupSize.Y + margin > viewport.Y && anchor.Y - popupSize.Y - offset >= margin)
            y = anchor.Y - popupSize.Y - offset;
        else if (y < margin && anchor.Bottom + offset + popupSize.Y + margin <= viewport.Y)
            y = anchor.Bottom + offset;

        // Clamp strictly within viewport safe margins
        x = Math.Clamp(x, margin, MathF.Max(margin, viewport.X - popupSize.X - margin));
        y = Math.Clamp(y, margin, MathF.Max(margin, viewport.Y - popupSize.Y - margin));
        return new EgoVec2(x, y);
    }
}

/// <summary>
/// HeroUI Compound Modal (<c>Backdrop + Dialog + Header + Body + Footer</c>) with scrim, ESC &amp; backdrop dismissal, and wheel blocking.
/// </summary>
public static class EgoModal
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref bool isOpen,
        ReadOnlySpan<char> title,
        Action<EgoUi> renderBody,
        Action<EgoUi>? renderFooter = null,
        float width = 480f,
        bool dismissOnBackdrop = true,
        bool dismissOnEscape = true,
        bool showCloseButton = true,
        int zIndex = 1000)
    {
        if (!isOpen)
            return false;

        var t = ui.Theme;
        if (dismissOnEscape && ui.ConsumeKey(EgoKey.Escape))
        {
            isOpen = false;
            ui.RequestDirty();
            return false;
        }

        using var backdrop = ui.Div(id)
            .Position(EgoPosition.Fixed)
            .InsetAll(0f)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Bg(t.GetColor("--scrim", EgoColor.FromRgba(6, 10, 18, 178)))
            .ZIndex(zIndex)
            .Interactive();

        var fadeIn = ui.UseMountTween(0f, 1f, 0.18f, EgoEase.OutCubic);
        var popIn = ui.UseMountTween(0f, 1f, 0.24f, EgoEase.OutBack);
        backdrop.Opacity(Math.Clamp(fadeIn, 0.05f, 1f));

        // Block scroll bleed-through to underlying views
        ui.ConsumeScrollWheel();

        var dialogScale = 0.94f + 0.06f * popIn;
        var dialogSlideY = (1f - Math.Clamp(fadeIn, 0f, 1f)) * 14f;
        using var dialog = ui.Column("__dialog")
            .Width(MathF.Min(width, MathF.Max(260f, ui.Input.ViewportSize.X - 32f)))
            .MaxHeight(MathF.Max(220f, ui.Input.ViewportSize.Y - 48f))
            .Pad(18f)
            .Gap(12f)
            .Bg(t.GetColor("--overlay", EgoColor.FromHex("#1A2438")))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(t.GetNumber("--radius-lg", 14f))
            .Shadow(0f, 18f, 44f, EgoColor.FromRgba(0, 0, 0, 180))
            .Translate(0f, dialogSlideY)
            .Scale(dialogScale)
            .CapturePointer();

        if (!title.IsEmpty || showCloseButton)
        {
            using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(8f))
            {
                if (!title.IsEmpty)
                    ui.Label("__ttl", title).FontSize(17f).Bold().Color(t.GetColor("--overlay-foreground", EgoColor.White));
                else
                    using (ui.Div("__sp").Grow(1f)) { }

                if (showCloseButton && EgoButton.Close(ui, "__cls", EgoSize.Sm))
                {
                    isOpen = false;
                    ui.RequestDirty();
                }
            }
            EgoSeparator.Horizontal(ui, marginVertical: 0f);
        }

        using (ui.Column("__body").WidthPct(100f).Grow(1f).Gap(8f).Overflow(EgoOverflow.Scroll))
        {
            renderBody(ui);
        }

        if (renderFooter is not null)
        {
            EgoSeparator.Horizontal(ui, marginVertical: 0f);
            using (ui.Row("__ftr").WidthPct(100f).Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(8f))
                renderFooter(ui);
        }

        if (dismissOnBackdrop && backdrop.Clicked() && !dialog.ContainsPointer())
        {
            isOpen = false;
            ui.RequestDirty();
        }

        return isOpen;
    }
}

public enum EgoAlertDialogOutcome : byte
{
    Pending = 0,
    Confirmed = 1,
    Cancelled = 2,
}

/// <summary>
/// HeroUI AlertDialog: strict confirmation dialog for destructive or critical actions
/// (backdrop dismissal disabled by default to prevent accidental closure).
/// </summary>
public static class EgoAlertDialog
{
    public static EgoAlertDialogOutcome Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref bool isOpen,
        ReadOnlySpan<char> title,
        ReadOnlySpan<char> message,
        ReadOnlySpan<char> confirmLabel = default,
        ReadOnlySpan<char> cancelLabel = default,
        EgoSemanticVariant confirmVariant = EgoSemanticVariant.Danger,
        int zIndex = 1040)
    {
        if (!isOpen)
            return EgoAlertDialogOutcome.Pending;

        var outcome = EgoAlertDialogOutcome.Pending;
        var confirmTxt = confirmLabel.IsEmpty ? "Confirm" : confirmLabel;
        var cancelTxt = cancelLabel.IsEmpty ? "Cancel" : cancelLabel;

        var confirmedLocal = false;
        var cancelledLocal = false;
        var msgStr = message.ToString();
        var confirmStr = confirmTxt.ToString();
        var cancelStr = cancelTxt.ToString();

        EgoModal.Render(
            ui, id, ref isOpen, title,
            renderBody: u =>
            {
                u.Label("__msg", msgStr)
                    .FontSize(14f)
                    .Color(u.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
            },
            renderFooter: u =>
            {
                if (EgoButton.Clicked(u, "__cancel", cancelStr, EgoSemanticVariant.Secondary, EgoSize.Md))
                    cancelledLocal = true;
                if (EgoButton.Clicked(u, "__confirm", confirmStr, confirmVariant, EgoSize.Md))
                    confirmedLocal = true;
            },
            width: 420f,
            dismissOnBackdrop: false,
            dismissOnEscape: true,
            showCloseButton: false,
            zIndex: zIndex);

        if (confirmedLocal)
        {
            isOpen = false;
            outcome = EgoAlertDialogOutcome.Confirmed;
            ui.RequestDirty();
        }
        else if (cancelledLocal || !isOpen)
        {
            isOpen = false;
            outcome = EgoAlertDialogOutcome.Cancelled;
            ui.RequestDirty();
        }

        return outcome;
    }
}

public enum EgoDrawerSide : byte { Left = 0, Right = 1, Bottom = 2, Top = 3 }

/// <summary>
/// HeroUI Drawer / Sheet slide-out overlay panel with spring entrance animation and scrim backdrop.
/// </summary>
public static class EgoDrawer
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref bool isOpen,
        ReadOnlySpan<char> title,
        Action<EgoUi> renderBody,
        EgoDrawerSide side = EgoDrawerSide.Right,
        float extent = 360f,
        bool dismissOnBackdrop = true,
        int zIndex = 1020)
    {
        var openProgress = ui.UseTween(isOpen ? 1f : 0f, isOpen ? 0.26f : 0.20f, isOpen ? EgoEase.OutExpo : EgoEase.InCubic);
        if (!isOpen && openProgress < 0.01f)
            return false;

        var t = ui.Theme;
        if (isOpen && ui.ConsumeKey(EgoKey.Escape))
        {
            isOpen = false;
            ui.RequestDirty();
        }

        var vp = ui.Input.ViewportSize;
        var clampedExtent = side is EgoDrawerSide.Left or EgoDrawerSide.Right
            ? MathF.Min(extent, MathF.Max(220f, vp.X - 32f))
            : MathF.Min(extent, MathF.Max(180f, vp.Y - 32f));

        using var backdrop = ui.Div(id)
            .Position(EgoPosition.Fixed)
            .InsetAll(0f)
            .Bg(t.GetColor("--scrim", EgoColor.FromRgba(6, 10, 18, 178)).WithAlpha(0.65f * openProgress))
            .ZIndex(zIndex)
            .Interactive();

        if (isOpen)
            ui.ConsumeScrollWheel();

        var offset = (1f - openProgress) * clampedExtent;
        var panel = ui.Column("__drawer_panel")
            .Position(EgoPosition.Fixed)
            .Pad(16f)
            .Gap(10f)
            .Bg(t.GetColor("--overlay", EgoColor.FromHex("#1A2438")))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Shadow(0f, 12f, 36f, EgoColor.FromRgba(0, 0, 0, 175))
            .ZIndex(zIndex + 1)
            .CapturePointer();

        ref var ps = ref ui.Arena.Get(panel.NodeIndex).Style;
        switch (side)
        {
            case EgoDrawerSide.Left:
                panel.Size(clampedExtent, vp.Y);
                ps.InsetTop = EgoLength.Px(0f);
                ps.InsetLeft = EgoLength.Px(-offset);
                break;
            case EgoDrawerSide.Bottom:
                panel.Size(vp.X, clampedExtent).Radius(14f, 14f, 0f, 0f);
                ps.InsetLeft = EgoLength.Px(0f);
                ps.InsetBottom = EgoLength.Px(-offset);
                break;
            case EgoDrawerSide.Top:
                panel.Size(vp.X, clampedExtent).Radius(0f, 0f, 14f, 14f);
                ps.InsetLeft = EgoLength.Px(0f);
                ps.InsetTop = EgoLength.Px(-offset);
                break;
            default: // Right
                panel.Size(clampedExtent, vp.Y);
                ps.InsetTop = EgoLength.Px(0f);
                ps.InsetRight = EgoLength.Px(-offset);
                break;
        }

        using (panel)
        {
            using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
            {
                ui.Label("__ttl", title).FontSize(16f).Bold().Color(t.GetColor("--overlay-foreground", EgoColor.White));
                if (EgoButton.Close(ui, "__cls", EgoSize.Sm))
                {
                    isOpen = false;
                    ui.RequestDirty();
                }
            }
            EgoSeparator.Horizontal(ui, marginVertical: 0f);
            using (ui.Column("__body").WidthPct(100f).Grow(1f).Gap(8f).Overflow(EgoOverflow.Scroll))
                renderBody(ui);
        }

        if (isOpen && dismissOnBackdrop && backdrop.Clicked() && !panel.ContainsPointer())
        {
            isOpen = false;
            ui.RequestDirty();
        }

        return isOpen;
    }
}

/// <summary>
/// HeroUI Popover, ContextMenu, and delayed Tooltip overlays with automatic viewport clamping/flipping.
/// </summary>
public static class EgoPopover
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref bool isOpen,
        EgoRect anchorRect,
        Action<EgoUi> renderContent,
        EgoPlacement placement = EgoPlacement.BottomStart,
        float width = 260f,
        int zIndex = 1080)
    {
        if (!isOpen)
            return false;

        if (ui.ConsumeKey(EgoKey.Escape))
        {
            isOpen = false;
            ui.RequestDirty();
            return false;
        }

        var t = ui.Theme;
        var prevSize = ui.UseState(new EgoVec2(width, 160f));
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(anchorRect, prevSize.Value, ui.Input.ViewportSize, placement);

        using var pop = ui.Column(id)
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .Width(width)
            .Pad(10f)
            .Gap(6f)
            .Bg(t.GetColor("--overlay", EgoColor.FromHex("#1A2438")))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(t.GetNumber("--radius-md", 10f))
            .Shadow(0f, 10f, 28f, EgoColor.FromRgba(0, 0, 0, 150))
            .ZIndex(zIndex)
            .CapturePointer();

        var popAnim = ui.UseMountTween(0f, 1f, 0.16f, EgoEase.OutCubic);
        pop.Opacity(Math.Clamp(popAnim, 0.05f, 1f)).Translate(0f, (1f - popAnim) * -6f);

        renderContent(ui);

        var actualRect = ui.GetLastRect(pop.Id);
        if (!actualRect.IsEmpty)
            prevSize.Value = actualRect.Size;
        if (ui.Input.PointerPressed && !actualRect.IsEmpty && !actualRect.Contains(ui.Input.PointerPos) && !anchorRect.Contains(ui.Input.PointerPos))
        {
            isOpen = false;
            ui.RequestDirty();
        }

        return isOpen;
    }

    /// <summary>Floating right-click ContextMenu anchored to a screen point, backed by <see cref="EgoListBox"/>.</summary>
    public static int ContextMenu(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref bool isOpen,
        EgoVec2 anchorPoint,
        ReadOnlySpan<EgoListBoxItem> items,
        float width = 220f,
        int zIndex = 1120)
    {
        if (!isOpen)
            return -1;

        var selected = -1;
        var activated = -1;
        var anchorRect = new EgoRect(anchorPoint.X, anchorPoint.Y, 1f, 1f);
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(anchorRect, new EgoVec2(width, MathF.Min(280f, items.Length * 32f + 12f)), ui.Input.ViewportSize, EgoPlacement.BottomStart, offset: 2f);

        if (ui.ConsumeKey(EgoKey.Escape))
        {
            isOpen = false;
            ui.RequestDirty();
            return -1;
        }

        using var menu = ui.Column(id)
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .Width(width)
            .ZIndex(zIndex)
            .CapturePointer();

        var menuAnim = ui.UseMountTween(0f, 1f, 0.15f, EgoEase.OutCubic);
        menu.Opacity(Math.Clamp(menuAnim, 0.05f, 1f)).Translate(0f, (1f - menuAnim) * -5f);

        EgoListBox.RenderSingle(ui, "__ctx_list", items, ref selected, out activated);

        if (activated >= 0)
        {
            isOpen = false;
            ui.RequestDirty();
            return activated;
        }

        var rect = ui.GetLastRect(menu.Id);
        if (ui.Input.PointerPressed && !rect.IsEmpty && !rect.Contains(ui.Input.PointerPos))
        {
            isOpen = false;
            ui.RequestDirty();
        }
        return -1;
    }
}

public static class EgoTooltip
{
    public static void Attach(
        EgoUi ui,
        ReadOnlySpan<char> id,
        in EgoWidgetResult target,
        ReadOnlySpan<char> text,
        EgoPlacement placement = EgoPlacement.Top,
        float delaySeconds = 0.35f,
        int zIndex = 1160)
    {
        if (text.IsEmpty)
            return;

        var hoverTimer = ui.UseState(0f);
        if (target.Hovered)
        {
            if (hoverTimer.Value < delaySeconds)
            {
                hoverTimer.Value += ui.Input.DeltaTime;
                ui.RequestActiveAnimation();
                return;
            }
        }
        else
        {
            if (hoverTimer.Value > 0f)
                hoverTimer.Value = 0f;
            return;
        }

        var t = ui.Theme;
        var measured = ui.MeasureText(text, 12f, false, 260f);
        var tipSize = new EgoVec2(measured.X + 18f, measured.Y + 12f);
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(target.PrevRect, tipSize, ui.Input.ViewportSize, placement, offset: 6f);

        using (var tip = ui.Div(id)
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .MaxWidth(280f)
            .Pad(5f, 9f)
            .Bg(t.GetColor("--overlay", EgoColor.FromHex("#0F172A")))
            .Border(1f, t.GetColor("--border-hover", EgoColor.FromHex("#475569")))
            .Radius(t.GetNumber("--radius-xs", 4f))
            .Shadow(0f, 6f, 16f, EgoColor.FromRgba(0, 0, 0, 150))
            .ZIndex(zIndex))
        {
            var tipAnim = ui.UseMountTween(0f, 1f, 0.14f, EgoEase.OutCubic);
            tip.Opacity(Math.Clamp(tipAnim, 0.05f, 1f)).Translate(0f, (1f - tipAnim) * 4f);
            ui.Label("__tip", text).FontSize(12f).Color(t.GetColor("--overlay-foreground", EgoColor.White));
        }
    }
}
