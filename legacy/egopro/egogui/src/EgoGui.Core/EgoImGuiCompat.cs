namespace EgoGui.Core;

/// <summary>
/// Dear ImGui-compatible ergonomic helpers built directly on EgoGui's L1 Multi-Pass + Hooks kernel.
/// Zero boilerplate for debuggers, inspectors, and live engine tools.
/// </summary>
public static class EgoImGuiCompat
{
    public static EgoWindowScope BeginWindow(
        this EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> title,
        ref bool open,
        EgoRect defaultRect)
    {
        if (!open)
            return new EgoWindowScope(ui, isOpen: false);

        var winScope = ui.OpenContainer(id, UiNodeKind.Window, EgoNodeStyle.Default);
        var rectState = ui.UseState(defaultRect);
        var collapsed = ui.UseState(false);

        ref var winNode = ref ui.Arena.Get(winScope.NodeIndex);
        winNode.Flags |= UiNodeFlags.CapturesPointer | UiNodeFlags.ClipChildren;
        winNode.Style.Position = EgoPosition.Fixed;
        winNode.Style.InsetLeft = EgoLength.Px(rectState.Value.X);
        winNode.Style.InsetTop = EgoLength.Px(rectState.Value.Y);
        winNode.Style.Width = EgoLength.Px(rectState.Value.Width);
        winNode.Style.Height = collapsed.Value ? EgoLength.Auto : EgoLength.Px(rectState.Value.Height);
        winNode.Style.ZIndex = 100;
        winNode.Style.Background = ui.Theme.GetColor("--bg-surface", EgoColor.FromHex("#182030"));
        winNode.Style.BorderColor = ui.Theme.GetColor("--border-subtle", EgoColor.FromHex("#314263"));
        winNode.Style.BorderWidth = 1f;
        winNode.Style.Radius = EgoCornerRadii.All(8f);
        winNode.Style.Shadow = new EgoShadow(0f, 10f, 24f, 0f, EgoColor.FromRgba(0, 0, 0, 140));
        winNode.Style.Overflow = EgoOverflow.Hidden;

        // Title bar (click collapse / drag move / close button)
        using (ui.Row("__titlebar").Pad(6f, 10f).Gap(8f).Bg(ui.Theme.GetColor("--bg-card", EgoColor.FromHex("#1F2A3F"))))
        {
            var titleBtn = ui.Button("__collapse", collapsed.Value ? ">" : "v").Pad(2f);
            if (titleBtn.Clicked())
                collapsed.Value = !collapsed.Value;

            ui.Label("__title", title).Bold().Grow(1f);

            var dragHandle = ui.Arena.Get(winScope.NodeIndex);
            var barRect = ui.GetLastRect(dragHandle.Id);
            if (!barRect.IsEmpty && ui.Input.PointerDown && ui.ActiveId == dragHandle.Id)
            {
                var r = rectState.Value;
                rectState.Value = new EgoRect(r.X + ui.Input.PointerDelta.X, r.Y + ui.Input.PointerDelta.Y, r.Width, r.Height);
            }

            if (ui.Button("__close", "X").Pad(2f).Clicked())
                open = false;
        }

        if (collapsed.Value)
        {
            winScope.Dispose();
            return new EgoWindowScope(ui, isOpen: false);
        }

        var body = ui.Column("__body").Pad(10f).Gap(8f).Grow(1f);
        return new EgoWindowScope(ui, isOpen: true, bodyDepth: 2);
    }

    public static bool CollapsingHeader(this EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> label, bool defaultOpen = false)
    {
        using (ui.Key(id))
        {
            var expanded = ui.UseState(defaultOpen);
            if (ui.Button("__hdr", label).Clicked())
                expanded.Value = !expanded.Value;
            return expanded.Value;
        }
    }

    public static bool DragFloat(
        this EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        ref float value,
        float speed = 0.1f,
        float min = float.NegativeInfinity,
        float max = float.PositiveInfinity)
    {
        var changed = false;
        using (ui.Row(id).Gap(8f))
        {
            ui.Label("__lbl", label).Width(110f);
            var drag = ui.Button("__val", $"{value:0.##}").Grow(1f);
            var res = drag.Result();
            if (res.Active && ui.Input.PointerDown && ui.Input.PointerDelta.X != 0f)
            {
                var next = Math.Clamp(value + ui.Input.PointerDelta.X * speed, min, max);
                if (MathF.Abs(next - value) > 0.00001f)
                {
                    value = next;
                    changed = true;
                }
            }
        }
        return changed;
    }

    public static void Separator(this EgoUi ui)
    {
        using (ui.Div().Height(1f).Bg(ui.Theme.GetColor("--border-subtle", EgoColor.FromHex("#314263"))))
        {
        }
    }
}

public readonly ref struct EgoWindowScope
{
    private readonly EgoUi _ui;
    private readonly int _popCount;

    public bool IsOpen { get; }

    internal EgoWindowScope(EgoUi ui, bool isOpen, int bodyDepth = 0)
    {
        _ui = ui;
        IsOpen = isOpen;
        _popCount = isOpen ? bodyDepth : 0;
    }

    public void Dispose()
    {
        for (var i = 0; i < _popCount; i++)
            _ui.PopScope();
    }
}
