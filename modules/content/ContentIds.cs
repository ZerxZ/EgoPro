namespace EgoPro.Content;

internal static class ContentIds
{
    public static bool Valid(string id) => id.Length > 0 && char.IsAsciiLetterLower(id[0])
        && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
}
