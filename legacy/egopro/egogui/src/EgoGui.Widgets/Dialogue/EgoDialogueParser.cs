using System.Globalization;
using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Pure C# EraScript (<c>.erk</c> / <c>.ers</c>) Inline Pacing, Stage FX &amp; VN Rich-Text Parser
/// (NativeAOT-safe, zero Godot dependency, zero third-party libraries).
/// Directly parses EraScript's built-in Kojo pacing tags alongside Dialogue Manager-inspired inline directives and VN rich spans:
/// <list type="bullet">
///   <item><b>EraScript Built-In Pacing &amp; Stage Tags</b>: <c>[-]</c> (short pause), <c>[&gt;]</c> (beat pause),
///     <c>[wait]</c> / <c>[wait=0.5]</c>, <c>[br]</c> (line break), <c>[clear]</c> (NVL clear),
///     standalone <c>[shake]</c> (stage shake), <c>[flash]</c> (screen flash);</item>
///   <item><b>Metadata &amp; Static Localization Tags</b>: <c>[#voice=res://... #mood=smile, #pos=center, #shake]</c>, <c>[ID:kojo_key]</c>;</item>
///   <item><b>EraScript Interpolation, Inline Random &amp; Nested Conditionals</b>: <c>${expr}</c> / <c>{{expr}}</c>,
///     <c>[[hi|hello|hey]]</c>, nested <c>[if cond]body[else]alt[/if]</c>;</item>
///   <item><b>Typewriter Directives</b>: <c>[speed=0.4]</c>..<c>[/speed]</c>, <c>[next=auto|1.5]</c>,
///     <c>[do expr]</c>, <c>[do! expr]</c>, <c>[set k=v]</c>;</item>
///   <item><b>VN Visual BBCode</b>: <c>[b]</c>, <c>[color=gold|#RRGGBB]</c>, <c>[bg=#RRGGBB]</c>, <c>[mark]</c>,
///     <c>[size=18]</c>, paired <c>[shake]...[/shake]</c>, <c>[wave]...[/wave]</c>, <c>[ruby=振假名]汉字[/ruby]</c>,
///     <c>[img]...[/img]</c>, <c>[icon=...]</c>, plus escaped <c>\[</c> / <c>\]</c>.</item>
/// </list>
/// Every speed change and inline pause/cue is indexed strictly in <b>visible character coordinates</b> matching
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
        string AutoNextTime,
        string ExtractedStaticId = "");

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
        Random? rng = null,
        string speakerKey = "",
        IReadOnlyList<EgoDialogueLine>? concurrentLines = null)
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

        string resolvedStaticId = !string.IsNullOrEmpty(staticId)
            ? staticId
            : (!string.IsNullOrEmpty(parsed.ExtractedStaticId)
                ? parsed.ExtractedStaticId
                : (string.IsNullOrEmpty(id) ? parsed.PlainText : id));

        return new EgoDialogueLine
        {
            Id = id,
            Type = EgoDialogueLineType.Dialogue,
            NextId = nextId,
            SpeakerKey = speakerKey ?? "",
            Character = character,
            CharacterTitle = characterTitle,
            RawText = rawText ?? "",
            PlainText = parsed.PlainText,
            Spans = parsed.Spans,
            ThoughtText = thoughtText,
            Timestamp = timestamp,
            StaticId = resolvedStaticId,
            AccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex,
            Speeds = parsed.Speeds,
            InlineMutations = parsed.InlineMutations,
            Responses = responses ?? [],
            ConcurrentLines = concurrentLines ?? [],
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

        // 1. Resolve EraScript ${expr} or {{expr}} variable interpolations when an inline resolver is supplied
        if (variableResolver is not null &&
            (working.Contains("${", StringComparison.Ordinal) || working.Contains("{{", StringComparison.Ordinal)))
        {
            working = ResolveInterpolations(working, variableResolver);
        }

        // 2. Resolve [[optionA|optionB|optionC]] inline random picks
        if (working.Contains("[[", StringComparison.Ordinal))
            working = ResolveInlineRandoms(working, rng ?? Random.Shared);

        // 3. Resolve nested [if cond]body[else]alt[/if] inline conditionals (innermost-outward)
        if (conditionEvaluator is not null && working.Contains("[if ", StringComparison.OrdinalIgnoreCase))
            working = ResolveInlineConditionals(working, conditionEvaluator);

        // 4. Single-pass extraction of [ID:...], [#tags], typewriter directives, visual BBCode spans & escaped brackets!
        var plainSb = new StringBuilder(working.Length);
        var spanSb = new StringBuilder();
        var spans = new List<EgoDialogueRichSpan>();
        var speeds = new Dictionary<int, float>();
        var mutations = new List<EgoDialogueInlineMutation>();
        var tags = new List<string>();
        var tagSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string autoNext = "";
        string extractedStaticId = "";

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

            // Escaped brackets \[ or \] or \:
            if (ch == '\\' && i + 1 < len && (working[i + 1] == '[' || working[i + 1] == ']' || working[i + 1] == ':'))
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

                    // A0. Static localization key [ID:xxx]
                    if (inner.StartsWith("ID:", StringComparison.OrdinalIgnoreCase))
                    {
                        extractedStaticId = inner[3..].Trim();
                        i = close + 1;
                        continue;
                    }

                    // A. Metadata [#tag1, #key=val]
                    if (inner.StartsWith('#'))
                    {
                        ExtractTagsInto(inner, tags, tagSet);
                        i = close + 1;
                        continue;
                    }

                    // A2. Inline [img]...[/img] or [icon=name]
                    if (TryConsumeInlineImageOrIconTag(inner, working, close, tags, tagSet, out int nextCursor))
                    {
                        i = nextCursor;
                        continue;
                    }

                    // B. EraScript built-in .erk pacing & stage FX tags: [-], [>], [br], [clear], [flash], standalone [shake]
                    if (TryConsumeEraScriptPacingOrStageTag(inner, working, close, plainSb, spanSb, mutations, tags, tagSet))
                    {
                        i = close + 1;
                        continue;
                    }

                    // C. Typewriter pacing & inline directives ([wait=...], [speed=...], [/speed], [next=...], [do ...], [do! ...], [set ...])
                    if (TryConsumeDialogueDirective(inner, plainSb.Length, speeds, mutations, ref autoNext))
                    {
                        i = close + 1;
                        continue;
                    }

                    // D. Visual VN / Galgame BBCode tags ([b], [color=...], [bg=...], [mark], [size=...], paired [shake], [wave], [ruby=...])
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

        // Trim trailing whitespace left behind when trailing [#tags] or [ID:...] were stripped
        string plain = plainSb.ToString();
        if ((tags.Count > 0 || extractedStaticId.Length > 0) && plain.Length > 0 && char.IsWhiteSpace(plain[^1]))
        {
            plain = plain.TrimEnd();
            while (spans.Count > 0)
            {
                var last = spans[^1];
                int allowedLen = Math.Max(0, plain.Length - last.VisibleStart);
                if (allowedLen >= last.Text.Length)
                    break;
                if (allowedLen == 0)
                    spans.RemoveAt(spans.Count - 1);
                else
                {
                    spans[^1] = last with { Text = last.Text[..allowedLen] };
                    break;
                }
            }
        }

        return new ParseResult(plain, spans, speeds, mutations, tags, autoNext, extractedStaticId);
    }

    internal static string NormalizeSmartQuotes(string expr)
    {
        if (expr.IndexOfAny(['“', '”', '‘', '’']) < 0)
            return expr;
        return expr
            .Replace('“', '"')
            .Replace('”', '"')
            .Replace('‘', '\'')
            .Replace('’', '\'');
    }

    private static int FindMatchingCloseBracket(string s, int openIdx)
    {
        int depth = 0;
        bool inQuote = false;
        char quoteChar = '\0';
        for (int i = openIdx; i < s.Length; i++)
        {
            char c = s[i];
            if (inQuote)
            {
                if (c == '\\' && i + 1 < s.Length) { i++; continue; }
                if (c == quoteChar) inQuote = false;
                continue;
            }
            if (c is '"' or '\'')
            {
                inQuote = true;
                quoteChar = c;
                continue;
            }
            if (c == '[') depth++;
            else if (c == ']')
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
            string trimmed = part.Trim();
            int searchFrom = 0;
            while (searchFrom < trimmed.Length)
            {
                int nextHash = trimmed.IndexOf(" #", searchFrom, StringComparison.Ordinal);
                string token = nextHash >= 0 ? trimmed[searchFrom..nextHash] : trimmed[searchFrom..];
                string cleaned = token.Trim().TrimStart('#').Trim();
                if (cleaned.Length > 0 && seen.Add(cleaned))
                    target.Add(cleaned);
                if (nextHash < 0) break;
                searchFrom = nextHash + 1;
            }
        }
    }

    private static bool TryConsumeInlineImageOrIconTag(
        string inner,
        string fullText,
        int closeIdx,
        List<string> tags,
        HashSet<string> tagSet,
        out int nextCursor)
    {
        nextCursor = closeIdx + 1;
        if (inner.StartsWith("icon=", StringComparison.OrdinalIgnoreCase))
        {
            string iconVal = "icon=" + inner[5..].Trim().Trim('"', '\'');
            if (tagSet.Add(iconVal)) tags.Add(iconVal);
            return true;
        }
        if (string.Equals(inner, "img", StringComparison.OrdinalIgnoreCase) ||
            inner.StartsWith("img=", StringComparison.OrdinalIgnoreCase) ||
            inner.StartsWith("img ", StringComparison.OrdinalIgnoreCase))
        {
            int endImg = fullText.IndexOf("[/img]", closeIdx + 1, StringComparison.OrdinalIgnoreCase);
            if (endImg >= 0)
            {
                string path = fullText[(closeIdx + 1)..endImg].Trim();
                if (path.Length > 0)
                {
                    string imgTag = "img=" + path;
                    if (tagSet.Add(imgTag)) tags.Add(imgTag);
                }
                nextCursor = endImg + 6;
                return true;
            }
        }
        return false;
    }

    private static bool TryConsumeEraScriptPacingOrStageTag(
        string inner,
        string fullText,
        int closeIdx,
        StringBuilder plainSb,
        StringBuilder spanSb,
        List<EgoDialogueInlineMutation> mutations,
        List<string> tags,
        HashSet<string> tagSet)
    {
        if (inner == "-")
        {
            mutations.Add(new EgoDialogueInlineMutation(plainSb.Length, "wait", "-", 0.18f, IsBlocking: true));
            return true;
        }
        if (inner == ">")
        {
            mutations.Add(new EgoDialogueInlineMutation(plainSb.Length, "wait", ">", 0.32f, IsBlocking: true));
            return true;
        }
        if (string.Equals(inner, "br", StringComparison.OrdinalIgnoreCase))
        {
            plainSb.Append('\n');
            spanSb.Append('\n');
            return true;
        }
        if (string.Equals(inner, "clear", StringComparison.OrdinalIgnoreCase))
        {
            if (tagSet.Add("nvl_clear"))
                tags.Add("nvl_clear");
            return true;
        }
        if (string.Equals(inner, "flash", StringComparison.OrdinalIgnoreCase))
        {
            if (tagSet.Add("flash"))
                tags.Add("flash");
            return true;
        }
        if (string.Equals(inner, "shake", StringComparison.OrdinalIgnoreCase))
        {
            bool hasClosingTag = fullText.IndexOf("[/shake]", closeIdx + 1, StringComparison.OrdinalIgnoreCase) >= 0;
            if (!hasClosingTag)
            {
                if (tagSet.Add("shake"))
                    tags.Add("shake");
                return true;
            }
        }
        return false;
    }

    private static bool TryConsumeDialogueDirective(
        string inner,
        int visibleIndex,
        Dictionary<int, float> speeds,
        List<EgoDialogueInlineMutation> mutations,
        ref string autoNext)
    {
        string normalized = inner.EndsWith('/') ? inner[..^1].TrimEnd() : inner;
        if (normalized.Length == 0)
            return false;

        if (string.Equals(normalized, "/speed", StringComparison.OrdinalIgnoreCase))
        {
            speeds[visibleIndex] = 1.0f;
            return true;
        }

        if (normalized.StartsWith("wait", StringComparison.OrdinalIgnoreCase) &&
            (normalized.Length == 4 || normalized[4] == '=' || normalized[4] == ' '))
        {
            string arg = normalized.Length > 4 ? normalized[5..].Trim() : "0.5";
            if (!float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float sec))
                sec = 0.5f;
            mutations.Add(new EgoDialogueInlineMutation(visibleIndex, "wait", arg, Math.Clamp(sec, 0f, 30f), IsBlocking: true));
            return true;
        }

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

        if (string.Equals(normalized, "next", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("next=", StringComparison.OrdinalIgnoreCase))
        {
            autoNext = normalized.Length > 5 ? normalized[5..].Trim() : "0";
            return true;
        }

        if (TrySplitMutationPrefix(normalized, out string kind, out string expr, out bool blocking))
        {
            mutations.Add(new EgoDialogueInlineMutation(visibleIndex, kind, NormalizeSmartQuotes(expr), 0f, blocking));
            return true;
        }

        return false;
    }

    internal static bool TrySplitMutationPrefix(string text, out string kind, out string expr, out bool blocking)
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
            // EraScript ${expr}
            if (i + 1 < input.Length && input[i] == '$' && input[i + 1] == '{')
            {
                int end = input.IndexOf('}', i + 2);
                if (end > i + 2)
                {
                    string key = NormalizeSmartQuotes(input[(i + 2)..end].Trim());
                    string? val = resolver(key);
                    sb.Append(val ?? $"${{{key}}}");
                    i = end + 1;
                    continue;
                }
            }

            // Template {{expr}}
            if (i + 1 < input.Length && input[i] == '{' && input[i + 1] == '{')
            {
                int end = input.IndexOf("}}", i + 2, StringComparison.Ordinal);
                if (end > i + 2)
                {
                    string key = NormalizeSmartQuotes(input[(i + 2)..end].Trim());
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
        for (int guard = 0; guard < 64; guard++)
        {
            int start = -1;
            int searchIdx = 0;
            while (searchIdx < cur.Length)
            {
                int found = cur.IndexOf("[if ", searchIdx, StringComparison.OrdinalIgnoreCase);
                if (found < 0) break;
                int closeBracket = FindMatchingCloseBracket(cur, found);
                if (closeBracket < 0) break;
                bool selfClosing = cur[found..(closeBracket + 1)].EndsWith("/]", StringComparison.Ordinal);
                if (!selfClosing)
                    start = found;
                searchIdx = closeBracket + 1;
            }
            if (start < 0) break;

            int headerEnd = FindMatchingCloseBracket(cur, start);
            if (headerEnd < 0) break;
            int close = cur.IndexOf("[/if]", headerEnd + 1, StringComparison.OrdinalIgnoreCase);
            if (close < 0) break;

            string cond = NormalizeSmartQuotes(cur[(start + 4)..headerEnd].Trim());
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
