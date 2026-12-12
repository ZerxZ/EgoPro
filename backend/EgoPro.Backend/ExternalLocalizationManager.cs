using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace EgoPro.Backend;

public sealed record LocalizationSourceInfo(
    string DisplayPath,
    string Kind,
    IReadOnlyList<string> Locales,
    int EntryCount);

public sealed record LocalizationSnapshot(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> TablesByLocale,
    IReadOnlyList<LocalizationSourceInfo> Sources,
    int LooseFileCount,
    int ZipPackCount,
    int TotalEntryCount)
{
    public static LocalizationSnapshot Empty { get; } = new(
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase),
        [],
        0,
        0,
        0);
}

/// <summary>
/// 纯 C# 外部工程本地化（i18n）管理器（零 Godot 依赖）：
/// <list type="bullet">
///   <item>扫描 <c>localization/</c> 与 <c>mods/*/localization/</c>，同时原生支持散文件与 <c>.zip</c> 语言压缩包；</item>
///   <item>支持 ParaTranz JSON、扁平 Key-Value JSON、GNU Gettext <c>.po</c> 与多语种 <c>.csv</c>/<c>.tsv</c>；</item>
///   <item>支持热重载无锁快照切换、动态语种切换（如 <c>zh-CN</c> / <c>en-US</c> / <c>ja-JP</c>）与一键导出 <c>.zip</c> 语言包。</item>
/// </list>
/// </summary>
public sealed class ExternalLocalizationManager
{
    private static readonly HashSet<string> s_supportedDataExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".json", ".po", ".csv", ".tsv",
    };

    private volatile LocalizationSnapshot _snapshot = LocalizationSnapshot.Empty;
    private volatile string _activeLocale;

    public ExternalLocalizationManager(string initialLocale = "zh-CN")
    {
        _activeLocale = NormalizeLocale(initialLocale);
    }

    public string ActiveLocale => _activeLocale;
    public LocalizationSnapshot Snapshot => _snapshot;

    public int LoadedSourceCount => _snapshot.Sources.Count;
    public int LooseFileCount => _snapshot.LooseFileCount;
    public int ZipPackCount => _snapshot.ZipPackCount;
    public int TotalEntryCount => _snapshot.TotalEntryCount;

    public void SetLocale(string? locale)
    {
        _activeLocale = NormalizeLocale(locale);
    }

    public IReadOnlyList<string> GetAvailableLocales()
    {
        LocalizationSnapshot snap = _snapshot;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "zh-CN" };
        foreach (string loc in snap.TablesByLocale.Keys)
            set.Add(loc);
        set.Add(_activeLocale);
        return set.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public string Translate(string key, string? fallback = null, string? explicitLocale = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        LocalizationSnapshot snap = _snapshot;
        string target = NormalizeLocale(explicitLocale ?? _activeLocale);

        if (LookupLanguage(snap, target, key) is { } translated) return translated;

        // 3. 标准回退链：en-US -> zh-CN
        if (!target.Equals("en-US", StringComparison.OrdinalIgnoreCase) && TryLookup(snap, "en-US", key, out string val))
            return val;
        if (!target.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) && TryLookup(snap, "zh-CN", key, out val))
            return val;

        return !string.IsNullOrEmpty(fallback) ? fallback! : key;
    }

    // .erc 已经提供原文，缺译时不应误用另一种语言的译文。
    internal string? LookupCurrentLanguage(string key) => LookupLanguage(_snapshot, _activeLocale, key);

    private static string? LookupLanguage(LocalizationSnapshot snap, string target, string key)
    {
        if (TryLookup(snap, target, key, out var exact)) return exact;
        int separator = target.IndexOf('-');
        ReadOnlySpan<char> prefix = separator < 0 ? target : target.AsSpan(0, separator);
        foreach (var (locale, table) in snap.TablesByLocale)
        {
            if (locale.Length < prefix.Length || (locale.Length > prefix.Length && locale[prefix.Length] != '-')) continue;
            if (locale.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && table.TryGetValue(key, out string? value) && !string.IsNullOrEmpty(value)) return value;
        }
        return null;
    }

    public IReadOnlyDictionary<string, string> GetEntriesForLocale(string? locale = null)
    {
        LocalizationSnapshot snap = _snapshot;
        string target = NormalizeLocale(locale ?? _activeLocale);
        if (snap.TablesByLocale.TryGetValue(target, out IReadOnlyDictionary<string, string>? table))
            return table;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 从一组有序本地化路径（散文件与 <c>.zip</c> 压缩包）重新加载全部词条；后加载项自动覆写先加载项（支持 Mod 覆盖）。
    /// </summary>
    public LocalizationSnapshot ReloadFromFiles(IReadOnlyList<string> localizationFiles, string? displayBaseDir = null)
    {
        var mutableTables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var sources = new List<LocalizationSourceInfo>();
        int looseCount = 0;
        int zipCount = 0;

        foreach (string path in localizationFiles)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                continue;

            string displayPath = string.IsNullOrWhiteSpace(displayBaseDir)
                ? Path.GetFileName(path)
                : Path.GetRelativePath(displayBaseDir, path).Replace('\\', '/');
            string ext = Path.GetExtension(path);

            if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                LoadZipPack(path, displayPath, mutableTables, sources);
                zipCount++;
            }
            else if (s_supportedDataExts.Contains(ext))
            {
                string? inferredLocale = InferLocaleFromPath(displayPath, Path.GetFileNameWithoutExtension(path));
                string content;
                try { content = File.ReadAllText(path, Encoding.UTF8); }
                catch { continue; }

                var touchedLocales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int added = ParseTextContent(ext, content, inferredLocale, mutableTables, touchedLocales);
                if (added > 0 || touchedLocales.Count > 0)
                {
                    sources.Add(new LocalizationSourceInfo(
                        displayPath,
                        ext.TrimStart('.').ToLowerInvariant(),
                        touchedLocales.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                        added));
                }
                looseCount++;
            }
        }

        int totalEntries = 0;
        var frozen = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, Dictionary<string, string>> kv in mutableTables)
        {
            totalEntries += kv.Value.Count;
            frozen[kv.Key] = kv.Value;
        }

        var next = new LocalizationSnapshot(frozen, sources, looseCount, zipCount, totalEntries);
        _snapshot = next;
        return next;
    }

    /// <summary>
    /// 一键将指定语种（或整个 <c>localization/</c> 目录下的散文件）打包为标准可分发的 <c>.zip</c> 本地化语言包。
    /// </summary>
    public static (bool Success, string OutputPath, int FileCount, string Message) ExportLocaleToZip(
        string localizationRoot,
        string? locale,
        string outputZipPath)
    {
        if (string.IsNullOrWhiteSpace(localizationRoot) || !Directory.Exists(localizationRoot))
            return (false, outputZipPath, 0, $"本地化目录不存在：{localizationRoot}");

        string normalizedLocale = string.IsNullOrWhiteSpace(locale) ? "all" : NormalizeLocale(locale);
        string fullOut = Path.GetFullPath(outputZipPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOut)!);

        var filesToPack = new List<(string FullPath, string EntryName)>();
        if (normalizedLocale == "all")
        {
            foreach (string file in Directory.EnumerateFiles(localizationRoot, "*", SearchOption.AllDirectories)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string ext = Path.GetExtension(file);
                if (!s_supportedDataExts.Contains(ext))
                    continue;
                string rel = Path.GetRelativePath(localizationRoot, file).Replace('\\', '/');
                filesToPack.Add((file, rel));
            }
        }
        else
        {
            string localeDir = Path.Combine(localizationRoot, normalizedLocale);
            if (Directory.Exists(localeDir))
            {
                foreach (string file in Directory.EnumerateFiles(localeDir, "*", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (!s_supportedDataExts.Contains(Path.GetExtension(file)))
                        continue;
                    string rel = Path.GetRelativePath(localizationRoot, file).Replace('\\', '/');
                    filesToPack.Add((file, rel));
                }
            }

            // 顶层多语种 CSV/TSV 与同名文件也一并收入
            foreach (string file in Directory.EnumerateFiles(localizationRoot, "*", SearchOption.TopDirectoryOnly)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string ext = Path.GetExtension(file);
                string stem = Path.GetFileNameWithoutExtension(file);
                if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".tsv", StringComparison.OrdinalIgnoreCase) ||
                    (s_supportedDataExts.Contains(ext) && NormalizeLocale(stem).Equals(normalizedLocale, StringComparison.OrdinalIgnoreCase)))
                {
                    filesToPack.Add((file, Path.GetFileName(file)));
                }
            }
        }

        if (filesToPack.Count == 0)
            return (false, fullOut, 0, $"未找到可打包的本地化文件（目标语种：{normalizedLocale}）。");

        if (File.Exists(fullOut))
            File.Delete(fullOut);

        using (ZipArchive zip = ZipFile.Open(fullOut, ZipArchiveMode.Create))
        {
            ZipArchiveEntry manifestEntry = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
            using (var sw = new StreamWriter(manifestEntry.Open(), new UTF8Encoding(false)))
            {
                string manifestJson = JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["schema_version"] = 1,
                    ["format"] = "egopro_localization_pack",
                    ["locale"] = normalizedLocale,
                    ["created_utc"] = DateTime.UtcNow.ToString("O"),
                    ["files"] = filesToPack.Select(static f => f.EntryName).ToArray(),
                }, new JsonSerializerOptions { WriteIndented = true });
                sw.Write(manifestJson);
            }

            foreach ((string fullPath, string entryName) in filesToPack)
            {
                zip.CreateEntryFromFile(fullPath, entryName, CompressionLevel.Optimal);
            }
        }

        return (true, fullOut, filesToPack.Count, $"已打包 {filesToPack.Count} 个本地化文件 -> {Path.GetFileName(fullOut)}");
    }

    public static string NormalizeLocale(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "zh-CN";

        string cleaned = raw.Trim().Replace('_', '-');
        return cleaned.ToLowerInvariant() switch
        {
            "zh" or "zh-cn" or "zh-hans" or "cn" or "chs" => "zh-CN",
            "zh-tw" or "zh-hant" or "zh-hk" or "cht" => "zh-TW",
            "en" or "en-us" or "us" => "en-US",
            "en-gb" or "uk" => "en-GB",
            "ja" or "ja-jp" or "jp" => "ja-JP",
            "ko" or "ko-kr" or "kr" => "ko-KR",
            _ => cleaned,
        };
    }

    private static bool TryLookup(LocalizationSnapshot snap, string locale, string key, out string value)
    {
        value = string.Empty;
        if (snap.TablesByLocale.TryGetValue(locale, out IReadOnlyDictionary<string, string>? table) &&
            table.TryGetValue(key, out string? found) &&
            !string.IsNullOrEmpty(found))
        {
            value = found;
            return true;
        }
        return false;
    }

    private static void LoadZipPack(
        string zipPath,
        string displayPath,
        Dictionary<string, Dictionary<string, string>> mutableTables,
        List<LocalizationSourceInfo> sources)
    {
        try
        {
            using ZipArchive archive = ZipFile.OpenRead(zipPath);

            // 1. 先检查 zip 内是否有 manifest.json 声明默认语种
            string? zipDefaultLocale = InferLocaleFromFileStem(Path.GetFileNameWithoutExtension(zipPath));
            ZipArchiveEntry? manifestEntry = archive.Entries.FirstOrDefault(static e =>
                e.FullName.Equals("manifest.json", StringComparison.OrdinalIgnoreCase) ||
                e.Name.Equals("manifest.json", StringComparison.OrdinalIgnoreCase));
            if (manifestEntry is not null)
            {
                try
                {
                    using var sr = new StreamReader(manifestEntry.Open(), Encoding.UTF8);
                    using JsonDocument doc = JsonDocument.Parse(sr.ReadToEnd());
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (doc.RootElement.TryGetProperty("locale", out JsonElement locEl) && locEl.ValueKind == JsonValueKind.String)
                        {
                            string locStr = locEl.GetString() ?? "";
                            if (!string.IsNullOrWhiteSpace(locStr) && !locStr.Equals("all", StringComparison.OrdinalIgnoreCase))
                                zipDefaultLocale = NormalizeLocale(locStr);
                        }
                        else if (doc.RootElement.TryGetProperty("default_locale", out JsonElement defEl) && defEl.ValueKind == JsonValueKind.String)
                        {
                            zipDefaultLocale = NormalizeLocale(defEl.GetString());
                        }
                    }
                }
                catch
                {
                }
            }

            var touchedLocales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int addedTotal = 0;

            foreach (ZipArchiveEntry entry in archive.Entries.OrderBy(static e => e.FullName, StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(entry.Name))
                    continue; // 目录项
                if (entry.Name.Equals("manifest.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                string ext = Path.GetExtension(entry.Name);
                if (!s_supportedDataExts.Contains(ext))
                    continue;

                string? inferredLocale = InferLocaleFromPath(entry.FullName, Path.GetFileNameWithoutExtension(entry.Name))
                                         ?? zipDefaultLocale;

                string content;
                using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                    content = sr.ReadToEnd();

                addedTotal += ParseTextContent(ext, content, inferredLocale, mutableTables, touchedLocales);
            }

            sources.Add(new LocalizationSourceInfo(
                displayPath,
                "zip",
                touchedLocales.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                addedTotal));
        }
        catch
        {
            // 跳过损坏的 zip 文件，不影响其他语言包热重载
        }
    }

    private static int ParseTextContent(
        string ext,
        string content,
        string? inferredLocale,
        Dictionary<string, Dictionary<string, string>> tables,
        HashSet<string> touchedLocales)
    {
        return ext.ToLowerInvariant() switch
        {
            ".json" => ParseJsonContent(content, inferredLocale, tables, touchedLocales),
            ".po" => ParsePoContent(content, inferredLocale, tables, touchedLocales),
            ".csv" => ParseDelimitedContent(content, ',', inferredLocale, tables, touchedLocales),
            ".tsv" => ParseDelimitedContent(content, '\t', inferredLocale, tables, touchedLocales),
            _ => 0,
        };
    }

    private static int ParseJsonContent(
        string content,
        string? inferredLocale,
        Dictionary<string, Dictionary<string, string>> tables,
        HashSet<string> touchedLocales)
    {
        int count = 0;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(content, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });

            JsonElement root = doc.RootElement;
            string locale = NormalizeLocale(inferredLocale);

            // 格式 A: ParaTranz JSON 数组 [ { "key": "...", "original": "...", "translation": "..." }, ... ]
            if (root.ValueKind == JsonValueKind.Array)
            {
                Dictionary<string, string> target = GetOrAddLocaleTable(tables, locale);
                foreach (JsonElement item in root.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    string key = item.TryGetProperty("key", out JsonElement k) && k.ValueKind == JsonValueKind.String
                        ? k.GetString() ?? ""
                        : "";
                    if (string.IsNullOrWhiteSpace(key)) continue;

                    string translation = item.TryGetProperty("translation", out JsonElement t) && t.ValueKind == JsonValueKind.String
                        ? t.GetString() ?? ""
                        : "";
                    if (string.IsNullOrEmpty(translation))
                        continue; // 未翻译词条留空，以便自动回退

                    target[key] = translation;
                    count++;
                }
                if (count > 0) touchedLocales.Add(locale);
                return count;
            }

            if (root.ValueKind != JsonValueKind.Object)
                return 0;

            // 格式 B: 结构化语言对象 { "locale": "ja-JP", "entries": { "ui.play": "..." } }
            if (root.TryGetProperty("entries", out JsonElement entriesEl) && entriesEl.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("locale", out JsonElement locEl) && locEl.ValueKind == JsonValueKind.String)
                    locale = NormalizeLocale(locEl.GetString());
                Dictionary<string, string> target = GetOrAddLocaleTable(tables, locale);
                foreach (JsonProperty prop in entriesEl.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string val = prop.Value.GetString() ?? "";
                        if (!string.IsNullOrEmpty(val))
                        {
                            target[prop.Name] = val;
                            count++;
                        }
                    }
                }
                if (count > 0) touchedLocales.Add(locale);
                return count;
            }

            // 格式 C: 扁平 Key-Value JSON { "ui.play": "Play", ... }（忽略以 _ 或 $ 开头的元数据字段）
            Dictionary<string, string> flatTarget = GetOrAddLocaleTable(tables, locale);
            foreach (JsonProperty prop in root.EnumerateObject())
            {
                if (prop.Name.StartsWith('_') || prop.Name.StartsWith('$'))
                    continue;
                if (prop.Name.Equals("locale", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.String)
                    continue;
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    string val = prop.Value.GetString() ?? "";
                    if (!string.IsNullOrEmpty(val))
                    {
                        flatTarget[prop.Name] = val;
                        count++;
                    }
                }
            }
            if (count > 0) touchedLocales.Add(locale);
        }
        catch
        {
        }

        return count;
    }

    private static int ParsePoContent(
        string content,
        string? inferredLocale,
        Dictionary<string, Dictionary<string, string>> tables,
        HashSet<string> touchedLocales)
    {
        string locale = NormalizeLocale(inferredLocale);
        string? detectedHeaderLocale = null;

        string? curCtx = null;
        string? curId = null;
        string? curStr = null;
        string activeField = "";

        var pendingEntries = new List<(string Key, string Value)>();

        void FlushEntry()
        {
            if (curId is not null && curStr is not null)
            {
                if (curId.Length == 0)
                {
                    // PO Header Block: 解析 Language: ja-JP
                    foreach (string line in curStr.Split('\n'))
                    {
                        if (line.StartsWith("Language:", StringComparison.OrdinalIgnoreCase))
                        {
                            string rawLang = line["Language:".Length..].Trim();
                            if (!string.IsNullOrWhiteSpace(rawLang))
                                detectedHeaderLocale = NormalizeLocale(rawLang);
                        }
                    }
                }
                else if (curStr.Length > 0)
                {
                    string key = !string.IsNullOrWhiteSpace(curCtx) ? curCtx! : curId;
                    pendingEntries.Add((key, curStr));
                }
            }

            curCtx = null;
            curId = null;
            curStr = null;
            activeField = "";
        }

        foreach (string rawLine in content.Replace("\r\n", "\n").Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                FlushEntry();
                continue;
            }
            if (line.StartsWith('#'))
                continue;

            if (line.StartsWith("msgctxt ", StringComparison.Ordinal))
            {
                if (curStr is not null) FlushEntry();
                curCtx = UnquotePoString(line["msgctxt ".Length..]);
                activeField = "msgctxt";
            }
            else if (line.StartsWith("msgid ", StringComparison.Ordinal))
            {
                if (curStr is not null) FlushEntry();
                curId = UnquotePoString(line["msgid ".Length..]);
                activeField = "msgid";
            }
            else if (line.StartsWith("msgstr ", StringComparison.Ordinal))
            {
                curStr = UnquotePoString(line["msgstr ".Length..]);
                activeField = "msgstr";
            }
            else if (line.StartsWith('"'))
            {
                string part = UnquotePoString(line);
                if (activeField == "msgctxt") curCtx = (curCtx ?? "") + part;
                else if (activeField == "msgid") curId = (curId ?? "") + part;
                else if (activeField == "msgstr") curStr = (curStr ?? "") + part;
            }
        }
        FlushEntry();

        string finalLocale = detectedHeaderLocale ?? locale;
        if (pendingEntries.Count == 0)
            return 0;

        Dictionary<string, string> target = GetOrAddLocaleTable(tables, finalLocale);
        foreach ((string k, string v) in pendingEntries)
            target[k] = v;
        touchedLocales.Add(finalLocale);
        return pendingEntries.Count;
    }

    private static int ParseDelimitedContent(
        string content,
        char delimiter,
        string? inferredLocale,
        Dictionary<string, Dictionary<string, string>> tables,
        HashSet<string> touchedLocales)
    {
        List<List<string>> rows = ParseDelimitedRows(content, delimiter);
        if (rows.Count == 0)
            return 0;

        int count = 0;
        List<string> header = rows[0];
        bool hasMultiLocaleHeader = header.Count >= 2 &&
                                    (header[0].Equals("keys", StringComparison.OrdinalIgnoreCase) ||
                                     header[0].Equals("key", StringComparison.OrdinalIgnoreCase) ||
                                     header[0].Equals("id", StringComparison.OrdinalIgnoreCase));

        if (hasMultiLocaleHeader)
        {
            // 检测列标题是否为语种（Godot/EraScript 多语种 CSV：keys,zh-CN,en-US,ja-JP）
            bool secondColIsTranslationLiteral = header.Count == 2 &&
                                                 (header[1].Equals("translation", StringComparison.OrdinalIgnoreCase) ||
                                                  header[1].Equals("value", StringComparison.OrdinalIgnoreCase) ||
                                                  header[1].Equals("text", StringComparison.OrdinalIgnoreCase));

            if (secondColIsTranslationLiteral)
            {
                string loc = NormalizeLocale(inferredLocale);
                Dictionary<string, string> target = GetOrAddLocaleTable(tables, loc);
                for (int r = 1; r < rows.Count; r++)
                {
                    if (rows[r].Count < 2) continue;
                    string key = rows[r][0].Trim();
                    string val = rows[r][1];
                    if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(val))
                    {
                        target[key] = val;
                        count++;
                    }
                }
                if (count > 0) touchedLocales.Add(loc);
                return count;
            }

            // 多语种矩阵
            for (int c = 1; c < header.Count; c++)
            {
                string rawCol = header[c].Trim();
                if (string.IsNullOrWhiteSpace(rawCol) || rawCol.Equals("comment", StringComparison.OrdinalIgnoreCase) ||
                    rawCol.Equals("notes", StringComparison.OrdinalIgnoreCase) || rawCol.Equals("context", StringComparison.OrdinalIgnoreCase))
                    continue;

                string colLocale = NormalizeLocale(rawCol);
                Dictionary<string, string> target = GetOrAddLocaleTable(tables, colLocale);
                int colAdded = 0;
                for (int r = 1; r < rows.Count; r++)
                {
                    if (rows[r].Count <= c) continue;
                    string key = rows[r][0].Trim();
                    string val = rows[r][c];
                    if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(val))
                    {
                        target[key] = val;
                        colAdded++;
                        count++;
                    }
                }
                if (colAdded > 0) touchedLocales.Add(colLocale);
            }
            return count;
        }

        // 无表头 2 列 CSV/TSV
        string fallbackLoc = NormalizeLocale(inferredLocale);
        Dictionary<string, string> fallbackTarget = GetOrAddLocaleTable(tables, fallbackLoc);
        foreach (List<string> row in rows)
        {
            if (row.Count < 2) continue;
            string key = row[0].Trim();
            string val = row[1];
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(val))
            {
                fallbackTarget[key] = val;
                count++;
            }
        }
        if (count > 0) touchedLocales.Add(fallbackLoc);
        return count;
    }

    private static List<List<string>> ParseDelimitedRows(string content, char delimiter)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char ch = content[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cell.Append(ch);
                }
            }
            else
            {
                if (ch == '"' && cell.Length == 0)
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    currentRow.Add(cell.ToString());
                    cell.Clear();
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                        i++;
                    currentRow.Add(cell.ToString());
                    cell.Clear();
                    if (currentRow.Any(static s => !string.IsNullOrWhiteSpace(s)))
                        rows.Add(currentRow);
                    currentRow = [];
                }
                else
                {
                    cell.Append(ch);
                }
            }
        }

        if (cell.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(cell.ToString());
            if (currentRow.Any(static s => !string.IsNullOrWhiteSpace(s)))
                rows.Add(currentRow);
        }

        return rows;
    }

    private static string UnquotePoString(string raw)
    {
        string s = raw.Trim();
        if (s.Length >= 2 && s[0] == '"' && s[^1] == '"')
            s = s[1..^1];

        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                char next = s[++i];
                sb.Append(next switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    '"' => '"',
                    '\\' => '\\',
                    _ => next,
                });
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    private static string? InferLocaleFromPath(string relativePath, string fileStem)
    {
        string[] segs = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        // 优先从路径目录段中识别标准语种名（如 localization/ja-JP/ui.json 或 en-US/messages.po）
        for (int i = segs.Length - 2; i >= 0; i--)
        {
            if (LooksLikeLocaleTag(segs[i]))
                return NormalizeLocale(segs[i]);
        }

        return InferLocaleFromFileStem(fileStem);
    }

    private static string? InferLocaleFromFileStem(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem))
            return null;
        if (LooksLikeLocaleTag(stem))
            return NormalizeLocale(stem);

        // 支持诸如 ja-JP-community / en-US_pack / en_patch 等命名
        string[] parts = stem.Split(['_', '.'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 0 && LooksLikeLocaleTag(parts[0]))
            return NormalizeLocale(parts[0]);

        string[] dashParts = stem.Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (dashParts.Length >= 2 && LooksLikeLocaleTag($"{dashParts[0]}-{dashParts[1]}"))
            return NormalizeLocale($"{dashParts[0]}-{dashParts[1]}");
        if (dashParts.Length >= 1 && LooksLikeLocaleTag(dashParts[0]))
            return NormalizeLocale(dashParts[0]);

        return null;
    }

    private static bool LooksLikeLocaleTag(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;
        string lower = token.Trim().Replace('_', '-').ToLowerInvariant();
        if (lower is "zh" or "zh-cn" or "zh-tw" or "zh-hk" or "zh-hans" or "zh-hant"
            or "en" or "en-us" or "en-gb"
            or "ja" or "ja-jp" or "jp"
            or "ko" or "ko-kr"
            or "fr" or "fr-fr" or "de" or "de-de" or "es" or "es-es" or "ru" or "ru-ru" or "pt-br")
        {
            return true;
        }

        string[] segs = lower.Split('-');
        return segs.Length == 2 && segs[0].Length == 2 && segs[1].Length is 2 or 4 &&
               segs[0].All(char.IsLetter) && segs[1].All(char.IsLetter);
    }

    private static Dictionary<string, string> GetOrAddLocaleTable(
        Dictionary<string, Dictionary<string, string>> tables,
        string locale)
    {
        if (!tables.TryGetValue(locale, out Dictionary<string, string>? table))
        {
            table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            tables[locale] = table;
        }
        return table;
    }
}
