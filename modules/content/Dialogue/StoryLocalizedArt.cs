using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>基础图确定所属包。语言变体只能在同一个包里选择，不参与跨包搜索。</summary>
public static class StoryLocalizedArt
{
    public const string Prefix = "art/locales/";

    public static string Scene(string id, string locale, Func<string, bool> exists)
    {
        if (!ContentIds.Valid(id)) throw new InvalidDataException($"场景图片键无效 {id}");
        string path = $"art/scenes/{id}.png";
        return Find(path, locale, exists) ?? path;
    }

    internal static string? Find(string path, string? locale, Func<string, bool> exists)
    {
        if (locale == null) return exists(path) ? path : null;
        return EraResourceResolver.Resolve(path, locale, (language, key) =>
        {
            string candidate = language.Length == 0 ? key : $"{Prefix}{language}/{key[4..]}";
            return exists(candidate) ? candidate : null;
        }, fallbackLocale: "zh");
    }

    public static void ValidateOwner(string path, IReadOnlySet<string> files)
    {
        if (!path.StartsWith(Prefix, StringComparison.Ordinal)) return;
        string[] parts = path.Split('/');
        if (parts.Length < 5 || parts[2] != EraResourceResolver.NormalizeLocale(parts[2]))
            throw new InvalidDataException($"图片语言目录需要规范的小写语言标签 {path}");
        string image = Path.GetFileNameWithoutExtension(parts[^1]);
        if (!ContentIds.Valid(image)) throw new InvalidDataException($"图片键无效 {path}");
        switch (parts)
        {
            case [_, _, _, "scenes", _] when files.Contains($"art/scenes/{image}.png"):
                return;
            case [_, _, _, "actors", var portrait, var look, _]
                when ContentIds.Valid(portrait) && ContentIds.Valid(look) && files.Contains($"art/scenes/{portrait}.png")
                    && (look == "default" || files.Contains(StoryPortraits.Image(portrait, look, "normal"))):
                return;
            default:
                throw new InvalidDataException($"语言变体需要同包基础立绘或场景图，非默认外观还需要 normal.png {path}");
        }
    }
}
