using System.Globalization;
using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

public enum EgoRichBlockKind : byte
{
    Paragraph = 0,
    Heading1 = 1,
    Heading2 = 2,
    Quote = 3,
    Divider = 4,
}

public readonly record struct EgoRichSpan(
    string Text,
    bool Bold = false,
    EgoColor? Color = null,
    EgoColor? BgColor = null,
    float FontSizeOverride = 0f,
    bool IsCode = false,
    bool IsTag = false,
    string? LinkTarget = null);

public sealed record EgoRichBlock(EgoRichBlockKind Kind, IReadOnlyList<EgoRichSpan> Spans);

/// <summary>
/// Lightweight BBCode + Markdown-lite Rich Text Parser for EgoGui:
/// supports <c>[b]</c>, <c>**bold**</c>, <c>[color=#RRGGBB|gold|cyan|lime|mint|violet|danger]</c>,
/// <c>[bg=#RRGGBB]</c>, <c>[mark]</c>, <c>[size=16]</c>, <c>[code]</c>, <c>`code`</c>,
/// <c>[tag=accent]chip[/tag]</c>, <c>[link=target]label[/link]</c>, <c># Heading</c>, <c>&gt; Quote</c>, and <c>[hr]</c>/<c>---</c>.
/// </summary>
public static class EgoRichTextParser
{
    private readonly record struct StyleFrame(
        bool Bold,
        EgoColor? Color,
        EgoColor? BgColor,
        float FontSize,
        bool IsCode,
        bool IsTag,
        string? LinkTarget);

    public static List<EgoRichBlock> Parse(string? markup)
    {
        var blocks = new List<EgoRichBlock>();
        if (string.IsNullOrEmpty(markup))
            return blocks;

        var lines = markup.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                blocks.Add(new EgoRichBlock(EgoRichBlockKind.Paragraph, []));
                continue;
            }

            if (trimmed is "---" or "***" || string.Equals(trimmed, "[hr]", StringComparison.OrdinalIgnoreCase))
            {
                blocks.Add(new EgoRichBlock(EgoRichBlockKind.Divider, []));
                continue;
            }

            var kind = EgoRichBlockKind.Paragraph;
            var content = raw;
            if (trimmed.StartsWith("## ", StringComparison.Ordinal))
            {
                kind = EgoRichBlockKind.Heading2;
                content = trimmed[3..];
            }
            else if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                kind = EgoRichBlockKind.Heading1;
                content = trimmed[2..];
            }
            else if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                kind = EgoRichBlockKind.Quote;
                content = trimmed[2..];
            }
            else if (trimmed.StartsWith("[h1]", StringComparison.OrdinalIgnoreCase) &&
                     trimmed.EndsWith("[/h1]", StringComparison.OrdinalIgnoreCase))
            {
                kind = EgoRichBlockKind.Heading1;
                content = trimmed[4..^5];
            }
            else if (trimmed.StartsWith("[h2]", StringComparison.OrdinalIgnoreCase) &&
                     trimmed.EndsWith("[/h2]", StringComparison.OrdinalIgnoreCase))
            {
                kind = EgoRichBlockKind.Heading2;
                content = trimmed[4..^5];
            }
            else if (trimmed.StartsWith("[quote]", StringComparison.OrdinalIgnoreCase) &&
                     trimmed.EndsWith("[/quote]", StringComparison.OrdinalIgnoreCase))
            {
                kind = EgoRichBlockKind.Quote;
                content = trimmed[7..^8];
            }

            var spans = ParseInline(content);
            blocks.Add(new EgoRichBlock(kind, spans));
        }

        return blocks;
    }

    private static List<EgoRichSpan> ParseInline(string line)
    {
        var spans = new List<EgoRichSpan>();
        var stack = new Stack<StyleFrame>();
        stack.Push(new StyleFrame(false, null, null, 0f, false, false, null));

        var sb = new StringBuilder();
        var i = 0;

        void Flush()
        {
            if (sb.Length == 0) return;
            var cur = stack.Peek();
            spans.Add(new EgoRichSpan(
                sb.ToString(),
                cur.Bold,
                cur.Color,
                cur.BgColor,
                cur.FontSize,
                cur.IsCode,
                cur.IsTag,
                cur.LinkTarget));
            sb.Clear();
        }

        while (i < line.Length)
        {
            // Markdown **bold**
            if (i + 1 < line.Length && line[i] == '*' && line[i + 1] == '*')
            {
                Flush();
                var cur = stack.Peek();
                if (cur.Bold && stack.Count > 1)
                    stack.Pop();
                else
                    stack.Push(cur with { Bold = true });
                i += 2;
                continue;
            }

            // Markdown `code`
            if (line[i] == '`')
            {
                var end = line.IndexOf('`', i + 1);
                if (end > i + 1)
                {
                    Flush();
                    var cur = stack.Peek();
                    spans.Add(new EgoRichSpan(line[(i + 1)..end], cur.Bold, cur.Color, cur.BgColor, cur.FontSize, IsCode: true));
                    i = end + 1;
                    continue;
                }
            }

            // BBCode [tag...] / [/tag]
            if (line[i] == '[')
            {
                var close = line.IndexOf(']', i + 1);
                if (close > i + 1)
                {
                    var inner = line[(i + 1)..close].Trim();
                    if (TryApplyBbTag(inner, stack, Flush))
                    {
                        i = close + 1;
                        continue;
                    }
                }
            }

            sb.Append(line[i]);
            i++;
        }

        Flush();
        return spans;
    }

    private static bool TryApplyBbTag(string tagText, Stack<StyleFrame> stack, Action flush)
    {
        if (tagText.Length == 0)
            return false;

        if (tagText[0] == '/')
        {
            var closeName = tagText[1..].Trim().ToLowerInvariant();
            if (closeName is "b" or "color" or "bg" or "mark" or "size" or "code" or "tag" or "link")
            {
                flush();
                if (stack.Count > 1)
                    stack.Pop();
                return true;
            }
            return false;
        }

        var eqIdx = tagText.IndexOf('=');
        var name = (eqIdx >= 0 ? tagText[..eqIdx] : tagText).Trim().ToLowerInvariant();
        var arg = eqIdx >= 0 ? tagText[(eqIdx + 1)..].Trim().Trim('"', '\'') : string.Empty;
        var cur = stack.Peek();

        switch (name)
        {
            case "b":
                flush();
                stack.Push(cur with { Bold = true });
                return true;
            case "color":
                if (TryResolveNamedOrHexColor(arg, out var fg))
                {
                    flush();
                    stack.Push(cur with { Color = fg });
                    return true;
                }
                return false;
            case "bg":
                if (TryResolveNamedOrHexColor(arg, out var bg))
                {
                    flush();
                    stack.Push(cur with { BgColor = bg });
                    return true;
                }
                return false;
            case "mark":
                flush();
                stack.Push(cur with
                {
                    BgColor = EgoColor.FromRgba(245, 196, 65, 76),
                    Color = cur.Color ?? EgoColor.FromHex("#FDE68A"),
                });
                return true;
            case "size":
                if (float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out var sz) && sz is >= 9f and <= 36f)
                {
                    flush();
                    stack.Push(cur with { FontSize = sz });
                    return true;
                }
                return false;
            case "code":
                flush();
                stack.Push(cur with { IsCode = true });
                return true;
            case "tag":
                flush();
                var tagCol = TryResolveNamedOrHexColor(arg, out var tc) ? tc : EgoColor.FromHex("#38BDF8");
                stack.Push(cur with { IsTag = true, Color = tagCol, Bold = true });
                return true;
            case "link":
                flush();
                stack.Push(cur with
                {
                    LinkTarget = string.IsNullOrEmpty(arg) ? "#" : arg,
                    Color = EgoColor.FromHex("#38BDF8"),
                    Bold = true,
                });
                return true;
            default:
                return false;
        }
    }

    public static bool TryResolveNamedOrHexColor(string? value, out EgoColor color)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            color = default;
            return false;
        }
        var key = value.Trim().ToLowerInvariant();
        switch (key)
        {
            case "gold" or "yellow" or "amber": color = EgoColor.FromHex("#F4C95D"); return true;
            case "cyan" or "sky" or "blue": color = EgoColor.FromHex("#5CE1FF"); return true;
            case "lime" or "green": color = EgoColor.FromHex("#C6F624"); return true;
            case "mint" or "emerald": color = EgoColor.FromHex("#5CE8B6"); return true;
            case "violet" or "purple": color = EgoColor.FromHex("#C77DFF"); return true;
            case "pink" or "rose": color = EgoColor.FromHex("#FF85B3"); return true;
            case "danger" or "red": color = EgoColor.FromHex("#F87171"); return true;
            case "muted" or "gray": color = EgoColor.FromHex("#94A3B8"); return true;
            case "white": color = EgoColor.White; return true;
            default:
                return EgoColorWidgets.TryParseHex(value, out color);
        }
    }
}

/// <summary>
/// Rich Text Renderer &amp; Formatting Toolbar widget for <see cref="EgoUi"/>.
/// Automatically performs flow-wrapped inline span layout (supporting CJK &amp; Latin),
/// inline colored tags, highlights, code badges, headings, quote callouts, and interactive links.
/// </summary>
public static class EgoRichText
{
    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        string? markup,
        float maxWidth,
        out string? clickedLink,
        float baseFontSize = 13f,
        EgoColor? defaultColor = null)
    {
        clickedLink = null;
        var t = ui.Theme;
        var fg = defaultColor ?? t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));
        var accent = t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var codeBg = t.GetColor("--surface-tertiary", EgoColor.FromRgba(30, 44, 68, 220));
        var safeW = MathF.Max(80f, maxWidth);

        var blocks = EgoRichTextParser.Parse(markup);
        using (ui.Column(id).Width(safeW).Gap(5f))
        {
            if (blocks.Count == 0)
            {
                ui.Label("__rt_empty", "（空白富文本内容）").FontSize(baseFontSize - 0.5f).Color(muted);
                return;
            }

            for (var bIdx = 0; bIdx < blocks.Count; bIdx++)
            {
                var block = blocks[bIdx];
                using (ui.Key(bIdx))
                {
                    if (block.Kind == EgoRichBlockKind.Divider)
                    {
                        using (ui.Div("__hr").Width(safeW).Height(1.2f).Bg(border)) { }
                        continue;
                    }

                    if (block.Spans.Count == 0)
                    {
                        using (ui.Div("__sp").Height(baseFontSize * 0.55f)) { }
                        continue;
                    }

                    var blockFontSize = block.Kind switch
                    {
                        EgoRichBlockKind.Heading1 => baseFontSize + 5f,
                        EgoRichBlockKind.Heading2 => baseFontSize + 2.5f,
                        _ => baseFontSize,
                    };
                    var blockBold = block.Kind is EgoRichBlockKind.Heading1 or EgoRichBlockKind.Heading2;

                    if (block.Kind == EgoRichBlockKind.Quote)
                    {
                        using (ui.Row("__q").Width(safeW).Pad(6f, 10f).Gap(8f)
                            .Bg(accent.WithAlpha(0.10f)).Border(1f, accent.WithAlpha(0.35f)).Radius(5f))
                        {
                            using (ui.Div("__qbar").Width(3f).MinHeight(18f).Bg(accent).Radius(2f)) { }
                            RenderInlineFlow(ui, "__qflow", block.Spans, safeW - 34f, blockFontSize, false, fg, codeBg, ref clickedLink);
                        }
                    }
                    else
                    {
                        RenderInlineFlow(ui, "__flow", block.Spans, safeW, blockFontSize, blockBold, fg, codeBg, ref clickedLink);
                    }
                }
            }
        }
    }

    private static void RenderInlineFlow(
        EgoUi ui,
        ReadOnlySpan<char> id,
        IReadOnlyList<EgoRichSpan> spans,
        float maxWidth,
        float defaultFontSize,
        bool defaultBold,
        EgoColor defaultFg,
        EgoColor codeBg,
        ref string? clickedLink)
    {
        using (ui.Row(id).Width(maxWidth).Wrap().Gap(2f).Align(EgoAlign.Center))
        {
            var tokenOrdinal = 0;
            for (var sIdx = 0; sIdx < spans.Count; sIdx++)
            {
                var sp = spans[sIdx];
                var fontSize = sp.FontSizeOverride > 0f ? sp.FontSizeOverride : defaultFontSize;
                var bold = defaultBold || sp.Bold;
                var color = sp.Color ?? defaultFg;

                if (sp.IsTag)
                {
                    using (ui.Key(tokenOrdinal++))
                    using (ui.Row("__tag").Height(fontSize + 8f).Pad(0f, 7f).Align(EgoAlign.Center)
                        .Bg(color.WithAlpha(0.18f)).Border(1f, color.WithAlpha(0.75f)).Radius(999f))
                    {
                        ui.Label("__tt", sp.Text).FontSize(MathF.Max(10.5f, fontSize - 1f)).Bold().Color(color).NoWrap();
                    }
                    continue;
                }

                if (sp.IsCode)
                {
                    using (ui.Key(tokenOrdinal++))
                    using (ui.Row("__code").Height(fontSize + 7f).Pad(0f, 6f).Align(EgoAlign.Center)
                        .Bg(codeBg).Border(1f, color.WithAlpha(0.32f)).Radius(4f))
                    {
                        ui.Label("__ct", sp.Text).FontSize(MathF.Max(11f, fontSize - 0.5f)).Color(EgoColor.FromHex("#7DD3FC")).NoWrap();
                    }
                    continue;
                }

                // Split long runs into wrappable CJK/word fragments so Row.Wrap() wraps cleanly at maxWidth
                var fragments = SplitWrappableFragments(sp.Text, maxCharsPerRun: 14);
                for (var fIdx = 0; fIdx < fragments.Count; fIdx++)
                {
                    var frag = fragments[fIdx];
                    using (ui.Key(tokenOrdinal++))
                    {
                        if (sp.LinkTarget is not null)
                        {
                            using var linkBox = ui.Row("__lnk").Pad(1f, 3f).Radius(3f)
                                .HoverBg(color.WithAlpha(0.16f)).Interactive();
                            ui.Label("__lt", frag).FontSize(fontSize).Bold(bold).Color(color).NoWrap();
                            if (linkBox.Clicked())
                                clickedLink = sp.LinkTarget;
                        }
                        else if (sp.BgColor is { } bgCol)
                        {
                            using (ui.Row("__bg").Pad(1f, 4f).Bg(bgCol).Radius(3f))
                            {
                                ui.Label("__bt", frag).FontSize(fontSize).Bold(bold).Color(color).NoWrap();
                            }
                        }
                        else
                        {
                            ui.Label("__tx", frag).FontSize(fontSize).Bold(bold).Color(color).NoWrap();
                        }
                    }
                }
            }
        }
    }

    private static List<string> SplitWrappableFragments(string text, int maxCharsPerRun)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
            return result;

        var start = 0;
        var len = text.Length;
        while (start < len)
        {
            var end = Math.Min(len, start + maxCharsPerRun);
            if (end < len)
            {
                // Prefer breaking after space or CJK punctuation/character
                var split = -1;
                for (var p = end; p > start + 2; p--)
                {
                    var ch = text[p - 1];
                    if (ch == ' ' || ch >= 0x2E80 || ch is '，' or '。' or '、' or '；' or ',' or '.' or '!')
                    {
                        split = p;
                        break;
                    }
                }
                if (split > start)
                    end = split;
            }
            result.Add(text[start..end]);
            start = end;
        }

        return result;
    }

    /// <summary>
    /// Modern Rich Text formatting toolbar inserting BBCode/Markdown tags with a live preview toggle.
    /// Returns <c>true</c> if <paramref name="markup"/> was modified.
    /// </summary>
    public static bool RenderToolbar(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref string markup,
        ref bool showLivePreview,
        float width,
        EgoColor accentColor)
    {
        var changed = false;
        var t = ui.Theme;
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var btnBg = t.GetColor("--surface-tertiary", EgoColor.FromHex("#1A2438"));
        var fg = t.GetColor("--foreground", EgoColor.White);
        var hexStr = EgoColorWidgets.ToHexString(accentColor);

        using (ui.Row(id).Width(width).Wrap().Gap(5f).Align(EgoAlign.Center))
        {
            if (ToolChip(ui, "__b", "B 加粗", btnBg, border, fg)) { markup += "**加粗重点**"; changed = true; }
            if (ToolChip(ui, "__col", "🎨 主题色", btnBg, accentColor, accentColor)) { markup += $"[color={hexStr}]高亮台词[/color]"; changed = true; }
            if (ToolChip(ui, "__gold", "★ 金色", btnBg, EgoColor.FromHex("#F4C95D"), EgoColor.FromHex("#F4C95D"))) { markup += "[color=gold]关键设定[/color]"; changed = true; }
            if (ToolChip(ui, "__tag", "🏷 标签", btnBg, EgoColor.FromHex("#5CE1FF"), EgoColor.FromHex("#5CE1FF"))) { markup += "[tag=cyan]标签[/tag]"; changed = true; }
            if (ToolChip(ui, "__mk", "🖍 荧光", btnBg, EgoColor.FromHex("#FDE68A"), EgoColor.FromHex("#FDE68A"))) { markup += "[mark]注目[/mark]"; changed = true; }
            if (ToolChip(ui, "__cd", "</> 代码", btnBg, border, EgoColor.FromHex("#7DD3FC"))) { markup += "`code`"; changed = true; }
            if (ToolChip(ui, "__q", "❝ 引用", btnBg, border, fg)) { markup += "\n> 角色名言或背景引用"; changed = true; }

            using (ui.Div("__sp").Grow(1f)) { }

            if (ToolChip(
                ui, "__prev",
                showLivePreview ? "👁 预览:开" : "👁 预览:关",
                showLivePreview ? accentColor.WithAlpha(0.22f) : btnBg,
                showLivePreview ? accentColor : border,
                showLivePreview ? accentColor : fg))
            {
                showLivePreview = !showLivePreview;
                ui.RequestDirty();
            }
        }

        if (changed)
            ui.RequestDirty();
        return changed;
    }

    private static bool ToolChip(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> label, EgoColor bg, EgoColor border, EgoColor fg)
    {
        using var chip = ui.Row(id).Height(25f).Pad(0f, 8f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
            .Bg(bg).Border(1f, border).Radius(4f).Interactive();
        ui.Label("__l", label).FontSize(11.2f).Bold().Color(fg).NoWrap();
        return chip.Clicked();
    }
}
