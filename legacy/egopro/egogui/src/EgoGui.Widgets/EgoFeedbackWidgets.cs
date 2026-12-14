using EgoGui.Core;

namespace EgoGui.Widgets;

public readonly record struct EgoAlertResult(bool Dismissed, bool ActionClicked);

/// <summary>
/// HeroUI v3 inline Alert banner (<c>Info / Success / Warning / Danger / Neutral</c>).
/// </summary>
public static class EgoAlert
{
    public static EgoAlertResult Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> title,
        ReadOnlySpan<char> description = default,
        EgoStatusIntent intent = EgoStatusIntent.Info,
        bool dismissible = false,
        ReadOnlySpan<char> actionLabel = default,
        ulong iconTexId = 0UL)
    {
        var dismissed = false;
        var actionClicked = false;

        var t = ui.Theme;
        t.ResolveIntentColors(intent, out var accent, out var softBg, out _, out var border);

        using (ui.Row(id)
            .WidthPct(100f)
            .Gap(10f)
            .Pad(10f, 12f)
            .Align(EgoAlign.Center)
            .Bg(softBg)
            .Border(1f, border)
            .Radius(t.GetNumber("--radius-md", 10f)))
        {
            // Left semantic accent indicator bar
            using (ui.Div("__bar").Width(3f).Height(description.IsEmpty ? 20f : 34f).Radius(2f).Bg(accent)) { }

            if (iconTexId != 0UL)
                ui.Image("__ico", iconTexId).Size(18f, 18f).Tint(accent);

            using (ui.Column("__body").Grow(1f).Gap(2f))
            {
                if (!title.IsEmpty)
                    ui.Label("__ttl", title).FontSize(14f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
                if (!description.IsEmpty)
                    ui.Label("__dsc", description).FontSize(12.5f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
            }

            if (!actionLabel.IsEmpty)
            {
                if (EgoButton.Clicked(ui, "__act", actionLabel, EgoSemanticVariant.Outline, EgoSize.Xs))
                    actionClicked = true;
            }

            if (dismissible && EgoButton.Close(ui, "__cls", EgoSize.Xs))
                dismissed = true;
        }

        return new EgoAlertResult(dismissed, actionClicked);
    }
}

/// <summary>
/// HeroUI semantic Meter (threshold-colored gauge), Spinner, ProgressCircle, and Skeleton shimmer placeholders.
/// </summary>
public static class EgoMeter
{
    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        float value,
        float min = 0f,
        float max = 100f,
        float lowThreshold = 33f,
        float highThreshold = 75f,
        bool higherIsBetter = true,
        bool showValue = true,
        float barHeight = 8f)
    {
        var t = ui.Theme;
        var norm = max > min ? Math.Clamp((value - min) / (max - min), 0f, 1f) : 0f;

        EgoStatusIntent intent;
        if (higherIsBetter)
            intent = value >= highThreshold ? EgoStatusIntent.Success : (value >= lowThreshold ? EgoStatusIntent.Warning : EgoStatusIntent.Danger);
        else
            intent = value <= lowThreshold ? EgoStatusIntent.Success : (value <= highThreshold ? EgoStatusIntent.Warning : EgoStatusIntent.Danger);

        t.ResolveIntentColors(intent, out var fillCol, out _, out _, out _);

        using (ui.Column(id).WidthPct(100f).Gap(4f))
        {
            var smoothNorm = ui.UseTween(norm, 0.26f, EgoEase.OutCubic);
            if (!label.IsEmpty || showValue)
            {
                using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
                {
                    if (!label.IsEmpty)
                        ui.Label("__lbl", label).FontSize(13f).Color(t.GetColor("--foreground", EgoColor.White));
                    if (showValue)
                    {
                        Span<char> buf = stackalloc char[16];
                        ((int)MathF.Round(smoothNorm * 100f)).TryFormat(buf, out var n);
                        buf[n++] = '%';
                        ui.Label("__val", buf[..n]).FontSize(12f).Bold().Color(fillCol);
                    }
                }
            }
            ui.ProgressBar("__bar", smoothNorm)
                .Height(barHeight)
                .WidthPct(100f)
                .Fill(fillCol)
                .Radius(barHeight * 0.5f);
        }
    }
}

public static class EgoSpinner
{
    public static void Render(EgoUi ui, ReadOnlySpan<char> id, float sizePx = 20f, EgoColor? color = null)
    {
        ui.RequestActiveAnimation();
        var col = color ?? ui.Theme.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var phase = ui.ElapsedTime * 6.5f;

        using (ui.Div(id).Size(sizePx, sizePx))
        {
            const int dots = 8;
            var radius = sizePx * 0.36f;
            var dotSz = MathF.Max(2.5f, sizePx * 0.19f);
            var center = sizePx * 0.5f;

            for (var i = 0; i < dots; i++)
            {
                var angle = (i / (float)dots) * MathF.Tau;
                var head = (phase % MathF.Tau + MathF.Tau) % MathF.Tau;
                var diff = ((head - angle) % MathF.Tau + MathF.Tau) % MathF.Tau;
                var alpha = Math.Clamp(1f - diff / MathF.Tau, 0.14f, 1f);
                var x = center + MathF.Cos(angle) * radius - dotSz * 0.5f;
                var y = center + MathF.Sin(angle) * radius - dotSz * 0.5f;

                using (ui.Key(i))
                using (ui.Div("__d")
                    .Position(EgoPosition.Absolute)
                    .Inset(y, x)
                    .Size(dotSz, dotSz)
                    .Radius(dotSz * 0.5f)
                    .Bg(col.WithAlpha(col.Af * alpha)))
                { }
            }
        }
    }
}

public static class EgoProgressCircle
{
    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        float normalized01,
        float sizePx = 44f,
        EgoColor? color = null,
        bool showPercent = true)
    {
        var t = ui.Theme;
        var norm = Math.Clamp(normalized01, 0f, 1f);
        var activeCol = color ?? t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var trackCol = t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));

        using (ui.Div(id).Size(sizePx, sizePx).Justify(EgoJustify.Center).Align(EgoAlign.Center))
        {
            var smoothNorm = Math.Clamp(ui.UseTween(norm, 0.28f, EgoEase.OutCubic), 0f, 1f);
            const int segs = 16;
            var litCount = (int)MathF.Round(smoothNorm * segs);
            var radius = sizePx * 0.40f;
            var dotSz = MathF.Max(3f, sizePx * 0.12f);
            var center = sizePx * 0.5f;

            for (var i = 0; i < segs; i++)
            {
                var angle = -MathF.PI * 0.5f + (i / (float)segs) * MathF.Tau;
                var x = center + MathF.Cos(angle) * radius - dotSz * 0.5f;
                var y = center + MathF.Sin(angle) * radius - dotSz * 0.5f;
                using (ui.Key(i))
                using (ui.Div("__s")
                    .Position(EgoPosition.Absolute)
                    .Inset(y, x)
                    .Size(dotSz, dotSz)
                    .Radius(dotSz * 0.5f)
                    .Bg(i < litCount ? activeCol : trackCol))
                { }
            }

            if (showPercent)
            {
                Span<char> buf = stackalloc char[8];
                ((int)MathF.Round(smoothNorm * 100f)).TryFormat(buf, out var len);
                buf[len++] = '%';
                ui.Label("__pct", buf[..len])
                    .FontSize(MathF.Max(9f, sizePx * 0.24f))
                    .Bold()
                    .Color(t.GetColor("--foreground", EgoColor.White));
            }
        }
    }
}

public static class EgoSkeleton
{
    private static EgoColor ComputeShimmerColor(EgoUi ui)
    {
        ui.RequestActiveAnimation();
        var baseCol = ui.Theme.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D"));
        var hiCol = ui.Theme.GetColor("--surface-tertiary", EgoColor.FromHex("#2C3E5E"));
        var pulse = 0.5f + 0.5f * MathF.Sin(ui.ElapsedTime * 3.4f);
        return EgoColor.Lerp(baseCol, hiCol, pulse);
    }

    public static void Rect(EgoUi ui, ReadOnlySpan<char> id, float width, float height, float? radius = null)
    {
        var rad = radius ?? ui.Theme.GetNumber("--radius-sm", 6f);
        using (ui.Div(id).Size(width, height).Radius(rad).Bg(ComputeShimmerColor(ui))) { }
    }

    public static void Circle(EgoUi ui, ReadOnlySpan<char> id, float diameter)
    {
        using (ui.Div(id).Size(diameter, diameter).Radius(diameter * 0.5f).Bg(ComputeShimmerColor(ui))) { }
    }

    public static void TextLines(EgoUi ui, ReadOnlySpan<char> id, int lineCount = 3, float lineHeight = 12f, float gap = 8f)
    {
        var col = ComputeShimmerColor(ui);
        using (ui.Column(id).WidthPct(100f).Gap(gap))
        {
            for (var i = 0; i < lineCount; i++)
            {
                var widthPct = (i == lineCount - 1 && lineCount > 1) ? 68f : 100f;
                using (ui.Key(i))
                using (ui.Div("__ln").WidthPct(widthPct).Height(lineHeight).Radius(lineHeight * 0.5f).Bg(col)) { }
            }
        }
    }
}

public sealed class EgoToastEntry
{
    public long Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public EgoStatusIntent Intent { get; init; } = EgoStatusIntent.Info;
    public float RemainingSeconds { get; set; }
    public float TotalDuration { get; init; } = 3.5f;
}

/// <summary>
/// Lightweight zero-boilerplate toast notification queue (no global provider wrapper required).
/// </summary>
public sealed class EgoToastQueue
{
    private readonly List<EgoToastEntry> _items = new(8);
    private long _nextId = 1;

    public int MaxVisible { get; set; } = 4;
    public IReadOnlyList<EgoToastEntry> Items => _items;
    public int Count => _items.Count;

    public long Push(string title, string description = "", EgoStatusIntent intent = EgoStatusIntent.Info, float durationSeconds = 3.5f)
    {
        var id = _nextId++;
        _items.Add(new EgoToastEntry
        {
            Id = id,
            Title = title,
            Description = description,
            Intent = intent,
            RemainingSeconds = MathF.Max(0.25f, durationSeconds),
            TotalDuration = MathF.Max(0.25f, durationSeconds),
        });
        while (_items.Count > Math.Max(1, MaxVisible * 2))
            _items.RemoveAt(0);
        return id;
    }

    public bool Dismiss(long id)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].Id == id)
            {
                _items.RemoveAt(i);
                return true;
            }
        }
        return false;
    }

    public void Clear() => _items.Clear();

    public void Step(float deltaTime)
    {
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            _items[i].RemainingSeconds -= deltaTime;
            if (_items[i].RemainingSeconds <= 0f)
                _items.RemoveAt(i);
        }
    }
}

public static class EgoToastHost
{
    public static void Render(
        EgoUi ui,
        EgoToastQueue queue,
        EgoPlacement placement = EgoPlacement.TopEnd,
        float width = 340f,
        int zIndex = 1200,
        float edgeOffset = 16f)
    {
        queue.Step(ui.Input.DeltaTime);
        if (queue.Count == 0)
            return;

        ui.RequestActiveAnimation();
        var t = ui.Theme;
        var vp = ui.Input.ViewportSize;
        var safe = ui.Input.SafeArea;
        float effectiveW = MathF.Min(width, MathF.Max(220f, vp.X - safe.Horizontal - 24f));

        var host = ui.Column("__toast_host")
            .Position(EgoPosition.Fixed)
            .Width(effectiveW)
            .Gap(8f)
            .ZIndex(zIndex);

        ref var style = ref ui.Arena.Get(host.NodeIndex).Style;
        bool isTop = placement is EgoPlacement.TopStart or EgoPlacement.Top or EgoPlacement.TopEnd;
        bool isBottom = placement is EgoPlacement.BottomStart or EgoPlacement.Bottom or EgoPlacement.BottomEnd;
        bool isCenteredX = placement is EgoPlacement.Top or EgoPlacement.Bottom;

        style.InsetTop = isTop ? EgoLength.Px(safe.Top + edgeOffset) : EgoLength.Auto;
        style.InsetBottom = isBottom ? EgoLength.Px(safe.Bottom + edgeOffset) : EgoLength.Auto;
        if (isCenteredX)
        {
            float centeredLeft = MathF.Max(safe.Left + 12f, safe.Left + (MathF.Max(effectiveW, vp.X - safe.Horizontal) - effectiveW) * 0.5f);
            style.InsetLeft = EgoLength.Px(centeredLeft);
            style.InsetRight = EgoLength.Auto;
        }
        else
        {
            style.InsetLeft = placement is EgoPlacement.TopStart or EgoPlacement.BottomStart ? EgoLength.Px(safe.Left + 16f) : EgoLength.Auto;
            style.InsetRight = placement is EgoPlacement.TopEnd or EgoPlacement.BottomEnd ? EgoLength.Px(safe.Right + 16f) : EgoLength.Auto;
        }

        using (host)
        {
            var start = Math.Max(0, queue.Count - queue.MaxVisible);
            long dismissId = 0;

            for (var i = start; i < queue.Count; i++)
            {
                var item = queue.Items[i];
                t.ResolveIntentColors(item.Intent, out var accent, out _, out _, out var border);
                var fade = Math.Clamp(item.RemainingSeconds / 0.35f, 0f, 1f);

                using (ui.Key(item.Id))
                {
                    var enterAnim = ui.Input.ReducedMotion ? 1f : ui.UseMountTween(0f, 1f, 0.24f, EgoEase.OutCubic);
                    var slideX = 0f;
                    var slideY = 0f;
                    if (!ui.Input.ReducedMotion)
                    {
                        if (isCenteredX)
                            slideY = (1f - enterAnim) * (isTop ? -18f : 18f);
                        else
                        {
                            var slideSign = placement is EgoPlacement.TopStart or EgoPlacement.BottomStart ? -1f : 1f;
                            slideX = (1f - enterAnim) * 36f * slideSign;
                        }
                    }
                    var alpha = Math.Clamp(enterAnim, 0.05f, 1f) * fade;
                    using (ui.Column("__toast")
                        .WidthPct(100f)
                        .Pad(10f, 12f)
                        .Gap(8f)
                        .Bg(t.GetColor("--overlay", EgoColor.FromHex("#1A2438")))
                        .Border(1f, border)
                        .Radius(t.GetNumber("--radius-md", 10f))
                        .Shadow(0f, 8f, 22f, EgoColor.FromRgba(0, 0, 0, 120))
                        .Translate(slideX, slideY)
                        .Opacity(alpha)
                        .CapturePointer())
                    {
                        using (ui.Row("__row").WidthPct(100f).Gap(8f).Align(EgoAlign.Center))
                        {
                            using (ui.Div("__ind").Size(8f, 8f).Shrink(0f).Radius(4f).Bg(accent)) { }
                            using (ui.Column("__txt").Grow(1f).MinWidth(0f).Gap(3f))
                            {
                                ui.Label("__ttl", item.Title).FontSize(13.2f).Bold().Ellipsis(1).Color(t.GetColor("--overlay-foreground", EgoColor.White));
                                if (!string.IsNullOrEmpty(item.Description))
                                    ui.Label("__dsc", item.Description).FontSize(11.6f).Ellipsis(2).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
                            }
                            if (EgoButton.Close(ui, "__cls", EgoSize.Xs))
                                dismissId = item.Id;
                        }
                        ui.ProgressBar("__life", Math.Clamp(item.RemainingSeconds / MathF.Max(0.1f, item.TotalDuration), 0f, 1f))
                            .Height(2.5f)
                            .WidthPct(100f)
                            .Fill(accent);
                    }
                }
            }

            if (dismissId != 0)
                queue.Dismiss(dismissId);
        }
    }
}
