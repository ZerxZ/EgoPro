using EgoGui.Core;

namespace EgoGui.Widgets;

public readonly record struct EgoTabItem(string Label, int BadgeCount = 0, ulong IconTexId = 0UL, bool Disabled = false);

public enum EgoTabsVariant : byte
{
    Underlined = 0,
    Pill = 1,
    Segmented = 2,
}

/// <summary>
/// HeroUI Tabs &amp; SegmentedControl with horizontal/vertical orientation, badge counts, disabled tabs,
/// and underlined/pill/segmented styling.
/// </summary>
public static class EgoTabs
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoTabItem> tabs,
        ref int activeIndex,
        EgoTabsVariant variant = EgoTabsVariant.Underlined,
        bool vertical = false,
        EgoSize size = EgoSize.Md)
    {
        var changed = false;
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var accentFg = t.GetColor("--accent-foreground", EgoColor.White);
        var fg = t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));
        EgoButton.GetSizeMetrics(size, out var padV, out var padH, out var fontSize, out var iconPx, out _);

        var root = vertical ? ui.Column(id) : ui.Row(id);
        root.Gap(variant == EgoTabsVariant.Segmented ? 2f : 4f);
        if (variant == EgoTabsVariant.Segmented)
        {
            root.Pad(3f)
                .Bg(t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
                .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
                .Radius(t.GetNumber("--radius-md", 10f));
        }

        using (root)
        {
            for (var i = 0; i < tabs.Length; i++)
            {
                ref readonly var tab = ref tabs[i];
                var isActive = i == activeIndex;

                using (ui.Key(i))
                {
                    var itemBg = variant switch
                    {
                        EgoTabsVariant.Pill => isActive ? accent : EgoColor.Transparent,
                        EgoTabsVariant.Segmented => isActive ? t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")) : EgoColor.Transparent,
                        _ => EgoColor.Transparent,
                    };
                    var itemFg = (variant == EgoTabsVariant.Pill && isActive) ? accentFg : (isActive ? fg : muted);

                    using var tabWrap = ui.Column("__tab")
                        .Gap(0f)
                        .Radius(t.GetNumber("--radius-sm", 6f))
                        .Bg(itemBg)
                        .HoverBg(isActive ? itemBg : t.GetColor("--surface-secondary", EgoColor.FromRgba(255, 255, 255, 16)))
                        .ActiveScale(0.97f)
                        .Transition(0.16f, EgoEase.OutCubic)
                        .Selected(isActive)
                        .Interactive()
                        .Disabled(tab.Disabled);

                    using (ui.Row("__inner").Pad(padV, padH).Gap(6f).Align(EgoAlign.Center).Justify(EgoJustify.Center))
                    {
                        if (tab.IconTexId != 0UL)
                            ui.Image("__ico", tab.IconTexId).Size(iconPx, iconPx).Tint(itemFg);
                        ui.Label("__lbl", tab.Label).FontSize(fontSize).Bold(isActive).Color(itemFg).NoWrap();
                        if (tab.BadgeCount > 0)
                            EgoBadge.Count(ui, "__bdg", tab.BadgeCount, intent: isActive ? EgoStatusIntent.Info : EgoStatusIntent.Neutral);
                    }

                    if (variant == EgoTabsVariant.Underlined)
                    {
                        var barScale = ui.UseTween(isActive ? 1f : 0f, 0.20f, EgoEase.OutCubic);
                        using (ui.Div("__ind")
                            .Height(2.5f)
                            .WidthPct(100f)
                            .Radius(2f)
                            .Scale(MathF.Max(0.01f, barScale), 1f)
                            .Opacity(barScale)
                            .Bg(accent))
                        { }
                    }

                    if (tabWrap.Clicked() && !tab.Disabled && activeIndex != i)
                    {
                        activeIndex = i;
                        changed = true;
                        ui.RequestDirty();
                    }
                }
            }
        }
        return changed;
    }

    public static bool Segmented(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> labels,
        ref int activeIndex,
        EgoSize size = EgoSize.Sm)
    {
        var items = new EgoTabItem[labels.Length];
        for (var i = 0; i < labels.Length; i++)
            items[i] = new EgoTabItem(labels[i]);
        return Render(ui, id, items, ref activeIndex, EgoTabsVariant.Segmented, vertical: false, size: size);
    }
}

/// <summary>
/// HeroUI Disclosure (single collapsible section) &amp; Accordion (single or multi-open collapsible group).
/// </summary>
public static class EgoDisclosure
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> title,
        ref bool isOpen,
        Action<EgoUi> renderBody,
        ReadOnlySpan<char> subtitle = default,
        bool bordered = true)
    {
        var changed = false;
        var t = ui.Theme;

        using var root = ui.Column(id)
            .WidthPct(100f)
            .Radius(t.GetNumber("--radius-md", 10f))
            .Bg(t.GetColor("--surface", EgoColor.FromHex("#161E2E")));
        if (bordered)
            root.Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")));

        using (var hdr = ui.Row("__hdr")
            .WidthPct(100f)
            .Pad(10f, 12f)
            .Gap(8f)
            .Justify(EgoJustify.SpaceBetween)
            .Align(EgoAlign.Center)
            .HoverBg(t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
            .Radius(t.GetNumber("--radius-md", 10f))
            .Transition(0.14f, EgoEase.OutCubic)
            .Interactive())
        {
            using (ui.Column("__tl").Grow(1f).Gap(2f))
            {
                ui.Label("__ttl", title).FontSize(14f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
                if (!subtitle.IsEmpty)
                    ui.Label("__sub", subtitle).FontSize(12f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
            }
            ui.Label("__chev", isOpen ? "▾" : "▸")
                .FontSize(13f)
                .Bold()
                .Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));

            if (hdr.Clicked())
            {
                isOpen = !isOpen;
                changed = true;
                ui.RequestDirty();
            }
        }

        var openAnim = ui.UseTween(isOpen ? 1f : 0f, isOpen ? 0.22f : 0.16f, isOpen ? EgoEase.OutCubic : EgoEase.InCubic);
        if (isOpen || openAnim > 0.02f)
        {
            EgoSeparator.Horizontal(ui, marginVertical: 0f);
            using (ui.Column("__body")
                .WidthPct(100f)
                .Pad(10f, 12f)
                .Gap(6f)
                .Opacity(Math.Clamp(openAnim, 0.02f, 1f))
                .Translate(0f, (1f - openAnim) * -6f))
            {
                renderBody(ui);
            }
        }

        return changed;
    }

    /// <summary>Multi-item Accordion supporting single-open (<paramref name="allowMultiple"/>=false) or multi-open bitmask.</summary>
    public static bool Accordion(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> titles,
        ref ulong openMask,
        Action<EgoUi, int> renderPanel,
        bool allowMultiple = false)
    {
        var changed = false;
        using (ui.Column(id).WidthPct(100f).Gap(6f))
        {
            var count = Math.Min(titles.Length, 64);
            for (var i = 0; i < count; i++)
            {
                var bit = 1UL << i;
                var isOpen = (openMask & bit) != 0UL;
                var idx = i;
                using (ui.Key(i))
                {
                    if (Render(ui, "__acc", titles[i], ref isOpen, u => renderPanel(u, idx)))
                    {
                        if (allowMultiple)
                        {
                            if (isOpen) openMask |= bit;
                            else openMask &= ~bit;
                        }
                        else
                        {
                            openMask = isOpen ? bit : 0UL;
                        }
                        changed = true;
                    }
                }
            }
        }
        return changed;
    }
}

/// <summary>
/// HeroUI Breadcrumbs hierarchical path bar.
/// </summary>
public static class EgoBreadcrumbs
{
    public static int Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> segments,
        ReadOnlySpan<char> separator = default)
    {
        var clickedIndex = -1;
        var sep = separator.IsEmpty ? "/" : separator;
        var t = ui.Theme;
        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));
        var fg = t.GetColor("--foreground", EgoColor.White);

        using (ui.Row(id).Wrap().Gap(6f).Align(EgoAlign.Center))
        {
            for (var i = 0; i < segments.Length; i++)
            {
                var isLast = i == segments.Length - 1;
                using (ui.Key(i))
                {
                    if (i > 0)
                        ui.Label("__sep", sep).FontSize(12f).Color(muted.WithAlpha(0.65f)).NoWrap();

                    if (isLast)
                    {
                        ui.Label("__cur", segments[i]).FontSize(13f).Bold().Color(fg).NoWrap();
                    }
                    else
                    {
                        using var btn = ui.Row("__seg")
                            .Pad(2f, 5f)
                            .Radius(4f)
                            .HoverBg(t.GetColor("--surface-secondary", EgoColor.FromRgba(255, 255, 255, 16)))
                            .Interactive();
                        ui.Label("__lbl", segments[i]).FontSize(13f).Color(muted).NoWrap();
                        if (btn.Clicked())
                            clickedIndex = i;
                    }
                }
            }
        }

        return clickedIndex;
    }
}

/// <summary>
/// HeroUI Pagination control with Prev/Next and smart ellipsis compression.
/// </summary>
public static class EgoPagination
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref int currentPage,
        int totalPages,
        EgoSize size = EgoSize.Sm)
    {
        if (totalPages <= 1) return false;
        currentPage = Math.Clamp(currentPage, 1, totalPages);
        var changed = false;
        var muted = ui.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4"));

        using (ui.Row(id).Gap(4f).Align(EgoAlign.Center))
        {
            if (EgoButton.Clicked(ui, "__prev", "‹", EgoSemanticVariant.Secondary, size, disabled: currentPage <= 1))
            {
                currentPage--;
                changed = true;
            }

            Span<int> pages = stackalloc int[12];
            var count = BuildPageSequence(currentPage, totalPages, pages);
            Span<char> numBuf = stackalloc char[12];

            for (var i = 0; i < count; i++)
            {
                var p = pages[i];
                using (ui.Key(i))
                {
                    if (p < 0)
                    {
                        ui.Label("__el", "…").FontSize(13f).Color(muted).Pad(0f, 4f);
                    }
                    else
                    {
                        p.TryFormat(numBuf, out var len);
                        var isCur = p == currentPage;
                        if (EgoButton.Clicked(ui, "__pg", numBuf[..len], isCur ? EgoSemanticVariant.Primary : EgoSemanticVariant.Ghost, size))
                        {
                            if (currentPage != p)
                            {
                                currentPage = p;
                                changed = true;
                            }
                        }
                    }
                }
            }

            if (EgoButton.Clicked(ui, "__next", "›", EgoSemanticVariant.Secondary, size, disabled: currentPage >= totalPages))
            {
                currentPage++;
                changed = true;
            }
        }

        if (changed) ui.RequestDirty();
        return changed;
    }

    private static int BuildPageSequence(int current, int total, Span<int> dest)
    {
        var n = 0;
        if (total <= 7)
        {
            for (var p = 1; p <= total; p++) dest[n++] = p;
            return n;
        }

        dest[n++] = 1;
        var winStart = Math.Max(2, current - 1);
        var winEnd = Math.Min(total - 1, current + 1);
        if (winStart > 2) dest[n++] = -1;
        for (var p = winStart; p <= winEnd; p++) dest[n++] = p;
        if (winEnd < total - 1) dest[n++] = -1;
        dest[n++] = total;
        return n;
    }
}

/// <summary>
/// HeroUI Select, DropdownMenu, and searchable ComboBox built over <see cref="EgoOverlayStack"/> and <see cref="EgoListBox"/>.
/// </summary>
public static class EgoPickers
{
    public static bool Select(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoListBoxItem> options,
        ref int selectedIndex,
        ReadOnlySpan<char> placeholder = default,
        EgoSize size = EgoSize.Md,
        bool disabled = false,
        int zIndex = 1100)
    {
        var changed = false;
        var t = ui.Theme;
        var openState = ui.UseState(false);
        EgoButton.GetSizeMetrics(size, out var padV, out var padH, out var fontSize, out _, out var minH);

        var hasSel = selectedIndex >= 0 && selectedIndex < options.Length;
        var display = hasSel ? options[selectedIndex].Label : (placeholder.IsEmpty ? "Select..." : placeholder.ToString());

        EgoWidgetResult triggerRes;
        using (var trig = ui.Row(id)
            .WidthPct(100f)
            .MinHeight(minH)
            .Pad(padV, padH)
            .Gap(8f)
            .Justify(EgoJustify.SpaceBetween)
            .Align(EgoAlign.Center)
            .Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
            .Border(1.5f, openState.Value ? t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")) : t.GetColor("--field-border", EgoColor.FromHex("#334566")))
            .HoverBorder(t.GetColor("--border-hover", EgoColor.FromHex("#5372A6")))
            .Radius(t.GetNumber("--radius-sm", 6f))
            .Interactive()
            .Disabled(disabled))
        {
            ui.Label("__val", display)
                .FontSize(fontSize)
                .Color(hasSel ? t.GetColor("--field-foreground", EgoColor.White) : t.GetColor("--field-placeholder", EgoColor.FromHex("#64748B")))
                .Ellipsis();
            ui.Label("__arr", openState.Value ? "▴" : "▾").FontSize(12f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
            triggerRes = trig.Result();
        }

        if (!disabled && triggerRes.Clicked)
        {
            openState.Value = !openState.Value;
            ui.RequestDirty();
        }

        if (openState.Value)
        {
            var isOpen = openState.Value;
            var menuW = MathF.Max(180f, triggerRes.PrevRect.Width);
            var pos = EgoOverlayStack.PlaceRelativeToAnchor(triggerRes.PrevRect, new EgoVec2(menuW, MathF.Min(260f, options.Length * 34f + 12f)), ui.Input.ViewportSize);

            if (ui.ConsumeKey(EgoKey.Escape))
                isOpen = false;

            using var pop = ui.Column("__sel_pop")
                .Position(EgoPosition.Fixed)
                .Inset(pos.Y, pos.X)
                .Width(menuW)
                .Shadow(0f, 10f, 28f, EgoColor.FromRgba(0, 0, 0, 150))
                .ZIndex(zIndex)
                .CapturePointer();

            var popAnim = ui.UseMountTween(0f, 1f, 0.16f, EgoEase.OutCubic);
            pop.Opacity(Math.Clamp(popAnim, 0.05f, 1f)).Translate(0f, (1f - popAnim) * -6f);

            changed = EgoListBox.RenderSingle(ui, "__sel_lb", options, ref selectedIndex, out var activated);
            if (activated >= 0)
                isOpen = false;

            var popRect = ui.GetLastRect(pop.Id);
            if (ui.Input.PointerPressed && !popRect.IsEmpty && !popRect.Contains(ui.Input.PointerPos) && !triggerRes.PrevRect.Contains(ui.Input.PointerPos))
                isOpen = false;

            openState.Value = isOpen;
        }

        return changed;
    }

    public static int DropdownMenu(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> triggerLabel,
        ReadOnlySpan<EgoListBoxItem> items,
        EgoSemanticVariant triggerVariant = EgoSemanticVariant.Secondary,
        EgoSize size = EgoSize.Md,
        float menuWidth = 220f,
        int zIndex = 1100)
    {
        var openState = ui.UseState(false);
        var trigRes = EgoButton.Render(ui, id, triggerLabel, triggerVariant, size);
        if (trigRes.Clicked)
        {
            openState.Value = !openState.Value;
            ui.RequestDirty();
        }

        if (!openState.Value)
            return -1;

        var isOpen = openState.Value;
        var activated = -1;
        var selected = -1;
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(trigRes.PrevRect, new EgoVec2(menuWidth, MathF.Min(280f, items.Length * 34f + 12f)), ui.Input.ViewportSize);

        if (ui.ConsumeKey(EgoKey.Escape))
            isOpen = false;

        using var pop = ui.Column("__dd_pop")
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .Width(menuWidth)
            .Shadow(0f, 10f, 28f, EgoColor.FromRgba(0, 0, 0, 150))
            .ZIndex(zIndex)
            .CapturePointer();

        var ddAnim = ui.UseMountTween(0f, 1f, 0.16f, EgoEase.OutCubic);
        pop.Opacity(Math.Clamp(ddAnim, 0.05f, 1f)).Translate(0f, (1f - ddAnim) * -6f);

        EgoListBox.RenderSingle(ui, "__dd_lb", items, ref selected, out activated);
        if (activated >= 0)
            isOpen = false;

        var popRect = ui.GetLastRect(pop.Id);
        if (ui.Input.PointerPressed && !popRect.IsEmpty && !popRect.Contains(ui.Input.PointerPos) && !trigRes.PrevRect.Contains(ui.Input.PointerPos))
            isOpen = false;

        openState.Value = isOpen;
        return activated;
    }

    public static bool ComboBox(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoListBoxItem> options,
        ref string query,
        ref int selectedIndex,
        ReadOnlySpan<char> placeholder = default,
        EgoSize size = EgoSize.Md,
        int zIndex = 1100)
    {
        var changed = false;
        var openState = ui.UseState(false);

        EgoRect anchorRect;
        using (var wrap = ui.Column(id).WidthPct(100f))
        {
            var edited = EgoTextInput.SearchField(ui, "__cb_in", ref query, out var submitted, placeholder.IsEmpty ? "Filter..." : placeholder, size: size);
            if (edited)
                openState.Value = true;
            if (submitted)
                openState.Value = false;
            anchorRect = ui.GetLastRect(wrap.Id);
            if (ui.Input.PointerPressed && !anchorRect.IsEmpty && anchorRect.Contains(ui.Input.PointerPos))
                openState.Value = true;
        }

        if (!openState.Value)
            return false;

        // Filter matching options
        var filtered = new List<EgoListBoxItem>(options.Length);
        var map = new List<int>(options.Length);
        for (var i = 0; i < options.Length; i++)
        {
            if (string.IsNullOrEmpty(query) || options[i].Label.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                filtered.Add(options[i]);
                map.Add(i);
            }
        }

        var localSel = -1;
        for (var i = 0; i < map.Count; i++)
        {
            if (map[i] == selectedIndex) { localSel = i; break; }
        }

        var menuW = MathF.Max(200f, anchorRect.Width);
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(anchorRect, new EgoVec2(menuW, MathF.Min(260f, Math.Max(1, filtered.Count) * 34f + 12f)), ui.Input.ViewportSize);

        if (ui.ConsumeKey(EgoKey.Escape))
            openState.Value = false;

        using var pop = ui.Column("__cb_pop")
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .Width(menuW)
            .ZIndex(zIndex)
            .CapturePointer();

        if (filtered.Count == 0)
        {
            using (EgoSurface.Begin(ui, "__empty", EgoSurfaceVariant.Secondary, 10f))
                ui.Label("__none", "No matching items").FontSize(12.5f).Color(ui.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
        }
        else
        {
            var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(filtered);
            EgoListBox.RenderSingle(ui, "__cb_lb", span, ref localSel, out var localAct);
            if (localAct >= 0 && localAct < map.Count)
            {
                selectedIndex = map[localAct];
                query = options[selectedIndex].Label;
                openState.Value = false;
                changed = true;
                ui.RequestDirty();
            }
        }

        var popRect = ui.GetLastRect(pop.Id);
        if (ui.Input.PointerPressed && !popRect.IsEmpty && !popRect.Contains(ui.Input.PointerPos) && !anchorRect.Contains(ui.Input.PointerPos))
            openState.Value = false;

        return changed;
    }
}
