using EraScript.Kojo;
using EraScript.Localization;
using System.Text.Json;

namespace EgoPro.Content;

/// <summary>只接收宿主从同一内容包枚举的相对路径和文本，语言文件不能指定要挂载的目录。</summary>
public sealed class PackLanguages
{
    private readonly Dictionary<string, (string Package, string Source)> _owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, List<ParaTranzEntry>>> _entries = new(StringComparer.Ordinal);
    private readonly HashSet<string> _packages = new(StringComparer.Ordinal);

    internal const string FallbackLocale = "zh";

    public StoryLocalization Open(string? locale) => new(this, locale);
    public StoryLocalization ForExport(string package) => new(this, null, package);

    public static IEnumerable<string> FilesFor(string locale) =>
        EraResourceResolver.LanguageChain(locale, FallbackLocale).Where(tag => tag.Length != 0).Select(tag => tag + ".json");

    public void Include(string package, IEnumerable<string> sources, IReadOnlyDictionary<string, string> files)
    {
        if ((package != "@base" && !ContentIds.Valid(package)) || _packages.Contains(package))
            throw new InvalidDataException($"语言包所属项目无效或重复 {package}");
        var owned = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in sources)
        {
            if (!path.EndsWith(".erk", StringComparison.Ordinal) && !path.EndsWith(".erc", StringComparison.Ordinal)) continue;
            string mounted = ContentAddons.MountedPath(package, path);
            if (_owners.ContainsKey(mounted) || !owned.TryAdd(path, mounted))
                throw new InvalidDataException($"语言资源来源重复 {path}");
        }

        // 全包通过后才登记归属，拒绝的包不能留下部分词条或占用路径。
        var pending = new Dictionary<string, Dictionary<string, List<ParaTranzEntry>>>(StringComparer.Ordinal);
        foreach (var (file, json) in files)
        {
            string tag = Path.GetFileNameWithoutExtension(file);
            if (file != tag + ".json" || tag != EraResourceResolver.NormalizeLocale(tag))
                throw new InvalidDataException($"{package}/localization/{file} 需要小写语言标签和 .json 扩展名");
            foreach (var item in Read(json, $"{package}/localization/{file}"))
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Key) || item.Original == null || item.Translation == null)
                    throw new InvalidDataException($"{package}/localization/{file} 词条缺少 key、original 或 translation");
                int separator = item.Key.IndexOf(':');
                if (separator <= 0 || !owned.TryGetValue(item.Key[..separator], out string? path))
                    throw new InvalidDataException($"{package}/localization/{file} 只能翻译同包源码 {item.Key}");
                if (!pending.TryGetValue(path, out var variants)) pending.Add(path, variants = new(StringComparer.Ordinal));
                if (!variants.TryGetValue(tag, out var items)) variants.Add(tag, items = []);
                items.Add(item);
            }
        }
        _packages.Add(package);
        foreach (var (source, mounted) in owned) _owners.Add(mounted, (package, source));
        foreach (var (path, variants) in pending) _entries.Add(path, variants);
    }

    private static IReadOnlyList<ParaTranzEntry> Read(string json, string file)
    {
        try
        {
            if (!json.AsSpan().TrimStart().StartsWith("[", StringComparison.Ordinal))
                throw new InvalidDataException($"{file} 需要 ParaTranz JSON 数组");
            return ParaTranzExtractor.FromJson(json);
        }
        catch (JsonException ex) { throw new InvalidDataException($"{file} 语言文件无效，{ex.Message}", ex); }
    }

    internal IEnumerable<string> Paths => _entries.Keys;
    internal bool HasTranslations(string path) => _entries.ContainsKey(path);
    /// <summary>按挂载后的源码路径查原始包 ID，无译文的源码也有归属。</summary>
    public string? Owner(string path) => _owners.GetValueOrDefault(path).Package;
    internal string SourcePath(string path) => _owners.TryGetValue(path, out var owner) ? owner.Source : path;
    internal IEnumerable<KeyValuePair<string, List<ParaTranzEntry>>> Variants(string path) =>
        _entries.TryGetValue(path, out var entries) ? entries : [];
}
