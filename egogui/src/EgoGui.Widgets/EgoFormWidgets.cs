using System.Globalization;
using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// HeroUI v3 Form field primitives: Fieldset, Label, Description, and FieldError.
/// </summary>
public static class EgoFormField
{
    public static EgoNodeScope Fieldset(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> legend = default, float gap = 10f)
    {
        var t = ui.Theme;
        var scope = ui.Column(id)
            .WidthPct(100f)
            .Gap(gap)
            .Pad(12f)
            .Bg(t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(t.GetNumber("--radius-md", 10f));

        if (!legend.IsEmpty)
        {
            ui.Label("__legend", legend)
                .FontSize(14f)
                .Bold()
                .Color(t.GetColor("--foreground", EgoColor.White));
            EgoSeparator.Horizontal(ui, marginVertical: 0f);
        }
        return scope;
    }

    public static void Label(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> text, bool required = false)
    {
        var t = ui.Theme;
        using (ui.Row(id).Gap(3f).Align(EgoAlign.Center))
        {
            ui.Label("__l", text).FontSize(13f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
            if (required)
                ui.Label("__req", "*").FontSize(13f).Bold().Color(t.GetColor("--danger", EgoColor.FromHex("#EF4444")));
        }
    }

    public static void Description(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> text) =>
        ui.Label(id, text).FontSize(11.5f).Color(ui.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4")));

    public static void Error(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> errorText)
    {
        if (errorText.IsEmpty) return;
        ui.Label(id, errorText).FontSize(11.5f).Bold().Color(ui.Theme.GetColor("--danger", EgoColor.FromHex("#EF4444")));
    }
}

/// <summary>
/// Pure C# self-drawn TextInput, InputGroup, SearchField, TextArea, NumberField, and InputOTP.
/// Supports caret blink, selection, keyboard navigation, clipboard (Ctrl+A/C/V/X), and OS IME bridge hooks.
/// </summary>
public static class EgoTextInput
{
    private struct EditState
    {
        public int Caret;
        public int SelAnchor;
        public bool WasFocused;
    }

    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref string text,
        out bool submitted,
        ReadOnlySpan<char> placeholder = default,
        bool password = false,
        bool invalid = false,
        bool disabled = false,
        int maxLength = 256,
        EgoSize size = EgoSize.Md,
        bool clearable = false,
        ulong leadingIconTexId = 0UL,
        ReadOnlySpan<char> prefixText = default,
        ReadOnlySpan<char> suffixText = default)
    {
        submitted = false;
        text ??= string.Empty;
        var changed = false;
        var t = ui.Theme;
        EgoButton.GetSizeMetrics(size, out var padV, out var padH, out var fontSize, out var iconPx, out var minH);

        var borderIdle = invalid
            ? t.GetColor("--danger", EgoColor.FromHex("#EF4444"))
            : t.GetColor("--field-border", t.GetColor("--border", EgoColor.FromHex("#334566")));
        var borderFocus = invalid
            ? t.GetColor("--danger", EgoColor.FromHex("#EF4444"))
            : t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA"));

        using var box = ui.Row(id)
            .WidthPct(100f)
            .MinHeight(minH)
            .Gap(6f)
            .Pad(padV, padH)
            .Align(EgoAlign.Center)
            .Bg(t.GetColor("--field", t.GetColor("--bg-input", EgoColor.FromHex("#111724"))))
            .Border(1.5f, borderIdle)
            .HoverBorder(t.GetColor("--border-hover", EgoColor.FromHex("#5372A6")))
            .FocusBorder(borderFocus)
            .InvalidBorder(t.GetColor("--danger", EgoColor.FromHex("#EF4444")))
            .Radius(t.GetNumber("--radius-sm", 6f))
            .Interactive()
            .Invalid(invalid)
            .Disabled(disabled);

        var nodeId = box.Id;
        var state = ui.UseState(new EditState { Caret = text.Length, SelAnchor = text.Length });
        var focused = !disabled && ui.IsFocused(nodeId);
        var prevRect = ui.GetLastRect(nodeId);

        // Focus & IME lifecycle notifications
        if (focused && !state.Ref.WasFocused)
        {
            state.Ref.WasFocused = true;
            state.Ref.Caret = text.Length;
            state.Ref.SelAnchor = text.Length;
            ui.ImeBridge.BeginTextInput(nodeId, prevRect, multiline: false);
        }
        else if (!focused && state.Ref.WasFocused)
        {
            state.Ref.WasFocused = false;
            ui.ImeBridge.EndTextInput(nodeId);
        }

        if (!disabled && box.Result().Hovered && ui.Input.DoubleClicked)
        {
            ui.SetFocus(nodeId);
            state.Ref.SelAnchor = 0;
            state.Ref.Caret = text.Length;
        }

        // Clamp caret to string length
        state.Ref.Caret = Math.Clamp(state.Ref.Caret, 0, text.Length);
        state.Ref.SelAnchor = Math.Clamp(state.Ref.SelAnchor, 0, text.Length);

        if (focused)
        {
            ui.RequestActiveAnimation(); // keep caret blink smooth
            changed |= ProcessSingleLineInput(ui, ref text, ref state.Ref, maxLength, out submitted, multiline: false);
            ui.ImeBridge.UpdateCaretRect(nodeId, prevRect);
        }

        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));
        var fg = t.GetColor("--field-foreground", t.GetColor("--foreground", EgoColor.White));
        var phCol = t.GetColor("--field-placeholder", muted);

        if (leadingIconTexId != 0UL)
            ui.Image("__lico", leadingIconTexId).Size(iconPx, iconPx).Tint(muted);
        if (!prefixText.IsEmpty)
            ui.Label("__pre", prefixText).FontSize(fontSize - 1f).Color(muted).NoWrap();

        using (ui.Row("__text_area").Grow(1f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
        {
            if (text.Length == 0 && !placeholder.IsEmpty)
            {
                ui.Label("__ph", placeholder).FontSize(fontSize).Color(phCol).NoWrap();
            }
            else
            {
                var displayText = password && text.Length > 0 ? new string('•', text.Length) : text;
                var selStart = Math.Min(state.Ref.Caret, state.Ref.SelAnchor);
                var selEnd = Math.Max(state.Ref.Caret, state.Ref.SelAnchor);

                if (focused && selEnd > selStart)
                {
                    var preW = ui.MeasureText(displayText.AsSpan(0, selStart), fontSize).X;
                    var selW = MathF.Max(2f, ui.MeasureText(displayText.AsSpan(selStart, selEnd - selStart), fontSize).X);
                    using (ui.Div("__sel")
                        .Position(EgoPosition.Absolute)
                        .Inset(0f, preW)
                        .Size(selW, fontSize * 1.35f)
                        .Radius(2f)
                        .Bg(t.GetColor("--accent-soft", EgoColor.FromRgba(59, 130, 246, 85))))
                    { }
                }

                ui.Label("__val", displayText).FontSize(fontSize).Color(fg).NoWrap();

                if (focused && ((int)(ui.ElapsedTime * 2f) % 2 == 0))
                {
                    var caretX = ui.MeasureText(displayText.AsSpan(0, Math.Clamp(state.Ref.Caret, 0, displayText.Length)), fontSize).X;
                    using (ui.Div("__caret")
                        .Position(EgoPosition.Absolute)
                        .Inset(0f, caretX)
                        .Size(1.5f, fontSize * 1.3f)
                        .Bg(t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA"))))
                    { }
                }
            }
        }

        if (!suffixText.IsEmpty)
            ui.Label("__suf", suffixText).FontSize(fontSize - 1f).Color(muted).NoWrap();

        if (clearable && !disabled && text.Length > 0 && EgoButton.Close(ui, "__clr", EgoSize.Xs))
        {
            text = string.Empty;
            state.Ref.Caret = 0;
            state.Ref.SelAnchor = 0;
            changed = true;
            ui.RequestDirty();
        }

        return changed;
    }

    public static bool SearchField(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref string query,
        out bool submitted,
        ReadOnlySpan<char> placeholder = default,
        ulong searchIconTexId = 0UL,
        EgoSize size = EgoSize.Md)
    {
        var ph = placeholder.IsEmpty ? "Search..." : placeholder;
        var changed = Render(
            ui, id, ref query, out submitted, ph,
            password: false, invalid: false, disabled: false, maxLength: 128,
            size: size, clearable: true, leadingIconTexId: searchIconTexId);
        return changed;
    }

    public static bool TextArea(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref string text,
        float height = 108f,
        ReadOnlySpan<char> placeholder = default,
        bool invalid = false,
        bool disabled = false,
        int maxLength = 4096)
    {
        text ??= string.Empty;
        var changed = false;
        var t = ui.Theme;

        using var box = ui.Column(id)
            .WidthPct(100f)
            .Height(height)
            .Pad(8f, 10f)
            .Bg(t.GetColor("--field", t.GetColor("--bg-input", EgoColor.FromHex("#111724"))))
            .Border(1.5f, invalid ? t.GetColor("--danger", EgoColor.FromHex("#EF4444")) : t.GetColor("--field-border", EgoColor.FromHex("#334566")))
            .FocusBorder(invalid ? t.GetColor("--danger", EgoColor.FromHex("#EF4444")) : t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")))
            .Radius(t.GetNumber("--radius-sm", 6f))
            .Overflow(EgoOverflow.Scroll)
            .Interactive()
            .Invalid(invalid)
            .Disabled(disabled);

        var nodeId = box.Id;
        var state = ui.UseState(new EditState { Caret = text.Length, SelAnchor = text.Length });
        var focused = !disabled && ui.IsFocused(nodeId);
        state.Ref.Caret = Math.Clamp(state.Ref.Caret, 0, text.Length);
        state.Ref.SelAnchor = Math.Clamp(state.Ref.SelAnchor, 0, text.Length);

        if (focused)
        {
            ui.RequestActiveAnimation();
            changed = ProcessSingleLineInput(ui, ref text, ref state.Ref, maxLength, out _, multiline: true);
        }

        if (text.Length == 0 && !placeholder.IsEmpty)
            ui.Label("__ph", placeholder).FontSize(13.5f).Color(t.GetColor("--field-placeholder", EgoColor.FromHex("#64748B")));
        else
            ui.Label("__val", text).FontSize(13.5f).Color(t.GetColor("--field-foreground", EgoColor.White));

        return changed;
    }

    private static bool ProcessSingleLineInput(
        EgoUi ui,
        ref string text,
        ref EditState state,
        int maxLength,
        out bool submitted,
        bool multiline)
    {
        submitted = false;
        var changed = false;
        var mods = ui.Input.Modifiers;
        var ctrl = (mods & EgoKeyModifiers.Ctrl) != 0;
        var shift = (mods & EgoKeyModifiers.Shift) != 0;

        if (ctrl && ui.ConsumeKey(EgoKey.A, EgoKeyModifiers.Ctrl))
        {
            state.SelAnchor = 0;
            state.Caret = text.Length;
            ui.RequestDirty();
            return false;
        }

        if (ctrl && ui.ConsumeKey(EgoKey.C, EgoKeyModifiers.Ctrl))
        {
            var s = Math.Min(state.Caret, state.SelAnchor);
            var e = Math.Max(state.Caret, state.SelAnchor);
            if (e > s) ui.Clipboard.SetText(text.AsSpan(s, e - s));
            return false;
        }

        if (ctrl && ui.ConsumeKey(EgoKey.X, EgoKeyModifiers.Ctrl))
        {
            var s = Math.Min(state.Caret, state.SelAnchor);
            var e = Math.Max(state.Caret, state.SelAnchor);
            if (e > s)
            {
                ui.Clipboard.SetText(text.AsSpan(s, e - s));
                text = text.Remove(s, e - s);
                state.Caret = state.SelAnchor = s;
                ui.RequestDirty();
                return true;
            }
            return false;
        }

        if (ctrl && ui.ConsumeKey(EgoKey.V, EgoKeyModifiers.Ctrl))
        {
            var paste = ui.Clipboard.GetText();
            if (!string.IsNullOrEmpty(paste))
                changed |= InsertText(ref text, ref state, paste, maxLength, multiline);
            return changed;
        }

        if (ui.ConsumeKey(EgoKey.Left))
        {
            state.Caret = Math.Max(0, state.Caret - 1);
            if (!shift) state.SelAnchor = state.Caret;
            ui.RequestDirty();
        }
        else if (ui.ConsumeKey(EgoKey.Right))
        {
            state.Caret = Math.Min(text.Length, state.Caret + 1);
            if (!shift) state.SelAnchor = state.Caret;
            ui.RequestDirty();
        }
        else if (ui.ConsumeKey(EgoKey.Home))
        {
            state.Caret = 0;
            if (!shift) state.SelAnchor = 0;
            ui.RequestDirty();
        }
        else if (ui.ConsumeKey(EgoKey.End))
        {
            state.Caret = text.Length;
            if (!shift) state.SelAnchor = text.Length;
            ui.RequestDirty();
        }
        else if (ui.ConsumeKey(EgoKey.Backspace))
        {
            var s = Math.Min(state.Caret, state.SelAnchor);
            var e = Math.Max(state.Caret, state.SelAnchor);
            if (e > s)
            {
                text = text.Remove(s, e - s);
                state.Caret = state.SelAnchor = s;
                changed = true;
            }
            else if (state.Caret > 0)
            {
                text = text.Remove(state.Caret - 1, 1);
                state.Caret--;
                state.SelAnchor = state.Caret;
                changed = true;
            }
        }
        else if (ui.ConsumeKey(EgoKey.Delete))
        {
            var s = Math.Min(state.Caret, state.SelAnchor);
            var e = Math.Max(state.Caret, state.SelAnchor);
            if (e > s)
            {
                text = text.Remove(s, e - s);
                state.Caret = state.SelAnchor = s;
                changed = true;
            }
            else if (state.Caret < text.Length)
            {
                text = text.Remove(state.Caret, 1);
                changed = true;
            }
        }
        else if (ui.ConsumeKey(EgoKey.Enter))
        {
            if (multiline)
                changed |= InsertText(ref text, ref state, "\n", maxLength, multiline: true);
            else
                submitted = true;
        }
        else if (ui.ConsumeKey(EgoKey.Escape))
        {
            ui.ClearFocus();
        }

        var typed = ui.TypedText;
        if (!typed.IsEmpty)
            changed |= InsertText(ref text, ref state, typed, maxLength, multiline);

        if (changed)
            ui.RequestDirty();
        return changed;
    }

    private static bool InsertText(ref string text, ref EditState state, ReadOnlySpan<char> insert, int maxLength, bool multiline)
    {
        var sb = new StringBuilder(insert.Length);
        for (var i = 0; i < insert.Length; i++)
        {
            var ch = insert[i];
            if (ch == '\r') continue;
            if (ch == '\n' && !multiline) continue;
            if (char.IsControl(ch) && ch != '\n' && ch != '\t') continue;
            sb.Append(ch);
        }
        if (sb.Length == 0) return false;

        var s = Math.Min(state.Caret, state.SelAnchor);
        var e = Math.Max(state.Caret, state.SelAnchor);
        var baseLen = text.Length - (e - s);
        var allow = Math.Max(0, maxLength - baseLen);
        if (allow == 0) return false;
        var toInsert = sb.Length > allow ? sb.ToString(0, allow) : sb.ToString();

        text = string.Concat(text.AsSpan(0, s), toInsert, text.AsSpan(e));
        state.Caret = s + toInsert.Length;
        state.SelAnchor = state.Caret;
        return true;
    }
}

/// <summary>
/// HeroUI NumberField (numeric stepper with +/- buttons, Shift×10 acceleration, and min/max clamping).
/// </summary>
public static class EgoNumberField
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref float value,
        float min = float.NegativeInfinity,
        float max = float.PositiveInfinity,
        float step = 1f,
        string format = "0.##",
        ReadOnlySpan<char> suffix = default,
        EgoSize size = EgoSize.Sm,
        bool disabled = false)
    {
        var changed = false;
        var t = ui.Theme;
        var mult = (ui.Input.Modifiers & EgoKeyModifiers.Shift) != 0 ? 10f : 1f;
        var effStep = MathF.Max(0.0001f, step) * mult;
        EgoButton.GetSizeMetrics(size, out _, out _, out var fontSize, out _, out var minH);

        using (ui.Row(id)
            .MinHeight(minH)
            .Align(EgoAlign.Center)
            .Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
            .Border(1f, t.GetColor("--field-border", EgoColor.FromHex("#334566")))
            .Radius(t.GetNumber("--radius-sm", 6f))
            .Overflow(EgoOverflow.Hidden))
        {
            if (EgoButton.Clicked(ui, "__dec", "−", EgoSemanticVariant.Ghost, size, disabled: disabled || value <= min))
            {
                value = Math.Clamp(value - effStep, min, max);
                changed = true;
                ui.RequestDirty();
            }

            Span<char> buf = stackalloc char[32];
            value.TryFormat(buf, out var n, format, CultureInfo.InvariantCulture);
            using (ui.Row("__val_box").Grow(1f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Pad(0f, 8f).Gap(3f))
            {
                ui.Label("__num", buf[..n]).FontSize(fontSize).Bold().Color(t.GetColor("--field-foreground", EgoColor.White)).NoWrap();
                if (!suffix.IsEmpty)
                    ui.Label("__suf", suffix).FontSize(fontSize - 1f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4"))).NoWrap();
            }

            if (EgoButton.Clicked(ui, "__inc", "+", EgoSemanticVariant.Ghost, size, disabled: disabled || value >= max))
            {
                value = Math.Clamp(value + effStep, min, max);
                changed = true;
                ui.RequestDirty();
            }
        }
        return changed;
    }

    public static bool RenderInt(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref int value,
        int min = int.MinValue,
        int max = int.MaxValue,
        int step = 1,
        ReadOnlySpan<char> suffix = default,
        EgoSize size = EgoSize.Sm,
        bool disabled = false)
    {
        float f = value;
        if (Render(ui, id, ref f, min, max, step, "0", suffix, size, disabled))
        {
            value = Math.Clamp((int)MathF.Round(f), min, max);
            return true;
        }
        return false;
    }
}

/// <summary>
/// HeroUI InputOTP: segmented fixed-length verification / room-code input.
/// </summary>
public static class EgoInputOtp
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref string code,
        int length = 6,
        bool digitsOnly = true,
        bool disabled = false)
    {
        length = Math.Clamp(length, 2, 12);
        code ??= string.Empty;
        if (code.Length > length)
            code = code[..length];

        var changed = false;
        var t = ui.Theme;

        using var root = ui.Row(id).Gap(6f).Align(EgoAlign.Center).Interactive().Disabled(disabled);
        var focused = !disabled && ui.IsFocused(root.Id);

        if (focused)
        {
            if (ui.ConsumeKey(EgoKey.Backspace) && code.Length > 0)
            {
                code = code[..^1];
                changed = true;
            }
            else if ((ui.Input.Modifiers & EgoKeyModifiers.Ctrl) != 0 && ui.ConsumeKey(EgoKey.V, EgoKeyModifiers.Ctrl))
            {
                var pasted = ui.Clipboard.GetText();
                var sb = new StringBuilder(length);
                foreach (var ch in pasted)
                {
                    if (sb.Length >= length) break;
                    if (digitsOnly ? char.IsAsciiDigit(ch) : char.IsLetterOrDigit(ch))
                        sb.Append(char.ToUpperInvariant(ch));
                }
                if (sb.Length > 0)
                {
                    code = sb.ToString();
                    changed = true;
                }
            }
            else if (!ui.TypedText.IsEmpty)
            {
                var sb = new StringBuilder(code, length);
                foreach (var ch in ui.TypedText)
                {
                    if (sb.Length >= length) break;
                    if (digitsOnly ? char.IsAsciiDigit(ch) : char.IsLetterOrDigit(ch))
                    {
                        sb.Append(char.ToUpperInvariant(ch));
                        changed = true;
                    }
                }
                if (changed) code = sb.ToString();
            }

            if (changed) ui.RequestDirty();
        }

        var activeSlot = Math.Min(code.Length, length - 1);
        Span<char> chBuf = stackalloc char[1];
        for (var i = 0; i < length; i++)
        {
            var isCur = focused && i == activeSlot;
            var hasChar = i < code.Length;
            if (hasChar) chBuf[0] = code[i];

            using (ui.Key(i))
            using (ui.Div("__slot")
                .Size(36f, 42f)
                .Justify(EgoJustify.Center)
                .Align(EgoAlign.Center)
                .Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
                .Border(isCur ? 2f : 1f, isCur ? t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")) : t.GetColor("--field-border", EgoColor.FromHex("#334566")))
                .Radius(t.GetNumber("--radius-sm", 6f)))
            {
                if (hasChar)
                    ui.Label("__c", chBuf).FontSize(17f).Bold().Color(t.GetColor("--field-foreground", EgoColor.White));
                else if (isCur)
                    ui.Label("__cur", "_").FontSize(16f).Color(t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")));
            }
        }

        return changed;
    }
}

/// <summary>
/// HeroUI Checkbox, CheckboxGroup, animated Switch (spring thumb), RadioGroup, and dual-thumb RangeSlider.
/// </summary>
public static class EgoSelectionControls
{
    public static bool Checkbox(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> label, ref bool isChecked, bool disabled = false)
    {
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));

        using var row = ui.Row(id).Gap(8f).Align(EgoAlign.Center).Interactive().Disabled(disabled);
        var checkAnim = ui.UseTween(isChecked ? 1f : 0f, 0.18f, isChecked ? EgoEase.OutBack : EgoEase.OutCubic);
        var boxBg = EgoColor.Lerp(t.GetColor("--field", EgoColor.FromHex("#111724")), accent, Math.Clamp(checkAnim, 0f, 1f));
        var boxBorder = EgoColor.Lerp(t.GetColor("--field-border", EgoColor.FromHex("#334566")), accent, Math.Clamp(checkAnim, 0f, 1f));
        using (ui.Div("__box")
            .Size(18f, 18f)
            .Justify(EgoJustify.Center)
            .Align(EgoAlign.Center)
            .Radius(4f)
            .Bg(boxBg)
            .Border(1.5f, boxBorder)
            .Scale(0.92f + 0.08f * checkAnim))
        {
            if (checkAnim > 0.15f)
                ui.Label("__chk", "✓").FontSize(12f).Bold().Color(t.GetColor("--accent-foreground", EgoColor.White)).Opacity(Math.Clamp(checkAnim, 0f, 1f));
        }

        if (!label.IsEmpty)
            ui.Label("__lbl", label).FontSize(13.5f).Color(t.GetColor("--foreground", EgoColor.White));

        if (row.Clicked())
        {
            isChecked = !isChecked;
            ui.RequestDirty();
            return true;
        }
        return false;
    }

    public static bool CheckboxGroup(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<string> labels, ref ulong checkedMask, bool horizontal = false, bool disabled = false)
    {
        var changed = false;
        using ((horizontal ? ui.Row(id).Wrap() : ui.Column(id)).Gap(8f))
        {
            var count = Math.Min(labels.Length, 64);
            for (var i = 0; i < count; i++)
            {
                var bit = 1UL << i;
                var val = (checkedMask & bit) != 0UL;
                using (ui.Key(i))
                {
                    if (Checkbox(ui, "__cb", labels[i], ref val, disabled))
                    {
                        if (val) checkedMask |= bit;
                        else checkedMask &= ~bit;
                        changed = true;
                    }
                }
            }
        }
        return changed;
    }

    public static bool Switch(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> label, ref bool isOn, bool disabled = false)
    {
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var trackOff = t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));

        using var row = ui.Row(id).Gap(10f).Align(EgoAlign.Center).Interactive().Disabled(disabled);
        var knobProgress = ui.UseSpring(isOn ? 1f : 0f, stiffness: 420f, damping: 30f);

        const float trackW = 40f;
        const float trackH = 22f;
        const float knobSz = 16f;
        var knobX = 3f + Math.Clamp(knobProgress, 0f, 1f) * (trackW - knobSz - 6f);

        using (ui.Div("__track")
            .Size(trackW, trackH)
            .Radius(trackH * 0.5f)
            .Bg(EgoColor.Lerp(trackOff, accent, Math.Clamp(knobProgress, 0f, 1f)))
            .Border(1f, isOn ? accent : t.GetColor("--border", EgoColor.FromHex("#314263"))))
        {
            using (ui.Div("__knob")
                .Position(EgoPosition.Absolute)
                .Inset((trackH - knobSz) * 0.5f, knobX)
                .Size(knobSz, knobSz)
                .Radius(knobSz * 0.5f)
                .Bg(EgoColor.White)
                .Shadow(0f, 1f, 3f, EgoColor.FromRgba(0, 0, 0, 110)))
            { }
        }

        if (!label.IsEmpty)
            ui.Label("__lbl", label).FontSize(13.5f).Color(t.GetColor("--foreground", EgoColor.White));

        if (row.Clicked())
        {
            isOn = !isOn;
            ui.RequestDirty();
            return true;
        }
        return false;
    }

    public static bool RadioGroup(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<string> options, ref int selectedIndex, bool horizontal = false, bool disabled = false)
    {
        var changed = false;
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));

        using ((horizontal ? ui.Row(id).Wrap() : ui.Column(id)).Gap(8f))
        {
            for (var i = 0; i < options.Length; i++)
            {
                var isSel = i == selectedIndex;
                using (ui.Key(i))
                using (var item = ui.Row("__rad").Gap(8f).Align(EgoAlign.Center).Interactive().Disabled(disabled))
                {
                    var selAnim = ui.UseTween(isSel ? 1f : 0f, 0.18f, isSel ? EgoEase.OutBack : EgoEase.OutCubic);
                    using (ui.Div("__outer")
                        .Size(18f, 18f)
                        .Justify(EgoJustify.Center)
                        .Align(EgoAlign.Center)
                        .Radius(9f)
                        .Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
                        .Border(isSel ? 2f : 1.5f, EgoColor.Lerp(t.GetColor("--field-border", EgoColor.FromHex("#334566")), accent, Math.Clamp(selAnim, 0f, 1f))))
                    {
                        if (selAnim > 0.05f)
                        {
                            using (ui.Div("__inner").Size(8f, 8f).Radius(4f).Bg(accent).Scale(MathF.Max(0.1f, selAnim)).Opacity(Math.Clamp(selAnim, 0f, 1f))) { }
                        }
                    }
                    ui.Label("__lbl", options[i]).FontSize(13.5f).Color(t.GetColor("--foreground", EgoColor.White));

                    if (item.Clicked() && selectedIndex != i)
                    {
                        selectedIndex = i;
                        changed = true;
                        ui.RequestDirty();
                    }
                }
            }
        }
        return changed;
    }

    private struct RangeDragState
    {
        public byte ActiveThumb; // 0 = none, 1 = low, 2 = high
    }

    /// <summary>Dual-thumb range slider (<c>[lowValue, highValue]</c> within <c>[min, max]</c>).</summary>
    public static bool RangeSlider(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref float lowValue,
        ref float highValue,
        float min,
        float max,
        bool disabled = false)
    {
        var changed = false;
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var span = MathF.Max(0.0001f, max - min);
        lowValue = Math.Clamp(lowValue, min, max);
        highValue = Math.Clamp(highValue, lowValue, max);

        var tLow = (lowValue - min) / span;
        var tHigh = (highValue - min) / span;

        using var root = ui.Div(id)
            .WidthPct(100f)
            .Height(22f)
            .Interactive()
            .Disabled(disabled);

        var drag = ui.UseState(default(RangeDragState));
        var prev = ui.GetLastRect(root.Id);

        if (!disabled && !prev.IsEmpty)
        {
            if (root.Hovered() && ui.Input.PointerPressed)
            {
                var p = Math.Clamp((ui.Input.PointerPos.X - prev.X) / MathF.Max(1f, prev.Width), 0f, 1f);
                drag.Ref.ActiveThumb = MathF.Abs(p - tLow) <= MathF.Abs(p - tHigh) ? (byte)1 : (byte)2;
            }
            if (!ui.Input.PointerDown)
                drag.Ref.ActiveThumb = 0;

            if (drag.Ref.ActiveThumb != 0)
            {
                var p = Math.Clamp((ui.Input.PointerPos.X - prev.X) / MathF.Max(1f, prev.Width), 0f, 1f);
                var val = min + p * span;
                if (drag.Ref.ActiveThumb == 1)
                {
                    var next = Math.Clamp(val, min, highValue);
                    if (MathF.Abs(next - lowValue) > 0.0001f) { lowValue = next; changed = true; ui.RequestDirty(); }
                }
                else
                {
                    var next = Math.Clamp(val, lowValue, max);
                    if (MathF.Abs(next - highValue) > 0.0001f) { highValue = next; changed = true; ui.RequestDirty(); }
                }
                tLow = (lowValue - min) / span;
                tHigh = (highValue - min) / span;
            }
        }

        var w = prev.Width > 1f ? prev.Width : 200f;
        const float trackH = 6f;
        const float thumbSz = 16f;

        using (ui.Div("__track")
            .Position(EgoPosition.Absolute)
            .Inset((22f - trackH) * 0.5f, 0f)
            .WidthPct(100f)
            .Height(trackH)
            .Radius(trackH * 0.5f)
            .Bg(t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"))))
        { }

        var fillX = tLow * w;
        var fillW = MathF.Max(2f, (tHigh - tLow) * w);
        using (ui.Div("__fill")
            .Position(EgoPosition.Absolute)
            .Inset((22f - trackH) * 0.5f, fillX)
            .Size(fillW, trackH)
            .Radius(trackH * 0.5f)
            .Bg(accent))
        { }

        var lowX = Math.Clamp(tLow * w - thumbSz * 0.5f, 0f, MathF.Max(0f, w - thumbSz));
        var highX = Math.Clamp(tHigh * w - thumbSz * 0.5f, 0f, MathF.Max(0f, w - thumbSz));

        using (ui.Div("__th_l")
            .Position(EgoPosition.Absolute)
            .Inset((22f - thumbSz) * 0.5f, lowX)
            .Size(thumbSz, thumbSz)
            .Radius(thumbSz * 0.5f)
            .Bg(EgoColor.White)
            .Border(2f, accent))
        { }

        using (ui.Div("__th_h")
            .Position(EgoPosition.Absolute)
            .Inset((22f - thumbSz) * 0.5f, highX)
            .Size(thumbSz, thumbSz)
            .Radius(thumbSz * 0.5f)
            .Bg(EgoColor.White)
            .Border(2f, accent))
        { }

        return changed;
    }
}
