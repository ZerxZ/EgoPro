namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
    private static void FindMatchingBracket(string text, int caret, out int idxA, out int idxB)
    {
        idxA = -1;
        idxB = -1;
        if (text.Length == 0) return;

        var probe = -1;
        if (caret > 0 && IsBracket(text[caret - 1])) probe = caret - 1;
        else if (caret < text.Length && IsBracket(text[caret])) probe = caret;
        if (probe < 0) return;

        var ch = text[probe];
        var (target, dir) = ch switch
        {
            '(' => (')', 1),
            '[' => (']', 1),
            '{' => ('}', 1),
            ')' => ('(', -1),
            ']' => ('[', -1),
            '}' => ('{', -1),
            _ => ('\0', 0),
        };
        if (dir == 0) return;

        var depth = 0;
        var limit = Math.Min(text.Length, 4000);
        for (var step = 0; step < limit; step++)
        {
            var i = probe + step * dir;
            if (i < 0 || i >= text.Length) break;
            if (text[i] == ch) depth++;
            else if (text[i] == target)
            {
                depth--;
                if (depth == 0)
                {
                    idxA = probe;
                    idxB = i;
                    return;
                }
            }
        }
    }

    private static int CountLeadingSpaces(ReadOnlySpan<char> line, int tabSize)
    {
        var cols = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == ' ') cols++;
            else if (line[i] == '\t') cols += Math.Max(1, tabSize);
            else break;
        }
        return cols;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
    private static bool IsBracket(char c) => c is '(' or ')' or '[' or ']' or '{' or '}';
    private static bool IsBracketPair(char open, char close) =>
        (open == '(' && close == ')') || (open == '[' && close == ']') || (open == '{' && close == '}') ||
        (open == '"' && close == '"') || (open == '\'' && close == '\'');

    private static char GetClosingPair(char open) => open switch
    {
        '(' => ')',
        '[' => ']',
        '{' => '}',
        '"' => '"',
        '\'' => '\'',
        _ => '\0',
    };
}
