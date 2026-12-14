using System.Globalization;
using System.Text;

namespace EgoPro.Profiles;

public static class DuelistName
{
    // 按用户眼中的字素计数，组合音标或带肤色的表情各占一格。
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl) ||
            value.AsSpan().ContainsAny('\u2028', '\u2029'))
            return null;

        string name;
        try { name = value.Trim().Normalize(); }
        catch (ArgumentException) { return null; }

        if (new StringInfo(name).LengthInTextElements is < 1 or > 12) return null;
        return name.EnumerateRunes().Any(rune => !Rune.IsWhiteSpace(rune) &&
            Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Format or UnicodeCategory.NonSpacingMark))
            ? name : null;
    }
}
