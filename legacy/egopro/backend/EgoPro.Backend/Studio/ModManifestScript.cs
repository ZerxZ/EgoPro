using EgoPro.Backend.Scripting;
using System.Text;
using System.Text.Json;

namespace EgoPro.Backend.Studio;

/// <summary>Mod 根目录的声明文件。扫描、工坊、导出统一使用这一份定义。</summary>
public static class ModManifestScript
{
    public const string FileName = "mod.ers";
    internal const string LegacyName = "mod.json";

    public static StudioModManifest Parse(string source)
    {
        var result = new StudioModManifest();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var call in EraLiteralCall.Read(source, FileName))
        {
            if (seen.Count == 0 && call.Name != "mod") throw call.Error("第一条必须是 mod(\"id\")。");
            if (!seen.Add(call.Name) && call.Name is not ("add_dependency" or "add_tag"))
                throw call.Error("重复声明。");
            switch (call.Name)
            {
                case "mod": result.Id = call.Text(); break;
                case "set_name": result.Name = call.Text(); break;
                case "set_author": result.Author = call.Text(); break;
                case "set_description": result.Description = call.Text(); break;
                case "set_version": result.Version = call.Text(); break;
                case "set_kind": result.Kind = call.Text(); break;
                case "set_api_version": result.ApiVersion = call.Text(); break;
                case "set_enabled": result.Enabled = call.Flag(); break;
                case "set_bundle": result.Bundle = call.Flag(); break;
                case "set_load_order": result.LoadOrder = call.Number(); break;
                case "add_dependency": result.Dependencies.Add(call.Text()); break;
                case "add_tag": result.Tags.Add(call.Text()); break;
                default: throw call.Error("未知的清单声明。");
            }
        }
        if (!seen.Contains("mod") || string.IsNullOrWhiteSpace(result.Id)
            || !seen.Contains("set_name") || string.IsNullOrWhiteSpace(result.Name))
            throw new InvalidDataException("mod.ers 需要非空的 mod 和 set_name。");
        return result;
    }

    public static string Format(StudioModManifest mod)
    {
        var text = new StringBuilder();
        void Line(string name, string value) => text.Append(name).Append('(').Append(value).Append(")\n");
        void Field(string name, string value) =>
            Line(name, "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                .Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"");
        Field("mod", mod.Id);
        Field("set_name", mod.Name);
        Field("set_version", mod.Version);
        Field("set_author", mod.Author);
        Field("set_description", mod.Description);
        Field("set_kind", mod.Kind);
        Field("set_api_version", mod.ApiVersion);
        Line("set_load_order", mod.LoadOrder.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Line("set_enabled", mod.Enabled ? "true" : "false");
        Line("set_bundle", mod.Bundle ? "true" : "false");
        foreach (string dep in mod.Dependencies) Field("add_dependency", dep);
        foreach (string tag in mod.Tags) Field("add_tag", tag);
        return text.ToString();
    }

    internal static StudioModManifest Read(string file, string source, JsonSerializerOptions options)
    {
        if (file.Equals(FileName, StringComparison.OrdinalIgnoreCase)) return Parse(source);
        var mod = JsonSerializer.Deserialize<StudioModManifest>(source, options)
            ?? throw new InvalidDataException("旧清单为空。");
        if (mod.Dependencies == null || mod.Tags == null || mod.Author == null || mod.Description == null
            || mod.Version == null || mod.Kind == null || mod.ApiVersion == null)
            throw new InvalidDataException("旧清单的字段不能为 null。");
        return mod;
    }
}
