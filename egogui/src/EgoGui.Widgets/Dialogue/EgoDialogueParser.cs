using System.Globalization;
using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Pure C# Dialogue Manager Inline Tag &amp; VN Rich-Text Parser (NativeAOT-safe, zero Godot dependency).
/// Directly unifies Godot Dialogue Manager's <c>DMResolvedLineData</c> + <c>DMResolvedTagData</c> with EgoGui rich spans:
/// <list type="bullet">
///   <item><b>Metadata Tags</b>: <c>[#voice=res://... #mood=smile, #pos=center, #shake]</c>;</item>
///   <item><b>Inline Random &amp; Interpolation</b>: <c>[[hi|hello|hey]]</c>, <c>{{player_name}}</c>, <c>[if cond]body[/if]</c>;</item>
///   <item><b>Typewriter Directives</b>: <c>[wait=0.5]</c>, <c>[speed=0.4]</c>.. <c>[/speed]</c>, <c>[next=auto|1.5]</c>,
///     <c>[do expr]</c>, <c>[do! expr]</c>, <c>[set k=v]</c>, <c>[$&gt; expr]</c>, <c>[$&gt;&gt; expr]</c>;</item>
///   <item><b>VN Visual BBCode</b>: <c>[b]</c>, <c>[color=gold|#RRGGBB]</c>, <c>[bg=#RRGGBB]</c>, <c>[mark]</c>,
///     <c>[size=18]</c>, <c>[shake]</c>, <c>[wave]</c>, <c>[ruby=振假名]汉字[/ruby]</c>, plus escaped <c>\[</c> / <c>\]</c>.</item>
/// </list>
/// Every speed change and inline mutation is indexed strictly in <b>visible character coordinates</b> matching
/// <see cref="EgoDialogueLine.PlainText"/> so typewriter stepping never corrupts markup tags!
/// </summary>
public static class EgoDialogueParser
{
    public readonly record struct ParseResult(
        string PlainText,
        IReadOnlyList<EgoDialogueRichSpan> Spans,
        IReadOnlyDictionary<int, float> Speeds,
        IReadOnlyList<EgoDialogueInlineMutation> InlineMutations,
        IReadOnlyList<string> Tags,
        string AutoNextTime);

    private readonly record struct StyleFrame(
        bool Bold,
        EgoColor? Color,
        EgoColor? BgColor,
        float FontSize,
        string? Ruby,
        EgoDialogueTextEffect Effect);

    public static EgoDialogueLine ParseLine(
        string rawText,
        string id = "",
        string nextId = "",
        string character = "",
        string characterTitle = "",
        string accentHex = "#38E1FF",
        string timestamp = "",
        string thoughtText = "",
        string staticId = "",
        IReadOnlyList<EgoDialogueResponse>? responses = null,
        IReadOnlyList<string>? extraTags = null,
        Func<string, string?>? variableResolver = null,
        Func<string, bool>? conditionEvaluator = null,
        Random? rng = null)
    {
        ParseResult parsed = ParseInline(rawText, variableResolver, conditionEvaluator, rng);

        List<string> mergedTags;
        if (extraTags is { Count: > 0 })
        {
            mergedTags = new List<string>(parsed.Tags.Count + extraTags.Count);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in parsed.Tags)
                if (seen.Add(t)) mergedTags.Add(t);
            foreach (string t in extraTags)
                if (!string.IsNullOrWhiteSpace(t) && seen.Add(t.Trim())) mergedTags.Add(t.Trim());
        }
        else
        {
            mergedTags = parsed.Tags as List<string> ?? [.. parsed.Tags];
        }

        return new EgoDialogueLine
        {
            Id = id,
            Type = EgoDialogueLineType.Dialogue,
            NextId = nextId,
            Character = character,
            CharacterTitle = characterTitle,
            RawText = rawText ?? "",
            PlainText = parsed.PlainText,
            Spans = parsed.Spans,
            ThoughtText = thoughtText,
            Timestamp = timestamp,
            StaticId = string.IsNullOrEmpty(staticId) ? (string.IsNullOrEmpty(id) ? parsed.PlainText : id) : staticId,
            AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex,
            Speeds = parsed.Speeds,
            InlineMutations = parsed.InlineMutations,
            Responses = responses ?? [],
            Time = parsed.AutoNextTime,
            Tags = mergedTags,
        };
    }

    public static ParseResult ParseInline(
        string? rawInput,
        Func<string, string?>? variableResolver = null,
        Func<string, bool>? conditionEvaluator = null,
        Random? rng = null)
    {
        if (string.IsNullOrEmpty(rawInput))
            return new ParseResult("", [], new Dictionary<int, float>(), [], [], "");

        string working = rawInput;

        // 1. Resolve {{var}} variable interpolations
        if (variableResolver is not null && working.Contains("{{", StringComparison.Ordinal))
            working = ResolveInterpolations(working, variableResolver);

        // 2. Resolve [[optionA|optionB|optionC]] inline random picks
        if (working.Contains("[[", StringComparison.Ordinal))
            working = ResolveInlineRandoms(working, rng ?? Random.Shared);

        // 3. Resolve [if cond]body[/if] inline conditionals
        if (conditionEvaluator is not null && working.Contains("[if ", StringComparison.OrdinalIgnoreCase))
            working = ResolveInlineConditionals(working, conditionEvaluator);

        // 4. Single-pass extraction of [#tags], Dialogue Manager directives, visual BBCode spans & escaped brackets!
        var plainSb = new StringBuilder(working.Length);
        var spanSb = new StringBuilder();
        var spans = new List<EgoDialogueRichSpan>();
        var speeds = new Dictionary<int, float>();
        var mutations = new List<EgoDialogueInlineMutation>();
        var tags = new List<string>();
        var tagSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string autoNext = "";

        var styleStack = new Stack<StyleFrame>();
        styleStack.Push(new StyleFrame(false, null, null, 0f, null, EgoDialogueTextEffect.None));
        int currentSpanStart = 0;

        void FlushSpan()
        {
            if (spanSb.Length == 0)
                return;
            StyleFrame cur = styleStack.Peek();
            spans.Add(new EgoDialogueRichSpan(
                spanSb.ToString(),
                currentSpanStart,
                cur.Bold,
                cur.Color,
                cur.BgColor,
                cur.FontSize,
                cur.Ruby,
                cur.Effect));
            spanSb.Clear();
            currentSpanStart = plainSb.Length;
        }

        int i = 0;
        int len = working.Length;
        while (i < len)
        {
            char ch = working[i];

            // Escaped brackets \[ or \]
            if (ch == '\\' && i + 1 < len && (working[i + 1] == '[' || working[i + 1] == ']'))
            {
                plainSb.Append(working[i + 1]);
                spanSb.Append(working[i + 1]);
                i += 2;
                continue;
            }

            if (ch == '[')
            {
                int close = FindMatchingCloseBracket(working, i);
                if (close > i + 1)
                {
                    string inner = working[(i + 1)..close].Trim();

                    // A. Metadata [#tag1, #key=val]
                    if (inner.StartsWith('#'))
                    {
                        ExtractTagsInto(inner, tags, tagSet);
                        i = close + 1;
                        continue;
                    }

                    // B. Dialogue Manager inline directives ([wait=...], [speed=...], [/speed], [next=...], [do ...], [do! ...], [set ...], [$> ...], [$>> ...])
                    if (TryConsumeDialogueDirective(inner, plainSb.Length, speeds, mutations, ref autoNext))
                    {
                        i = close + 1;
                        continue;
                    }

                    // C. Visual VN / Galgame BBCode tags ([b], [color=...], [bg=...], [mark], [size=...], [shake], [wave], [ruby=...])
                    if (TryApplyVisualTag(inner, styleStack, FlushSpan))
                    {
                        i = close + 1;
                        continue;
                    }
                }
            }

            plainSb.Append(ch);
            spanSb.Append(ch);
            i++;
        }

        FlushSpan();

        // Trim trailing whitespace left behind when trailing [#tags] were stripped (only if tags existed)
        string plain = plainSb.ToString();
        if (tags.Count > 0 && plain.Length > 0 && char.IsWhiteSpace(plain[^1]))
        {
            plain = plain.TrimEnd();
            if (spans.Count > 0)
            {
                var last = spans[^1];
                int allowedLen = Math.Max(0, plain.Length - last.VisibleStart);
                if (allowedLen < last.Text.Length)
                {
                    if (allowedLen == 0) spans.RemoveAt(spans.Count - 1);
                    else spans[^1] = last with { Text = last.Text[..allowedLen] };
                }
            }
        }

        return new ParseResult(plain, spans, speeds, mutations, tags, autoNext);
    }

    private static int FindMatchingCloseBracket(string s, int openIdx)
    {
        int depth = 0;
        for (int i = openIdx; i < s.Length; i++)
        {
            if (s[i] == '[') depth++;
            else if (s[i] == ']')
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    private static void ExtractTagsInto(string inner, List<string> target, HashSet<string> seen)
    {
        string[] parts = inner.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string part in parts)
        {
            string cleaned = part.Trim().TrimStart('#').Trim();
            if (cleaned.Length > 0 && seen.Add(cleaned))
                target.Add(cleaned);
        }
    }

    private static bool TryConsumeDialogueDirective(
        string inner,
        int visibleIndex,
        Dictionary<int, float> speeds,
        List<EgoDialogueInlineMutation> mutations,
        ref string autoNext)
    {
        // Strip optional self-closing trailing '/'
        string normalized = inner.EndsWith('/') ? inner[..^1].TrimEnd() : inner;
        if (normalized.Length == 0)
            return false;

        // Closing [/speed]
        if (string.Equals(normalized, "/speed", StringComparison.OrdinalIgnoreCase))
        {
            speeds[visibleIndex] = 1.0f;
            return true;
        }

        // [wait=0.5] or [wait=1]
        if (normalized.StartsWith("wait", StringComparison.OrdinalIgnoreCase) &&
            (normalized.Length == 4 || normalized[4] == '=' || normalized[4] == ' '))
        {
            string arg = normalized.Length > 4 ? normalized[5..].Trim() : "0.5";
            if (!float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float sec))
                sec = 0.5f;
            mutations.Add(new EgoDialogueInlineMutation(visibleIndex, "wait", arg, Math.Clamp(sec, 0f, 30f), IsBlocking: true));
            return true;
        }

        // [speed=0.4]
        if (normalized.StartsWith("speed=", StringComparison.OrdinalIgnoreCase))
        {
            string arg = normalized[6..].Trim();
            if (float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float spd) && spd > 0.05f)
            {
                speeds[visibleIndex] = Math.Clamp(spd, 0.05f, 20f);
                return true;
            }
            return false;
        }

        // [next=auto] or [next=1.2] or [next]
        if (string.Equals(normalized, "next", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("next=", StringComparison.OrdinalIgnoreCase))
        {
            autoNext = normalized.Length > 5 ? normalized[5..].Trim() : "0";
            return true;
        }

        // Inline mutations: [do ...], [do! ...], [set ...], [$> ...], [$>> ...]
        if (TrySplitMutationPrefix(normalized, out string kind, out string expr, out bool blocking))
        {
            mutations.Add(new EgoDialogueInlineMutation(visibleIndex, kind, expr, 0f, blocking));
            return true;
        }

        return false;
    }

    private static bool TrySplitMutationPrefix(string text, out string kind, out string expr, out bool blocking)
    {
        if (text.StartsWith("do! ", StringComparison.OrdinalIgnoreCase))
        {
            kind = "do!"; expr = text[4..].Trim(); blocking = false; return true;
        }
        if (text.StartsWith("do ", StringComparison.OrdinalIgnoreCase))
        {
            kind = "do"; expr = text[3..].Trim(); blocking = true; return true;
        }
        if (text.StartsWith("set ", StringComparison.OrdinalIgnoreCase))
        {
            kind = "set"; expr = text[4..].Trim(); blocking = true; return true;
        }
        if (text.StartsWith("$>> ", StringComparison.Ordinal))
        {
            kind = "$>>"; expr = text[4..].Trim(); blocking = false; return true;
        }
        if (text.StartsWith("$> ", StringComparison.Ordinal))
        {
            kind = "$>"; expr = text[3..].Trim(); blocking = true; return true;
        }
        kind = ""; expr = ""; blocking = true; return false;
    }

    private static bool TryApplyVisualTag(string inner, Stack<StyleFrame> stack, Action flush)
    {
        if (inner.Length == 0)
            return false;

        if (inner[0] == '/')
        {
            string closeName = inner[1..].Trim().ToLowerInvariant();
            if (closeName is "b" or "color" or "bg" or "mark" or "size" or "shake" or "wave" or "ruby")
            {
                flush();
                if (stack.Count > 1) stack.Pop();
                return true;
            }
            return false;
        }

        int eqIdx = inner.IndexOf('=');
        string name = (eqIdx >= 0 ? inner[..eqIdx] : inner).Trim().ToLowerInvariant();
        string arg = eqIdx >= 0 ? inner[(eqIdx + 1)..].Trim().Trim('"', '\'') : "";
        StyleFrame cur = stack.Peek();

        switch (name)
        {
            case "b":
                flush();
                stack.Push(cur with { Bold = true });
                return true;
            case "color":
                if (EgoRichTextParser.TryResolveNamedOrHexColor(arg, out EgoColor fg))
                {
                    flush();
                    stack.Push(cur with { Color = fg });
                    return true;
                }
                return false;
            case "bg":
                if (EgoRichTextParser.TryResolveNamedOrHexColor(arg, out EgoColor bg))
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
                if (float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float sz) && sz is >= 9f and <= 36f)
                {
                    flush();
                    stack.Push(cur with { FontSize = sz });
                    return true;
                }
                return false;
            case "shake":
                flush();
                stack.Push(cur with { Effect = EgoDialogueTextEffect.Shake });
                return true;
            case "wave":
                flush();
                stack.Push(cur with { Effect = EgoDialogueTextEffect.Wave });
                return true;
            case "ruby":
                flush();
                stack.Push(cur with { Ruby = string.IsNullOrWhiteSpace(arg) ? null : arg });
                return true;
            default:
                return false;
        }
    }

    private static string ResolveInterpolations(string input, Func<string, string?> resolver)
    {
        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            if (i + 1 < input.Length && input[i] == '{' && input[i + 1] == '{')
            {
                int end = input.IndexOf("}}", i + 2, StringComparison.Ordinal);
                if (end > i + 2)
                {
                    string key = input[(i + 2)..end].Trim();
                    string? val = resolver(key);
                    sb.Append(val ?? $"{{{{{key}}}}}");
                    i = end + 2;
                    continue;
                }
            }
            sb.Append(input[i++]);
        }
        return sb.ToString();
    }

    private static string ResolveInlineRandoms(string input, Random rng)
    {
        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            if (i + 1 < input.Length && input[i] == '[' && input[i + 1] == '[')
            {
                int end = input.IndexOf("]]", i + 2, StringComparison.Ordinal);
                if (end > i + 2)
                {
                    string body = input[(i + 2)..end];
                    string[] options = body.Split('|');
                    if (options.Length > 0)
                        sb.Append(options[rng.Next(options.Length)]);
                    i = end + 2;
                    continue;
                }
            }
            sb.Append(input[i++]);
        }
        return sb.ToString();
    }

    private static string ResolveInlineConditionals(string input, Func<string, bool> eval)
    {
        string cur = input;
        for (int guard = 0; guard < 32; guard++)
        {
            int start = cur.IndexOf("[if ", StringComparison.OrdinalIgnoreCase);
            if (start < 0) break;
            int headerEnd = cur.IndexOf(']', start + 4);
            if (headerEnd < 0) break;
            int close = cur.IndexOf("[/if]", headerEnd + 1, StringComparison.OrdinalIgnoreCase);
            if (close < 0) break;

            string cond = cur[(start + 4)..headerEnd].Trim();
            string body = cur[(headerEnd + 1)..close];
            string replacement;
            int elseIdx = body.IndexOf("[else]", StringComparison.OrdinalIgnoreCase);
            if (elseIdx >= 0)
            {
                string truePart = body[..elseIdx];
                string falsePart = body[(elseIdx + 6)..];
                replacement = eval(cond) ? truePart : falsePart;
            }
            else
            {
                replacement = eval(cond) ? body : "";
            }
            cur = cur[..start] + replacement + cur[(close + 5)..];
        }
        return cur;
    }
}
