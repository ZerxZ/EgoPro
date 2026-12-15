using EraScript.Ast;
using EraScript.Config;
using EraScript.Localization;

namespace EgoPro.Content;

/// <summary>整份 ERC 一次绑定，允许多个角色、活动和旧版界面键共存。只使用明示可译的字段。</summary>
internal static class ConfigTexts
{
    internal static Func<ConfigDecl, ConfigDecl> Bind(StoryLocalization languages, string path,
        IEnumerable<ConfigDecl> declarations, Func<string, EraConfigKindDescriptor?> schema)
    {
        if (!languages.NeedsSource(path)) return static source => source;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in declarations)
        {
            Visit(source, (key, text) =>
            {
                if (!values.TryAdd(key, text)) throw new InvalidDataException($"{path} 重复的文本键 {key}");
                return null;
            });
        }
        var translate = languages.Bind(path, values);
        return source => Visit(source, (key, _) => translate(key));

        ConfigDecl Visit(ConfigDecl source, Func<string, string, string?> map)
        {
            if (schema(source.Kind) is not { } descriptor) return source;
            return EraConfigLocalization.Map(source, descriptor, (field, text) =>
            {
                string key = source.Kind == "ui_text" ? "text." + source.Key : $"{source.Kind}.{source.Key}.{field}";
                return map(key, text.Value);
            }, includeConventions: false);
        }
    }
}
