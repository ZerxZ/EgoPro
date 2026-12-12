using EgoGui.Core;

namespace EgoGui.Widgets;

public enum EgoSyntaxLanguage : byte
{
    PlainText = 0,
    EraScript = 1,
    EraConfig = 2,
    CSharp = 3,
    Lua = 4,
    Json = 5,
}

public enum EgoTokenKind : byte
{
    Plain = 0,
    Keyword,
    Directive,
    Type,
    Function,
    Variable,
    String,
    Interpolation,
    Number,
    Comment,
    Operator,
    Punctuation,
    Property,
    Speaker,
}

public readonly record struct EgoSyntaxToken(int Start, int Length, EgoTokenKind Kind);

public enum EgoCodeDiagnosticSeverity : byte
{
    Info = 0,
    Warning = 1,
    Error = 2,
}

public readonly record struct EgoCodeDiagnostic(
    int Line,
    int Column,
    int Length,
    EgoCodeDiagnosticSeverity Severity,
    string Message,
    string Code = "");

public readonly record struct EgoCodeCompletionItem(
    string Label,
    string InsertText,
    string KindTag,
    string Detail = "",
    EgoColor? Accent = null);

public sealed class EgoCodeColorTheme
{
    public EgoColor Background { get; init; }
    public EgoColor GutterBackground { get; init; }
    public EgoColor GutterForeground { get; init; }
    public EgoColor GutterActiveForeground { get; init; }
    public EgoColor ActiveLineBackground { get; init; }
    public EgoColor SelectionBackground { get; init; }
    public EgoColor MatchHighlightBackground { get; init; }
    public EgoColor ActiveMatchBackground { get; init; }
    public EgoColor WordHighlightBackground { get; init; }
    public EgoColor BracketMatchBorder { get; init; }
    public EgoColor IndentGuide { get; init; }
    public EgoColor Caret { get; init; }
    public EgoColor Border { get; init; }
    public EgoColor StatusBarBackground { get; init; }
    public EgoColor MinimapBackground { get; init; }

    public EgoColor Plain { get; init; }
    public EgoColor Keyword { get; init; }
    public EgoColor Directive { get; init; }
    public EgoColor Type { get; init; }
    public EgoColor Function { get; init; }
    public EgoColor Variable { get; init; }
    public EgoColor String { get; init; }
    public EgoColor Interpolation { get; init; }
    public EgoColor Number { get; init; }
    public EgoColor Comment { get; init; }
    public EgoColor Operator { get; init; }
    public EgoColor Punctuation { get; init; }
    public EgoColor Property { get; init; }
    public EgoColor Speaker { get; init; }

    public EgoColor ResolveTokenColor(EgoTokenKind kind) => kind switch
    {
        EgoTokenKind.Keyword => Keyword,
        EgoTokenKind.Directive => Directive,
        EgoTokenKind.Type => Type,
        EgoTokenKind.Function => Function,
        EgoTokenKind.Variable => Variable,
        EgoTokenKind.String => String,
        EgoTokenKind.Interpolation => Interpolation,
        EgoTokenKind.Number => Number,
        EgoTokenKind.Comment => Comment,
        EgoTokenKind.Operator => Operator,
        EgoTokenKind.Punctuation => Punctuation,
        EgoTokenKind.Property => Property,
        EgoTokenKind.Speaker => Speaker,
        _ => Plain,
    };

    public static EgoCodeColorTheme OneDark { get; } = new()
    {
        Background = EgoColor.FromHex("#0D1320"),
        GutterBackground = EgoColor.FromHex("#0A0F1A"),
        GutterForeground = EgoColor.FromHex("#526480"),
        GutterActiveForeground = EgoColor.FromHex("#E2E8F0"),
        ActiveLineBackground = EgoColor.FromRgba(56, 189, 248, 22),
        SelectionBackground = EgoColor.FromRgba(56, 189, 248, 72),
        MatchHighlightBackground = EgoColor.FromRgba(250, 204, 21, 56),
        ActiveMatchBackground = EgoColor.FromRgba(251, 146, 60, 128),
        WordHighlightBackground = EgoColor.FromRgba(148, 163, 184, 42),
        BracketMatchBorder = EgoColor.FromHex("#38BDF8"),
        IndentGuide = EgoColor.FromRgba(148, 163, 184, 34),
        Caret = EgoColor.FromHex("#A3E635"),
        Border = EgoColor.FromHex("#2A3B59"),
        StatusBarBackground = EgoColor.FromHex("#0B111D"),
        MinimapBackground = EgoColor.FromRgba(8, 12, 22, 190),

        Plain = EgoColor.FromHex("#E2E8F0"),
        Keyword = EgoColor.FromHex("#C678DD"),
        Directive = EgoColor.FromHex("#F472B6"),
        Type = EgoColor.FromHex("#E5C07B"),
        Function = EgoColor.FromHex("#61AFEF"),
        Variable = EgoColor.FromHex("#38BDF8"),
        String = EgoColor.FromHex("#98C379"),
        Interpolation = EgoColor.FromHex("#FBBF24"),
        Number = EgoColor.FromHex("#D19A66"),
        Comment = EgoColor.FromHex("#637085"),
        Operator = EgoColor.FromHex("#56B6C2"),
        Punctuation = EgoColor.FromHex("#94A3B8"),
        Property = EgoColor.FromHex("#67E8F9"),
        Speaker = EgoColor.FromHex("#A3E635"),
    };

    public static EgoCodeColorTheme OneLight { get; } = new()
    {
        Background = EgoColor.FromHex("#FAFBFD"),
        GutterBackground = EgoColor.FromHex("#F1F5F9"),
        GutterForeground = EgoColor.FromHex("#94A3B8"),
        GutterActiveForeground = EgoColor.FromHex("#0F172A"),
        ActiveLineBackground = EgoColor.FromRgba(37, 99, 235, 18),
        SelectionBackground = EgoColor.FromRgba(37, 99, 235, 52),
        MatchHighlightBackground = EgoColor.FromRgba(234, 179, 8, 72),
        ActiveMatchBackground = EgoColor.FromRgba(249, 115, 22, 120),
        WordHighlightBackground = EgoColor.FromRgba(15, 23, 42, 24),
        BracketMatchBorder = EgoColor.FromHex("#2563EB"),
        IndentGuide = EgoColor.FromRgba(100, 116, 139, 44),
        Caret = EgoColor.FromHex("#2563EB"),
        Border = EgoColor.FromHex("#CBD5E1"),
        StatusBarBackground = EgoColor.FromHex("#EFF3F8"),
        MinimapBackground = EgoColor.FromRgba(241, 245, 249, 210),

        Plain = EgoColor.FromHex("#1E293B"),
        Keyword = EgoColor.FromHex("#9333EA"),
        Directive = EgoColor.FromHex("#DB2777"),
        Type = EgoColor.FromHex("#B45309"),
        Function = EgoColor.FromHex("#2563EB"),
        Variable = EgoColor.FromHex("#0284C7"),
        String = EgoColor.FromHex("#15803D"),
        Interpolation = EgoColor.FromHex("#C2410C"),
        Number = EgoColor.FromHex("#B45309"),
        Comment = EgoColor.FromHex("#64748B"),
        Operator = EgoColor.FromHex("#0E7490"),
        Punctuation = EgoColor.FromHex("#475569"),
        Property = EgoColor.FromHex("#0369A1"),
        Speaker = EgoColor.FromHex("#059669"),
    };

    public static EgoCodeColorTheme FromTheme(EgoThemeVars theme)
    {
        var bg = theme.GetColor("--background", theme.GetColor("--bg-canvas", EgoColor.FromHex("#0F131C")));
        var luminance = 0.299f * bg.Rf + 0.587f * bg.Gf + 0.114f * bg.Bf;
        return luminance > 0.55f ? OneLight : OneDark;
    }
}

public interface IEgoSyntaxHighlighter
{
    string LineCommentPrefix { get; }
    int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output);
}

public interface IEgoCodeCompletionProvider
{
    void CollectCompletions(
        EgoSyntaxLanguage language,
        string fullText,
        int caretOffset,
        string prefix,
        List<EgoCodeCompletionItem> results);
}

public static class EgoSyntaxHighlighters
{
    private static readonly PlainHighlighter PlainInst = new();
    private static readonly EraScriptHighlighter EraScriptInst = new();
    private static readonly EraConfigHighlighter EraConfigInst = new();
    private static readonly CSharpHighlighter CSharpInst = new();
    private static readonly LuaHighlighter LuaInst = new();
    private static readonly JsonHighlighter JsonInst = new();

    public static IEgoSyntaxHighlighter Get(EgoSyntaxLanguage language) => language switch
    {
        EgoSyntaxLanguage.EraScript => EraScriptInst,
        EgoSyntaxLanguage.EraConfig => EraConfigInst,
        EgoSyntaxLanguage.CSharp => CSharpInst,
        EgoSyntaxLanguage.Lua => LuaInst,
        EgoSyntaxLanguage.Json => JsonInst,
        _ => PlainInst,
    };

    private sealed class PlainHighlighter : IEgoSyntaxHighlighter
    {
        public string LineCommentPrefix => "//";
        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            if (line.Length > 0)
                output.Add(new EgoSyntaxToken(0, line.Length, EgoTokenKind.Plain));
            return 0;
        }
    }

    private sealed class EraScriptHighlighter : IEgoSyntaxHighlighter
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
        {
            "export", "import", "from", "function", "fn", "let", "const", "var", "if", "else", "elif",
            "for", "while", "in", "return", "break", "continue", "true", "false", "null", "struct",
            "enum", "match", "switch", "case", "default", "and", "or", "not", "async", "await",
        };

        public string LineCommentPrefix => "//";

        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            if (line.IsEmpty) return blockStateIn;
            var i = 0;
            var len = line.Length;
            var state = blockStateIn;

            if (state == 1)
            {
                var closeIdx = line.IndexOf("*/");
                if (closeIdx < 0)
                {
                    output.Add(new EgoSyntaxToken(0, len, EgoTokenKind.Comment));
                    return 1;
                }
                output.Add(new EgoSyntaxToken(0, closeIdx + 2, EgoTokenKind.Comment));
                i = closeIdx + 2;
                state = 0;
            }

            // Skip leading spaces to check dialogue speaker syntax: `speaker.expr: dialogue text`
            var lead = i;
            while (lead < len && (line[lead] == ' ' || line[lead] == '\t')) lead++;
            if (state == 0 && lead < len && line[lead] != '@' && line[lead] != '/' && line[lead] != '#')
            {
                if (TryMatchDialogueLine(line, lead, output))
                    return 0;
            }

            while (i < len)
            {
                var ch = line[i];

                // Whitespace
                if (ch is ' ' or '\t')
                {
                    var start = i;
                    while (i < len && (line[i] == ' ' || line[i] == '\t')) i++;
                    output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.Plain));
                    continue;
                }

                // Comments
                if (ch == '/' && i + 1 < len && line[i + 1] == '/')
                {
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                    return 0;
                }
                if (ch == '/' && i + 1 < len && line[i + 1] == '*')
                {
                    var rest = line.Slice(i + 2);
                    var endRel = rest.IndexOf("*/");
                    if (endRel < 0)
                    {
                        output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                        return 1;
                    }
                    output.Add(new EgoSyntaxToken(i, endRel + 4, EgoTokenKind.Comment));
                    i += endRel + 4;
                    continue;
                }
                if (ch == '#')
                {
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                    return 0;
                }

                // @DIRECTIVE (@EVENT, @KOJO, @IF, @CHOICE, @SPINE, @DUEL, @RETURN...)
                if (ch == '@')
                {
                    var start = i++;
                    while (i < len && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                    output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.Directive));
                    continue;
                }

                // ${interpolation}
                if (ch == '$' && i + 1 < len && line[i + 1] == '{')
                {
                    var start = i;
                    i += 2;
                    while (i < len && line[i] != '}') i++;
                    if (i < len) i++;
                    output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.Interpolation));
                    continue;
                }

                // Strings with embedded ${...}
                if (ch is '"' or '\'')
                {
                    i = EmitStringWithInterpolation(line, i, ch, output);
                    continue;
                }

                // Numbers
                if (char.IsDigit(ch))
                {
                    var start = i++;
                    while (i < len && (char.IsDigit(line[i]) || line[i] == '.' || line[i] == '_' || line[i] is 'x' or 'X' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))
                        i++;
                    output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.Number));
                    continue;
                }

                // Identifiers / keywords / function calls
                if (IsIdentStart(ch))
                {
                    var start = i++;
                    while (i < len && IsIdentPart(line[i])) i++;
                    var word = line.Slice(start, i - start).ToString();
                    var kind = Keywords.Contains(word)
                        ? EgoTokenKind.Keyword
                        : (i < len && line[i] == '(' ? EgoTokenKind.Function : (char.IsUpper(word[0]) ? EgoTokenKind.Type : EgoTokenKind.Variable));
                    output.Add(new EgoSyntaxToken(start, i - start, kind));
                    continue;
                }

                // Operators & Punctuation
                if ("+-*/%=!<>&|^~?:".IndexOf(ch) >= 0)
                {
                    var start = i++;
                    while (i < len && "+-*/%=!<>&|^~".IndexOf(line[i]) >= 0 && i - start < 3) i++;
                    output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.Operator));
                    continue;
                }

                output.Add(new EgoSyntaxToken(i, 1, EgoTokenKind.Punctuation));
                i++;
            }

            return state;
        }

        private static bool TryMatchDialogueLine(ReadOnlySpan<char> line, int lead, List<EgoSyntaxToken> output)
        {
            // 1. EraScript `.erk` narration prefix `> narration text` (exclude `>=` and `>>` operators)
            if (line[lead] == '>' && (lead + 1 >= line.Length || (line[lead + 1] != '=' && line[lead + 1] != '>')))
            {
                if (lead > 0)
                    output.Add(new EgoSyntaxToken(0, lead, EgoTokenKind.Plain));
                output.Add(new EgoSyntaxToken(lead, 1, EgoTokenKind.Operator));
                EmitRichDialogueBodyTokens(line, lead + 1, output);
                return true;
            }

            // 2. EraScript `.erk` shorthand `.expr: text` or `speaker:` / `speaker.expr:`
            var p = lead;
            if (line[p] == '.')
            {
                p++;
                if (p >= line.Length || !IsIdentStart(line[p])) return false;
                while (p < line.Length && IsIdentPart(line[p])) p++;
                if (p >= line.Length || line[p] != ':') return false;
                if (lead > 0)
                    output.Add(new EgoSyntaxToken(0, lead, EgoTokenKind.Plain));
                output.Add(new EgoSyntaxToken(lead, 1, EgoTokenKind.Punctuation));
                output.Add(new EgoSyntaxToken(lead + 1, p - lead - 1, EgoTokenKind.Property));
                output.Add(new EgoSyntaxToken(p, 1, EgoTokenKind.Operator));
                EmitRichDialogueBodyTokens(line, p + 1, output);
                return true;
            }

            if (!IsIdentStart(line[p])) return false;
            while (p < line.Length && (IsIdentPart(line[p]) || line[p] == '.')) p++;
            if (p >= line.Length || line[p] != ':') return false;
            if (p + 1 < line.Length && line[p + 1] == ':') return false;

            var prefixWord = line.Slice(lead, p - lead);
            if (prefixWord.Equals("default", StringComparison.Ordinal) || prefixWord.Equals("case", StringComparison.Ordinal))
                return false;

            if (lead > 0)
                output.Add(new EgoSyntaxToken(0, lead, EgoTokenKind.Plain));

            var dotIdx = prefixWord.IndexOf('.');
            if (dotIdx > 0)
            {
                output.Add(new EgoSyntaxToken(lead, dotIdx, EgoTokenKind.Speaker));
                output.Add(new EgoSyntaxToken(lead + dotIdx, 1, EgoTokenKind.Punctuation));
                output.Add(new EgoSyntaxToken(lead + dotIdx + 1, prefixWord.Length - dotIdx - 1, EgoTokenKind.Property));
            }
            else
            {
                output.Add(new EgoSyntaxToken(lead, prefixWord.Length, EgoTokenKind.Speaker));
            }
            output.Add(new EgoSyntaxToken(p, 1, EgoTokenKind.Operator));

            // 3. Rich inline dialogue body highlighting (absorbs DMSyntaxHighlighter inline tags for EraScript .erk!)
            EmitRichDialogueBodyTokens(line, p + 1, output);
            return true;
        }

        private static void EmitRichDialogueBodyTokens(ReadOnlySpan<char> line, int startOffset, List<EgoSyntaxToken> output)
        {
            int cur = startOffset;
            int segStart = cur;
            int len = line.Length;

            void FlushPlainString(int upTo)
            {
                if (upTo > segStart)
                    output.Add(new EgoSyntaxToken(segStart, upTo - segStart, EgoTokenKind.String));
            }

            while (cur < len)
            {
                char ch = line[cur];

                // Escaped \[ \] \: \{
                if (ch == '\\' && cur + 1 < len)
                {
                    cur += 2;
                    continue;
                }

                // EraScript ${expr} interpolation or {{expr}}
                if ((ch == '$' && cur + 1 < len && line[cur + 1] == '{') ||
                    (ch == '{' && cur + 1 < len && line[cur + 1] == '{'))
                {
                    FlushPlainString(cur);
                    bool doubleBrace = ch == '{';
                    int iEnd = cur + 2;
                    while (iEnd < len && line[iEnd] != '}') iEnd++;
                    if (iEnd < len) iEnd++;
                    if (doubleBrace && iEnd < len && line[iEnd] == '}') iEnd++;
                    output.Add(new EgoSyntaxToken(cur, iEnd - cur, EgoTokenKind.Interpolation));
                    cur = iEnd;
                    segStart = cur;
                    continue;
                }

                // ParaTranz {placeholder}
                if (ch == '{' && cur + 1 < len && IsIdentStart(line[cur + 1]))
                {
                    int pEnd = cur + 2;
                    while (pEnd < len && IsIdentPart(line[pEnd])) pEnd++;
                    if (pEnd < len && line[pEnd] == '}')
                    {
                        FlushPlainString(cur);
                        output.Add(new EgoSyntaxToken(cur, pEnd + 1 - cur, EgoTokenKind.Interpolation));
                        cur = pEnd + 1;
                        segStart = cur;
                        continue;
                    }
                }

                // Inline [[randomA|randomB]]
                if (ch == '[' && cur + 1 < len && line[cur + 1] == '[')
                {
                    int close = line.Slice(cur + 2).IndexOf("]]");
                    if (close >= 0)
                    {
                        FlushPlainString(cur);
                        int totalLen = close + 4;
                        output.Add(new EgoSyntaxToken(cur, totalLen, EgoTokenKind.Operator));
                        cur += totalLen;
                        segStart = cur;
                        continue;
                    }
                }

                // Inline EraScript / VN tags: [-], [>], [ID:...], [#tags], [wait=...], [speed=...], [do ...], [if ...], [color=...], [ruby=...]
                if (ch == '[')
                {
                    int relClose = line.Slice(cur + 1).IndexOf(']');
                    if (relClose >= 0)
                    {
                        FlushPlainString(cur);
                        int tagLen = relClose + 2;
                        ReadOnlySpan<char> inner = line.Slice(cur + 1, relClose).Trim();
                        EgoTokenKind tagKind = ClassifyInlineDialogueTag(inner);
                        output.Add(new EgoSyntaxToken(cur, tagLen, tagKind));
                        cur += tagLen;
                        segStart = cur;
                        continue;
                    }
                }

                cur++;
            }

            FlushPlainString(len);
        }

        private static EgoTokenKind ClassifyInlineDialogueTag(ReadOnlySpan<char> inner)
        {
            if (inner.IsEmpty)
                return EgoTokenKind.Punctuation;
            if (inner.StartsWith("ID:", StringComparison.OrdinalIgnoreCase))
                return EgoTokenKind.Comment;
            if (inner[0] == '#')
                return EgoTokenKind.Property;
            if (inner.SequenceEqual("-") || inner.SequenceEqual(">") ||
                inner.StartsWith("wait", StringComparison.OrdinalIgnoreCase) ||
                inner.StartsWith("speed", StringComparison.OrdinalIgnoreCase) ||
                inner.SequenceEqual("/speed") ||
                inner.StartsWith("next", StringComparison.OrdinalIgnoreCase) ||
                inner.SequenceEqual("br") || inner.SequenceEqual("clear") ||
                inner.SequenceEqual("flash") ||
                inner.StartsWith("do ", StringComparison.OrdinalIgnoreCase) ||
                inner.StartsWith("do! ", StringComparison.OrdinalIgnoreCase) ||
                inner.StartsWith("set ", StringComparison.OrdinalIgnoreCase))
            {
                return EgoTokenKind.Directive;
            }
            if (inner.StartsWith("if ", StringComparison.OrdinalIgnoreCase) ||
                inner.SequenceEqual("else") ||
                inner.SequenceEqual("/if"))
            {
                return EgoTokenKind.Keyword;
            }
            return EgoTokenKind.Type;
        }
    }

    private sealed class EraConfigHighlighter : IEgoSyntaxHighlighter
    {
        private static readonly HashSet<string> SectionKeywords = new(StringComparer.Ordinal)
        {
            "chara", "character", "talent", "talents", "defaults", "include", "item", "skill",
            "base", "abl", "abilities", "relations", "schedule", "mark", "marks", "exp", "cflag",
            "visual", "card", "cards", "deck", "decks", "expr_portraits", "card_codes", "tags",
            "true", "false", "null", "male", "female", "futanari", "genderless",
        };

        public string LineCommentPrefix => "//";

        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            if (line.IsEmpty) return blockStateIn;
            var i = 0;
            var len = line.Length;
            while (i < len)
            {
                var ch = line[i];
                if (ch is ' ' or '\t')
                {
                    var s = i;
                    while (i < len && (line[i] == ' ' || line[i] == '\t')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Plain));
                    continue;
                }
                if ((ch == '/' && i + 1 < len && line[i + 1] == '/') || ch == '#')
                {
                    // #RRGGBB hex color literal inside .erc vs comment
                    if (ch == '#' && i + 6 < len && IsHex(line[i + 1]) && IsHex(line[i + 2]))
                    {
                        var s = i++;
                        while (i < len && IsHex(line[i])) i++;
                        output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Interpolation));
                        continue;
                    }
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                    return 0;
                }
                if (ch is '"' or '\'')
                {
                    i = EmitStringWithInterpolation(line, i, ch, output);
                    continue;
                }
                if (char.IsDigit(ch) || (ch == '-' && i + 1 < len && char.IsDigit(line[i + 1])))
                {
                    var s = i++;
                    while (i < len && (char.IsDigit(line[i]) || line[i] == '.' || line[i] == '_')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Number));
                    continue;
                }
                if (IsIdentStart(ch))
                {
                    var s = i++;
                    while (i < len && IsIdentPart(line[i])) i++;
                    var word = line.Slice(s, i - s).ToString();
                    var look = i;
                    while (look < len && line[look] == ' ') look++;
                    var isKey = look < len && (line[look] == ':' || line[look] == '=');
                    var kind = SectionKeywords.Contains(word)
                        ? EgoTokenKind.Keyword
                        : (isKey ? EgoTokenKind.Property : EgoTokenKind.Variable);
                    output.Add(new EgoSyntaxToken(s, i - s, kind));
                    continue;
                }
                output.Add(new EgoSyntaxToken(i, 1, ch is ':' or '=' ? EgoTokenKind.Operator : EgoTokenKind.Punctuation));
                i++;
            }
            return 0;
        }
    }

    private sealed class CSharpHighlighter : IEgoSyntaxHighlighter
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
        {
            "using", "namespace", "public", "private", "protected", "internal", "static", "readonly",
            "sealed", "abstract", "virtual", "override", "partial", "class", "struct", "record",
            "interface", "enum", "void", "var", "new", "return", "if", "else", "for", "foreach",
            "while", "do", "switch", "case", "default", "break", "continue", "true", "false", "null",
            "async", "await", "ref", "out", "in", "this", "base", "try", "catch", "finally", "throw",
            "is", "not", "and", "or", "where", "get", "set", "init",
        };
        private static readonly HashSet<string> Types = new(StringComparer.Ordinal)
        {
            "int", "float", "double", "bool", "string", "char", "byte", "long", "ulong", "uint", "short",
            "object", "decimal", "Span", "ReadOnlySpan", "List", "Dictionary", "Task", "Action", "Func",
        };

        public string LineCommentPrefix => "//";

        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            if (line.IsEmpty) return blockStateIn;
            var i = 0;
            var len = line.Length;
            if (blockStateIn == 1)
            {
                var end = line.IndexOf("*/");
                if (end < 0) { output.Add(new EgoSyntaxToken(0, len, EgoTokenKind.Comment)); return 1; }
                output.Add(new EgoSyntaxToken(0, end + 2, EgoTokenKind.Comment));
                i = end + 2;
            }

            while (i < len)
            {
                var ch = line[i];
                if (ch is ' ' or '\t')
                {
                    var s = i;
                    while (i < len && (line[i] == ' ' || line[i] == '\t')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Plain));
                    continue;
                }
                if (ch == '/' && i + 1 < len && line[i + 1] == '/')
                {
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                    return 0;
                }
                if (ch == '/' && i + 1 < len && line[i + 1] == '*')
                {
                    var endRel = line.Slice(i + 2).IndexOf("*/");
                    if (endRel < 0) { output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment)); return 1; }
                    output.Add(new EgoSyntaxToken(i, endRel + 4, EgoTokenKind.Comment));
                    i += endRel + 4;
                    continue;
                }
                if (ch == '#')
                {
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Directive));
                    return 0;
                }
                if (ch is '"' or '\'')
                {
                    i = EmitSimpleString(line, i, ch, output);
                    continue;
                }
                if (char.IsDigit(ch))
                {
                    var s = i++;
                    while (i < len && (char.IsLetterOrDigit(line[i]) || line[i] == '.' || line[i] == '_')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Number));
                    continue;
                }
                if (IsIdentStart(ch))
                {
                    var s = i++;
                    while (i < len && IsIdentPart(line[i])) i++;
                    var word = line.Slice(s, i - s).ToString();
                    var kind = Keywords.Contains(word) ? EgoTokenKind.Keyword
                        : Types.Contains(word) ? EgoTokenKind.Type
                        : (i < len && line[i] == '(' ? EgoTokenKind.Function : (char.IsUpper(word[0]) ? EgoTokenKind.Type : EgoTokenKind.Plain));
                    output.Add(new EgoSyntaxToken(s, i - s, kind));
                    continue;
                }
                output.Add(new EgoSyntaxToken(i, 1, "+-*/%=!<>&|^~?:".IndexOf(ch) >= 0 ? EgoTokenKind.Operator : EgoTokenKind.Punctuation));
                i++;
            }
            return 0;
        }
    }

    private sealed class LuaHighlighter : IEgoSyntaxHighlighter
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
        {
            "local", "function", "end", "if", "then", "else", "elseif", "for", "while", "do",
            "repeat", "until", "return", "break", "in", "and", "or", "not", "true", "false", "nil",
        };

        public string LineCommentPrefix => "--";

        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            if (line.IsEmpty) return blockStateIn;
            var i = 0;
            var len = line.Length;
            if (blockStateIn == 1)
            {
                var end = line.IndexOf("]]");
                if (end < 0) { output.Add(new EgoSyntaxToken(0, len, EgoTokenKind.Comment)); return 1; }
                output.Add(new EgoSyntaxToken(0, end + 2, EgoTokenKind.Comment));
                i = end + 2;
            }

            while (i < len)
            {
                var ch = line[i];
                if (ch is ' ' or '\t')
                {
                    var s = i;
                    while (i < len && (line[i] == ' ' || line[i] == '\t')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Plain));
                    continue;
                }
                if (ch == '-' && i + 1 < len && line[i + 1] == '-')
                {
                    if (i + 3 < len && line[i + 2] == '[' && line[i + 3] == '[')
                    {
                        var endRel = line.Slice(i + 4).IndexOf("]]");
                        if (endRel < 0) { output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment)); return 1; }
                        output.Add(new EgoSyntaxToken(i, endRel + 6, EgoTokenKind.Comment));
                        i += endRel + 6;
                        continue;
                    }
                    output.Add(new EgoSyntaxToken(i, len - i, EgoTokenKind.Comment));
                    return 0;
                }
                if (ch is '"' or '\'')
                {
                    i = EmitSimpleString(line, i, ch, output);
                    continue;
                }
                if (char.IsDigit(ch))
                {
                    var s = i++;
                    while (i < len && (char.IsLetterOrDigit(line[i]) || line[i] == '.')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Number));
                    continue;
                }
                if (IsIdentStart(ch))
                {
                    var s = i++;
                    while (i < len && IsIdentPart(line[i])) i++;
                    var word = line.Slice(s, i - s).ToString();
                    var kind = Keywords.Contains(word) ? EgoTokenKind.Keyword
                        : (i < len && line[i] == '(' ? EgoTokenKind.Function : EgoTokenKind.Variable);
                    output.Add(new EgoSyntaxToken(s, i - s, kind));
                    continue;
                }
                output.Add(new EgoSyntaxToken(i, 1, "+-*/%=<>~#:".IndexOf(ch) >= 0 ? EgoTokenKind.Operator : EgoTokenKind.Punctuation));
                i++;
            }
            return 0;
        }
    }

    private sealed class JsonHighlighter : IEgoSyntaxHighlighter
    {
        public string LineCommentPrefix => "//";

        public int TokenizeLine(ReadOnlySpan<char> line, int blockStateIn, List<EgoSyntaxToken> output)
        {
            var i = 0;
            var len = line.Length;
            while (i < len)
            {
                var ch = line[i];
                if (ch is ' ' or '\t')
                {
                    var s = i;
                    while (i < len && (line[i] == ' ' || line[i] == '\t')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Plain));
                    continue;
                }
                if (ch == '"')
                {
                    var s = i++;
                    while (i < len)
                    {
                        if (line[i] == '\\' && i + 1 < len) { i += 2; continue; }
                        if (line[i] == '"') { i++; break; }
                        i++;
                    }
                    var look = i;
                    while (look < len && (line[look] == ' ' || line[look] == '\t')) look++;
                    var isProp = look < len && line[look] == ':';
                    output.Add(new EgoSyntaxToken(s, i - s, isProp ? EgoTokenKind.Property : EgoTokenKind.String));
                    continue;
                }
                if (char.IsDigit(ch) || (ch == '-' && i + 1 < len && char.IsDigit(line[i + 1])))
                {
                    var s = i++;
                    while (i < len && (char.IsDigit(line[i]) || line[i] is '.' or 'e' or 'E' or '+' or '-')) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Number));
                    continue;
                }
                if (char.IsLetter(ch))
                {
                    var s = i++;
                    while (i < len && char.IsLetter(line[i])) i++;
                    output.Add(new EgoSyntaxToken(s, i - s, EgoTokenKind.Keyword));
                    continue;
                }
                output.Add(new EgoSyntaxToken(i, 1, EgoTokenKind.Punctuation));
                i++;
            }
            return 0;
        }
    }

    private static int EmitSimpleString(ReadOnlySpan<char> line, int start, char quote, List<EgoSyntaxToken> output)
    {
        var i = start + 1;
        while (i < line.Length)
        {
            if (line[i] == '\\' && i + 1 < line.Length) { i += 2; continue; }
            if (line[i] == quote) { i++; break; }
            i++;
        }
        output.Add(new EgoSyntaxToken(start, i - start, EgoTokenKind.String));
        return i;
    }

    private static int EmitStringWithInterpolation(ReadOnlySpan<char> line, int start, char quote, List<EgoSyntaxToken> output)
    {
        var segStart = start;
        var i = start + 1;
        while (i < line.Length)
        {
            if (line[i] == '\\' && i + 1 < line.Length) { i += 2; continue; }
            if (line[i] == '$' && i + 1 < line.Length && line[i + 1] == '{')
            {
                if (i > segStart)
                    output.Add(new EgoSyntaxToken(segStart, i - segStart, EgoTokenKind.String));
                var iStart = i;
                i += 2;
                while (i < line.Length && line[i] != '}') i++;
                if (i < line.Length) i++;
                output.Add(new EgoSyntaxToken(iStart, i - iStart, EgoTokenKind.Interpolation));
                segStart = i;
                continue;
            }
            if (line[i] == quote)
            {
                i++;
                break;
            }
            i++;
        }
        if (i > segStart)
            output.Add(new EgoSyntaxToken(segStart, i - segStart, EgoTokenKind.String));
        return i;
    }

    private static bool IsIdentStart(char c) => char.IsLetter(c) || c == '_';
    private static bool IsIdentPart(char c) => char.IsLetterOrDigit(c) || c == '_';
    private static bool IsHex(char c) => c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');
}

public sealed class EgoDefaultCompletionProvider : IEgoCodeCompletionProvider
{
    public static readonly EgoDefaultCompletionProvider Instance = new();

    private static readonly EgoCodeCompletionItem[] EraScriptItems =
    [
        new("@EVENT", "@EVENT \"event_name\"", "DIR", "声明剧本事件入口", EgoColor.FromHex("#F472B6")),
        new("@KOJO", "@KOJO \"kojo_id\"", "DIR", "声明口上分支入口", EgoColor.FromHex("#F472B6")),
        new("@IF", "@IF duel.self_lp <= 4000", "CTRL", "条件分支开始", EgoColor.FromHex("#F59E0B")),
        new("@ELIF", "@ELIF ", "CTRL", "否则如果分支", EgoColor.FromHex("#F59E0B")),
        new("@ELSE", "@ELSE", "CTRL", "默认条件分支", EgoColor.FromHex("#F59E0B")),
        new("@ENDIF", "@ENDIF", "CTRL", "结束条件块", EgoColor.FromHex("#F59E0B")),
        new("@CHOICE", "@CHOICE \"选项文本\" -> target_branch", "DIR", "展示决斗者交互分支选项", EgoColor.FromHex("#C084FC")),
        new("@BG", "@BG \"星光决斗大厅\"", "SCN", "切换视觉小说背景场景", EgoColor.FromHex("#34D399")),
        new("@BGM", "@BGM \"assets/audio/bgm.ogg\"", "AUD", "播放或切换背景音乐", EgoColor.FromHex("#FF85B3")),
        new("@SPINE", "@SPINE speaker \"idle\" \"smile\"", "ANI", "控制 Spine 多轨立绘与表情", EgoColor.FromHex("#A3E635")),
        new("@DUEL", "@DUEL \"opponent_deck\"", "CMD", "从剧情直接发起决斗", EgoColor.FromHex("#FBBF24")),
        new("@DO", "@DO ", "VAR", "执行变量赋值或表达式", EgoColor.FromHex("#38BDF8")),
        new("@GOTO", "@GOTO \"event_name\"", "FLOW", "跳转到指定事件标签", EgoColor.FromHex("#14B8A6")),
        new("@CALL", "@CALL \"sub_event\"", "FLOW", "调用子事件并返回", EgoColor.FromHex("#14B8A6")),
        new("@JUMP", "@JUMP target_kojo", "FLOW", "跳转到指定 @KOJO 段落", EgoColor.FromHex("#14B8A6")),
        new("@RANDOM", "@RANDOM\n    [WEIGHT: 2] ", "CTRL", "按权重随机抽取口上分支", EgoColor.FromHex("#F59E0B")),
        new("@RETURN", "@RETURN true", "FLOW", "结束当前事件并返回结果", EgoColor.FromHex("#14B8A6")),
        new("also_say()", "also_say(leon, \"smile\", \"算我一个！\")", "FN", "同屏并发角色台词与双气泡合唱", EgoColor.FromHex("#F59E0B")),
        new("wait()", "wait(0.4)", "FN", "阻塞过场等待（超时自动收起对话框防闪烁）", EgoColor.FromHex("#61AFEF")),
        new("cue()", "cue(\"milestone_name\")", "FN", "广播剧情段落节点信标", EgoColor.FromHex("#14B8A6")),
        new("duel.turn", "duel.turn", "VAR", "当前决斗回合数", EgoColor.FromHex("#38BDF8")),
        new("duel.phase", "duel.phase", "VAR", "当前决斗阶段名称", EgoColor.FromHex("#38BDF8")),
        new("duel.self_lp", "duel.self_lp", "VAR", "决斗者当前生命值 LP", EgoColor.FromHex("#38BDF8")),
        new("duel.opp_lp", "duel.opp_lp", "VAR", "对手当前生命值 LP", EgoColor.FromHex("#38BDF8")),
        new("duel.hand_count", "duel.hand_count", "VAR", "决斗者当前手牌数", EgoColor.FromHex("#38BDF8")),
        new("player.name", "player.name", "VAR", "决斗者自定义档案名称", EgoColor.FromHex("#38BDF8")),
        new("player_gender()", "player_gender()", "FN", "返回决斗者当前四性别标识", EgoColor.FromHex("#61AFEF")),
        new("monster_gender()", "monster_gender(90000101)", "FN", "查询怪兽卡性别（默认 genderless）", EgoColor.FromHex("#61AFEF")),
    ];

    private static readonly EgoCodeCompletionItem[] EraConfigItems =
    [
        new("character", "character new_chara {\n    id: 1001\n    name: \"新角色\"\n    gender: female\n}", "SNIP", "声明 .erc 角色定义块", EgoColor.FromHex("#C678DD")),
        new("gender", "gender: genderless", "PROP", "四性别：male / female / futanari / genderless", EgoColor.FromHex("#67E8F9")),
        new("base", "base {\n    stamina: 1200\n    energy: 1000\n}", "BLK", "基础数值池区块", EgoColor.FromHex("#C678DD")),
        new("abilities", "abilities {\n    duel_skill: 5\n}", "BLK", "能力等级区块 (0~9)", EgoColor.FromHex("#C678DD")),
        new("visual", "visual {\n    color: \"#38BDF8\"\n    expressions: [\"normal\", \"smile\"]\n}", "BLK", "立绘与主题色配置", EgoColor.FromHex("#C678DD")),
        new("expr_portraits", "expr_portraits {\n    normal: \"assets/portraits/normal.png\"\n}", "BLK", "分表情独立立绘图片映射", EgoColor.FromHex("#C678DD")),
        new("schedule", "schedule {\n    morning: \"duel_plaza\"\n}", "BLK", "角色每日日程安排", EgoColor.FromHex("#C678DD")),
    ];

    public void CollectCompletions(
        EgoSyntaxLanguage language,
        string fullText,
        int caretOffset,
        string prefix,
        List<EgoCodeCompletionItem> results)
    {
        var source = language switch
        {
            EgoSyntaxLanguage.EraScript => EraScriptItems,
            EgoSyntaxLanguage.EraConfig => EraConfigItems,
            _ => Array.Empty<EgoCodeCompletionItem>(),
        };

        for (var i = 0; i < source.Length; i++)
        {
            ref readonly var item = ref source[i];
            if (string.IsNullOrEmpty(prefix) || item.Label.Contains(prefix, StringComparison.OrdinalIgnoreCase))
                results.Add(item);
        }
    }
}
