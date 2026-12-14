using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend.Studio;

public static class StudioCategories
{
    public readonly record struct CategoryMeta(string Key, string Label, string ShortLabel, string AccentHex);

    public static readonly IReadOnlyList<CategoryMeta> ModCategories =
    [
        new("content", "综合内容包", "综合", "#5CE1FF"),
        new("character", "角色与口上", "角色", "#FF85B3"),
        new("story", "剧情剧本", "剧本", "#C77DFF"),
        new("diy_cards", "DIY 卡包", "卡包", "#F4C95D"),
        new("asset_pack", "美术与音频", "美术", "#5CE8B6"),
        new("language_pack", "本地化语言包", "汉化", "#C6F624"),
    ];

    public static readonly IReadOnlyList<CategoryMeta> ManifestCategories =
    [
        new("game", "完整游戏工程", "游戏工程", "#5CE1FF"),
        new("story", "剧情口上合集", "剧情合集", "#C77DFF"),
        new("mod_pack", "Mod 组合预设", "Mod 预设", "#C6F624"),
        new("duel_pack", "决斗卡包规则", "卡包规则", "#F4C95D"),
        new("dev", "开发与测试", "开发调试", "#5CE8B6"),
    ];

    public static CategoryMeta GetModCategory(string? key)
    {
        foreach (var c in ModCategories)
        {
            if (string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))
                return c;
        }
        return ModCategories[0];
    }

    public static CategoryMeta GetManifestCategory(string? key)
    {
        foreach (var c in ManifestCategories)
        {
            if (string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))
                return c;
        }
        return ManifestCategories[0];
    }
}

/// <summary>
/// <c>mods/&lt;id&gt;/mod.ers</c> 开放模组清单模型（纯 C# 零 Godot 依赖）。
/// </summary>
public sealed class StudioModManifest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "my_mod";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "未命名模组";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("author")]
    public string Author { get; set; } = "Creator";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "content";

    [JsonPropertyName("api_version")]
    public string ApiVersion { get; set; } = "1";

    [JsonPropertyName("load_order")]
    public int LoadOrder { get; set; } = 100;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("bundle")]
    public bool Bundle { get; set; }

    [JsonIgnore]
    public string ManifestError { get; set; } = "";

    [JsonPropertyName("dependencies")]
    public List<string> Dependencies { get; set; } = [];

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonIgnore]
    public string FolderName { get; set; } = "";

    [JsonIgnore]
    public string FolderPath { get; set; } = "";

    [JsonIgnore]
    public int ScriptFileCount { get; set; }

    [JsonIgnore]
    public int CharacterFileCount { get; set; }

    [JsonIgnore]
    public int AssetFileCount { get; set; }

    [JsonIgnore]
    public long TotalBytes { get; set; }

    public StudioModManifest Clone() => new()
    {
        Id = Id,
        Name = Name,
        Version = Version,
        Author = Author,
        Description = Description,
        Kind = Kind,
        ApiVersion = ApiVersion,
        LoadOrder = LoadOrder,
        Enabled = Enabled,
        Bundle = Bundle,
        ManifestError = ManifestError,
        Dependencies = [.. Dependencies],
        Tags = [.. Tags],
        FolderName = FolderName,
        FolderPath = FolderPath,
        ScriptFileCount = ScriptFileCount,
        CharacterFileCount = CharacterFileCount,
        AssetFileCount = AssetFileCount,
        TotalBytes = TotalBytes,
    };
}

/// <summary>
/// 持久化于 <c>mods/mod_load_order.json</c> 的模组加载顺序与启停清单，由 <see cref="EgoProWorkspaceLocator"/> 在运行时直接消费。
/// </summary>
public sealed class ModLoadOrderConfig
{
    public const string FileName = "mod_load_order.json";

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("ordered_mod_folders")]
    public List<string> OrderedModFolders { get; set; } = [];

    [JsonPropertyName("disabled_mod_folders")]
    public List<string> DisabledModFolders { get; set; } = [];
}

/// <summary>
/// 分类启动清单条目（<c>saves/studio_launch_manifests.json</c>）：
/// 保存一组可一键切换、启动或导出的「游戏工程 + Mod 加载序 + 默认卡组/语种/入口剧本」预设。
/// </summary>
public sealed class StudioLaunchManifest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "新启动清单";

    [JsonPropertyName("category")]
    public string Category { get; set; } = "game";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("project_root")]
    public string ProjectRoot { get; set; } = "";

    [JsonPropertyName("enabled_mod_folders")]
    public List<string> EnabledModFolders { get; set; } = [];

    [JsonPropertyName("disabled_mod_folders")]
    public List<string> DisabledModFolders { get; set; } = [];

    [JsonPropertyName("entry_script")]
    public string EntryScript { get; set; } = "";

    [JsonPropertyName("default_locale")]
    public string DefaultLocale { get; set; } = "zh-CN";

    [JsonPropertyName("default_player_deck")]
    public string DefaultPlayerDeck { get; set; } = "";

    [JsonPropertyName("default_bot_deck")]
    public string DefaultBotDeck { get; set; } = "";

    [JsonPropertyName("accent_hex")]
    public string AccentHex { get; set; } = "#5CE1FF";

    [JsonPropertyName("pinned")]
    public bool Pinned { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("updated_utc")]
    public string UpdatedUtc { get; set; } = "";

    [JsonPropertyName("last_launched_utc")]
    public string LastLaunchedUtc { get; set; } = "";

    public StudioLaunchManifest Clone() => new()
    {
        Id = Id,
        Name = Name,
        Category = Category,
        Description = Description,
        ProjectRoot = ProjectRoot,
        EnabledModFolders = [.. EnabledModFolders],
        DisabledModFolders = [.. DisabledModFolders],
        EntryScript = EntryScript,
        DefaultLocale = DefaultLocale,
        DefaultPlayerDeck = DefaultPlayerDeck,
        DefaultBotDeck = DefaultBotDeck,
        AccentHex = AccentHex,
        Pinned = Pinned,
        Tags = [.. Tags],
        UpdatedUtc = UpdatedUtc,
        LastLaunchedUtc = LastLaunchedUtc,
    };
}

public sealed class StudioLaunchManifestStoreFile
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("active_manifest_id")]
    public string ActiveManifestId { get; set; } = "";

    [JsonPropertyName("manifests")]
    public List<StudioLaunchManifest> Manifests { get; set; } = [];
}

/// <summary>
/// 纯 C# 游戏工程 Mod 编辑器与分类启动清单管理服务（零 Godot 依赖）：
/// 统一管理 <c>mods/&lt;id&gt;/mod.ers</c>、<c>mods/mod_load_order.json</c> 以及 <c>saves/studio_launch_manifests.json</c>。
/// </summary>
public static class StudioManifestService
{
    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public const string LaunchManifestsFileName = "studio_launch_manifests.json";

    // =========================================================================
    // 0. Portable Relative Path Helpers (优先相对路径，保证工程与清单可迁移)
    // =========================================================================

    public static string NormalizeSlashes(string? path)
        => string.IsNullOrWhiteSpace(path) ? "" : path.Trim().Replace('\\', '/');

    /// <summary>
    /// 尽量将路径转换为相对于 <paramref name="baseRoot"/> 的可移植正斜杠相对路径（同目录返回 <c>"."</c>，支持最多 <paramref name="maxParentHops"/> 层 <c>../</c>）。
    /// 跨盘符或过深层级才回退为正斜杠规范路径。
    /// </summary>
    public static string ToPortableRelativePath(string? targetPath, string? baseRoot, int maxParentHops = 2)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return "";

        string trimmed = targetPath.Trim();
        if (trimmed == "." || trimmed == "./")
            return ".";

        if (string.IsNullOrWhiteSpace(baseRoot))
            return NormalizeSlashes(trimmed);

        try
        {
            string fullBase = Path.GetFullPath(baseRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullTarget = Path.IsPathRooted(trimmed)
                ? Path.GetFullPath(trimmed).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : Path.GetFullPath(Path.Combine(fullBase, trimmed)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(fullBase, fullTarget, StringComparison.OrdinalIgnoreCase))
                return ".";

            string? baseDrive = Path.GetPathRoot(fullBase);
            string? targetDrive = Path.GetPathRoot(fullTarget);
            if (!string.Equals(baseDrive, targetDrive, StringComparison.OrdinalIgnoreCase))
                return NormalizeSlashes(fullTarget);

            string rel = Path.GetRelativePath(fullBase, fullTarget).Replace('\\', '/');
            int parentHops = 0;
            string probe = rel;
            while (probe.StartsWith("../", StringComparison.Ordinal) || probe == "..")
            {
                parentHops++;
                probe = probe == ".." ? "" : probe[3..];
            }

            return parentHops <= maxParentHops ? rel : NormalizeSlashes(fullTarget);
        }
        catch
        {
            return NormalizeSlashes(trimmed);
        }
    }

    /// <summary>
    /// 将清单中保存的可移植相对路径（如 <c>"."</c>、<c>"../MyGame"</c>、<c>"scripts/intro.erk"</c>）还原为本机绝对路径；
    /// 兼容已保存绝对路径的旧清单。
    /// </summary>
    public static string ResolvePortablePath(string? storedPath, string? baseRoot)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            return string.IsNullOrWhiteSpace(baseRoot) ? "" : Path.GetFullPath(baseRoot);

        string clean = storedPath.Trim();
        if (Path.IsPathRooted(clean))
            return Path.GetFullPath(clean);

        if (string.IsNullOrWhiteSpace(baseRoot))
            return Path.GetFullPath(clean);

        return Path.GetFullPath(Path.Combine(baseRoot, clean));
    }

    // =========================================================================
    // 1. Mod Discovery, CRUD & Load-Order Persistence
    // =========================================================================

    public static ModLoadOrderConfig LoadModOrderConfig(string modsRoot)
    {
        if (string.IsNullOrWhiteSpace(modsRoot))
            return new ModLoadOrderConfig();

        string path = Path.Combine(modsRoot, ModLoadOrderConfig.FileName);
        if (!File.Exists(path))
            return new ModLoadOrderConfig();

        try
        {
            string raw = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize<ModLoadOrderConfig>(raw, s_json) ?? new ModLoadOrderConfig();
        }
        catch
        {
            return new ModLoadOrderConfig();
        }
    }

    public static void SaveModOrderConfig(string modsRoot, IReadOnlyList<StudioModManifest> orderedMods)
    {
        if (string.IsNullOrWhiteSpace(modsRoot))
            return;

        Directory.CreateDirectory(modsRoot);
        var cfg = new ModLoadOrderConfig();
        for (int i = 0; i < orderedMods.Count; i++)
        {
            var m = orderedMods[i];
            string folder = string.IsNullOrWhiteSpace(m.FolderName) ? SanitizeFolderKey(m.Id) : m.FolderName;
            if (string.IsNullOrWhiteSpace(folder))
                continue;
            cfg.OrderedModFolders.Add(folder);
            if (!m.Enabled)
                cfg.DisabledModFolders.Add(folder);
        }

        string path = Path.Combine(modsRoot, ModLoadOrderConfig.FileName);
        File.WriteAllText(path, JsonSerializer.Serialize(cfg, s_json), new UTF8Encoding(false));
    }

    public static List<StudioModManifest> ScanMods(string modsRoot)
    {
        var result = new List<StudioModManifest>();
        if (string.IsNullOrWhiteSpace(modsRoot) || !Directory.Exists(modsRoot))
            return result;

        ModLoadOrderConfig orderCfg = LoadModOrderConfig(modsRoot);
        var disabledSet = new HashSet<string>(orderCfg.DisabledModFolders, StringComparer.OrdinalIgnoreCase);
        var rankMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < orderCfg.OrderedModFolders.Count; i++)
            rankMap[orderCfg.OrderedModFolders[i]] = i;

        foreach (string dir in Directory.EnumerateDirectories(modsRoot))
        {
            string folder = Path.GetFileName(dir);
            if (string.IsNullOrWhiteSpace(folder) || folder.StartsWith('.'))
                continue;

            StudioModManifest manifest = LoadSingleModManifest(dir, folder);
            if (manifest.ManifestError.Length != 0 || disabledSet.Contains(folder))
                manifest.Enabled = false;
            else if (orderCfg.OrderedModFolders.Count > 0 && rankMap.ContainsKey(folder))
                manifest.Enabled = true;

            PopulateModStats(manifest, dir);
            result.Add(manifest);
        }

        result.Sort((a, b) =>
        {
            bool hasA = rankMap.TryGetValue(a.FolderName, out int rA);
            bool hasB = rankMap.TryGetValue(b.FolderName, out int rB);
            if (hasA && hasB) return rA.CompareTo(rB);
            if (hasA != hasB) return hasA ? -1 : 1;
            int cmpOrder = a.LoadOrder.CompareTo(b.LoadOrder);
            return cmpOrder != 0 ? cmpOrder : StringComparer.OrdinalIgnoreCase.Compare(a.FolderName, b.FolderName);
        });

        return result;
    }

    /// <summary>
    /// 从 <c>.zip</c> 压缩包一键安装 Mod 到 <paramref name="modsRoot"/>（纯 C# 零 Godot 依赖，兼容 Android / 桌面端）：
    /// 自动识别「顶层单文件夹包含 mod.ers」与「压缩包根目录即 mod.ers / data / scripts」两种常见打包布局，
    /// 严格校验 Zip-Slip 路径越界，并在解压后自动注册为启用状态。
    /// </summary>
    public static (bool Success, StudioModManifest? Mod, string Message) InstallModFromZip(
        string zipFilePath,
        string modsRoot)
    {
        if (string.IsNullOrWhiteSpace(zipFilePath) || !File.Exists(zipFilePath))
            return (false, null, "未找到所选 Mod 压缩包文件。");
        if (string.IsNullOrWhiteSpace(modsRoot))
            return (false, null, "Mods 根目录不能为空。");

        try
        {
            Directory.CreateDirectory(modsRoot);
            using ZipArchive archive = ZipFile.OpenRead(zipFilePath);
            var fileEntries = archive.Entries
                .Where(static e => !string.IsNullOrWhiteSpace(e.Name))
                .ToList();
            if (fileEntries.Count == 0)
                return (false, null, "压缩包为空，未包含任何 Mod 文件。");

            static bool IsSafeRelativeArchivePath(string norm) =>
                !string.IsNullOrWhiteSpace(norm) &&
                !norm.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase) &&
                !norm.StartsWith("../", StringComparison.Ordinal) &&
                !norm.Equals("..", StringComparison.Ordinal) &&
                !norm.Contains("/../", StringComparison.Ordinal) &&
                !norm.EndsWith("/..", StringComparison.Ordinal);

            // Detect whether all safe entries live under a single top-level directory (e.g. "ryugu_sisters/...")
            var topDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool anyRootFile = false;
            foreach (ZipArchiveEntry entry in fileEntries)
            {
                string norm = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (!IsSafeRelativeArchivePath(norm))
                    continue;
                int slash = norm.IndexOf('/');
                if (slash <= 0)
                    anyRootFile = true;
                else
                    topDirs.Add(norm[..slash]);
            }

            string stripPrefix = (!anyRootFile && topDirs.Count == 1) ? topDirs.First() + "/" : "";
            // 两种 ZIP 布局共用与本地扫描相同的清单优先级，错误在解包前报告。
            var packaged = ReadArchiveManifest(fileEntries, stripPrefix);
            string? manifestId = packaged?.Id;
            string rawFolder = !string.IsNullOrWhiteSpace(manifestId)
                ? manifestId!
                : (!string.IsNullOrEmpty(stripPrefix)
                    ? stripPrefix.TrimEnd('/')
                    : Path.GetFileNameWithoutExtension(zipFilePath));
            string folderKey = SanitizeFolderKey(rawFolder);
            if (folderKey.StartsWith('.')) return (false, null, "无效的模组目录名。");
            if (string.IsNullOrWhiteSpace(folderKey))
                folderKey = $"mod_{DateTime.UtcNow:yyyyMMddHHmmss}";

            string modDir = Path.GetFullPath(Path.Combine(modsRoot, folderKey));
            Directory.CreateDirectory(modDir);
            string modDirPrefix = modDir.EndsWith(Path.DirectorySeparatorChar)
                ? modDir
                : modDir + Path.DirectorySeparatorChar;

            int extracted = 0;
            foreach (ZipArchiveEntry entry in fileEntries)
            {
                string norm = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (norm.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
                    continue;
                string rel = !string.IsNullOrEmpty(stripPrefix) && norm.StartsWith(stripPrefix, StringComparison.OrdinalIgnoreCase)
                    ? norm[stripPrefix.Length..]
                    : norm;
                if (string.IsNullOrWhiteSpace(rel))
                    continue;

                string destFull = Path.GetFullPath(Path.Combine(modDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!destFull.StartsWith(modDirPrefix, StringComparison.OrdinalIgnoreCase))
                    continue; // Strict Zip-Slip protection

                string? parent = Path.GetDirectoryName(destFull);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);

                using Stream inStream = entry.Open();
                using FileStream outStream = File.Create(destFull);
                inStream.CopyTo(outStream);
                extracted++;
            }

            if (extracted == 0)
                return (false, null, "未能从压缩包中提取有效文件。");

            if (packaged is null && !File.Exists(Path.Combine(modDir, ModManifestScript.FileName))
                && !File.Exists(Path.Combine(modDir, ModManifestScript.LegacyName)))
            {
                var synth = new StudioModManifest
                {
                    Id = folderKey,
                    Name = Path.GetFileNameWithoutExtension(zipFilePath),
                    Version = "1.0.0",
                    Author = "Community",
                    Description = $"从 {Path.GetFileName(zipFilePath)} 导入的外部 Mod 包",
                    Kind = "content",
                    Enabled = true,
                };
                File.WriteAllText(Path.Combine(modDir, ModManifestScript.FileName), ModManifestScript.Format(synth));
            }

            // Ensure mod is enabled in mod_load_order.json
            List<StudioModManifest> allMods = ScanMods(modsRoot);
            StudioModManifest? installed = allMods.FirstOrDefault(m =>
                string.Equals(m.FolderName, folderKey, StringComparison.OrdinalIgnoreCase));
            if (installed is { ManifestError.Length: > 0 }) return (false, null, installed.ManifestError);
            if (installed is not null)
            {
                installed.Enabled = true;
                SaveModOrderConfig(modsRoot, allMods);
            }

            string dispName = installed?.Name ?? folderKey;
            return (true, installed, $"已成功安装 Mod「{dispName}」至 mods/{folderKey}（共 {extracted} 个文件）！");
        }
        catch (Exception ex)
        {
            return (false, null, $"导入 Mod 压缩包失败：{ex.Message}");
        }
    }

    public static (bool Success, StudioModManifest? Mod, string Message) CreateModScaffold(
        string modsRoot,
        string modId,
        string name,
        string author,
        string kind = "content",
        string description = "")
    {
        if (string.IsNullOrWhiteSpace(modsRoot))
            return (false, null, "Mods 根目录不能为空。");

        string folder = SanitizeFolderKey(modId);
        if (string.IsNullOrWhiteSpace(folder))
            folder = "mod_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");

        string modDir = Path.Combine(modsRoot, folder);
        if (Directory.Exists(modDir))
            return (false, null, $"Mod 目录已存在：{folder}");

        Directory.CreateDirectory(modDir);
        Directory.CreateDirectory(Path.Combine(modDir, "scripts"));
        Directory.CreateDirectory(Path.Combine(modDir, "data", "characters"));
        Directory.CreateDirectory(Path.Combine(modDir, "localization"));
        Directory.CreateDirectory(Path.Combine(modDir, "assets", "spine", "characters"));
        Directory.CreateDirectory(Path.Combine(modDir, "package"));

        var manifest = new StudioModManifest
        {
            Id = string.IsNullOrWhiteSpace(modId) ? folder : modId.Trim(),
            Name = string.IsNullOrWhiteSpace(name) ? folder : name.Trim(),
            Version = "1.0.0",
            Author = string.IsNullOrWhiteSpace(author) ? "Creator" : author.Trim(),
            Description = description?.Trim() ?? "",
            Kind = string.IsNullOrWhiteSpace(kind) ? "content" : kind.Trim(),
            LoadOrder = 100,
            Enabled = true,
            FolderName = folder,
            FolderPath = Path.GetFullPath(modDir),
        };

        var saved = SaveModManifest(manifest);
        if (!saved.Success) return (false, null, saved.Message);

        // Starter EraScript v1.0 event file (100% original zero-Konami & EraCompiler-valid!)
        string starterScript = $$"""
            // {{manifest.Name}} ({{manifest.Id}}) — EraScript v1.0 扩展剧情脚本
            // 支持热重载（F5）、实时剧情模式试玩与零内置库沙箱安全运行

            @EVENT("{{folder}}_intro")
            @KOJO on_{{folder}}_intro
            	aria.smile: 已加载扩展模组「{{manifest.Name}}」！随时可以开启新的剧情分支。
            	@CHOICE "explore" 「立刻展开模组剧情！」
            		aria.excited: 星芒回路全开，让我们一起看看这次的全新篇章吧！
            		@DO aria.favor += 3
            	@CHOICE "later" 「先回决斗场看看卡组构筑。」
            		aria.normal: 明白，随时在工作台或决斗中触发本事件即可。
            	@RETURN true
            """;
        File.WriteAllText(Path.Combine(modDir, "scripts", $"{folder}_events.erk"), starterScript, new UTF8Encoding(false));

        PopulateModStats(manifest, modDir);
        return (true, manifest, $"✓ 已创建模组骨架：{folder}");
    }

    public static (bool Success, string Message) SaveModManifest(StudioModManifest manifest)
    {
        if (string.IsNullOrWhiteSpace(manifest.FolderPath))
            return (false, "模组目录路径无效。");

        try
        {
            string source = ModManifestScript.Format(manifest);
            _ = ModManifestScript.Parse(source);
            Directory.CreateDirectory(manifest.FolderPath);
            File.WriteAllText(Path.Combine(manifest.FolderPath, ModManifestScript.FileName), source);
            manifest.ManifestError = "";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return (false, $"保存 mod.ers 失败，{ex.Message}");
        }
        return (true, $"✓ 已保存模组清单：{manifest.FolderName}/mod.ers");
    }

    public static (bool Success, string Message) DeleteMod(string modsRoot, string folderName)
    {
        if (string.IsNullOrWhiteSpace(modsRoot) || string.IsNullOrWhiteSpace(folderName))
            return (false, "参数无效。");

        string fullMods = Path.GetFullPath(modsRoot);
        string target = Path.GetFullPath(Path.Combine(fullMods, folderName));
        if (!target.StartsWith(fullMods + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return (false, "安全拦截：禁止删除 Mods 目录外的路径。");
        if (!Directory.Exists(target))
            return (false, $"模组目录不存在：{folderName}");

        Directory.Delete(target, recursive: true);
        return (true, $"已删除模组：{folderName}");
    }

    // =========================================================================
    // 2. Categorized Launch Manifests Store (saves/studio_launch_manifests.json)
    // =========================================================================

    public static StudioLaunchManifestStoreFile LoadLaunchManifests(string savesRoot, string currentProjectRoot, IReadOnlyList<StudioModManifest> currentMods)
    {
        string path = Path.Combine(savesRoot, LaunchManifestsFileName);
        StudioLaunchManifestStoreFile? store = null;

        if (!string.IsNullOrWhiteSpace(savesRoot) && File.Exists(path))
        {
            try
            {
                store = JsonSerializer.Deserialize<StudioLaunchManifestStoreFile>(File.ReadAllText(path, Encoding.UTF8), s_json);
            }
            catch
            {
                store = null;
            }
        }

        store ??= new StudioLaunchManifestStoreFile();
        if (!string.IsNullOrWhiteSpace(currentProjectRoot))
        {
            // Auto-migrate legacy absolute paths pointing inside/near current workspace to portable relative paths
            foreach (var existing in store.Manifests)
            {
                existing.ProjectRoot = ToPortableRelativePath(existing.ProjectRoot, currentProjectRoot);
                existing.EntryScript = ToPortableRelativePath(existing.EntryScript, currentProjectRoot);
            }
        }

        if (store.Manifests.Count == 0 && !string.IsNullOrWhiteSpace(currentProjectRoot))
        {
            EgoProProjectManifest proj = EgoProWorkspaceLocator.LoadManifestOrDefault(currentProjectRoot);
            var defEntry = new StudioLaunchManifest
            {
                Id = "default_workspace",
                Name = string.IsNullOrWhiteSpace(proj.Title) ? "当前默认工作区" : proj.Title,
                Category = "game",
                Description = string.IsNullOrWhiteSpace(proj.Description) ? "由当前工作区自动生成的默认启动清单" : proj.Description,
                ProjectRoot = ".",
                EnabledModFolders = currentMods.Where(static m => m.Enabled).Select(static m => m.FolderName).ToList(),
                DisabledModFolders = currentMods.Where(static m => !m.Enabled).Select(static m => m.FolderName).ToList(),
                EntryScript = ToPortableRelativePath(proj.EntryKojo, currentProjectRoot),
                DefaultLocale = proj.DefaultLocale,
                DefaultPlayerDeck = proj.DefaultPlayerDeck,
                DefaultBotDeck = proj.DefaultBotDeck,
                AccentHex = "#5CE1FF",
                Pinned = true,
                UpdatedUtc = DateTime.UtcNow.ToString("O"),
            };
            store.Manifests.Add(defEntry);
            store.ActiveManifestId = defEntry.Id;
        }

        return store;
    }

    public static void SaveLaunchManifests(string savesRoot, StudioLaunchManifestStoreFile store)
    {
        if (string.IsNullOrWhiteSpace(savesRoot))
            return;
        Directory.CreateDirectory(savesRoot);
        string path = Path.Combine(savesRoot, LaunchManifestsFileName);
        File.WriteAllText(path, JsonSerializer.Serialize(store, s_json), new UTF8Encoding(false));
    }

    public static StudioLaunchManifest CreateSnapshotManifest(
        string name,
        string category,
        string description,
        EgoProWorkspaceLocator workspace,
        IReadOnlyList<StudioModManifest> mods)
    {
        var catMeta = StudioCategories.GetManifestCategory(category);
        return new StudioLaunchManifest
        {
            Id = "mf_" + Guid.NewGuid().ToString("N")[..10],
            Name = string.IsNullOrWhiteSpace(name) ? $"{workspace.Manifest.Title} · 清单" : name.Trim(),
            Category = catMeta.Key,
            Description = description?.Trim() ?? "",
            ProjectRoot = ".",
            EnabledModFolders = mods.Where(static m => m.Enabled).Select(static m => m.FolderName).ToList(),
            DisabledModFolders = mods.Where(static m => !m.Enabled).Select(static m => m.FolderName).ToList(),
            EntryScript = ToPortableRelativePath(workspace.Manifest.EntryKojo, workspace.GameRoot),
            DefaultLocale = workspace.Manifest.DefaultLocale,
            DefaultPlayerDeck = workspace.Manifest.DefaultPlayerDeck,
            DefaultBotDeck = workspace.Manifest.DefaultBotDeck,
            AccentHex = catMeta.AccentHex,
            UpdatedUtc = DateTime.UtcNow.ToString("O"),
        };
    }

    /// <summary>
    /// 将启动清单中记录的 Mod 启停状态与加载顺序写入目标工程的 <c>mods/mod_load_order.json</c>
    /// （支持 <c>"."</c> 或相对路径自动按 <paramref name="baseRoot"/> 还原）。
    /// </summary>
    public static (bool Success, string Message) ApplyManifestModOrder(StudioLaunchManifest manifest, string? baseRoot = null)
    {
        string resolvedRoot = ResolvePortablePath(manifest.ProjectRoot, baseRoot);
        if (string.IsNullOrWhiteSpace(resolvedRoot) || !Directory.Exists(resolvedRoot))
            return (false, $"清单指向的工程目录不存在：{manifest.ProjectRoot}");

        EgoProProjectManifest proj = EgoProWorkspaceLocator.LoadManifestOrDefault(resolvedRoot);
        string modsRoot = Path.Combine(resolvedRoot, proj.ModsDir);
        Directory.CreateDirectory(modsRoot);

        var cfg = new ModLoadOrderConfig
        {
            OrderedModFolders = [.. manifest.EnabledModFolders, .. manifest.DisabledModFolders],
            DisabledModFolders = [.. manifest.DisabledModFolders],
        };
        string path = Path.Combine(modsRoot, ModLoadOrderConfig.FileName);
        File.WriteAllText(path, JsonSerializer.Serialize(cfg, s_json), new UTF8Encoding(false));
        manifest.LastLaunchedUtc = DateTime.UtcNow.ToString("O");
        return (true, $"✓ 已应用清单「{manifest.Name}」（启用 {manifest.EnabledModFolders.Count} 个 Mod）");
    }

    public static (bool Success, string Message) ExportSingleManifest(StudioLaunchManifest manifest, string outputFilePath)
    {
        if (string.IsNullOrWhiteSpace(outputFilePath))
            return (false, "导出路径不能为空。");
        string? dir = Path.GetDirectoryName(outputFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(outputFilePath, JsonSerializer.Serialize(manifest, s_json), new UTF8Encoding(false));
        return (true, $"✓ 已导出启动清单：{outputFilePath}");
    }

    public static (bool Success, StudioLaunchManifest? Manifest, string Message) ImportSingleManifest(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return (false, null, "清单文件不存在。");
        try
        {
            var mf = JsonSerializer.Deserialize<StudioLaunchManifest>(File.ReadAllText(filePath, Encoding.UTF8), s_json);
            if (mf is null)
                return (false, null, "清单 JSON 格式无效。");
            if (string.IsNullOrWhiteSpace(mf.Id))
                mf.Id = "mf_" + Guid.NewGuid().ToString("N")[..10];
            mf.UpdatedUtc = DateTime.UtcNow.ToString("O");
            return (true, mf, $"✓ 已导入清单：{mf.Name}");
        }
        catch (Exception ex)
        {
            return (false, null, $"读取清单失败：{ex.Message}");
        }
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private static StudioModManifest? ReadArchiveManifest(List<ZipArchiveEntry> entries, string prefix)
    {
        foreach (string name in new[] { ModManifestScript.FileName, ModManifestScript.LegacyName })
        {
            var files = entries.Where(e => e.FullName.Replace('\\', '/').TrimStart('/')
                .Equals(prefix + name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (files.Length == 0) continue;
            if (files.Length != 1 || files[0].Name != name || files[0].Length > 262144)
                throw new InvalidDataException($"压缩包中的 {name} 名称、数量或大小无效。");
            using var reader = new StreamReader(files[0].Open(), Encoding.UTF8);
            return ModManifestScript.Read(name, reader.ReadToEnd(), s_json);
        }
        return null;
    }

    private static StudioModManifest LoadSingleModManifest(string modDir, string folderName)
    {
        var m = new StudioModManifest { Id = folderName, Name = folderName };
        foreach (string file in new[] { ModManifestScript.FileName, ModManifestScript.LegacyName })
        {
            string path = Path.Combine(modDir, file);
            if (!File.Exists(path)) continue;
            try
            {
                m = ModManifestScript.Read(file, File.ReadAllText(path, Encoding.UTF8), s_json);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
            {
                m.Enabled = false;
                m.ManifestError = $"{file} {ex.Message}";
                m.Description = m.ManifestError;
            }
            break;
        }
        if (string.IsNullOrWhiteSpace(m.Id)) m.Id = folderName;
        if (string.IsNullOrWhiteSpace(m.Name)) m.Name = folderName;
        m.FolderName = folderName;
        m.FolderPath = Path.GetFullPath(modDir);
        return m;
    }

    private static void PopulateModStats(StudioModManifest manifest, string modDir)
    {
        int scripts = 0, charas = 0, assets = 0;
        long bytes = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(modDir, "*", SearchOption.AllDirectories))
            {
                var fi = new FileInfo(file);
                bytes += fi.Length;
                string ext = fi.Extension.ToLowerInvariant();
                if (ext is ".ers" or ".erk") scripts++;
                else if (ext == ".erc") charas++;
                else if (ext is ".png" or ".webp" or ".jpg" or ".jpeg" or ".ogg" or ".wav" or ".mp3" or ".atlas" or ".skel" or ".glb" or ".pck") assets++;
            }
        }
        catch
        {
        }
        manifest.ScriptFileCount = scripts;
        manifest.CharacterFileCount = charas;
        manifest.AssetFileCount = assets;
        manifest.TotalBytes = bytes;
    }

    public static string SanitizeFolderKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw.Trim())
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-' or '.')
                sb.Append(char.ToLowerInvariant(ch));
            else if (ch == ' ')
                sb.Append('_');
        }
        return sb.ToString().Trim('.');
    }
}
