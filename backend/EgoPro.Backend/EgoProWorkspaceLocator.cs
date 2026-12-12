using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

/// <summary>
/// EgoPro 外部游戏工程清单（<c>egopro.project.json</c>），对标 RPG Maker <c>game.rmmzproject</c> + Emuera 开放目录标准：
/// <list type="bullet">
///   <item><c>scripts/</c>：游戏 EraScript 脚本（<c>.ers</c> / <c>.erk</c>），支持实时热重载；</item>
///   <item><c>data/</c>：游戏静态数据（<c>.erc</c> / <c>.json</c> / <c>.csv</c> / 怪兽性别覆写表），支持实时热重载；</item>
///   <item><c>package/</c>：可选 Godot <c>.pck</c> 资产包（场景/立绘/模型/音频），启动器按需挂载；</item>
///   <item><c>mods/</c>：开放模组目录（<c>mods/&lt;id&gt;/</c>），支持后加载覆盖与热重载。</item>
/// </list>
/// </summary>
public sealed class EgoProProjectManifest
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 2;

    [JsonPropertyName("project_id")]
    public string ProjectId { get; set; } = "my_egopro_game";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "EgoPro External Project";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "0.1.0";

    [JsonPropertyName("author")]
    public string Author { get; set; } = "Creator";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("scripts_dir")]
    public string ScriptsDir { get; set; } = "scripts";

    [JsonPropertyName("data_dir")]
    public string DataDir { get; set; } = "data";

    [JsonPropertyName("localization_dir")]
    public string LocalizationDir { get; set; } = "localization";

    [JsonPropertyName("package_dir")]
    public string PackageDir { get; set; } = "package";

    [JsonPropertyName("mods_dir")]
    public string ModsDir { get; set; } = "mods";

    [JsonPropertyName("default_locale")]
    public string DefaultLocale { get; set; } = "zh-CN";

    /// <summary>
    /// 兼容旧版单目录布局（可选）；新外部项目统一使用 <c>scripts/</c>、<c>data/</c>、<c>package/</c>、<c>mods/</c>。
    /// </summary>
    [JsonPropertyName("content_dir")]
    public string ContentDir { get; set; } = "content";

    [JsonPropertyName("saves_dir")]
    public string SavesDir { get; set; } = "saves";

    [JsonPropertyName("decks_dir")]
    public string DecksDir { get; set; } = "decks";

    [JsonPropertyName("external_data_dir")]
    public string ExternalDataDir { get; set; } = "external_data";

    [JsonPropertyName("entry_kojo")]
    public string EntryKojo { get; set; } = "";

    [JsonPropertyName("default_player_deck")]
    public string DefaultPlayerDeck { get; set; } = "builtin:starlight_aria";

    [JsonPropertyName("default_bot_deck")]
    public string DefaultBotDeck { get; set; } = "builtin:vanguard_leon";

    [JsonPropertyName("package_mode")]
    public string PackageMode { get; set; } = "open_folder";

    [JsonPropertyName("launcher_mode")]
    public string LauncherMode { get; set; } = "external_script_simulator";

    [JsonPropertyName("hot_reload_enabled")]
    public bool HotReloadEnabled { get; set; } = true;

    [JsonPropertyName("default_monster_gender")]
    public string DefaultMonsterGender { get; set; } = "genderless";

    [JsonPropertyName("supported_genders")]
    public string[] SupportedGenders { get; set; } = ["male", "female", "futanari", "genderless"];

    [JsonPropertyName("zero_konami_compliant")]
    public bool ZeroKonamiCompliant { get; set; } = true;

    [JsonPropertyName("non_commercial_learning_only")]
    public bool NonCommercialLearningOnly { get; set; } = true;
}

/// <summary>
/// 外部游戏项目工作区定位器：
/// 统一解析外部工程的标准四目录（<c>scripts/</c>、<c>data/</c>、<c>package/</c>、<c>mods/</c>）以及便携 <c>saves/</c> / <c>external_data/</c>，
/// 同时向后兼容旧版 <c>content/</c> 工程目录。
/// </summary>
public sealed class EgoProWorkspaceLocator
{
    public const string ManifestFileName = "egopro.project.json";

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public EgoProWorkspaceLocator(string gameRoot, EgoProProjectManifest manifest, string resolutionSource)
    {
        GameRoot = Path.GetFullPath(gameRoot);
        Manifest = manifest;
        ResolutionSource = resolutionSource;
    }

    public string GameRoot { get; }
    public EgoProProjectManifest Manifest { get; }
    public string ResolutionSource { get; }

    public string ScriptsRoot => ResolveSubPath(Manifest.ScriptsDir, "scripts");
    public string DataRoot => ResolveSubPath(Manifest.DataDir, "data");
    public string LocalizationRoot => ResolveSubPath(Manifest.LocalizationDir, "localization");
    public string PackageRoot => ResolveSubPath(Manifest.PackageDir, "package");
    public string ModsRoot => ResolveSubPath(Manifest.ModsDir, "mods");
    public string ContentRoot => ResolveSubPath(Manifest.ContentDir, "content");
    public string SavesRoot => ResolveSubPath(Manifest.SavesDir, "saves");
    public string DecksRoot => ResolveSubPath(Manifest.DecksDir, "decks");
    public string ExternalDataRoot => ResolveSubPath(Manifest.ExternalDataDir, "external_data");

    public bool IsExternalProjectSource =>
        ResolutionSource is "explicit" or "cli_arg" or "env_var" or "exe_sibling";

    /// <summary>
    /// 按 <c>mods/mod_load_order.json</c> 与各 <c>mod.json</c> 的启停状态与优先级顺序枚举启用的 Mod 目录。
    /// 禁用的 Mod 自动跳过，确保 Mod 管理器与分类启动清单在运行时严格生效。
    /// </summary>
    public IReadOnlyList<string> EnumerateOrderedEnabledModDirectories()
    {
        if (!Directory.Exists(ModsRoot))
            return [];

        var mods = Studio.StudioManifestService.ScanMods(ModsRoot);
        var list = new List<string>(mods.Count);
        for (int i = 0; i < mods.Count; i++)
        {
            if (mods[i].Enabled && !string.IsNullOrWhiteSpace(mods[i].FolderPath) && Directory.Exists(mods[i].FolderPath))
                list.Add(mods[i].FolderPath);
        }
        return list;
    }

    /// <summary>
    /// 按确定加载顺序枚举全部外部 EraScript 脚本（<c>scripts/</c> → <c>mods/*/scripts/</c> → 兼容 <c>content/</c>）。
    /// </summary>
    public IReadOnlyList<string> EnumerateEraScriptFiles()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddMatching(string dir, params string[] exts)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string ext = Path.GetExtension(file);
                    if (exts.Any(e => ext.Equals(e, StringComparison.OrdinalIgnoreCase)))
                    {
                        string full = Path.GetFullPath(file);
                        if (seen.Add(full))
                            result.Add(full);
                    }
                }
            }
            catch
            {
            }
        }

        AddMatching(ScriptsRoot, ".ers");
        AddMatching(ScriptsRoot, ".erk");

        foreach (string modDir in EnumerateOrderedEnabledModDirectories())
        {
            AddMatching(Path.Combine(modDir, "scripts"), ".ers");
            AddMatching(Path.Combine(modDir, "scripts"), ".erk");
        }

        // 兼容旧版 content/kojo 与 content/scripts
        if (result.Count == 0 && Directory.Exists(ContentRoot))
        {
            AddMatching(Path.Combine(ContentRoot, "kojo"), ".erk");
            AddMatching(Path.Combine(ContentRoot, "scripts"), ".ers");
        }

        return result;
    }

    /// <summary>
    /// 按确定加载顺序枚举全部数据文件（<c>data/</c> → <c>mods/*/data/</c> → 兼容 <c>content/data/</c>）。
    /// </summary>
    public IReadOnlyList<string> EnumerateDataFiles()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddFrom(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string ext = Path.GetExtension(file);
                    if (ext.Equals(".erc", StringComparison.OrdinalIgnoreCase) ||
                        ext.Equals(".json", StringComparison.OrdinalIgnoreCase) ||
                        ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) ||
                        ext.Equals(".tsv", StringComparison.OrdinalIgnoreCase))
                    {
                        string full = Path.GetFullPath(file);
                        if (seen.Add(full))
                            result.Add(full);
                    }
                }
            }
            catch
            {
            }
        }

        AddFrom(DataRoot);
        foreach (string modDir in EnumerateOrderedEnabledModDirectories())
        {
            AddFrom(Path.Combine(modDir, "data"));
        }
        if (result.Count == 0)
            AddFrom(Path.Combine(ContentRoot, "data"));

        return result;
    }

    /// <summary>
    /// 按确定覆盖顺序枚举全部本地化文件与 <c>.zip</c> 语言包：
    /// <c>localization/*.zip</c> → <c>localization/**</c> 散文件 → <c>mods/*/localization/*.zip</c> → <c>mods/*/localization/**</c> 散文件。
    /// </summary>
    public IReadOnlyList<string> EnumerateLocalizationFiles()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddMatching(string dir, params string[] exts)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string ext = Path.GetExtension(file);
                    if (exts.Any(e => ext.Equals(e, StringComparison.OrdinalIgnoreCase)))
                    {
                        string full = Path.GetFullPath(file);
                        if (seen.Add(full))
                            result.Add(full);
                    }
                }
            }
            catch
            {
            }
        }

        AddMatching(LocalizationRoot, ".zip");
        AddMatching(LocalizationRoot, ".json", ".po", ".csv", ".tsv");

        foreach (string modDir in EnumerateOrderedEnabledModDirectories())
        {
            string modLoc = Path.Combine(modDir, "localization");
            AddMatching(modLoc, ".zip");
            AddMatching(modLoc, ".json", ".po", ".csv", ".tsv");
        }

        if (result.Count == 0)
        {
            string legacyLoc = Path.Combine(ContentRoot, "localization");
            AddMatching(legacyLoc, ".zip");
            AddMatching(legacyLoc, ".json", ".po", ".csv", ".tsv");
        }

        return result;
    }

    /// <summary>
    /// 枚举 <c>package/</c> 与 <c>mods/*/package/</c> 下全部 <c>.pck</c> 资源包（按字母稳定排序供运行时按序挂载）。
    /// </summary>
    public IReadOnlyList<string> EnumeratePackagePckFiles()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddPcks(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.EnumerateFiles(dir, "*.pck", SearchOption.AllDirectories)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string full = Path.GetFullPath(file);
                if (seen.Add(full))
                    result.Add(full);
            }
        }

        AddPcks(PackageRoot);
        foreach (string modDir in EnumerateOrderedEnabledModDirectories())
        {
            AddPcks(Path.Combine(modDir, "package"));
        }

        return result;
    }

    /// <summary>
    /// 枚举已发现的 Mod 目录名称（位于 <c>mods/&lt;mod_id&gt;/</c>）。
    /// </summary>
    public IReadOnlyList<string> EnumerateModDirectories()
    {
        if (!Directory.Exists(ModsRoot))
            return [];
        return Directory.EnumerateDirectories(ModsRoot)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public string ResolveEntryKojoPath()
    {
        if (!string.IsNullOrWhiteSpace(Manifest.EntryKojo))
        {
            string candidate = Path.IsPathRooted(Manifest.EntryKojo)
                ? Manifest.EntryKojo
                : Path.GetFullPath(Path.Combine(GameRoot, Manifest.EntryKojo));
            if (File.Exists(candidate))
                return candidate;
        }

        // 优先从标准 scripts/ 与 mods/*/scripts/ 寻找 .erk 入口脚本
        string? firstScriptErk = EnumerateEraScriptFiles()
            .FirstOrDefault(static f => f.EndsWith(".erk", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(firstScriptErk))
            return firstScriptErk;

        return string.Empty;
    }

    public string ResolveSubPath(string? relativeOrAbsolute, string defaultSubdir)
    {
        string raw = string.IsNullOrWhiteSpace(relativeOrAbsolute) ? defaultSubdir : relativeOrAbsolute.Trim();
        return Path.IsPathRooted(raw)
            ? Path.GetFullPath(raw)
            : Path.GetFullPath(Path.Combine(GameRoot, raw));
    }

    /// <summary>
    /// 类 RPG Maker「新建外部游戏工程」脚手架：
    /// 一键生成标准四目录（<c>scripts/</c>、<c>data/</c>、<c>package/</c>、<c>mods/</c>）+ <c>saves/</c> + <c>external_data/</c> + <c>egopro.project.json</c>。
    /// </summary>
    public static EgoProWorkspaceLocator CreateExternalProjectScaffold(
        string targetDir,
        string title = "我的 EgoPro 外部工程",
        string author = "Creator")
    {
        string root = Path.GetFullPath(targetDir);
        Directory.CreateDirectory(root);
        string scriptsDir = Path.Combine(root, "scripts");
        string dataDir = Path.Combine(root, "data");
        string localizationDir = Path.Combine(root, "localization");
        string packageDir = Path.Combine(root, "package");
        string modsDir = Path.Combine(root, "mods");
        string savesDir = Path.Combine(root, "saves");
        string extDir = Path.Combine(root, "external_data");

        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(localizationDir);
        Directory.CreateDirectory(Path.Combine(localizationDir, "zh-CN"));
        Directory.CreateDirectory(Path.Combine(localizationDir, "en-US"));
        Directory.CreateDirectory(Path.Combine(localizationDir, "ja-JP"));
        Directory.CreateDirectory(packageDir);
        Directory.CreateDirectory(modsDir);
        Directory.CreateDirectory(savesDir);
        Directory.CreateDirectory(extDir);

        string safeId = string.Concat(title.ToLowerInvariant().Where(static c => char.IsLetterOrDigit(c) || c == '_'));
        if (string.IsNullOrWhiteSpace(safeId)) safeId = "egopro_external_game";

        var manifest = new EgoProProjectManifest
        {
            SchemaVersion = 2,
            ProjectId = safeId,
            Title = string.IsNullOrWhiteSpace(title) ? "我的 EgoPro 外部工程" : title.Trim(),
            Version = "0.1.0",
            Author = string.IsNullOrWhiteSpace(author) ? "Creator" : author.Trim(),
            Description = "EgoPro 外部独立游戏项目（scripts/ EraScript、data/ 数据、localization/ 本地化含 .zip、package/ .pck、mods/ 模组，支持热重载）",
            ScriptsDir = "scripts",
            DataDir = "data",
            LocalizationDir = "localization",
            PackageDir = "package",
            ModsDir = "mods",
            DefaultLocale = "zh-CN",
            SavesDir = "saves",
            ExternalDataDir = "external_data",
            EntryKojo = "scripts/duel_events.erk",
            HotReloadEnabled = true,
            ZeroKonamiCompliant = true,
            NonCommercialLearningOnly = true,
        };
        SaveManifest(root, manifest);

        string entryErk = Path.Combine(scriptsDir, "duel_events.erk");
        if (!File.Exists(entryErk))
        {
            File.WriteAllText(entryErk,
                "// 外部项目 EraScript 口上与事件入口（保存后支持热重载生效）\r\n" +
                "// player / self 始终代表「决斗者」，支持四性别：male / female / futanari / genderless\r\n" +
                "// monster_gender(card_code) 默认返回 \"genderless\"（无性别），可在 data/monster_genders.json 中覆写\r\n" +
                "// tr(key, fallback) 可读取 localization/ 目录或 .zip 语言包中的多语种文本\r\n\r\n" +
                "@EVENT(\"duel_start\")\r\n" +
                "@KOJO on_duel_start\r\n" +
                "\tplayer.normal: ${tr(\"duel.welcome\", \"外部项目脚本已载入！\")} [${current_locale()}] ${player.name}（${player.gender_label}）\r\n" +
                "\t@RETURN true\r\n\r\n" +
                "@EVENT(\"duel_talk\")\r\n" +
                "@KOJO on_duel_talk\r\n" +
                "\tplayer.normal: 第 ${duel.turn} 回合（${duel.phase}），LP ${duel.self_lp}。\r\n" +
                "\t@CHOICE \"focus\" 专注思考下一手连锁\r\n" +
                "\t\tplayer.normal: 冷静分析局势，准备展开反击。\r\n" +
                "\t@CHOICE \"check\" 确认当前状态\r\n" +
                "\t\tplayer.normal: 决斗者性别=${player_gender()}，默认怪兽性别=${monster_gender(90000101)}。\r\n" +
                "\t@RETURN true\r\n",
                Encoding.UTF8);
        }

        string sampleErs = Path.Combine(scriptsDir, "game_rules.ers");
        if (!File.Exists(sampleErs))
        {
            File.WriteAllText(sampleErs,
                "// 外部项目 EraScript 共享逻辑脚本（零内置库沙箱运行，保存自动热重载）\r\n" +
                "export function calc_turn_bonus(turn: int, self_lp: int): int {\r\n" +
                "    return turn >= 3 && self_lp > 0 ? 10 : 5\r\n" +
                "}\r\n",
                Encoding.UTF8);
        }

        string monsterGendersJson = Path.Combine(dataDir, "monster_genders.json");
        if (!File.Exists(monsterGendersJson))
        {
            File.WriteAllText(monsterGendersJson,
                "{\r\n" +
                "  \"default_monster_gender\": \"genderless\",\r\n" +
                "  \"supported_genders\": [\"male\", \"female\", \"futanari\", \"genderless\"],\r\n" +
                "  \"overrides\": {}\r\n" +
                "}\r\n",
                Encoding.UTF8);
        }

        string charaErc = Path.Combine(dataDir, "characters.erc");
        if (!File.Exists(charaErc))
        {
            File.WriteAllText(charaErc,
                "// 外部项目角色与世界数据（.erc）\r\n" +
                "// 决斗者拥有独立档案，此处仅定义外部项目原创 NPC / 地点数据\r\n\r\n" +
                "location duel_hall {\r\n" +
                "\tname = \"自由决斗大厅\"\r\n" +
                "\tallow_duel = true\r\n" +
                "}\r\n",
                Encoding.UTF8);
        }

        string pkgReadme = Path.Combine(packageDir, "README_PACKAGE.txt");
        if (!File.Exists(pkgReadme))
        {
            File.WriteAllText(pkgReadme,
                "=== package/ 资源包目录（Godot .pck）===\r\n" +
                "将外部原创场景、体素模型、立绘或音频打包为 .pck 放入本目录，EgoPro 启动器加载项目时会自动按字母顺序挂载。\r\n" +
                "注意：EraScript 脚本请留在 scripts/、数据留在 data/、模组留在 mods/，以保持明文热重载与零 .pck 锁死体验。\r\n" +
                "合规红线：严禁在 .pck 中夹带任何科乐美（Konami）或第三方受版权保护素材。\r\n",
                Encoding.UTF8);
        }

        string modsReadme = Path.Combine(modsDir, "README_MODS.txt");
        if (!File.Exists(modsReadme))
        {
            File.WriteAllText(modsReadme,
                "=== mods/ 开放模组目录（支持热重载）===\r\n" +
                "每个模组放在独立子目录 mods/<mod_id>/ 下，可包含：\r\n" +
                "- scripts/       模组 EraScript 脚本（.ers / .erk）\r\n" +
                "- data/          模组数据与 monster_genders.json 覆写\r\n" +
                "- localization/  模组多语种翻译（散文件或 .zip 语言包，自动覆盖基础词条）\r\n" +
                "- package/       模组资源包（.pck）\r\n",
                Encoding.UTF8);
        }

        WriteStarterLocalizationFiles(localizationDir);

        return new EgoProWorkspaceLocator(root, manifest, "explicit");
    }

    /// <summary>
    /// 在指定 <c>localization/</c> 目录生成中/英/日三语示例与本地化指南（不含任何版权内容）。
    /// </summary>
    public static void WriteStarterLocalizationFiles(string localizationDir)
    {
        Directory.CreateDirectory(localizationDir);
        Directory.CreateDirectory(Path.Combine(localizationDir, "zh-CN"));
        Directory.CreateDirectory(Path.Combine(localizationDir, "en-US"));
        Directory.CreateDirectory(Path.Combine(localizationDir, "ja-JP"));

        string readmePath = Path.Combine(localizationDir, "README_LOCALIZATION.md");
        if (!File.Exists(readmePath))
        {
            File.WriteAllText(readmePath,
                "# localization/ 本地化与 `.zip` 语言包使用指南\r\n\r\n" +
                "本目录支持**散文件**与 **`.zip` 语言压缩包** 直接热加载，修改保存或拖入新 `.zip` 即可实时生效（也可按 `F5` 手动热载）：\r\n\r\n" +
                "1. **散文件结构**：\r\n" +
                "   - `localization/zh-CN/ui.json`（扁平 Key-Value JSON）\r\n" +
                "   - `localization/en-US/ui.json`（ParaTranz JSON 数组示例）\r\n" +
                "   - `localization/ja-JP/ui.po`（GNU Gettext `.po` 日语示例）\r\n" +
                "   - `localization/common.csv`（多语种 `keys,zh-CN,en-US,ja-JP` 表格示例）\r\n" +
                "2. **`.zip` 语言包结构**：直接将 `localization/ja-JP-pack.zip` 或 `localization/en-US.zip` 放入 `localization/` 或 `mods/<id>/localization/` 即可免解压挂载，包内可包含 `manifest.json` 与 `en-US/*.json`、`ja-JP/*.po`、`common.csv` 等任意支持格式。\r\n" +
                "3. **覆盖优先级**：`localization/*.zip` < `localization/**` 散文件 < `mods/*/localization/*.zip` < `mods/*/localization/**` 散文件。\r\n" +
                "4. **EraScript 调用方式**：在 `.erk` / `.ers` 中使用 `${tr(\"duel.welcome\", \"默认中文文本\")}` 与 `${current_locale()}`。\r\n",
                Encoding.UTF8);
        }

        string commonCsv = Path.Combine(localizationDir, "common.csv");
        if (!File.Exists(commonCsv))
        {
            File.WriteAllText(commonCsv,
                "keys,zh-CN,en-US,ja-JP\r\n" +
                "role.player,决斗者,Duelist,デュエリスト\r\n" +
                "gender.male,男性,Male,男性\r\n" +
                "gender.female,女性,Female,女性\r\n" +
                "gender.futanari,扶她,Futanari,ふたなり\r\n" +
                "gender.genderless,无性别,Genderless,無性別\r\n" +
                "rule.monster_default_gender,默认所有怪兽均为无性别,All monsters default to Genderless,デフォルトではすべてのモンスターが無性別です\r\n" +
                "notice.free_learning_only,仅供个人学习与免费体验，零官方版权素材，严禁商用,For personal learning and free non-commercial use only (Zero copyrighted official assets),個人学習・無料体験専用（公式素材不使用・商用厳禁）\r\n" +
                "about.original_work,\"灵感源自《游戏王》系列。漫画原作为高桥和希，相关原作与知识产权归高桥和希 / Studio Dice、集英社、KONAMI（科乐美）等原权利方所有。\",\"Inspired by the Yu-Gi-Oh! series. Original manga by Kazuki Takahashi; all original works and IP belong to Kazuki Takahashi / Studio Dice, Shueisha, KONAMI, and their respective rights holders.\",\"『遊☆戯☆王』シリーズに着想を得た非公式シミュレーターです。原作漫画は高橋和希氏によるものであり、原作および知的財産権は高橋和希／スタジオ・ダイス、集英社、KONAMI等の各権利者に帰属します。\"\r\n" +
                "about.non_affiliated,\"本项目与原作者、原版权方及关联公司无任何官方关联、背书或授权关系。\",\"This project has no official affiliation with, endorsement by, or license from the original author, rights holders, or affiliated companies.\",\"本プロジェクトは原作者・各権利者および関連企業とは一切の公式な関係・提携・許諾を有しません。\"\r\n" +
                "about.license,\"本项目不作个人归属宣示，代码与框架采用 EDOPro License 开放与复用；上游依赖（如 EraScript、YGOProSharp 等）请分别遵守其各自许可。\",\"This project makes no personal proprietary ownership claim; its code and framework are made available under the EDOPro License. Upstream dependencies (such as EraScript and YGOProSharp) remain subject to their respective licenses.\",\"本プロジェクトは個人による独占的帰属を主張せず、コードとフレームワークには EDOPro License を適用します。EraScript・YGOProSharp などの上流依存は各ライセンスに従ってください。\"\r\n" +
                "about.assets_and_noncommercial,\"本仓库及打包发行物不包含、不分发任何第三方受版权保护的卡图、音频、立绘或官方文本；仅供个人学习与免费体验，严禁用于任何商业用途。\",\"This repository and its packaged releases neither include nor distribute any third-party copyrighted card artwork, audio, character illustrations, or official text. Strictly for personal study and free non-commercial use.\",\"本リポジトリおよび配布パッケージには、第三者の著作権で保護されたカード画像・音声・立ち絵・公式テキストは一切含まれておらず再配布も行いません。個人の学習および無料体験専用であり商用利用は厳禁です。\"\r\n",
                Encoding.UTF8);
        }

        string zhJson = Path.Combine(localizationDir, "zh-CN", "ui.json");
        if (!File.Exists(zhJson))
        {
            File.WriteAllText(zhJson,
                "{\r\n" +
                "  \"ui.start_duel\": \"开始决斗\",\r\n" +
                "  \"ui.hot_reload\": \"热重载\",\r\n" +
                "  \"ui.settings\": \"设置\",\r\n" +
                "  \"ui.about\": \"关于与许可\",\r\n" +
                "  \"about.title\": \"关于 EgoPro / EgoAlterSphere\",\r\n" +
                "  \"duel.welcome\": \"外部项目脚本已载入！祝决斗顺利！\",\r\n" +
                "  \"duel.turn_banner\": \"我方回合\"\r\n" +
                "}\r\n",
                Encoding.UTF8);
        }

        // 英文 ParaTranz JSON 数组示例
        string enJson = Path.Combine(localizationDir, "en-US", "ui.json");
        if (!File.Exists(enJson))
        {
            File.WriteAllText(enJson,
                "[\r\n" +
                "  { \"key\": \"ui.start_duel\", \"original\": \"开始决斗\", \"translation\": \"Start Duel\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"ui.hot_reload\", \"original\": \"热重载\", \"translation\": \"Hot Reload\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"ui.settings\", \"original\": \"设置\", \"translation\": \"Settings\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"ui.about\", \"original\": \"关于与许可\", \"translation\": \"About & Licenses\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"about.title\", \"original\": \"关于 EgoPro / EgoAlterSphere\", \"translation\": \"About EgoPro / EgoAlterSphere\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"duel.welcome\", \"original\": \"外部项目脚本已载入！祝决斗顺利！\", \"translation\": \"External project scripts loaded! Have a great duel!\", \"stage\": 1 },\r\n" +
                "  { \"key\": \"duel.turn_banner\", \"original\": \"我方回合\", \"translation\": \"YOUR TURN\", \"stage\": 1 }\r\n" +
                "]\r\n",
                Encoding.UTF8);
        }

        // 日语 GNU Gettext .po 示例
        string jaPo = Path.Combine(localizationDir, "ja-JP", "ui.po");
        if (!File.Exists(jaPo))
        {
            File.WriteAllText(jaPo,
                "msgid \"\"\r\n" +
                "msgstr \"\"\r\n" +
                "\"Language: ja-JP\\n\"\r\n" +
                "\"Content-Type: text/plain; charset=UTF-8\\n\"\r\n\r\n" +
                "msgctxt \"ui.start_duel\"\r\n" +
                "msgid \"开始决斗\"\r\n" +
                "msgstr \"デュエル開始\"\r\n\r\n" +
                "msgctxt \"ui.hot_reload\"\r\n" +
                "msgid \"热重载\"\r\n" +
                "msgstr \"ホットリロード\"\r\n\r\n" +
                "msgctxt \"ui.settings\"\r\n" +
                "msgid \"设置\"\r\n" +
                "msgstr \"設定\"\r\n\r\n" +
                "msgctxt \"ui.about\"\r\n" +
                "msgid \"关于与许可\"\r\n" +
                "msgstr \"このアプリについて・ライセンス\"\r\n\r\n" +
                "msgctxt \"about.title\"\r\n" +
                "msgid \"关于 EgoPro / EgoAlterSphere\"\r\n" +
                "msgstr \"EgoPro / EgoAlterSphere について\"\r\n\r\n" +
                "msgctxt \"duel.welcome\"\r\n" +
                "msgid \"外部项目脚本已载入！祝决斗顺利！\"\r\n" +
                "msgstr \"外部プロジェクトのスクリプトを読み込みました！良いデュエルを！\"\r\n\r\n" +
                "msgctxt \"duel.turn_banner\"\r\n" +
                "msgid \"我方回合\"\r\n" +
                "msgstr \"自分のターン\"\r\n",
                Encoding.UTF8);
        }
    }

    /// <summary>
    /// Android 共享存储根目录下对用户完全可见的标准外置开放目录（与 <c>/storage/emulated/0/YGOMobile</c> 同级）：
    /// 安卓玩家可直接在文件管理器中将 Mod 文件夹放入 <c>/storage/emulated/0/EgoProMobile/mods/&lt;mod_id&gt;/</c>。
    /// </summary>
    public const string AndroidPublicRootPath = "/storage/emulated/0/EgoProMobile";

    /// <summary>
    /// 移动端（Android / iOS）开放目录初始化：
    /// 在可写用户数据目录（优先 Android 共享目录 <c>/storage/emulated/0/EgoProMobile</c>，未授权时回退应用专属目录）
    /// 创建标准目录骨架（<c>scripts/</c>、<c>data/</c>、<c>localization/</c>、<c>package/</c>、
    /// <c>mods/</c>、<c>saves/</c>、<c>decks/</c>、<c>external_data/</c>、<c>avatars/</c>）。
    /// </summary>
    public static EgoProWorkspaceLocator EnsureMobileOpenDataLayout(
        string writableDataRoot,
        string resolutionSource = "android_userdata")
    {
        string root = Path.GetFullPath(writableDataRoot);
        Directory.CreateDirectory(root);

        string[] subdirs =
        [
            "scripts",
            "data",
            "localization",
            "package",
            "mods",
            "saves",
            "decks",
            "external_data",
            "avatars",
        ];
        foreach (string sub in subdirs)
            Directory.CreateDirectory(Path.Combine(root, sub));

        const string guideText =
            "=== EgoProMobile 安卓外置目录使用指南（与 YGOMobile 同级）===\n" +
            "路径：内部存储/EgoProMobile/（/storage/emulated/0/EgoProMobile/）\n\n" +
            "【如何安装 Mod（两种方式）】\n" +
            "方式 1（手动解压，推荐）：\n" +
            "  将 Mod 文件夹直接放入本目录的 mods/ 下，例如：\n" +
            "  /storage/emulated/0/EgoProMobile/mods/ryugu_sisters/mod.json\n" +
            "  /storage/emulated/0/EgoProMobile/mods/ryugu_sisters/data/...\n" +
            "  /storage/emulated/0/EgoProMobile/mods/ryugu_sisters/scripts/...\n" +
            "  /storage/emulated/0/EgoProMobile/mods/ryugu_sisters/portraits/...\n" +
            "  /storage/emulated/0/EgoProMobile/mods/ryugu_sisters/cg/...\n" +
            "  放好后重启游戏，或在工作台「Mod 工坊」点击热重载即可生效！\n\n" +
            "方式 2（游戏内一键导入 .zip）：\n" +
            "  打开大厅「创作工坊 / 角色与Mod」→「Mod 工坊」→ 点击「导入 .zip」选择 Mod 压缩包即可自动解压安装。\n\n" +
            "【全部子目录说明】\n" +
            "1. mods/          : 放入开放模组文件夹（支持角色、立绘、口上、CG、本地化热重载）\n" +
            "2. scripts/       : 放入外部 EraScript 剧本（.ers / .erk）\n" +
            "3. data/          : 放入外部游戏静态数据（.erc / .json）\n" +
            "4. localization/  : 放入多语种散文件或 .zip 语言包\n" +
            "5. package/       : 放入可选 Godot .pck 资源包\n" +
            "6. decks/         : 决斗卡组（.ydk）\n" +
            "7. avatars/       : 自定义决斗者头像 player.png / partner.png / opp1.png / opp2.png\n" +
            "8. external_data/ : 自备 BYOD 卡库目录（也支持自动只读挂载 /storage/emulated/0/YGOMobile）\n" +
            "9. saves/         : 存档与个人设置\n";

        string readmeModsPath = Path.Combine(root, "README_ANDROID_MODS.txt");
        if (!File.Exists(readmeModsPath))
            File.WriteAllText(readmeModsPath, guideText, Encoding.UTF8);

        string readmeByodPath = Path.Combine(root, "README_ANDROID_BYOD.txt");
        if (!File.Exists(readmeByodPath))
            File.WriteAllText(readmeByodPath, guideText, Encoding.UTF8);

        EgoProProjectManifest manifest = LoadManifestOrDefault(root);
        return new EgoProWorkspaceLocator(root, manifest, resolutionSource);
    }

    /// <summary>
    /// 尝试初始化 Android 共享存储公共目录 <c>/storage/emulated/0/EgoProMobile</c>（或自定义测试根目录）：
    /// 仅当目录可创建且实际可写时返回就绪工作区，并将此前应用沙箱中的首次存档/模组/卡组无损增量迁入（绝不覆盖已有文件）。
    /// 未授予所有文件访问权限时安全返回 <c>null</c>。
    /// </summary>
    public static EgoProWorkspaceLocator? TryEnsureAndroidPublicWorkspace(
        string? sandboxFallbackRoot = null,
        string publicRoot = AndroidPublicRootPath)
    {
        if (string.IsNullOrWhiteSpace(publicRoot))
            return null;

        try
        {
            string fullPublic = Path.GetFullPath(publicRoot);
            Directory.CreateDirectory(fullPublic);
            if (!IsDirectoryWritable(fullPublic))
                return null;

            EgoProWorkspaceLocator ws = EnsureMobileOpenDataLayout(fullPublic, "android_egopromobile");

            if (!string.IsNullOrWhiteSpace(sandboxFallbackRoot))
            {
                string fullSandbox = Path.GetFullPath(sandboxFallbackRoot);
                if (!string.Equals(fullSandbox, fullPublic, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(fullSandbox))
                {
                    foreach (string sub in new[] { "saves", "mods", "decks", "avatars" })
                        CopyDirectoryMissingFilesOnly(Path.Combine(fullSandbox, sub), Path.Combine(fullPublic, sub));
                }
            }

            return ws;
        }
        catch
        {
            return null;
        }
    }

    private static void CopyDirectoryMissingFilesOnly(string sourceDir, string destDir)
    {
        if (!Directory.Exists(sourceDir))
            return;
        try
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(sourceDir, file);
                string dst = Path.Combine(destDir, rel);
                if (File.Exists(dst))
                    continue;
                string? parent = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);
                File.Copy(file, dst, overwrite: false);
            }
        }
        catch
        {
            // Non-fatal best-effort migration
        }
    }

    public static EgoProWorkspaceLocator Resolve(
        string? explicitProjectRoot = null,
        string? executableDir = null,
        string? godotProjectRoot = null,
        IReadOnlyList<string>? commandLineArgs = null,
        string? mobileUserDataRoot = null,
        string? desktopFallbackUserDataRoot = null)
    {
        if (TryAcceptRoot(explicitProjectRoot, "explicit", out EgoProWorkspaceLocator? found))
            return found!;

        IReadOnlyList<string> args = commandLineArgs ?? Environment.GetCommandLineArgs();
        string? cliProject = ParseProjectDirFromArgs(args);
        if (TryAcceptRoot(cliProject, "cli_arg", out found))
            return found!;

        string? envDir = Environment.GetEnvironmentVariable("EGOPRO_PROJECT_DIR");
        if (TryAcceptRoot(envDir, "env_var", out found))
            return found!;

        if (!string.IsNullOrWhiteSpace(mobileUserDataRoot))
            return EnsureMobileOpenDataLayout(mobileUserDataRoot);

        string exeBase = !string.IsNullOrWhiteSpace(executableDir)
            ? executableDir!
            : AppContext.BaseDirectory;
        string? macBundleParent = TryResolveMacAppBundleParent(exeBase);
        if (macBundleParent is not null && TryAcceptRoot(macBundleParent, "exe_sibling", out found, requireProjectMarker: true))
            return found!;
        if (TryAcceptRoot(exeBase, "exe_sibling", out found, requireProjectMarker: true))
            return found!;

        if (TryAcceptRoot(godotProjectRoot, "godot_project", out found))
            return found!;

        string cwd = Directory.GetCurrentDirectory();
        if (TryAcceptRoot(cwd, "cwd", out found, requireProjectMarker: true))
            return found!;

        // macOS .app 包内 (Contents/MacOS) 或只读安装目录（如 /Applications、/usr/bin、AppTranslocation）不可写时，
        // 自动回退到跨平台可写用户数据目录（~/Library/Application Support/EgoPro 或 ~/.local/share/EgoPro）
        if (macBundleParent is not null)
        {
            if (IsDirectoryWritable(macBundleParent))
                return new EgoProWorkspaceLocator(macBundleParent, new EgoProProjectManifest(), "macos_bundle_sibling");
            if (!string.IsNullOrWhiteSpace(desktopFallbackUserDataRoot))
                return EnsureDesktopUserDataLayout(desktopFallbackUserDataRoot);
        }

        if (Directory.Exists(exeBase) && IsDirectoryWritable(exeBase))
            return new EgoProWorkspaceLocator(exeBase, new EgoProProjectManifest(), "fallback");

        if (!string.IsNullOrWhiteSpace(desktopFallbackUserDataRoot))
            return EnsureDesktopUserDataLayout(desktopFallbackUserDataRoot);

        string fallbackDir = Directory.Exists(exeBase) ? exeBase : cwd;
        return new EgoProWorkspaceLocator(fallbackDir, new EgoProProjectManifest(), "fallback");
    }

    /// <summary>
    /// 若可执行文件位于 macOS <c>*.app/Contents/MacOS</c>（或 <c>Contents/Resources</c>）包内，返回 <c>.app</c> 所在的同级目录。
    /// </summary>
    public static string? TryResolveMacAppBundleParent(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            string normalized = Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            DirectoryInfo? cur = new(normalized);
            for (int depth = 0; depth < 5 && cur is not null; depth++, cur = cur.Parent)
            {
                if (cur.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase) && cur.Parent is not null)
                    return cur.Parent.FullName;
            }
        }
        catch
        {
        }

        return null;
    }

    private static EgoProWorkspaceLocator EnsureDesktopUserDataLayout(string writableDataRoot)
    {
        string root = Path.GetFullPath(writableDataRoot);
        Directory.CreateDirectory(root);
        foreach (string sub in new[] { "scripts", "data", "localization", "package", "mods", "saves", "external_data", "avatars" })
            Directory.CreateDirectory(Path.Combine(root, sub));

        EgoProProjectManifest manifest = LoadManifestOrDefault(root);
        return new EgoProWorkspaceLocator(root, manifest, "desktop_userdata");
    }

    private static bool IsDirectoryWritable(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return false;
            string probe = Path.Combine(dir, ".egopro_write_probe_" + Guid.NewGuid().ToString("N"));
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static EgoProProjectManifest LoadManifestOrDefault(string gameRoot)
    {
        string path = Path.Combine(gameRoot, ManifestFileName);
        if (!File.Exists(path))
            return new EgoProProjectManifest();

        try
        {
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<EgoProProjectManifest>(json, s_jsonOptions)
                   ?? new EgoProProjectManifest();
        }
        catch
        {
            return new EgoProProjectManifest();
        }
    }

    public static void SaveManifest(string gameRoot, EgoProProjectManifest manifest)
    {
        Directory.CreateDirectory(gameRoot);
        string path = Path.Combine(gameRoot, ManifestFileName);
        string json = JsonSerializer.Serialize(manifest, s_jsonOptions);
        File.WriteAllText(path, json);
    }

    private static string? ParseProjectDirFromArgs(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            if (string.Equals(a, "--project", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                return args[i + 1];
            if (a.StartsWith("--project=", StringComparison.OrdinalIgnoreCase))
                return a["--project=".Length..].Trim('"');
        }

        for (int i = 1; i < args.Count; i++)
        {
            string a = args[i].Trim('"');
            if (string.IsNullOrWhiteSpace(a) || a.StartsWith('-'))
                continue;
            if (Directory.Exists(a) && HasProjectMarker(a))
                return a;
            if (File.Exists(a) && string.Equals(Path.GetFileName(a), ManifestFileName, StringComparison.OrdinalIgnoreCase))
                return Path.GetDirectoryName(a);
        }

        return null;
    }

    private static bool TryAcceptRoot(
        string? candidate,
        string source,
        out EgoProWorkspaceLocator? locator,
        bool requireProjectMarker = false)
    {
        locator = null;
        if (string.IsNullOrWhiteSpace(candidate))
            return false;

        string full;
        try { full = Path.GetFullPath(candidate.Trim('"')); }
        catch { return false; }

        if (!Directory.Exists(full))
            return false;

        if (requireProjectMarker && !HasProjectMarker(full))
            return false;

        EgoProProjectManifest manifest = LoadManifestOrDefault(full);
        locator = new EgoProWorkspaceLocator(full, manifest, source);
        return true;
    }

    public static bool HasProjectMarker(string dir) =>
        File.Exists(Path.Combine(dir, ManifestFileName)) ||
        Directory.Exists(Path.Combine(dir, "scripts")) ||
        Directory.Exists(Path.Combine(dir, "data")) ||
        Directory.Exists(Path.Combine(dir, "localization")) ||
        Directory.Exists(Path.Combine(dir, "package")) ||
        Directory.Exists(Path.Combine(dir, "content"));
}
