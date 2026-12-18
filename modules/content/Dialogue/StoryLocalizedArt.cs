using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>基础图确定所属包。语言变体只能在同一个包里选择，不参与跨包搜索。</summary>
public static class StoryLocalizedArt
{
    public const string Prefix = "art/locales/";

    public static string Scene(string id, string? locale, Func<string, bool> exists)
    {
        if (!ContentIds.Valid(id)) throw new InvalidDataException($"场景图片键无效 {id}");
        string path = $"art/scenes/{id}.png";
        return Find(path, locale, exists) ?? path;
    }

    /// <summary>在同一包、同一语言目录内优先取 WebP，再取 PNG。路径以 art/ 开头。</summary>
    public static string? FindImage(string path, Func<string, bool> exists)
    {
        if (!path.StartsWith("art/", StringComparison.Ordinal) || path.Contains("..", StringComparison.Ordinal)
            || path.Contains('\\') || path.Contains(':') || Path.GetExtension(path) is not (".png" or ".webp"))
            throw new InvalidDataException($"图片路径无效 {path}");
        string webp = Path.ChangeExtension(path, ".webp");
        if (exists(webp)) return webp;
        string png = path.EndsWith(".png", StringComparison.Ordinal) ? path : Path.ChangeExtension(path, ".png");
        return exists(png) ? png : null;
    }

    internal static string? Find(string path, string? locale, Func<string, bool> exists)
    {
        if (locale == null) return FindImage(path, exists);
        return EraResourceResolver.Resolve(path, locale, (language, key) =>
        {
            string candidate = language.Length == 0 ? key : $"{Prefix}{language}/{key[4..]}";
            return FindImage(candidate, exists);
        }, fallbackLocale: "zh");
    }

    public static void ValidateOwner(string path, IReadOnlySet<string> files)
    {
        if (!path.StartsWith(Prefix, StringComparison.Ordinal)) return;
        string[] parts = path.Split('/');
        if (parts.Length < 5 || parts[2] != EraResourceResolver.NormalizeLocale(parts[2]))
            throw new InvalidDataException($"图片语言目录需要规范的小写语言标签 {path}");
        string image = Path.GetFileNameWithoutExtension(parts[^1]);
        if (!ContentIds.Valid(image) || Path.GetExtension(path) is not (".png" or ".webp"))
            throw new InvalidDataException($"图片键无效 {path}");
        switch (parts)
        {
            case [_, _, _, "scenes", _] when FindImage($"art/scenes/{image}.png", files.Contains) != null:
                return;
            case [_, _, _, "actors", var portrait, var look, _]
                when ContentIds.Valid(portrait) && ContentIds.Valid(look)
                    && FindImage($"art/scenes/{portrait}.png", files.Contains) != null
                    && (look == "default" || FindImage(StoryPortraits.Image(portrait, look, "normal"), files.Contains) != null):
                return;
            default:
                throw new InvalidDataException($"语言变体需要同包基础立绘或场景图，非默认外观还需要 normal.webp 或 normal.png {path}");
        }
    }
}
