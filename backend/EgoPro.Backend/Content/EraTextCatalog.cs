using System.Globalization;
using System.Text.RegularExpressions;
using EraScript.Attributes;

namespace EgoPro.Backend.Content;

[EraConfig("ui_text", Description = "界面、提示和叙事的原文。使用稳定 ID 和 {name} 命名占位。")]
public sealed partial class EgoUiTextErcConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public string Text { get; set; } = "";
}

public sealed partial class EraGameContentSnapshot
{
    public IReadOnlyDictionary<string, string> Texts { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private ExternalLocalizationManager? _translations;

    // 不把某个玩家的语言设置写入共享的默认内容缓存。
    public EraGameContentSnapshot WithLocalization(ExternalLocalizationManager translations)
    {
        var view = (EraGameContentSnapshot)MemberwiseClone();
        view._translations = translations;
        return view;
    }

    public string UiText(string key, string? fallback = null) =>
        _translations?.LookupCurrentLanguage(key) ?? Texts.GetValueOrDefault(key) ?? fallback ?? key;

    public string FormatText(string key, params (string Key, object? Value)[] values)
    {
        string template = UiText(key);
        if (values.Length == 0 || !template.Contains('{')) return template;
        // 单遍插值。玩家名称中的括号、美元符号等始终按原样显示。
        return Placeholder().Replace(template, match =>
        {
            string name = match.Groups[1].Value;
            foreach (var (token, value) in values)
                if (token == name) return Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
            return match.Value;
        });
    }

    [GeneratedRegex(@"\{([a-zA-Z0-9_]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
}
