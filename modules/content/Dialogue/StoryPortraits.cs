namespace EgoPro.Content;

/// <summary>只生成包内路径。调用者将 exists 限定在角色基础立绘的所属包中。</summary>
public static class StoryPortraits
{
    internal static string Image(string portrait, string appearance, string expression) =>
        $"art/actors/{portrait}/{appearance}/{expression}.png";

    // 差分只匹配制图时的同包、同外观基础图，不叠到换过构图的本地化图上。
    public static (string Texture, string? Body) ResolveLayers(string portrait, string appearance,
        string expression, Func<string, bool> exists, string? locale = null)
    {
        string image = Resolve(portrait, appearance, expression, exists, locale);
        if (expression != "normal" && !image.StartsWith(StoryLocalizedArt.Prefix, StringComparison.Ordinal)
            && image != Image(portrait, appearance, expression))
        {
            string face = Image(portrait, appearance, expression + ".face");
            if (exists(face) && exists(image)) return (face, image);
        }
        return (image, null);
    }

    public static string Resolve(string portrait, string appearance, string expression, Func<string, bool> exists,
        string? locale = null)
    {
        if (!ContentIds.Valid(portrait) || !ContentIds.Valid(appearance) || !ContentIds.Valid(expression))
            throw new InvalidDataException($"立绘、外观或表情键无效 {portrait} {appearance} {expression}");

        string normal = Image(portrait, appearance, "normal");
        // 非默认造型必须自带基础图，不能因一张表情图缺失而突然换装。
        if (appearance != "default" && !exists(normal))
            throw new InvalidDataException($"外观缺少基础图 {normal}");
        string exact = Image(portrait, appearance, expression);
        if (exact != normal && StoryLocalizedArt.Find(exact, locale, exists) is { } match) return match;
        if (StoryLocalizedArt.Find(normal, locale, exists) is { } fallback) return fallback;
        return locale == null ? $"art/scenes/{portrait}.png" : StoryLocalizedArt.Scene(portrait, locale, exists);
    }
}
