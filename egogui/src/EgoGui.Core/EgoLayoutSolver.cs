using System.Runtime.CompilerServices;

namespace EgoGui.Core;

/// <summary>
/// Zero-allocation Multi-Pass Layout Solver & Z-Order Hit-Tester:
/// Pass 1: Upward intrinsic measurement (text, flex, flex-wrap, CSS grid, aspect-ratio).
/// Pass 2: Downward layout solve (Flexbox + Wrap, CSS Grid fr/minmax/auto-fill/span, Absolute/Fixed/Sticky, ClipRect).
/// Pass 3: Reverse-Z HitTest and batched SDF + 20-byte triangle draw emission.
/// </summary>
public sealed class EgoLayoutSolver
{
    private const int MaxGridTracks = 12;

    // Pre-allocated scratch buffers so Solve() allocates 0 bytes on steady-state frames.
    private int[] _childIndices = new int[256];
    private float[] _trackSizes = new float[MaxGridTracks * 2];
    private float[] _trackPositions = new float[MaxGridTracks * 2];
    private float[] _flexSizes = new float[256];
    private int[] _paintOrder = new int[1024];
    private int _paintCount;

    public EgoId HoveredId { get; private set; }
    public EgoId ActiveId { get; private set; }
    public EgoId FocusedId { get; private set; }
    public EgoId ClickedId { get; private set; }
    public bool WantCaptureMouse { get; private set; }
    public bool WantCaptureKeyboard { get; private set; }
    public bool FocusRingVisible { get; set; }
    public EgoColor FocusRingColor { get; set; } = EgoColor.FromHex("#38BDF8");

    public void SetFocused(EgoId id) => FocusedId = id;

    public void Solve(
        UiNodeArena arena,
        FrameTextArena textArena,
        IEgoTextMeasurer textMeasurer,
        in EgoInputFrame input,
        EgoDrawBuffer drawBuffer,
        ReadOnlySpan<IEgoCustomDrawer?> customDrawers = default,
        EgoFiberStore? fibers = null)
    {
        if (arena.Count == 0)
        {
            HoveredId = default;
            ClickedId = default;
            WantCaptureMouse = false;
            WantCaptureKeyboard = FocusedId.IsValid;
            return;
        }

        var viewport = new EgoRect(0f, 0f, input.ViewportSize.X, input.ViewportSize.Y);

        // Pass 1: Upward Measure (bottom-up intrinsic sizes)
        MeasureNode(arena, textArena, textMeasurer, 0, viewport.Width, viewport.Height);

        // Pass 2: Downward Layout Solve (Flexbox + Grid + Absolute/Fixed/Sticky + ClipRect)
        ref var root = ref arena.Get(0);
        root.LayoutRect = viewport;
        root.ClipRect = viewport;
        LayoutChildren(arena, 0, viewport, viewport);

        // Build Z-sorted paint order for both HitTest (reverse) and Emit (forward)
        _paintCount = 0;
        CollectPaintOrder(arena, 0);

        // Pass 3A: Reverse-Z HitTest (top-most exact visual hit wins; on Touch modality, 48dp touch slop
        // falls back to the nearest interactive node above any blocking overlay/modal layer).
        HoveredId = default;
        ClickedId = default;
        WantCaptureMouse = false;

        int slopCandidateIdx = -1;
        float slopBestDistSq = float.MaxValue;
        bool exactInteractiveHit = false;

        for (var i = _paintCount - 1; i >= 0; i--)
        {
            var idx = _paintOrder[i];
            ref var node = ref arena.Get(idx);
            if (node.Style.Display == EgoDisplay.None) continue;

            var visibleRect = node.LayoutRect.Intersect(node.ClipRect);
            if (visibleRect.IsEmpty)
                continue;

            bool exactHit = visibleRect.Contains(input.PointerPos);
            if (!exactHit)
            {
                // Touch 48dp hit-slop candidate for enabled interactive nodes (never steals an exact visual hit)
                if (input.IsTouchMode &&
                    (node.Flags & UiNodeFlags.Interactive) != 0 &&
                    (node.Flags & UiNodeFlags.Disabled) == 0)
                {
                    var touchRect = visibleRect.ExpandForTouch(true).Intersect(node.ClipRect);
                    if (!touchRect.IsEmpty && touchRect.Contains(input.PointerPos))
                    {
                        float dx = input.PointerPos.X - visibleRect.Center.X;
                        float dy = input.PointerPos.Y - visibleRect.Center.Y;
                        float dSq = dx * dx + dy * dy;
                        if (dSq < slopBestDistSq)
                        {
                            slopBestDistSq = dSq;
                            slopCandidateIdx = idx;
                        }
                    }
                }
                continue;
            }

            var isDisabled = (node.Flags & UiNodeFlags.Disabled) != 0;
            if ((node.Flags & (UiNodeFlags.Interactive | UiNodeFlags.CapturesPointer)) != 0 ||
                node.Kind == UiNodeKind.Window)
            {
                WantCaptureMouse = true;
            }

            if (isDisabled)
            {
                if ((node.Flags & UiNodeFlags.CapturesPointer) != 0)
                    break;
                continue;
            }

            if ((node.Flags & UiNodeFlags.Interactive) != 0)
            {
                HoveredId = node.Id;
                node.Flags |= UiNodeFlags.Hovered;
                exactInteractiveHit = true;

                if (input.PointerPressed)
                {
                    ActiveId = node.Id;
                    FocusedId = node.Id;
                }
                break;
            }

            if ((node.Flags & UiNodeFlags.CapturesPointer) != 0 || node.Kind == UiNodeKind.Window)
                break;
        }

        if (!exactInteractiveHit && slopCandidateIdx >= 0)
        {
            ref var slopNode = ref arena.Get(slopCandidateIdx);
            HoveredId = slopNode.Id;
            slopNode.Flags |= UiNodeFlags.Hovered;
            WantCaptureMouse = true;

            if (input.PointerPressed)
            {
                ActiveId = slopNode.Id;
                FocusedId = slopNode.Id;
            }
        }

        // A gesture may be cancelled or transferred to scrolling without a release click.
        if (!input.PointerDown && !input.PointerPressed && !input.PointerReleased)
            ActiveId = default;

        if (input.PointerPressed && !HoveredId.IsValid)
        {
            ActiveId = default;
            FocusedId = default;
        }

        if (input.PointerReleased)
        {
            if (ActiveId.IsValid && ActiveId == HoveredId)
                ClickedId = ActiveId;
            ActiveId = default;
        }

        WantCaptureKeyboard = FocusedId.IsValid;

        // Pass 3B: Emit draw commands and 20-byte triangle batches
        drawBuffer.Reset(viewport);
        EmitSubtree(arena, drawBuffer, 0, viewport, customDrawers, fibers, input.DeltaTime, 0f, 0f, 1f);
    }

    private EgoVec2 MeasureNode(
        UiNodeArena arena,
        FrameTextArena textArena,
        IEgoTextMeasurer measurer,
        int nodeIdx,
        float availW,
        float availH)
    {
        ref var node = ref arena.Get(nodeIdx);
        if (node.Style.Display == EgoDisplay.None)
        {
            node.MeasuredSize = EgoVec2.Zero;
            return EgoVec2.Zero;
        }

        ref readonly var style = ref node.Style;
        var hasExplicitW = style.Width.Unit == EgoLengthUnit.Px || style.Width.Unit == EgoLengthUnit.Percent;
        var hasExplicitH = style.Height.Unit == EgoLengthUnit.Px || style.Height.Unit == EgoLengthUnit.Percent;
        var explicitW = hasExplicitW ? style.Width.Resolve(availW) : 0f;
        var explicitH = hasExplicitH ? style.Height.Resolve(availH) : 0f;

        var innerAvailW = MathF.Max(0f, (hasExplicitW ? explicitW : availW) - style.Padding.Horizontal);
        var innerAvailH = MathF.Max(0f, (hasExplicitH ? explicitH : availH) - style.Padding.Vertical);

        float contentW = 0f;
        float contentH = 0f;

        if (!node.Text.IsEmpty)
        {
            var span = textArena.GetSpan(node.Text);
            var wrapWidth = style.TextOverflow == EgoTextOverflow.NoWrap
                ? float.PositiveInfinity
                : (innerAvailW > 0f ? innerAvailW : float.PositiveInfinity);
            bool styled = style.FontRole != EgoFontRole.Default;
            var textSize = styled
                ? measurer.MeasureStyledText(span, style.FontSize, style.Bold, wrapWidth, style.FontRole)
                : measurer.MeasureText(span, style.FontSize, style.Bold, wrapWidth, style.Monospace);
            if (style.MaxLines > 0)
            {
                // Pick the line height of the actual script and face, including accessibility scaling.
                float lineHeight = styled
                    ? measurer.MeasureStyledLineHeight(span, style.FontSize, style.Bold, style.FontRole)
                    : measurer.MeasureText("M", style.FontSize, style.Bold, float.PositiveInfinity, style.Monospace).Y;
                var maxTextH = style.MaxLines * lineHeight;
                if (textSize.Y > maxTextH)
                    textSize = new EgoVec2(textSize.X, maxTextH);
            }
            contentW = textSize.X;
            contentH = textSize.Y;
        }

        if (node.ChildCount > 0)
        {
            if (style.Display == EgoDisplay.Grid)
            {
                MeasureGridChildren(arena, textArena, measurer, nodeIdx, in style, innerAvailW, innerAvailH, out var gw, out var gh);
                contentW = MathF.Max(contentW, gw);
                contentH = MathF.Max(contentH, gh);
            }
            else
            {
                MeasureFlexChildren(arena, textArena, measurer, nodeIdx, in style, innerAvailW, innerAvailH, out var fw, out var fh);
                contentW = MathF.Max(contentW, fw);
                contentH = MathF.Max(contentH, fh);
            }
        }

        ref var nodeAfter = ref arena.Get(nodeIdx);
        ref readonly var styleAfter = ref nodeAfter.Style;
        nodeAfter.ContentSize = new EgoVec2(contentW, contentH);

        var finalW = hasExplicitW ? explicitW : contentW + styleAfter.Padding.Horizontal;
        var finalH = hasExplicitH ? explicitH : contentH + styleAfter.Padding.Vertical;

        if (styleAfter.AspectRatio > 0f)
        {
            if (hasExplicitW && !hasExplicitH)
                finalH = finalW / styleAfter.AspectRatio;
            else if (hasExplicitH && !hasExplicitW)
                finalW = finalH * styleAfter.AspectRatio;
        }

        finalW = ClampAxis(finalW, styleAfter.MinWidth, styleAfter.MaxWidth, availW);
        finalH = ClampAxis(finalH, styleAfter.MinHeight, styleAfter.MaxHeight, availH);

        nodeAfter.MeasuredSize = new EgoVec2(finalW, finalH);
        return nodeAfter.MeasuredSize;
    }

    private void MeasureFlexChildren(
        UiNodeArena arena,
        FrameTextArena textArena,
        IEgoTextMeasurer measurer,
        int parentIdx,
        in EgoNodeStyle style,
        float availW,
        float availH,
        out float outW,
        out float outH)
    {
        var isRow = style.FlexDirection == EgoFlexDirection.Row;
        var mainGap = isRow ? style.EffectiveColGap : style.EffectiveRowGap;
        var crossGap = isRow ? style.EffectiveRowGap : style.EffectiveColGap;
        var wrap = style.FlexWrap == EgoFlexWrap.Wrap;

        float lineMain = 0f, lineCross = 0f;
        float totalMain = 0f, totalCross = 0f;
        int lineItems = 0, lines = 0;

        var child = arena.Get(parentIdx).FirstChild;
        while (child >= 0)
        {
            ref var cNode = ref arena.Get(child);
            var next = cNode.NextSibling;
            var pos = cNode.Style.Position;

            var childSize = MeasureNode(arena, textArena, measurer, child, availW, availH);
            if (cNode.Style.Display != EgoDisplay.None && pos is EgoPosition.Relative or EgoPosition.Sticky)
            {
                var cMain = (isRow ? childSize.X + cNode.Style.Margin.Horizontal : childSize.Y + cNode.Style.Margin.Vertical);
                var cCross = (isRow ? childSize.Y + cNode.Style.Margin.Vertical : childSize.X + cNode.Style.Margin.Horizontal);
                var availMain = isRow ? availW : availH;

                if (wrap && lineItems > 0 && availMain > 0f && lineMain + mainGap + cMain > availMain)
                {
                    totalMain = MathF.Max(totalMain, lineMain);
                    totalCross += (lines > 0 ? crossGap : 0f) + lineCross;
                    lines++;
                    lineMain = cMain;
                    lineCross = cCross;
                    lineItems = 1;
                }
                else
                {
                    lineMain += (lineItems > 0 ? mainGap : 0f) + cMain;
                    lineCross = MathF.Max(lineCross, cCross);
                    lineItems++;
                }
            }

            child = next;
        }

        if (lineItems > 0)
        {
            totalMain = MathF.Max(totalMain, lineMain);
            totalCross += (lines > 0 ? crossGap : 0f) + lineCross;
        }

        outW = isRow ? totalMain : totalCross;
        outH = isRow ? totalCross : totalMain;
    }

    private void MeasureGridChildren(
        UiNodeArena arena,
        FrameTextArena textArena,
        IEgoTextMeasurer measurer,
        int parentIdx,
        in EgoNodeStyle style,
        float availW,
        float availH,
        out float outW,
        out float outH)
    {
        var colCount = ResolveGridColumnCount(style.GridColumns, availW, style.EffectiveColGap);
        var colGap = style.EffectiveColGap;
        var rowGap = style.EffectiveRowGap;
        var approxColW = colCount > 0 ? MathF.Max(0f, (availW - colGap * (colCount - 1)) / colCount) : availW;

        var child = arena.Get(parentIdx).FirstChild;
        int col = 0, row = 0;
        float rowH = 0f, totalH = 0f, maxRowW = 0f, curRowW = 0f;

        while (child >= 0)
        {
            ref var cNode = ref arena.Get(child);
            var next = cNode.NextSibling;
            var pos = cNode.Style.Position;
            var span = Math.Clamp((int)cNode.Style.GridColSpan, 1, colCount);

            var childSize = MeasureNode(arena, textArena, measurer, child, approxColW * span + colGap * (span - 1), availH);
            if (cNode.Style.Display != EgoDisplay.None && pos is EgoPosition.Relative or EgoPosition.Sticky)
            {
                if (col + span > colCount && col > 0)
                {
                    maxRowW = MathF.Max(maxRowW, curRowW);
                    totalH += (row > 0 ? rowGap : 0f) + rowH;
                    row++;
                    col = 0;
                    rowH = 0f;
                    curRowW = 0f;
                }

                curRowW += (col > 0 ? colGap : 0f) + childSize.X + cNode.Style.Margin.Horizontal;
                rowH = MathF.Max(rowH, childSize.Y + cNode.Style.Margin.Vertical);
                col += span;
            }

            child = next;
        }

        if (col > 0)
        {
            maxRowW = MathF.Max(maxRowW, curRowW);
            totalH += (row > 0 ? rowGap : 0f) + rowH;
        }

        outW = MathF.Max(maxRowW, style.GridColumns.Count > 0 || style.GridColumns.AutoFillMinSize > 0f ? availW : maxRowW);
        outH = totalH;
    }

    private void LayoutChildren(UiNodeArena arena, int parentIdx, EgoRect viewport, EgoRect parentClip)
    {
        ref var parent = ref arena.Get(parentIdx);
        if (parent.ChildCount == 0 || parent.Style.Display == EgoDisplay.None)
            return;

        ref readonly var style = ref parent.Style;
        var parentRect = parent.LayoutRect;
        var inner = parentRect.Deflate(style.Padding);
        var childClip = style.Overflow != EgoOverflow.Visible
            ? parentClip.Intersect(parentRect)
            : parentClip;

        if (style.Display == EgoDisplay.Grid)
            LayoutGridFlow(arena, parentIdx, in style, inner, parent.ScrollOffset, childClip);
        else
            LayoutFlexFlow(arena, parentIdx, in style, inner, parent.ScrollOffset, childClip);

        // Position Absolute, Fixed, and Sticky adjustments
        var child = arena.Get(parentIdx).FirstChild;
        while (child >= 0)
        {
            ref var c = ref arena.Get(child);
            var next = c.NextSibling;

            if (c.Style.Display != EgoDisplay.None)
            {
                if (c.Style.Position == EgoPosition.Absolute)
                {
                    c.LayoutRect = SolveOutOfFlowRect(c.Style, c.MeasuredSize, parentRect);
                    c.ClipRect = childClip;
                }
                else if (c.Style.Position == EgoPosition.Fixed)
                {
                    c.LayoutRect = SolveOutOfFlowRect(c.Style, c.MeasuredSize, viewport);
                    c.ClipRect = viewport;
                }
                else if (c.Style.Position == EgoPosition.Sticky)
                {
                    var r = c.LayoutRect;
                    if (c.Style.InsetTop.IsDefined)
                    {
                        var minTop = inner.Y + c.Style.InsetTop.Resolve(inner.Height);
                        if (r.Y < minTop)
                            r = new EgoRect(r.X, MathF.Min(minTop, inner.Bottom - r.Height), r.Width, r.Height);
                    }
                    if (c.Style.InsetLeft.IsDefined)
                    {
                        var minLeft = inner.X + c.Style.InsetLeft.Resolve(inner.Width);
                        if (r.X < minLeft)
                            r = new EgoRect(MathF.Min(minLeft, inner.Right - r.Width), r.Y, r.Width, r.Height);
                    }
                    c.LayoutRect = r;
                }
            }

            child = next;
        }

        // Recurse into children AFTER all siblings at this level have their final LayoutRect
        child = arena.Get(parentIdx).FirstChild;
        while (child >= 0)
        {
            var next = arena.Get(child).NextSibling;
            var cClip = arena.Get(child).ClipRect;
            LayoutChildren(arena, child, viewport, cClip);
            child = next;
        }
    }

    private void LayoutFlexFlow(
        UiNodeArena arena,
        int parentIdx,
        in EgoNodeStyle style,
        EgoRect inner,
        EgoVec2 scrollOffset,
        EgoRect childClip)
    {
        var isRow = style.FlexDirection == EgoFlexDirection.Row;
        var mainAvail = isRow ? inner.Width : inner.Height;
        var crossAvail = isRow ? inner.Height : inner.Width;
        var mainGap = isRow ? style.EffectiveColGap : style.EffectiveRowGap;
        var crossGap = isRow ? style.EffectiveRowGap : style.EffectiveColGap;
        var wrap = style.FlexWrap == EgoFlexWrap.Wrap;

        // Collect flow children into scratch buffer
        var count = 0;
        var cur = arena.Get(parentIdx).FirstChild;
        while (cur >= 0)
        {
            ref var cn = ref arena.Get(cur);
            if (cn.Style.Display != EgoDisplay.None && cn.Style.Position is EgoPosition.Relative or EgoPosition.Sticky)
            {
                EnsureScratch(count + 1);
                _childIndices[count++] = cur;
            }
            cur = cn.NextSibling;
        }

        if (count == 0) return;

        // Process flex line by line (1 line if NoWrap, multiple lines if Wrap)
        var lineStart = 0;
        var crossCursor = (isRow ? inner.Y : inner.X) - (isRow ? scrollOffset.Y : scrollOffset.X);

        while (lineStart < count)
        {
            // Determine items belonging to this flex line
            var lineEnd = lineStart;
            float baseMainSum = 0f;
            float lineCrossMax = 0f;
            float growSum = 0f;
            float shrinkSum = 0f;

            while (lineEnd < count)
            {
                ref var cn = ref arena.Get(_childIndices[lineEnd]);
                var itemMain = ResolveFlexBasisMain(cn, isRow, mainAvail);
                var itemMarginMain = isRow ? cn.Style.Margin.Horizontal : cn.Style.Margin.Vertical;
                var itemCross = (isRow ? cn.MeasuredSize.Y + cn.Style.Margin.Vertical : cn.MeasuredSize.X + cn.Style.Margin.Horizontal);
                var nextSum = baseMainSum + (lineEnd > lineStart ? mainGap : 0f) + itemMain + itemMarginMain;

                if (wrap && lineEnd > lineStart && mainAvail > 0f && nextSum > mainAvail)
                    break;

                _flexSizes[lineEnd] = itemMain;
                baseMainSum = nextSum;
                lineCrossMax = MathF.Max(lineCrossMax, itemCross);
                growSum += MathF.Max(0f, cn.Style.FlexGrow);
                shrinkSum += MathF.Max(0f, cn.Style.FlexShrink) * MathF.Max(1f, itemMain);
                lineEnd++;
            }

            var lineCount = lineEnd - lineStart;
            var freeMain = mainAvail - baseMainSum;

            // Distribute flex-grow or flex-shrink
            if (freeMain > 0f && growSum > 0f)
            {
                for (var i = lineStart; i < lineEnd; i++)
                {
                    ref var cn = ref arena.Get(_childIndices[i]);
                    if (cn.Style.FlexGrow > 0f)
                        _flexSizes[i] += freeMain * (cn.Style.FlexGrow / growSum);
                }
                freeMain = 0f;
            }
            else if (freeMain < 0f && shrinkSum > 0f && !wrap)
            {
                var overflow = -freeMain;
                for (var i = lineStart; i < lineEnd; i++)
                {
                    ref var cn = ref arena.Get(_childIndices[i]);
                    var weight = MathF.Max(0f, cn.Style.FlexShrink) * MathF.Max(1f, _flexSizes[i]);
                    if (weight > 0f)
                    {
                        var minAxis = isRow ? cn.Style.MinWidth.Resolve(mainAvail) : cn.Style.MinHeight.Resolve(mainAvail);
                        _flexSizes[i] = MathF.Max(minAxis, _flexSizes[i] - overflow * (weight / shrinkSum));
                    }
                }
                freeMain = 0f;
            }

            // Recompute remaining space for justify-content
            float usedMain = (lineCount - 1) * mainGap;
            for (var i = lineStart; i < lineEnd; i++)
            {
                ref var cn = ref arena.Get(_childIndices[i]);
                usedMain += _flexSizes[i] + (isRow ? cn.Style.Margin.Horizontal : cn.Style.Margin.Vertical);
            }
            var rem = MathF.Max(0f, mainAvail - usedMain);

            float mainStartOffset = 0f;
            float extraGap = 0f;
            switch (style.JustifyContent)
            {
                case EgoJustify.Center:
                    mainStartOffset = rem * 0.5f;
                    break;
                case EgoJustify.End:
                    mainStartOffset = rem;
                    break;
                case EgoJustify.SpaceBetween when lineCount > 1:
                    extraGap = rem / (lineCount - 1);
                    break;
                case EgoJustify.SpaceAround when lineCount > 0:
                    extraGap = rem / lineCount;
                    mainStartOffset = extraGap * 0.5f;
                    break;
                case EgoJustify.SpaceEvenly when lineCount > 0:
                    extraGap = rem / (lineCount + 1);
                    mainStartOffset = extraGap;
                    break;
            }

            var effectiveLineCross = !wrap ? crossAvail : lineCrossMax;
            var mainCursor = (isRow ? inner.X : inner.Y) - (isRow ? scrollOffset.X : scrollOffset.Y) + mainStartOffset;

            for (var i = lineStart; i < lineEnd; i++)
            {
                ref var cn = ref arena.Get(_childIndices[i]);
                var mStart = isRow ? cn.Style.Margin.Left : cn.Style.Margin.Top;
                var mEnd = isRow ? cn.Style.Margin.Right : cn.Style.Margin.Bottom;
                var cStart = isRow ? cn.Style.Margin.Top : cn.Style.Margin.Left;
                var cEnd = isRow ? cn.Style.Margin.Bottom : cn.Style.Margin.Right;

                var itemMain = _flexSizes[i];
                var align = cn.Style.AlignSelf != EgoAlign.Auto ? cn.Style.AlignSelf : style.AlignItems;
                var explicitCross = isRow ? cn.Style.Height.IsDefined : cn.Style.Width.IsDefined;
                var itemCross = isRow ? cn.MeasuredSize.Y : cn.MeasuredSize.X;

                if (align == EgoAlign.Stretch && !explicitCross)
                    itemCross = MathF.Max(0f, effectiveLineCross - cStart - cEnd);

                var crossOffset = align switch
                {
                    EgoAlign.Center => cStart + (effectiveLineCross - cStart - cEnd - itemCross) * 0.5f,
                    EgoAlign.End => effectiveLineCross - cEnd - itemCross,
                    _ => cStart,
                };

                var rx = isRow ? mainCursor + mStart : crossCursor + crossOffset;
                var ry = isRow ? crossCursor + crossOffset : mainCursor + mStart;
                var rw = isRow ? itemMain : itemCross;
                var rh = isRow ? itemCross : itemMain;

                cn.LayoutRect = new EgoRect(rx, ry, MathF.Max(0f, rw), MathF.Max(0f, rh));
                cn.ClipRect = childClip;

                mainCursor += mStart + itemMain + mEnd + mainGap + extraGap;
            }

            crossCursor += effectiveLineCross + crossGap;
            lineStart = lineEnd;
        }
    }

    private void LayoutGridFlow(
        UiNodeArena arena,
        int parentIdx,
        in EgoNodeStyle style,
        EgoRect inner,
        EgoVec2 scrollOffset,
        EgoRect childClip)
    {
        var colGap = style.EffectiveColGap;
        var rowGap = style.EffectiveRowGap;
        var colCount = ResolveGridColumnCount(style.GridColumns, inner.Width, colGap);

        // Compute explicit/fr/minmax column widths into _trackSizes[0..colCount)
        ComputeGridTrackSizes(style.GridColumns, colCount, inner.Width, colGap, _trackSizes.AsSpan(0, colCount));

        // Column X offsets
        var xAcc = inner.X - scrollOffset.X;
        for (var c = 0; c < colCount; c++)
        {
            _trackPositions[c] = xAcc;
            xAcc += _trackSizes[c] + colGap;
        }

        // Gather flow children
        var count = 0;
        var cur = arena.Get(parentIdx).FirstChild;
        while (cur >= 0)
        {
            ref var cn = ref arena.Get(cur);
            if (cn.Style.Display != EgoDisplay.None && cn.Style.Position is EgoPosition.Relative or EgoPosition.Sticky)
            {
                EnsureScratch(count + 1);
                _childIndices[count++] = cur;
            }
            cur = cn.NextSibling;
        }
        if (count == 0) return;

        // Place row-by-row with ColSpan support
        var yCursor = inner.Y - scrollOffset.Y;
        var idx = 0;
        var rowIdx = 0;

        while (idx < count)
        {
            var rowStart = idx;
            var colCursor = 0;
            var rowHeight = style.GridRows.Count > rowIdx && style.GridRows.Tracks[rowIdx].Max.Unit == EgoLengthUnit.Px
                ? style.GridRows.Tracks[rowIdx].Max.Value
                : 0f;

            while (idx < count)
            {
                ref var cn = ref arena.Get(_childIndices[idx]);
                var span = Math.Clamp((int)cn.Style.GridColSpan, 1, colCount);
                if (colCursor + span > colCount && colCursor > 0)
                    break;

                rowHeight = MathF.Max(rowHeight, cn.MeasuredSize.Y + cn.Style.Margin.Vertical);
                colCursor += span;
                idx++;
            }

            // Assign rects for this row
            colCursor = 0;
            for (var i = rowStart; i < idx; i++)
            {
                ref var cn = ref arena.Get(_childIndices[i]);
                var span = Math.Clamp((int)cn.Style.GridColSpan, 1, colCount - colCursor);
                var cellX = _trackPositions[colCursor];
                var cellW = 0f;
                for (var s = 0; s < span; s++)
                    cellW += _trackSizes[colCursor + s] + (s > 0 ? colGap : 0f);

                var align = cn.Style.AlignSelf != EgoAlign.Auto ? cn.Style.AlignSelf : style.AlignItems;
                var w = cn.Style.Width.IsDefined ? cn.Style.Width.Resolve(cellW) : MathF.Max(0f, cellW - cn.Style.Margin.Horizontal);
                var h = cn.Style.Height.IsDefined ? cn.Style.Height.Resolve(rowHeight)
                    : (align == EgoAlign.Stretch ? MathF.Max(0f, rowHeight - cn.Style.Margin.Vertical) : cn.MeasuredSize.Y);

                var cy = align switch
                {
                    EgoAlign.Center => yCursor + cn.Style.Margin.Top + (rowHeight - cn.Style.Margin.Vertical - h) * 0.5f,
                    EgoAlign.End => yCursor + rowHeight - cn.Style.Margin.Bottom - h,
                    _ => yCursor + cn.Style.Margin.Top,
                };

                cn.LayoutRect = new EgoRect(cellX + cn.Style.Margin.Left, cy, w, h);
                cn.ClipRect = childClip;
                colCursor += span;
            }

            yCursor += rowHeight + rowGap;
            rowIdx++;
        }
    }

    private static int ResolveGridColumnCount(in EgoGridTemplate tpl, float availW, float colGap)
    {
        if (tpl.AutoFillMinSize > 0f)
        {
            var fit = (int)MathF.Floor((availW + colGap) / (tpl.AutoFillMinSize + colGap));
            return Math.Clamp(fit, 1, MaxGridTracks);
        }
        return tpl.Count > 0 ? Math.Min((int)tpl.Count, MaxGridTracks) : 1;
    }

    private static void ComputeGridTrackSizes(in EgoGridTemplate tpl, int colCount, float availW, float colGap, Span<float> outSizes)
    {
        var totalGap = colGap * Math.Max(0, colCount - 1);
        var usable = MathF.Max(0f, availW - totalGap);

        if (tpl.AutoFillMinSize > 0f || tpl.Count == 0)
        {
            var each = usable / colCount;
            for (var i = 0; i < colCount; i++)
                outSizes[i] = each;
            return;
        }

        float fixedSum = 0f;
        float frSum = 0f;
        for (var i = 0; i < colCount; i++)
        {
            var tr = tpl.Tracks[i];
            if (tr.Max.Unit == EgoLengthUnit.Fr)
            {
                var minPx = tr.IsMinMax ? tr.Min.Resolve(usable) : 0f;
                outSizes[i] = minPx;
                frSum += MathF.Max(0.0001f, tr.Max.Value);
            }
            else if (tr.Max.Unit == EgoLengthUnit.Px || tr.Max.Unit == EgoLengthUnit.Percent)
            {
                var s = tr.Max.Resolve(usable);
                outSizes[i] = s;
                fixedSum += s;
            }
            else
            {
                outSizes[i] = 0f;
                frSum += 1f;
            }
        }

        var rem = MathF.Max(0f, usable - fixedSum);
        if (frSum > 0f)
        {
            for (var i = 0; i < colCount; i++)
            {
                var tr = tpl.Tracks[i];
                if (tr.Max.Unit == EgoLengthUnit.Fr || tr.Max.Unit == EgoLengthUnit.Auto)
                {
                    var weight = tr.Max.Unit == EgoLengthUnit.Fr ? MathF.Max(0.0001f, tr.Max.Value) : 1f;
                    var alloc = rem * (weight / frSum);
                    var minPx = tr.IsMinMax ? tr.Min.Resolve(usable) : 0f;
                    outSizes[i] = MathF.Max(minPx, alloc);
                }
            }
        }
    }

    private static EgoRect SolveOutOfFlowRect(in EgoNodeStyle style, EgoVec2 measured, EgoRect container)
    {
        var w = style.Width.IsDefined ? style.Width.Resolve(container.Width) : measured.X;
        var h = style.Height.IsDefined ? style.Height.Resolve(container.Height) : measured.Y;

        float x;
        if (style.InsetLeft.IsDefined)
        {
            x = container.X + style.InsetLeft.Resolve(container.Width);
            if (!style.Width.IsDefined && style.InsetRight.IsDefined)
                w = MathF.Max(0f, container.Right - style.InsetRight.Resolve(container.Width) - x);
        }
        else if (style.InsetRight.IsDefined)
        {
            x = container.Right - style.InsetRight.Resolve(container.Width) - w;
        }
        else
        {
            x = container.X;
        }

        float y;
        if (style.InsetTop.IsDefined)
        {
            y = container.Y + style.InsetTop.Resolve(container.Height);
            if (!style.Height.IsDefined && style.InsetBottom.IsDefined)
                h = MathF.Max(0f, container.Bottom - style.InsetBottom.Resolve(container.Height) - y);
        }
        else if (style.InsetBottom.IsDefined)
        {
            y = container.Bottom - style.InsetBottom.Resolve(container.Height) - h;
        }
        else
        {
            y = container.Y;
        }

        return new EgoRect(x, y, MathF.Max(0f, w), MathF.Max(0f, h));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float ResolveFlexBasisMain(in UiNodeData node, bool isRow, float mainAvail)
    {
        if (node.Style.FlexBasis.IsDefined)
            return node.Style.FlexBasis.Resolve(mainAvail);
        if (isRow && node.Style.Width.IsDefined)
            return node.Style.Width.Resolve(mainAvail);
        if (!isRow && node.Style.Height.IsDefined)
            return node.Style.Height.Resolve(mainAvail);
        return isRow ? node.MeasuredSize.X : node.MeasuredSize.Y;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float ClampAxis(float value, EgoLength min, EgoLength max, float avail)
    {
        if (min.IsDefined) value = MathF.Max(value, min.Resolve(avail));
        if (max.IsDefined) value = MathF.Min(value, max.Resolve(avail));
        return MathF.Max(0f, value);
    }

    private void CollectPaintOrder(UiNodeArena arena, int nodeIdx)
    {
        ref var node = ref arena.Get(nodeIdx);
        if (node.Style.Display == EgoDisplay.None) return;

        if (_paintCount >= _paintOrder.Length)
            Array.Resize(ref _paintOrder, _paintOrder.Length * 2);
        _paintOrder[_paintCount++] = nodeIdx;

        // First collect children with ZIndex <= 0 in tree order; track positive-Z siblings for deterministic sorted pass.
        var c = node.FirstChild;
        var highZCount = 0;
        while (c >= 0)
        {
            if (arena.Get(c).Style.ZIndex <= 0)
                CollectPaintOrder(arena, c);
            else
                highZCount++;
            c = arena.Get(c).NextSibling;
        }

        if (highZCount > 0)
        {
            Span<int> highZ = highZCount <= 64 ? stackalloc int[highZCount] : new int[highZCount];
            var k = 0;
            c = node.FirstChild;
            while (c >= 0)
            {
                if (arena.Get(c).Style.ZIndex > 0)
                    highZ[k++] = c;
                c = arena.Get(c).NextSibling;
            }
            // Stable insertion sort by ZIndex ascending
            for (var i = 1; i < k; i++)
            {
                var item = highZ[i];
                var z = arena.Get(item).Style.ZIndex;
                var j = i - 1;
                while (j >= 0 && arena.Get(highZ[j]).Style.ZIndex > z)
                {
                    highZ[j + 1] = highZ[j];
                    j--;
                }
                highZ[j + 1] = item;
            }
            for (var i = 0; i < k; i++)
                CollectPaintOrder(arena, highZ[i]);
        }
    }

    private void EmitSubtree(
        UiNodeArena arena,
        EgoDrawBuffer drawBuffer,
        int nodeIdx,
        EgoRect viewport,
        ReadOnlySpan<IEgoCustomDrawer?> customDrawers,
        EgoFiberStore? fibers,
        float deltaTime,
        float parentOffsetX,
        float parentOffsetY,
        float parentOpacity)
    {
        ref var node = ref arena.Get(nodeIdx);
        if (node.Style.Display == EgoDisplay.None) return;

        ref readonly var style = ref node.Style;
        var isDisabled = (node.Flags & UiNodeFlags.Disabled) != 0;
        var isSelected = (node.Flags & UiNodeFlags.Selected) != 0;
        var isInvalid = (node.Flags & UiNodeFlags.Invalid) != 0;
        var isHovered = !isDisabled && node.Id == HoveredId;
        var isActive = !isDisabled && node.Id == ActiveId;
        var isFocused = !isDisabled && (node.Id == FocusedId || (node.Flags & UiNodeFlags.FocusVisible) != 0);

        if (isHovered) node.Flags |= UiNodeFlags.Hovered;
        if (isActive) node.Flags |= UiNodeFlags.Active;
        if (isFocused) node.Flags |= UiNodeFlags.Focused;
        if (!isDisabled && node.Id == ClickedId) node.Flags |= UiNodeFlags.Clicked;

        var opacity = Math.Clamp(style.Opacity, 0f, 1f) * parentOpacity;
        if (isDisabled && style.DisabledBackground.A == 0 && style.DisabledTextColor.A == 0)
            opacity *= 0.48f;
        if (opacity <= 0.001f)
            return;

        var bg = style.Background;
        if (isDisabled && style.DisabledBackground.A > 0) bg = style.DisabledBackground;
        else if (isActive && style.ActiveBackground.A > 0) bg = style.ActiveBackground;
        else if (isSelected && style.SelectedBackground.A > 0) bg = style.SelectedBackground;
        else if (isHovered && style.HoverBackground.A > 0) bg = style.HoverBackground;

        var borderCol = style.BorderColor;
        if (isDisabled && style.DisabledBorderColor.A > 0) borderCol = style.DisabledBorderColor;
        else if (isInvalid && style.InvalidBorderColor.A > 0) borderCol = style.InvalidBorderColor;
        else if (isFocused && style.FocusBorderColor.A > 0) borderCol = style.FocusBorderColor;
        else if (isSelected && style.SelectedBorderColor.A > 0) borderCol = style.SelectedBorderColor;
        else if (isHovered && style.HoverBorderColor.A > 0) borderCol = style.HoverBorderColor;

        var scaleX = style.ScaleX > 0f ? style.ScaleX : 1f;
        var scaleY = style.ScaleY > 0f ? style.ScaleY : 1f;
        if (isActive && style.ActiveScale > 0f && MathF.Abs(style.ActiveScale - 1f) > 0.0005f)
        {
            scaleX *= style.ActiveScale;
            scaleY *= style.ActiveScale;
        }
        else if (isHovered && style.HoverScale > 0f && MathF.Abs(style.HoverScale - 1f) > 0.0005f)
        {
            scaleX *= style.HoverScale;
            scaleY *= style.HoverScale;
        }

        if (fibers is not null && style.TransitionDuration > 0.0001f)
        {
            fibers.StepNodeTransition(
                node.Id,
                ref bg,
                ref borderCol,
                ref scaleX,
                ref scaleY,
                style.TransitionDuration,
                style.TransitionEase,
                deltaTime);
        }

        var totalOffsetX = parentOffsetX + style.TranslateX;
        var totalOffsetY = parentOffsetY + style.TranslateY;
        var rect = node.LayoutRect;
        if (totalOffsetX != 0f || totalOffsetY != 0f)
            rect = new EgoRect(rect.X + totalOffsetX, rect.Y + totalOffsetY, rect.Width, rect.Height);

        if ((MathF.Abs(scaleX - 1f) > 0.0005f || MathF.Abs(scaleY - 1f) > 0.0005f) && !rect.IsEmpty)
        {
            var cx = rect.X + rect.Width * 0.5f;
            var cy = rect.Y + rect.Height * 0.5f;
            var sw = MathF.Max(0.5f, rect.Width * scaleX);
            var sh = MathF.Max(0.5f, rect.Height * scaleY);
            rect = new EgoRect(cx - sw * 0.5f, cy - sh * 0.5f, sw, sh);
        }

        var gradEnd = style.GradientEnd;
        var shadow = style.Shadow;
        if (opacity < 0.999f)
        {
            if (bg.A > 0) bg = bg.WithAlpha(bg.Af * opacity);
            if (gradEnd.A > 0) gradEnd = gradEnd.WithAlpha(gradEnd.Af * opacity);
            if (borderCol.A > 0) borderCol = borderCol.WithAlpha(borderCol.Af * opacity);
            if (shadow.IsVisible)
                shadow = new EgoShadow(shadow.OffsetX, shadow.OffsetY, shadow.Blur, shadow.Spread, shadow.Color.WithAlpha(shadow.Color.Af * opacity));
        }

        if (bg.A > 0 || (style.BorderWidth > 0f && borderCol.A > 0) || shadow.IsVisible)
        {
            drawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = rect,
                FillColor = bg,
                GradientEndColor = gradEnd,
                GradientAngleDeg = style.GradientAngleDeg,
                BorderColor = borderCol,
                BorderWidth = style.BorderWidth,
                Radius = style.Radius,
                Chamfer = style.Chamfer,
                Shadow = shadow,
                ZIndex = style.ZIndex,
            });
        }

        // Keyboard / Gamepad accessible dual-layer focus halo (inner contrast moat + outer high-visibility ring, >= 4.5:1 against any theme surface)
        if (isFocused && FocusRingVisible && (node.Flags & UiNodeFlags.Interactive) != 0 && !rect.IsEmpty)
        {
            EgoColor ringCol = (style.FocusBorderColor.A > 0 ? style.FocusBorderColor : FocusRingColor).ScaleAlpha(opacity);
            if (ringCol.A > 0)
            {
                float ringLum = (0.2126f * ringCol.R + 0.7152f * ringCol.G + 0.0722f * ringCol.B) / 255f;
                EgoColor moatCol = (ringLum >= 0.40f
                    ? EgoColor.FromRgba(6, 11, 22, 240)
                    : EgoColor.FromRgba(255, 255, 255, 242)).ScaleAlpha(opacity);

                var moatRect = rect.Inflate(1.2f);
                var moatRad = style.Radius.IsZero
                    ? EgoCornerRadii.All(3f)
                    : new EgoCornerRadii(
                        style.Radius.TopLeft + 1.2f,
                        style.Radius.TopRight + 1.2f,
                        style.Radius.BottomRight + 1.2f,
                        style.Radius.BottomLeft + 1.2f);
                drawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = moatRect,
                    FillColor = EgoColor.Transparent,
                    BorderColor = moatCol,
                    BorderWidth = 1.6f,
                    Radius = moatRad,
                    Chamfer = style.Chamfer,
                    ZIndex = style.ZIndex + 1,
                });

                var ringRect = rect.Inflate(2.9f);
                var ringRad = style.Radius.IsZero
                    ? EgoCornerRadii.All(4.5f)
                    : new EgoCornerRadii(
                        style.Radius.TopLeft + 2.9f,
                        style.Radius.TopRight + 2.9f,
                        style.Radius.BottomRight + 2.9f,
                        style.Radius.BottomLeft + 2.9f);
                drawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = ringRect,
                    FillColor = EgoColor.Transparent,
                    BorderColor = ringCol,
                    BorderWidth = 2.5f,
                    Radius = ringRad,
                    Chamfer = style.Chamfer,
                    Shadow = new EgoShadow(0f, 0f, 7f, 0.4f, ringCol.WithAlpha(ringCol.Af * 0.36f)),
                    ZIndex = style.ZIndex + 1,
                });
            }
        }

        if (node.Kind == UiNodeKind.Image && node.TextureId != 0)
        {
            var tint = style.ImageTint.A > 0 ? style.ImageTint : EgoColor.White;
            if (opacity < 0.999f)
                tint = tint.WithAlpha(tint.Af * opacity);
            drawBuffer.AddImage(
                rect,
                node.TextureId,
                tint,
                style.Radius,
                style.ZIndex,
                style.RotationDeg,
                node.FoilRarity,
                node.FoilTint,
                node.FoilIsSquare != 0,
                node.FoilTiltX,
                node.FoilTiltY);
        }
        else if (node.Kind == UiNodeKind.CustomDraw &&
                 node.CustomDrawHandle >= 0 &&
                 node.CustomDrawHandle < customDrawers.Length &&
                 customDrawers[node.CustomDrawHandle] is { } customDrawer &&
                 !rect.IsEmpty &&
                 opacity > 0.001f)
        {
            customDrawer.EmitDrawCommands(drawBuffer, rect, opacity, style.ZIndex);
        }
        else if (node.Kind is UiNodeKind.ProgressBar or UiNodeKind.Slider)
        {
            var t = Math.Clamp(node.ScalarValue, 0f, 1f);
            var accent = node.AccentColor.A > 0 ? node.AccentColor : EgoColor.FromHex("#4EA8DE");
            if (opacity < 0.999f)
                accent = accent.WithAlpha(accent.Af * opacity);

            if (node.Kind == UiNodeKind.ProgressBar)
            {
                var fillW = t * rect.Width;
                if (fillW > 0f)
                {
                    drawBuffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(rect.X, rect.Y, fillW, rect.Height),
                        FillColor = accent,
                        Radius = style.Radius,
                        ZIndex = style.ZIndex,
                    });
                }
            }
            else
            {
                // Slider: thin track + filled track + circular thumb
                var trackH = MathF.Min(6f, MathF.Max(3f, rect.Height * 0.35f));
                var trackY = rect.Y + (rect.Height - trackH) * 0.5f;
                var fillW = t * rect.Width;
                if (fillW > 0f)
                {
                    drawBuffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(rect.X, trackY, fillW, trackH),
                        FillColor = accent,
                        Radius = EgoCornerRadii.All(trackH * 0.5f),
                        ZIndex = style.ZIndex,
                    });
                }
                var thumbSize = MathF.Max(12f, rect.Height - 2f);
                var thumbX = Math.Clamp(rect.X + fillW - thumbSize * 0.5f, rect.X, MathF.Max(rect.X, rect.Right - thumbSize));
                var thumbY = rect.Y + (rect.Height - thumbSize) * 0.5f;
                var thumbFill = EgoColor.White.WithAlpha(opacity);
                drawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(thumbX, thumbY, thumbSize, thumbSize),
                    FillColor = thumbFill,
                    BorderColor = accent,
                    BorderWidth = isHovered || isActive ? 2.5f : 2f,
                    Radius = EgoCornerRadii.All(thumbSize * 0.5f),
                    ZIndex = style.ZIndex,
                });
            }
        }

        if (!node.Text.IsEmpty)
        {
            var textRect = rect.Deflate(style.Padding);
            var textCol = isDisabled && style.DisabledTextColor.A > 0 ? style.DisabledTextColor : style.TextColor;
            if (opacity < 0.999f)
                textCol = textCol.WithAlpha(textCol.Af * opacity);
            drawBuffer.AddText(textRect, node.Text, style.FontSize, textCol, style.Bold, style.ZIndex, style.TextAlign, style.TextOverflow, style.MaxLines, style.Monospace, style.FontRole);
        }

        var pushedClip = style.Overflow != EgoOverflow.Visible;
        if (pushedClip)
            drawBuffer.PushClip(rect);

        var c = node.FirstChild;
        var highZCount = 0;
        while (c >= 0)
        {
            if (arena.Get(c).Style.ZIndex <= 0)
                EmitSubtree(arena, drawBuffer, c, viewport, customDrawers, fibers, deltaTime, totalOffsetX, totalOffsetY, opacity);
            else
                highZCount++;
            c = arena.Get(c).NextSibling;
        }

        if (highZCount > 0)
        {
            Span<int> highZ = highZCount <= 64 ? stackalloc int[highZCount] : new int[highZCount];
            var k = 0;
            c = node.FirstChild;
            while (c >= 0)
            {
                if (arena.Get(c).Style.ZIndex > 0)
                    highZ[k++] = c;
                c = arena.Get(c).NextSibling;
            }
            for (var i = 1; i < k; i++)
            {
                var item = highZ[i];
                var z = arena.Get(item).Style.ZIndex;
                var j = i - 1;
                while (j >= 0 && arena.Get(highZ[j]).Style.ZIndex > z)
                {
                    highZ[j + 1] = highZ[j];
                    j--;
                }
                highZ[j + 1] = item;
            }
            for (var i = 0; i < k; i++)
                EmitSubtree(arena, drawBuffer, highZ[i], viewport, customDrawers, fibers, deltaTime, totalOffsetX, totalOffsetY, opacity);
        }

        if (pushedClip)
            drawBuffer.PopClip();
    }

    private void EnsureScratch(int needed)
    {
        if (needed <= _childIndices.Length) return;
        var next = Math.Max(_childIndices.Length * 2, needed);
        Array.Resize(ref _childIndices, next);
        Array.Resize(ref _flexSizes, next);
    }
}
