using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// HeroUI v3 Semantic Button, IconButton, CloseButton, and Link components.
/// Supports intent variants, density sizes, leading/trailing tinted icons, loading pulse, and disabled states.
/// </summary>
public static class EgoButton
{
    public static void GetSizeMetrics(EgoSize size, out float padV, out float padH, out float fontSize, out float iconPx, out float minH)
    {
        switch (size)
        {
            case EgoSize.Xs:
                padV = 3f; padH = 8f; fontSize = 11f; iconPx = 12f; minH = 24f;
                break;
            case EgoSize.Sm:
                padV = 5f; padH = 11f; fontSize = 13f; iconPx = 14f; minH = 30f;
                break;
            case EgoSize.Lg:
                padV = 10f; padH = 18f; fontSize = 16f; iconPx = 18f; minH = 44f;
                break;
            default:
                padV = 7f; padH = 14f; fontSize = 14f; iconPx = 16f; minH = 36f;
                break;
        }
    }

    public static EgoWidgetResult Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        EgoSemanticVariant variant = EgoSemanticVariant.Secondary,
        EgoSize size = EgoSize.Md,
        ulong leadingIconTexId = 0UL,
        ulong trailingIconTexId = 0UL,
        bool loading = false,
        bool disabled = false,
        bool fullWidth = false,
        float? radius = null)
    {
        var t = ui.Theme;
        t.ResolveVariantColors(variant, out var bg, out var hoverBg, out var activeBg, out var fg, out var border);
        GetSizeMetrics(size, out var padV, out var padH, out var fontSize, out var iconPx, out var minH);
        var rad = radius ?? t.GetNumber("--radius-sm", 6f);
        var effDisabled = disabled || loading;

        using var scope = ui.Row(id)
            .Gap(6f)
            .Pad(padV, padH)
            .MinHeight(minH)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Radius(rad)
            .Bg(bg)
            .HoverBg(hoverBg)
            .ActiveBg(activeBg)
            .FocusBorder(t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")))
            .ActiveScale(0.97f)
            .Transition(0.14f, EgoEase.OutCubic)
            .Interactive()
            .Disabled(effDisabled);

        if (border.A > 0)
            scope.Border(1f, border).HoverBorder(t.GetColor("--border-hover", EgoColor.Lerp(border, EgoColor.White, 0.25f)));
        if (fullWidth)
            scope.WidthPct(100f);

        if (loading)
        {
            EgoSpinner.Render(ui, "__spin", iconPx, fg);
        }
        else if (leadingIconTexId != 0UL)
        {
            ui.Image("__lead_ico", leadingIconTexId).Size(iconPx, iconPx).Tint(fg);
        }

        if (!label.IsEmpty)
            ui.Label("__lbl", label).FontSize(fontSize).Bold(variant == EgoSemanticVariant.Primary).Color(fg).NoWrap();

        if (!loading && trailingIconTexId != 0UL)
            ui.Image("__trail_ico", trailingIconTexId).Size(iconPx, iconPx).Tint(fg);

        return scope.Result();
    }

    public static bool Clicked(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        EgoSemanticVariant variant = EgoSemanticVariant.Secondary,
        EgoSize size = EgoSize.Md,
        ulong leadingIconTexId = 0UL,
        bool loading = false,
        bool disabled = false) =>
        Render(ui, id, label, variant, size, leadingIconTexId, 0UL, loading, disabled).Clicked;

    public static EgoWidgetResult Icon(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ulong iconTexId,
        EgoSemanticVariant variant = EgoSemanticVariant.Ghost,
        EgoSize size = EgoSize.Md,
        bool disabled = false,
        bool circular = false)
    {
        GetSizeMetrics(size, out _, out _, out _, out var iconPx, out var minH);
        var t = ui.Theme;
        t.ResolveVariantColors(variant, out var bg, out var hoverBg, out var activeBg, out var fg, out var border);

        using var scope = ui.Row(id)
            .Size(minH, minH)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Radius(circular ? minH * 0.5f : t.GetNumber("--radius-sm", 6f))
            .Bg(bg)
            .HoverBg(hoverBg)
            .ActiveBg(activeBg)
            .FocusBorder(t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")))
            .HoverScale(1.05f)
            .ActiveScale(0.94f)
            .Transition(0.14f, EgoEase.OutCubic)
            .Interactive()
            .Disabled(disabled);

        if (border.A > 0)
            scope.Border(1f, border);

        if (iconTexId != 0UL)
            ui.Image("__ico", iconTexId).Size(iconPx, iconPx).Tint(fg);

        return scope.Result();
    }

    /// <summary>HeroUI standardized CloseButton with accessible touch target and optional SVG icon.</summary>
    public static bool Close(
        EgoUi ui,
        ReadOnlySpan<char> id,
        EgoSize size = EgoSize.Sm,
        ulong closeIconTexId = 0UL,
        bool disabled = false)
    {
        if (closeIconTexId != 0UL)
            return Icon(ui, id, closeIconTexId, EgoSemanticVariant.Ghost, size, disabled, circular: true).Clicked;

        GetSizeMetrics(size, out _, out _, out var fontSize, out _, out var minH);
        var t = ui.Theme;
        using var scope = ui.Row(id)
            .Size(minH, minH)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Radius(minH * 0.5f)
            .HoverBg(t.GetColor("--surface-tertiary", EgoColor.FromRgba(255, 255, 255, 28)))
            .ActiveBg(t.GetColor("--default", EgoColor.FromRgba(255, 255, 255, 42)))
            .FocusBorder(t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")))
            .HoverScale(1.06f)
            .ActiveScale(0.92f)
            .Transition(0.14f, EgoEase.OutCubic)
            .Interactive()
            .Disabled(disabled);
        ui.Label("__x", "×").FontSize(fontSize + 3f).Bold().Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
        return scope.Result().Clicked;
    }

    /// <summary>HeroUI semantic inline Link component.</summary>
    public static bool Link(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        EgoSize size = EgoSize.Md,
        bool disabled = false)
    {
        GetSizeMetrics(size, out _, out _, out var fontSize, out _, out _);
        var accent = ui.Theme.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var hoverAccent = ui.Theme.GetColor("--accent-hover", EgoColor.FromHex("#60A5FA"));

        using var scope = ui.Column(id).Gap(1f).Interactive().Disabled(disabled);
        var res = scope.Result();
        var col = res.Hovered ? hoverAccent : accent;
        ui.Label("__lnk", label).FontSize(fontSize).Color(col).NoWrap();
        using (ui.Div("__ul").Height(1f).WidthPct(100f).Bg(res.Hovered ? hoverAccent : accent.WithAlpha(0.55f))) { }
        return res.Clicked;
    }
}

/// <summary>
/// HeroUI ButtonGroup &amp; ToggleButtonGroup (single-select and multi-select bitmask) with joined corner radii.
/// </summary>
public static class EgoButtonGroup
{
    public static EgoNodeScope Begin(EgoUi ui, ReadOnlySpan<char> id) =>
        ui.Row(id).Gap(0f).Align(EgoAlign.Center);

    public static bool Item(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        int index,
        int count,
        bool selected = false,
        EgoSize size = EgoSize.Sm,
        bool disabled = false)
    {
        var t = ui.Theme;
        EgoButton.GetSizeMetrics(size, out var padV, out var padH, out var fontSize, out _, out var minH);
        var r = t.GetNumber("--radius-sm", 6f);
        var tl = index == 0 ? r : 0f;
        var bl = index == 0 ? r : 0f;
        var tr = index == count - 1 ? r : 0f;
        var br = index == count - 1 ? r : 0f;

        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var accentFg = t.GetColor("--accent-foreground", EgoColor.White);
        var bg = selected ? accent : t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D"));
        var hoverBg = selected ? t.GetColor("--accent-hover", EgoColor.FromHex("#60A5FA")) : t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));
        var fg = selected ? accentFg : t.GetColor("--foreground", EgoColor.White);
        var border = selected ? accent : t.GetColor("--border", EgoColor.FromHex("#314263"));

        using var scope = ui.Row(id)
            .Pad(padV, padH)
            .MinHeight(minH)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Bg(bg)
            .HoverBg(hoverBg)
            .Border(1f, border)
            .Radius(tl, tr, br, bl)
            .Selected(selected)
            .Interactive()
            .Disabled(disabled);

        ui.Label("__lbl", label).FontSize(fontSize).Bold(selected).Color(fg).NoWrap();
        return scope.Result().Clicked;
    }

    public static bool ToggleSingle(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> labels,
        ref int selectedIndex,
        EgoSize size = EgoSize.Sm,
        bool disabled = false)
    {
        var changed = false;
        using (Begin(ui, id))
        {
            for (var i = 0; i < labels.Length; i++)
            {
                using (ui.Key(i))
                {
                    if (Item(ui, "__tb", labels[i], i, labels.Length, i == selectedIndex, size, disabled))
                    {
                        if (selectedIndex != i)
                        {
                            selectedIndex = i;
                            changed = true;
                            ui.RequestDirty();
                        }
                    }
                }
            }
        }
        return changed;
    }

    public static bool ToggleMulti(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> labels,
        ref ulong selectedMask,
        EgoSize size = EgoSize.Sm,
        bool disabled = false)
    {
        var changed = false;
        using (Begin(ui, id))
        {
            var count = Math.Min(labels.Length, 64);
            for (var i = 0; i < count; i++)
            {
                var bit = 1UL << i;
                var isOn = (selectedMask & bit) != 0UL;
                using (ui.Key(i))
                {
                    if (Item(ui, "__tm", labels[i], i, count, isOn, size, disabled))
                    {
                        selectedMask ^= bit;
                        changed = true;
                        ui.RequestDirty();
                    }
                }
            }
        }
        return changed;
    }
}

/// <summary>
/// HeroUI Kbd keyboard/gamepad shortcut keycap component.
/// </summary>
public static class EgoKbd
{
    public static void Key(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> keyText, EgoSize size = EgoSize.Sm)
    {
        var t = ui.Theme;
        var fontSize = size switch { EgoSize.Xs => 10f, EgoSize.Lg => 14f, EgoSize.Md => 12f, _ => 11f };
        var padV = size == EgoSize.Xs ? 1f : 2f;
        var padH = size == EgoSize.Xs ? 4f : 6f;

        using (ui.Row(id)
            .Pad(padV, padH)
            .MinWidth(fontSize + padH * 1.4f)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Bg(t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
            .Border(1f, t.GetColor("--border-hover", EgoColor.FromHex("#5372A6")))
            .Radius(t.GetNumber("--radius-xs", 4f))
            .Shadow(0f, 1.5f, 0f, EgoColor.FromRgba(0, 0, 0, 140)))
        {
            ui.Label("__k", keyText)
                .FontSize(fontSize)
                .Bold()
                .Color(t.GetColor("--foreground", EgoColor.White))
                .NoWrap();
        }
    }

    public static void Combo(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<string> keys, EgoSize size = EgoSize.Sm)
    {
        var muted = ui.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4"));
        using (ui.Row(id).Gap(3f).Align(EgoAlign.Center))
        {
            for (var i = 0; i < keys.Length; i++)
            {
                if (i > 0)
                    ui.Label("__plus", "+").FontSize(10f).Color(muted).NoWrap();
                using (ui.Key(i))
                    Key(ui, "__kc", keys[i], size);
            }
        }
    }
}

/// <summary>
/// HeroUI Badge (text, count, status dot), Chip, and TagGroup components.
/// </summary>
public static class EgoBadge
{
    public static void Text(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> text,
        EgoStatusIntent intent = EgoStatusIntent.Neutral,
        bool solid = false,
        EgoSize size = EgoSize.Sm)
    {
        ui.Theme.ResolveIntentColors(intent, out var accent, out var softBg, out var onAccent, out var border);
        var fontSize = size switch { EgoSize.Xs => 10f, EgoSize.Lg => 13f, EgoSize.Md => 12f, _ => 11f };
        var padV = size == EgoSize.Xs ? 1f : 2f;
        var padH = size == EgoSize.Xs ? 5f : 8f;

        using (ui.Row(id)
            .Pad(padV, padH)
            .Align(EgoAlign.Center)
            .Justify(EgoJustify.Center)
            .Bg(solid ? accent : softBg)
            .Border(solid ? 0f : 1f, border)
            .Radius(999f))
        {
            ui.Label("__b", text)
                .FontSize(fontSize)
                .Bold()
                .Color(solid ? onAccent : (intent == EgoStatusIntent.Neutral ? ui.Theme.GetColor("--foreground", EgoColor.White) : accent))
                .NoWrap();
        }
    }

    public static void Count(EgoUi ui, ReadOnlySpan<char> id, int count, int maxCount = 99, EgoStatusIntent intent = EgoStatusIntent.Danger)
    {
        if (count <= 0) return;
        Span<char> buf = stackalloc char[16];
        int len;
        if (count > maxCount)
        {
            maxCount.TryFormat(buf, out len);
            buf[len++] = '+';
        }
        else
        {
            count.TryFormat(buf, out len);
        }
        Text(ui, id, buf[..len], intent, solid: true, size: EgoSize.Xs);
    }

    public static void Dot(EgoUi ui, ReadOnlySpan<char> id, EgoStatusIntent intent = EgoStatusIntent.Success, float diameter = 8f)
    {
        ui.Theme.ResolveIntentColors(intent, out var accent, out _, out _, out _);
        using (ui.Div(id).Size(diameter, diameter).Radius(diameter * 0.5f).Bg(accent)) { }
    }
}

public readonly record struct EgoChipResult(bool Clicked, bool Removed);

public static class EgoChip
{
    public static EgoChipResult Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        EgoStatusIntent intent = EgoStatusIntent.Neutral,
        bool selected = false,
        bool removable = false,
        EgoSize size = EgoSize.Sm,
        ulong iconTexId = 0UL,
        bool interactive = true)
    {
        var removed = false;
        var t = ui.Theme;
        t.ResolveIntentColors(intent, out var accent, out var softBg, out var onAccent, out var border);

        var fontSize = size == EgoSize.Xs ? 11f : (size == EgoSize.Lg ? 14f : 12f);
        var padV = size == EgoSize.Xs ? 2f : 4f;
        var padH = size == EgoSize.Xs ? 7f : 10f;
        var bg = selected ? accent : softBg;
        var fg = selected ? onAccent : (intent == EgoStatusIntent.Neutral ? t.GetColor("--foreground", EgoColor.White) : accent);

        using var scope = ui.Row(id)
            .Gap(5f)
            .Pad(padV, padH)
            .Align(EgoAlign.Center)
            .Bg(bg)
            .HoverBg(EgoColor.Lerp(bg, EgoColor.White, 0.12f))
            .Border(1f, selected ? accent : border)
            .Radius(999f)
            .HoverScale(1.03f)
            .ActiveScale(0.96f)
            .Transition(0.14f, EgoEase.OutCubic)
            .Selected(selected);

        if (interactive)
            scope.Interactive();

        if (iconTexId != 0UL)
            ui.Image("__ico", iconTexId).Size(fontSize + 1f, fontSize + 1f).Tint(fg);

        ui.Label("__lbl", label).FontSize(fontSize).Bold(selected).Color(fg).NoWrap();

        if (removable)
        {
            using var rmScope = ui.Row("__rm")
                .Size(16f, 16f)
                .Justify(EgoJustify.Center)
                .Align(EgoAlign.Center)
                .Radius(8f)
                .HoverBg(EgoColor.FromRgba(0, 0, 0, 64))
                .Interactive();
            ui.Label("__x", "×").FontSize(12f).Bold().Color(fg);
            if (rmScope.Clicked())
                removed = true;
        }

        return new EgoChipResult(interactive && !removed && scope.Clicked(), removed);
    }
}

public static class EgoTagGroup
{
    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> tags,
        out int clickedIndex,
        out int removedIndex,
        ulong selectedMask = 0UL,
        bool removable = true,
        EgoStatusIntent intent = EgoStatusIntent.Neutral,
        EgoSize size = EgoSize.Sm)
    {
        clickedIndex = -1;
        removedIndex = -1;
        using (ui.Row(id).Wrap().Gap(6f).Align(EgoAlign.Center))
        {
            for (var i = 0; i < tags.Length; i++)
            {
                var isSelected = i < 64 && (selectedMask & (1UL << i)) != 0UL;
                using (ui.Key(i))
                {
                    var res = EgoChip.Render(ui, "__tag", tags[i], intent, isSelected, removable, size);
                    if (res.Clicked)
                        clickedIndex = i;
                    if (res.Removed)
                        removedIndex = i;
                }
            }
        }
    }
}

public readonly record struct EgoAvatarItem(ulong TextureId, string Initials, EgoStatusIntent? Status = null);

/// <summary>
/// HeroUI Avatar &amp; AvatarGroup with automatic initials fallback and status dot.
/// </summary>
public static class EgoAvatar
{
    private static readonly EgoColor[] FallbackPalette =
    [
        EgoColor.FromHex("#2563EB"),
        EgoColor.FromHex("#7C3AED"),
        EgoColor.FromHex("#059669"),
        EgoColor.FromHex("#D97706"),
        EgoColor.FromHex("#DB2777"),
        EgoColor.FromHex("#0891B2"),
    ];

    public static EgoWidgetResult Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ulong textureId,
        ReadOnlySpan<char> fallbackInitials = default,
        float sizePx = 36f,
        bool circular = true,
        EgoStatusIntent? status = null,
        EgoColor? ringColor = null)
    {
        var rad = circular ? sizePx * 0.5f : ui.Theme.GetNumber("--radius-sm", 6f);
        var hash = EgoId.Hash(fallbackInitials.IsEmpty ? id : fallbackInitials).Value;
        var fallbackBg = FallbackPalette[hash % (ulong)FallbackPalette.Length];

        using var scope = ui.Div(id)
            .Size(sizePx, sizePx)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Radius(rad)
            .Bg(textureId == 0UL ? fallbackBg : ui.Theme.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
            .Border(ringColor.HasValue ? 2f : 1f, ringColor ?? ui.Theme.GetColor("--border", EgoColor.FromHex("#314263")))
            .Overflow(EgoOverflow.Hidden);

        if (textureId != 0UL)
        {
            ui.Image("__img", textureId).Size(sizePx, sizePx).Radius(rad);
        }
        else if (!fallbackInitials.IsEmpty)
        {
            var shown = fallbackInitials.Length > 2 ? fallbackInitials[..2] : fallbackInitials;
            ui.Label("__ini", shown).FontSize(MathF.Max(10f, sizePx * 0.38f)).Bold().Color(EgoColor.White).NoWrap();
        }

        if (status.HasValue)
        {
            var dotSz = MathF.Max(8f, sizePx * 0.28f);
            ui.Theme.ResolveIntentColors(status.Value, out var dotCol, out _, out _, out _);
            using (ui.Div("__dot")
                .Position(EgoPosition.Absolute)
                .InsetRightBottom(0f, 0f)
                .Size(dotSz, dotSz)
                .Radius(dotSz * 0.5f)
                .Bg(dotCol)
                .Border(1.5f, ui.Theme.GetColor("--surface", EgoColor.FromHex("#161E2E"))))
            { }
        }

        return scope.Result();
    }

    public static void Group(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoAvatarItem> items,
        int maxVisible = 4,
        float sizePx = 32f)
    {
        var shown = Math.Min(items.Length, Math.Max(1, maxVisible));
        var overflow = items.Length - shown;
        var ring = ui.Theme.GetColor("--surface", EgoColor.FromHex("#161E2E"));

        using (ui.Row(id).Gap(-sizePx * 0.22f).Align(EgoAlign.Center))
        {
            for (var i = 0; i < shown; i++)
            {
                using (ui.Key(i))
                    Render(ui, "__av", items[i].TextureId, items[i].Initials, sizePx, circular: true, status: items[i].Status, ringColor: ring);
            }
            if (overflow > 0)
            {
                Span<char> buf = stackalloc char[12];
                buf[0] = '+';
                overflow.TryFormat(buf[1..], out var written);
                using (ui.Div("__more")
                    .Size(sizePx, sizePx)
                    .Justify(EgoJustify.Center)
                    .Align(EgoAlign.Center)
                    .Radius(sizePx * 0.5f)
                    .Bg(ui.Theme.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
                    .Border(2f, ring))
                {
                    ui.Label("__ov", buf[..(written + 1)]).FontSize(MathF.Max(10f, sizePx * 0.34f)).Bold().Color(ui.Theme.GetColor("--foreground", EgoColor.White));
                }
            }
        }
    }
}
