using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using EgoPro.Backend;
using EgoPro.Backend.Content;

// 与运行时共用配置解析器和语言包加载器，不启动 Godot，不打开存档。
if (args.Length is < 1 or > 2 || !Directory.Exists(Path.Combine(args[0], "data")))
{
    Console.Error.WriteLine("dotnet run --project backend/EgoPro.TextCatalog -- <项目目录> [新建模板.json]");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var catalog = EraGameContentRegistry.LoadFromDirectories([Path.Combine(root, "data")]);
var source = SourceStrings.Collect(catalog);
var errors = new List<string>(catalog.Diagnostics);
var languageDir = Path.Combine(root, "localization");
var inputs = Directory.Exists(languageDir)
    ? Directory.EnumerateFiles(languageDir, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList()
    : [];
var tables = new ExternalLocalizationManager().ReloadFromFiles(inputs, root);
var placeholders = new Regex(@"\{([a-zA-Z0-9_]+)\}");
string[] Names(string value) => placeholders.Matches(value)
    .Select(m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal).ToArray();

foreach (var (locale, translations) in tables.TablesByLocale)
{
    int covered = 0;
    foreach (var (key, value) in translations)
    {
        if (!source.TryGetValue(key, out string? original) || string.IsNullOrEmpty(value)) continue;
        covered++;
        if (!Names(original).SequenceEqual(Names(value)))
            errors.Add($"{locale} / {key} 占位符不匹配，原文 [{string.Join(", ", Names(original))}]，译文 [{string.Join(", ", Names(value))}]");
    }
    Console.WriteLine($"{locale}   {covered}/{source.Count} 已译");
}

var literal = new Regex("""(?:\bStory\.text|\bViewText\.(?:Get|Format)|\bBackendBridge\.(?:ui_text|format_ui_text)|\b(?:UiText|FormatText))\(\s*"([a-zA-Z0-9_.-]+)"\s*([,)])""");
foreach (string folder in new[] { "bridge", "frontend", "backend/EgoPro.Backend", "scripts" })
{
    string dir = Path.Combine(root, folder);
    if (!Directory.Exists(dir)) continue;
    foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
    {
        if (Path.GetExtension(file) is not (".gd" or ".cs" or ".ers" or ".erk") || file.Split(Path.DirectorySeparatorChar).Any(d => d is "obj" or "bin")) continue;
        int n = 0;
        foreach (string line in File.ReadLines(file))
        {
            n++;
            foreach (Match m in literal.Matches(line))
            {
                if (m.Value.StartsWith("UiText(", StringComparison.Ordinal) && m.Groups[2].Value == ",") continue;
                string key = m.Groups[1].Value;
                if (!catalog.Texts.ContainsKey(key))
                    errors.Add($"{Path.GetRelativePath(root, file)}:{n} 缺少 {key}");
            }
        }
    }
}

Console.WriteLine($"{source.Count} 条原文，其中 {catalog.Texts.Count} 条 ui_text，{errors.Count} 项问题");
foreach (string error in errors) Console.Error.WriteLine(error);
if (errors.Count != 0) return 1;
if (args.Length == 2)
{
    string output = Path.GetFullPath(args[1]);
    if (File.Exists(output))
    {
        Console.Error.WriteLine($"模板已存在，请指定新文件 {output}");
        return 2;
    }
    var entries = source.OrderBy(t => t.Key, StringComparer.Ordinal)
        .Select(t => new { key = t.Key, original = t.Value, translation = "", stage = 0 });
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    using var stream = new FileStream(output, FileMode.CreateNew);
    JsonSerializer.Serialize(stream, entries, new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true
    });
    Console.WriteLine(output);
}
return 0;
