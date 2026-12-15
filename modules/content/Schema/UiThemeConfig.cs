using EraScript.Ast;
using EraScript.Attributes;

namespace EgoPro.Content.Schema;

[EraConfig("ui_theme")]
public sealed partial class UiThemeConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Localized = true)] public string Name { get; set; } = "";
    public string Accent { get; set; } = "";
    public string Base { get; set; } = "";
    public string Gold { get; set; } = "";

    internal static UiTheme Read(string path, ConfigDecl source, ConfigDecl display)
    {
        if (path.Split('/') is not ["data", "themes", _])
            throw new InvalidDataException($"{path} 主题须在 data/themes/ 下声明");
        if (source.Key is null or "custom" || source.Key.Length > 64 || !ContentIds.Valid(source.Key))
            throw new InvalidDataException($"{path} 主题 ID {source.Key} 无效或已保留");
        foreach (var field in source.Entries)
            if (field.Key is not ("name" or "accent" or "base" or "gold"))
                throw new InvalidDataException($"{path} 不支持主题字段 {field.Key}");

        var theme = FromConfigDecl(source, null);
        var name = ReferenceEquals(display, source) ? theme.Name : FromConfigDecl(display, null).Name;
        if (!ValidName(theme.Name) || !ValidName(name))
            throw new InvalidDataException($"{path} 请提供有效的主题名称 name");
        return new UiTheme(theme.Key, name, Color("accent", theme.Accent), Color("base", theme.Base),
            Color("gold", theme.Gold));

        static bool ValidName(string value) => !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);
        string Color(string field, string value)
        {
            if (value.Length != 7 || value[0] != '#' || !value.Skip(1).All(char.IsAsciiHexDigit))
                throw new InvalidDataException($"{path} 主题色 {field} 须使用 #RRGGBB");
            return value.ToUpperInvariant();
        }
    }
}
