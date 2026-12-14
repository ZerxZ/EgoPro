using System.Text;
using EraScript.Ast;
using EraScript.Diagnostics;
using EraScript.Parsing;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

/// <summary>
/// 纯 C# EraScript（<c>.erc</c>）外部内容编译加载器与序列化器（零 Godot 依赖）：
/// <list type="bullet">
///   <item>100% 由上游 Roslyn 增量源生成器 <c>EraScript.Generators.EraConfigGenerator</c>（<c>[EraConfig]</c>）零反射生成去糖规则表、LSP 元数据与 AST 水合器；</item>
///   <item>按「本体 <c>data/</c> → 启用 Mod 拓扑序 <c>mods/&lt;id&gt;/data/</c>」加载，原生支持 <c>defaults("kind")</c>、<c>extends("base_key")</c> 实体继承以及 Mod 同 ID 增量字段/集合覆写（<c>set_*</c> / <c>add_*</c> / <c>remove_*</c>）；</item>
///   <item>提供无损 <see cref="FormatWorldErc"/> 写回能力，供 Studio 开放世界地图编辑器实时编辑与热重载。</item>
/// </list>
/// </summary>
public static class EraGameContentRegistry
{
    private static readonly HostTypeCatalog s_contentCatalog = CreateContentCatalog();
    private static readonly object s_cacheLock = new();
    private static EraGameContentSnapshot? s_cachedDefault;

    public static EraGameContentSnapshot GetOrLoadDefault()
    {
        lock (s_cacheLock)
        {
            s_cachedDefault ??= LoadFromWorkspace(null);
            return s_cachedDefault;
        }
    }

    public static void InvalidateCache()
    {
        lock (s_cacheLock)
            s_cachedDefault = null;
    }

    /// <summary>
    /// 构建预注册全部 <c>[EraConfig]</c> 源生成描述符的 <see cref="HostTypeCatalog"/>（共享去糖规则、别名与 LSP 补全）。
    /// </summary>
    public static HostTypeCatalog CreateContentCatalog()
    {
        var catalog = HostTypeCatalog.CreateDefault();
        EgoProjectErcConfig.RegisterToCatalog(catalog);
        EgoCityErcConfig.RegisterToCatalog(catalog);
        EgoDistrictErcConfig.RegisterToCatalog(catalog);
        EgoRoomErcConfig.RegisterToCatalog(catalog);
        EgoBiomeAffixErcConfig.RegisterToCatalog(catalog);
        EgoCharaErcConfig.RegisterToCatalog(catalog);
        EgoCardErcConfig.RegisterToCatalog(catalog);
        EgoDeckErcConfig.RegisterToCatalog(catalog);
        EgoStoryEventErcConfig.RegisterToCatalog(catalog);
        EgoCommandCategoryErcConfig.RegisterToCatalog(catalog);
        EgoCommandErcConfig.RegisterToCatalog(catalog);
        EgoStorytellerErcConfig.RegisterToCatalog(catalog);
        EgoIncidentTemplateErcConfig.RegisterToCatalog(catalog);
        EgoDungeonRelicErcConfig.RegisterToCatalog(catalog);
        EgoDungeonMysteryErcConfig.RegisterToCatalog(catalog);
        EgoDungeonEnemyErcConfig.RegisterToCatalog(catalog);
        EgoShopPackErcConfig.RegisterToCatalog(catalog);
        EgoShopTierErcConfig.RegisterToCatalog(catalog);
        EgoShopFacilityErcConfig.RegisterToCatalog(catalog);
        EgoShopCustomerErcConfig.RegisterToCatalog(catalog);
        EgoDuelWagerErcConfig.RegisterToCatalog(catalog);
        EgoCardSpiritErcConfig.RegisterToCatalog(catalog);
        EgoMaterialComboErcConfig.RegisterToCatalog(catalog);
        EgoCosmeticErcConfig.RegisterToCatalog(catalog);
        EgoSoloGateErcConfig.RegisterToCatalog(catalog);
        EgoSoloNodeErcConfig.RegisterToCatalog(catalog);
        EgoMissionErcConfig.RegisterToCatalog(catalog);
        EgoUiThemeErcConfig.RegisterToCatalog(catalog);
        EgoUiEntryErcConfig.RegisterToCatalog(catalog);
        DuelDefaultsConfig.RegisterToCatalog(catalog);
        DialogueSceneConfig.RegisterToCatalog(catalog);
        EgoUiTextErcConfig.RegisterToCatalog(catalog);
        EgoSchemaCategoryErcConfig.RegisterToCatalog(catalog);
        EgoTalentErcConfig.RegisterToCatalog(catalog);
        EgoAbilitySchemaErcConfig.RegisterToCatalog(catalog);
        EgoStatSchemaErcConfig.RegisterToCatalog(catalog);
        EgoCgErcConfig.RegisterToCatalog(catalog);
        EgoFieldTileErcConfig.RegisterToCatalog(catalog);
        FieldEconomyConfig.RegisterToCatalog(catalog);
        FieldVisitorConfig.RegisterToCatalog(catalog);
        NpcScheduleConfig.RegisterToCatalog(catalog);
        NpcSimulationConfig.RegisterToCatalog(catalog);
        EgoFieldReactionErcConfig.RegisterToCatalog(catalog);
        catalog.RegisterConfigKind("mod");
        return catalog;
    }

    /// <summary>
    /// 从当前工作区（本体 <c>data/</c> + 启用 Mod 的 <c>data/</c>）加载全部 <c>.erc</c> 内容。
    /// 若未提供工作区，自动探测当前目录与可执行文件旁的 <c>data/</c> 目录。
    /// </summary>
    public static EraGameContentSnapshot LoadFromWorkspace(EgoProWorkspaceLocator? workspace)
    {
        var dirs = new List<string>();
        string? defaultBaseData = ProbeDefaultDataDirectory();
        if (!string.IsNullOrEmpty(defaultBaseData))
            dirs.Add(defaultBaseData);

        if (workspace is not null)
        {
            if (Directory.Exists(workspace.DataRoot))
                dirs.Add(workspace.DataRoot);
            foreach (string modDir in workspace.EnumerateOrderedEnabledModDirectories())
            {
                string modData = Path.Combine(modDir, "data");
                if (Directory.Exists(modData))
                    dirs.Add(modData);
            }
        }

        return LoadFromDirectories(dirs);
    }

    /// <summary>
    /// 按给定目录顺序编译加载全部 <c>.erc</c> 配置文件（后加载目录中的同 ID 声明块自动增量覆写前序定义）。
    /// </summary>
    public static EraGameContentSnapshot LoadFromDirectories(IEnumerable<string> dataDirectories)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string dir in dataDirectories)
        {
            if (string.IsNullOrWhiteSpace(dir) || IsProtectedSystemRoot(dir))
                continue;

            try
            {
                if (!Directory.Exists(dir))
                    continue;

                foreach (string file in Directory.EnumerateFiles(dir, "*.erc", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string full = Path.GetFullPath(file);
                    if (seen.Add(full))
                        files.Add(full);
                }
            }
            catch
            {
                // Android root partition (/data) or restricted sandbox directory: fail-soft without crashing boot.
            }
        }

        return LoadFromFiles(files);
    }

    public static EraGameContentSnapshot LoadFromFiles(IEnumerable<string> ercFiles)
    {
        var state = new ContentHydrationState();
        foreach (string file in ercFiles)
        {
            if (!File.Exists(file))
                continue;

            string source;
            try
            {
                source = File.ReadAllText(file, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                state.Diagnostics.Add($"[IO] 读取失败 {file}: {ex.Message}");
                continue;
            }

            ParseInto(source, file, state);
            state.LoadedFiles.Add(file);
        }

        return state.BuildSnapshot();
    }

    public static EraGameContentSnapshot LoadFromSource(string ercSource, string virtualPath = "inline.erc")
    {
        var state = new ContentHydrationState();
        ParseInto(ercSource, virtualPath, state);
        state.LoadedFiles.Add(virtualPath);
        return state.BuildSnapshot();
    }

    public static string? ProbeDefaultDataDirectory()
    {
        string[] candidates =
        [
            TryCombineSafe(SafeGetCurrentDirectory(), "data"),
            TryCombineSafe(AppContext.BaseDirectory, "data"),
        ];

        foreach (string c in candidates)
        {
            if (SafeHasErcFiles(c))
                return Path.GetFullPath(c);
        }

        // Walk upwards up to 8 parents (supports running dotnet test from backend/EgoPro.Backend.Tests/bin/Debug/net10.0)
        // Guarded against Android root partitions (/, /data, /data/user, /data/user/0) which throw UnauthorizedAccessException!
        string? cur = (AppContext.BaseDirectory ?? "").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
        {
            if (IsProtectedSystemRoot(cur))
                break;

            string probe = TryCombineSafe(cur, "data");
            if (SafeHasErcFiles(probe))
                return Path.GetFullPath(probe);

            try { cur = Directory.GetParent(cur)?.FullName; }
            catch { break; }
        }

        return null;
    }

    public static bool IsProtectedSystemRoot(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return true;

        string norm = path.Trim().Replace('\\', '/').TrimEnd('/');
        if (norm.Length == 0)
            return true; // "/"

        return norm.Equals("/data", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/data/data", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/data/user", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/data/user/0", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/system", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/vendor", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/apex", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/proc", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/dev", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("/storage/emulated", StringComparison.OrdinalIgnoreCase);
    }

    private static string SafeGetCurrentDirectory()
    {
        try { return Directory.GetCurrentDirectory(); }
        catch { return string.Empty; }
    }

    private static string TryCombineSafe(string? basePath, string child)
    {
        if (string.IsNullOrWhiteSpace(basePath) || IsProtectedSystemRoot(basePath))
            return string.Empty;
        try { return Path.Combine(basePath, child); }
        catch { return string.Empty; }
    }

    private static bool SafeHasErcFiles(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || IsProtectedSystemRoot(dir))
            return false;
        try
        {
            return Directory.Exists(dir) &&
                   Directory.EnumerateFiles(dir, "*.erc", SearchOption.AllDirectories).Any();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 探测卡包脚本目录（用于按 <see cref="EraCardDef.EffectScriptFile"/> 动态加载独立 <c>.lua</c> 卡片效果脚本，含启用 Mod 的 <c>data/cards/scripts</c>）。
    /// </summary>
    public static IReadOnlyList<string> ProbeCardScriptDirectories(EgoProWorkspaceLocator? workspace = null)
    {
        var dirs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
            string full = Path.GetFullPath(dir);
            if (seen.Add(full))
                dirs.Add(full);
        }

        // Mod card scripts take precedence over base data/cards/scripts when matching by filename
        if (workspace is not null)
        {
            foreach (string modDir in workspace.EnumerateOrderedEnabledModDirectories().Reverse())
            {
                TryAdd(Path.Combine(modDir, "data", "cards", "scripts"));
                TryAdd(Path.Combine(modDir, "scripts", "cards"));
            }
            TryAdd(Path.Combine(workspace.DataRoot, "cards", "scripts"));
            TryAdd(Path.Combine(workspace.GameRoot, "data", "cards", "scripts"));
        }

        string? baseData = ProbeDefaultDataDirectory();
        if (!string.IsNullOrEmpty(baseData))
            TryAdd(Path.Combine(baseData, "cards", "scripts"));

        return dirs;
    }

    // =========================================================================
    // Source-Generator-Driven .erc AST Hydration + Incremental Mod Merge
    // =========================================================================

    private sealed class ContentHydrationState
    {
        public EgoProjectErcConfig? Project;
        public readonly Dictionary<string, (EgoCityErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Cities = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDistrictErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Districts = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoRoomErcConfig Cfg, List<ConfigEntry> Raw)> Rooms = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoBiomeAffixErcConfig Cfg, List<ConfigEntry> Raw, int Order)> BiomeAffixes = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoCharaErcConfig Cfg, List<ConfigEntry> Raw)> Charas = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<int, (EgoCardErcConfig Cfg, List<ConfigEntry> Raw)> Cards = [];
        public readonly Dictionary<string, EgoCardErcConfig> CardsByKey = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDeckErcConfig Cfg, List<ConfigEntry> Raw)> Decks = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoStoryEventErcConfig Cfg, List<ConfigEntry> Raw)> Stories = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoCommandCategoryErcConfig Cfg, List<ConfigEntry> Raw, int Order)> CmdCategories = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<int, (EgoCommandErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Commands = [];
        public readonly Dictionary<string, int> CommandCodeByKey = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoStorytellerErcConfig Cfg, List<ConfigEntry> Raw)> Storytellers = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoIncidentTemplateErcConfig Cfg, List<ConfigEntry> Raw)> IncidentTemplates = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDungeonRelicErcConfig Cfg, List<ConfigEntry> Raw)> DungeonRelics = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDungeonMysteryErcConfig Cfg, List<ConfigEntry> Raw)> DungeonMysteries = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDungeonEnemyErcConfig Cfg, List<ConfigEntry> Raw)> DungeonEnemies = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoShopPackErcConfig Cfg, List<ConfigEntry> Raw)> ShopPacks = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<int, (EgoShopTierErcConfig Cfg, List<ConfigEntry> Raw)> ShopTiers = [];
        public readonly Dictionary<string, (EgoShopFacilityErcConfig Cfg, List<ConfigEntry> Raw)> ShopFacilities = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoShopCustomerErcConfig Cfg, List<ConfigEntry> Raw)> ShopCustomers = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoDuelWagerErcConfig Cfg, List<ConfigEntry> Raw, int Order)> DuelWagers = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoCardSpiritErcConfig Cfg, List<ConfigEntry> Raw)> CardSpirits = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoMaterialComboErcConfig Cfg, List<ConfigEntry> Raw)> MaterialCombos = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoCosmeticErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Cosmetics = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoSoloGateErcConfig Cfg, List<ConfigEntry> Raw, int Order)> SoloGates = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoSoloNodeErcConfig Cfg, List<ConfigEntry> Raw, int Order)> SoloNodes = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoUiThemeErcConfig Cfg, List<ConfigEntry> Raw, int Order)> UiThemes = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoUiEntryErcConfig Cfg, List<ConfigEntry> Raw, int Order)> UiEntries = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (DuelDefaultsConfig Cfg, List<ConfigEntry> Raw)> DuelSettings = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (DialogueSceneConfig Cfg, List<ConfigEntry> Raw)> DialogueScenes = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoUiTextErcConfig Cfg, List<ConfigEntry> Raw)> Texts = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (FieldEconomyConfig Cfg, List<ConfigEntry> Raw)> FieldEconomies = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (FieldVisitorConfig Cfg, List<ConfigEntry> Raw)> FieldVisitors = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (NpcScheduleConfig Cfg, List<ConfigEntry> Raw)> NpcSchedules = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (NpcSimulationConfig Cfg, List<ConfigEntry> Raw)> NpcSimulation = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoMissionErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Missions = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoSchemaCategoryErcConfig Cfg, List<ConfigEntry> Raw, int Order)> SchemaCategories = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoTalentErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Talents = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoAbilitySchemaErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Abilities = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoStatSchemaErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Stats = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoCgErcConfig Cfg, List<ConfigEntry> Raw, int Order)> Cgs = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoFieldTileErcConfig Cfg, List<ConfigEntry> Raw, int Order)> FieldTiles = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, (EgoFieldReactionErcConfig Cfg, List<ConfigEntry> Raw)> FieldReactions = new(StringComparer.OrdinalIgnoreCase);

        public readonly List<string> LoadedFiles = [];
        public readonly List<string> Diagnostics = [];

        public EraGameContentSnapshot BuildSnapshot() => new()
        {
            Project = Project?.ToDef(),
            Cities = Cities.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraCityDef>()
                .OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList(),
            Districts = Districts.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraDistrictDef>()
                .OrderBy(static d => d.CityId, StringComparer.Ordinal).ThenBy(static d => d.SortOrder).ThenBy(static d => d.GridY).ThenBy(static d => d.GridX).ToList(),
            Rooms = Rooms.Values.Select(static x => x.Cfg.ToDef()).OfType<EraRoomDef>()
                .OrderBy(static r => r.DistrictId, StringComparer.Ordinal).ThenBy(static r => r.GridY).ThenBy(static r => r.GridX).ToList(),
            BiomeAffixes = BiomeAffixes.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraBiomeAffixDef>()
                .OrderBy(static b => b.SortOrder).ThenBy(static b => b.Id, StringComparer.Ordinal).ToList(),
            Characters = Charas.Values.Select(static x => x.Cfg.ToDef()).OfType<EraCharaDef>().ToList(),
            Cards = Cards.Values.Select(static x => x.Cfg.ToDef()).OfType<EraCardDef>().OrderBy(static c => c.Id).ToList(),
            StarterDecks = Decks.Values.Select(static x => x.Cfg.ToDef()).OfType<EraStarterDeckDef>().ToList(),
            StoryEvents = Stories.Values.Select(static x => x.Cfg.ToDef()).OfType<EraStoryEventDef>().ToList(),
            Cgs = Cgs.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraCgDef>()
                .OrderBy(static c => c.SortOrder).ThenBy(static c => c.Id, StringComparer.Ordinal).ToList(),
            FieldTiles = FieldTiles.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraFieldTileDef>()
                .OrderBy(static t => t.SortOrder).ThenBy(static t => t.Id, StringComparer.Ordinal).ToList(),
            FieldReactions = FieldReactions.Values.Select(static x => x.Cfg.ToDef()).OfType<EraFieldReactionDef>()
                .OrderByDescending(static r => r.Priority).ThenBy(static r => r.Id, StringComparer.Ordinal).ToList(),
            CommandCategories = CmdCategories.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraCommandCategoryDef>()
                .OrderBy(static c => c.SortOrder).ThenBy(static c => c.Id, StringComparer.Ordinal).ToList(),
            Commands = Commands.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraCommandDef>()
                .OrderBy(static c => c.SortOrder).ThenBy(static c => c.Code).ToList(),
            Storytellers = Storytellers.Values.Select(static x => x.Cfg.ToDef()).OfType<EraStorytellerDef>().ToList(),
            IncidentTemplates = IncidentTemplates.Values.Select(static x => x.Cfg.ToDef()).OfType<EraIncidentTemplateDef>().ToList(),
            DungeonRelics = DungeonRelics.Values.Select(static x => x.Cfg.ToDef()).OfType<EraDungeonRelicDef>().ToList(),
            DungeonMysteries = DungeonMysteries.Values.Select(static x => x.Cfg.ToDef()).OfType<EraDungeonMysteryDef>().ToList(),
            DungeonEnemies = DungeonEnemies.Values.Select(static x => x.Cfg.ToDef()).OfType<EraDungeonEnemyDef>().ToList(),
            ShopPacks = ShopPacks.Values.Select(static x => x.Cfg.ToDef()).OfType<EraShopPackDef>().ToList(),
            ShopTiers = ShopTiers.Values.Select(static x => x.Cfg.ToDef(x.Cfg.Level ?? 1)).OfType<EraShopTierDef>()
                .OrderBy(static t => t.Level).ToList(),
            ShopFacilities = ShopFacilities.Values.Select(static x => x.Cfg.ToDef()).OfType<EraShopFacilityDef>().ToList(),
            ShopCustomers = ShopCustomers.Values.Select(static x => x.Cfg.ToDef()).OfType<EraShopCustomerDef>().ToList(),
            DuelWagers = DuelWagers.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraDuelWagerDef>()
                .OrderBy(static w => w.SortOrder).ToList(),
            CardSpirits = CardSpirits.Values.Select(static x => x.Cfg.ToDef()).OfType<EraCardSpiritDef>().ToList(),
            MaterialCombos = MaterialCombos.Values.Select(static x => x.Cfg.ToDef()).OfType<EraMaterialComboDef>().ToList(),
            Cosmetics = Cosmetics.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraCosmeticDef>()
                .OrderBy(static c => c.SortOrder).ThenBy(static c => c.NumericId).ToList(),
            SoloGates = SoloGates.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraSoloGateDef>()
                .OrderBy(static g => g.SortOrder).ToList(),
            SoloNodes = SoloNodes.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraSoloNodeDef>()
                .OrderBy(static n => n.SortOrder).ToList(),
            UiThemes = UiThemes.Values.Select(static x => x.Cfg.ToDef(x.Order)).OrderBy(static t => t.SortOrder).ToArray(),
            DuelDefaults = DuelSettings.TryGetValue("default", out var settings) ? settings.Cfg.ToDef() : new DuelDefaultsConfig().ToDef(),
            DialogueScenes = DialogueScenes.ToDictionary(static x => x.Key, static x => x.Value.Cfg.ToDef(), StringComparer.OrdinalIgnoreCase),
            Texts = Texts.ToDictionary(static x => x.Key, static x => x.Value.Cfg.Text, StringComparer.OrdinalIgnoreCase),
            FieldEconomy = (FieldEconomies.GetValueOrDefault("default").Cfg ?? new FieldEconomyConfig()).ToDef(),
            FieldVisitors = FieldVisitors.Values.Select(static x => x.Cfg.ToDef()).ToArray(),
            NpcSchedules = NpcSchedules.Values.Select(x => x.Cfg.ToDef(Diagnostics)).OfType<NpcScheduleRule>().ToArray(),
            NpcSimulationLevels = NpcSimulation.Values.Where(x => x.Cfg.IsValid(Diagnostics))
                .ToDictionary(x => x.Cfg.Key, x => x.Cfg.Level, StringComparer.OrdinalIgnoreCase),
            UiEntries = UiEntries.Values.Where(static x => !x.Cfg.Hidden).Select(static x => x.Cfg.ToDef(x.Order))
                .OrderBy(static e => e.SortOrder).ToArray(),
            Missions = Missions.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraMissionDef>()
                .OrderBy(static m => m.SortOrder).ToList(),
            SchemaCategories = SchemaCategories.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraSchemaCategoryDef>()
                .OrderBy(static c => c.SortOrder).ToList(),
            TalentSchemas = Talents.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraTalentSchemaDef>()
                .OrderBy(static t => t.SortOrder).ToList(),
            AbilitySchemas = Abilities.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraAbilitySchemaDef>()
                .OrderBy(static a => a.SortOrder).ToList(),
            StatSchemas = Stats.Values.Select(static x => x.Cfg.ToDef(x.Order)).OfType<EraStatSchemaDef>()
                .OrderBy(static s => s.SortOrder).ToList(),
            LoadedFiles = LoadedFiles,
            Diagnostics = Diagnostics,
        };
    }

    private static void ParseInto(string source, string filePath, ContentHydrationState s)
    {
        var (ast, parseDiags) = EraParser.Parse(source, filePath, s_contentCatalog);
        foreach (EraDiagnostic d in parseDiags)
        {
            if (d.Severity == DiagnosticSeverity.Error)
                s.Diagnostics.Add($"{filePath}({d.Span.Line},{d.Span.Column}): [{d.Code}] {d.Message}");
        }

        if (ast is null)
            return;

        var fileDefaults = new List<(string? TargetKind, ConfigEntry Entry)>();

        IReadOnlyList<ConfigEntry>? GetDefaultsForKind(string kind)
        {
            if (fileDefaults.Count == 0) return null;
            List<ConfigEntry>? matched = null;
            foreach (var (tk, entry) in fileDefaults)
            {
                if (tk is null || string.Equals(tk, kind, StringComparison.OrdinalIgnoreCase))
                {
                    matched ??= [];
                    matched.Add(entry);
                }
            }
            return matched;
        }

        static string? TryFindExtends(IReadOnlyList<ConfigEntry> entries)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (string.Equals(entries[i].Key, "extends", StringComparison.OrdinalIgnoreCase) &&
                    EraScript.Config.EraConfigAstReader.TryReadString(entries[i].Value, out string baseKey) &&
                    !string.IsNullOrWhiteSpace(baseKey))
                {
                    return baseKey;
                }
            }
            return null;
        }

        foreach (EraDecl decl in ast.Declarations)
        {
            if (decl is DefaultsDecl defDecl)
            {
                if (defDecl.ResetInherited)
                    fileDefaults.Clear();
                foreach (ConfigEntry e in defDecl.Entries)
                    fileDefaults.Add((defDecl.TargetKind, e));
                continue;
            }

            if (decl is not ConfigDecl cfg)
                continue;

            string kind = cfg.Kind.Trim().ToLowerInvariant();
            IReadOnlyList<ConfigEntry>? defaults = GetDefaultsForKind(kind);
            string? baseKey = TryFindExtends(cfg.Entries);

            void Upsert<T>(
                Dictionary<string, (T Cfg, List<ConfigEntry> Raw)> dict,
                Func<ConfigDecl, IReadOnlyList<ConfigEntry>?, T> fromDecl,
                Func<string, T> createWithKey,
                Action<T, IEnumerable<ConfigEntry>> apply,
                Func<T, string> getId,
                Action<T, string> setSource)
            {
                T probe = fromDecl(cfg, defaults);
                string id = getId(probe);
                if (string.IsNullOrWhiteSpace(id)) return;
                if (dict.TryGetValue(id, out var existing))
                {
                    apply(existing.Cfg, cfg.Entries);
                    setSource(existing.Cfg, filePath);
                    existing.Raw.AddRange(cfg.Entries);
                }
                else
                {
                    List<ConfigEntry> fullRaw;
                    if (baseKey is not null && dict.TryGetValue(baseKey, out var baseEnt))
                    {
                        probe = createWithKey(cfg.Key ?? id);
                        if (defaults is not null) apply(probe, defaults);
                        apply(probe, baseEnt.Raw);
                        apply(probe, cfg.Entries);
                        fullRaw = [.. (defaults ?? []), .. baseEnt.Raw, .. cfg.Entries];
                    }
                    else
                    {
                        fullRaw = [.. (defaults ?? []), .. cfg.Entries];
                    }
                    setSource(probe, filePath);
                    dict[id] = (probe, fullRaw);
                }
            }

            void UpsertOrdered<T>(
                Dictionary<string, (T Cfg, List<ConfigEntry> Raw, int Order)> dict,
                Func<ConfigDecl, IReadOnlyList<ConfigEntry>?, T> fromDecl,
                Func<string, T> createWithKey,
                Action<T, IEnumerable<ConfigEntry>> apply,
                Func<T, string> getId,
                Action<T, string> setSource)
            {
                T probe = fromDecl(cfg, defaults);
                string id = getId(probe);
                if (string.IsNullOrWhiteSpace(id)) return;
                if (dict.TryGetValue(id, out var existing))
                {
                    apply(existing.Cfg, cfg.Entries);
                    setSource(existing.Cfg, filePath);
                    existing.Raw.AddRange(cfg.Entries);
                }
                else
                {
                    List<ConfigEntry> fullRaw;
                    if (baseKey is not null && dict.TryGetValue(baseKey, out var baseEnt))
                    {
                        probe = createWithKey(cfg.Key ?? id);
                        if (defaults is not null) apply(probe, defaults);
                        apply(probe, baseEnt.Raw);
                        apply(probe, cfg.Entries);
                        fullRaw = [.. (defaults ?? []), .. baseEnt.Raw, .. cfg.Entries];
                    }
                    else
                    {
                        fullRaw = [.. (defaults ?? []), .. cfg.Entries];
                    }
                    setSource(probe, filePath);
                    dict[id] = (probe, fullRaw, dict.Count);
                }
            }

            switch (kind)
            {
                case "game":
                {
                    if (s.Project is null)
                        s.Project = EgoProjectErcConfig.FromConfigDecl(cfg, defaults);
                    else
                        s.Project.ApplyConfigEntries(cfg.Entries);
                    s.Project.SourceFile = filePath;
                    break;
                }
                case "city":
                    UpsertOrdered(s.Cities, EgoCityErcConfig.FromConfigDecl, static k => new EgoCityErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "district":
                    UpsertOrdered(s.Districts, EgoDistrictErcConfig.FromConfigDecl, static k => new EgoDistrictErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "room":
                    Upsert(s.Rooms, EgoRoomErcConfig.FromConfigDecl, static k => new EgoRoomErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "biome_affix":
                    UpsertOrdered(s.BiomeAffixes, EgoBiomeAffixErcConfig.FromConfigDecl, static k => new EgoBiomeAffixErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "chara":
                    Upsert(s.Charas, EgoCharaErcConfig.FromConfigDecl, static k => new EgoCharaErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "cg":
                    UpsertOrdered(s.Cgs, EgoCgErcConfig.FromConfigDecl, static k => new EgoCgErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "card":
                {
                    var probe = EgoCardErcConfig.FromConfigDecl(cfg, defaults);
                    int id = probe.ResolvedId;
                    if (id <= 0) break;
                    if (s.Cards.TryGetValue(id, out var existing))
                    {
                        existing.Cfg.ApplyConfigEntries(cfg.Entries);
                        existing.Cfg.SourceFile = filePath;
                        existing.Raw.AddRange(cfg.Entries);
                    }
                    else
                    {
                        List<ConfigEntry> fullRaw;
                        if (baseKey is not null && s.CardsByKey.TryGetValue(baseKey, out var baseCard) && s.Cards.TryGetValue(baseCard.ResolvedId, out var baseEnt))
                        {
                            probe = new EgoCardErcConfig { Key = cfg.Key ?? $"c{id}" };
                            if (defaults is not null) probe.ApplyConfigEntries(defaults);
                            probe.ApplyConfigEntries(baseEnt.Raw);
                            probe.ApplyConfigEntries(cfg.Entries);
                            fullRaw = [.. (defaults ?? []), .. baseEnt.Raw, .. cfg.Entries];
                        }
                        else
                        {
                            fullRaw = [.. (defaults ?? []), .. cfg.Entries];
                        }
                        probe.SourceFile = filePath;
                        s.Cards[id] = (probe, fullRaw);
                        if (!string.IsNullOrWhiteSpace(cfg.Key))
                            s.CardsByKey[cfg.Key!] = probe;
                    }
                    break;
                }
                case "deck":
                    Upsert(s.Decks,
                        static (decl, defs) =>
                        {
                            var d = EgoDeckErcConfig.FromConfigDecl(decl, defs);
                            if (defs is not null) d.ApplyIntListEntries(defs);
                            d.ApplyIntListEntries(decl.Entries);
                            return d;
                        },
                        static k => new EgoDeckErcConfig { Key = k },
                        static (c, e) => { var list = e as IReadOnlyList<ConfigEntry> ?? e.ToList(); c.ApplyConfigEntries(list); c.ApplyIntListEntries(list); },
                        static c => c.ResolvedId,
                        static (c, f) => c.SourceFile = f);
                    break;
                case "story_event":
                    Upsert(s.Stories, EgoStoryEventErcConfig.FromConfigDecl, static k => new EgoStoryEventErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "command_category":
                    UpsertOrdered(s.CmdCategories, EgoCommandCategoryErcConfig.FromConfigDecl, static k => new EgoCommandCategoryErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "command":
                {
                    var probe = EgoCommandErcConfig.FromConfigDecl(cfg, defaults);
                    string keyStr = !string.IsNullOrWhiteSpace(probe.Id) ? probe.Id : (cfg.Key ?? "");
                    int resolvedCode = probe.Code ?? (s.CommandCodeByKey.TryGetValue(keyStr, out int mappedCode) ? mappedCode : 700 + s.Commands.Count);
                    probe.Code = resolvedCode;

                    if (s.Commands.TryGetValue(resolvedCode, out var existing))
                    {
                        existing.Cfg.ApplyConfigEntries(cfg.Entries);
                        existing.Cfg.Code ??= resolvedCode;
                        existing.Cfg.SourceFile = filePath;
                        existing.Raw.AddRange(cfg.Entries);
                    }
                    else
                    {
                        List<ConfigEntry> fullRaw;
                        if (baseKey is not null && s.CommandCodeByKey.TryGetValue(baseKey, out int baseCode) && s.Commands.TryGetValue(baseCode, out var baseEnt))
                        {
                            probe = new EgoCommandErcConfig { Key = cfg.Key ?? keyStr };
                            if (defaults is not null) probe.ApplyConfigEntries(defaults);
                            probe.ApplyConfigEntries(baseEnt.Raw);
                            probe.ApplyConfigEntries(cfg.Entries);
                            probe.Code = resolvedCode;
                            fullRaw = [.. (defaults ?? []), .. baseEnt.Raw, .. cfg.Entries];
                        }
                        else
                        {
                            fullRaw = [.. (defaults ?? []), .. cfg.Entries];
                        }
                        probe.SourceFile = filePath;
                        s.Commands[resolvedCode] = (probe, fullRaw, s.Commands.Count);
                        if (!string.IsNullOrWhiteSpace(keyStr))
                            s.CommandCodeByKey[keyStr] = resolvedCode;
                    }
                    break;
                }
                case "storyteller":
                    Upsert(s.Storytellers, EgoStorytellerErcConfig.FromConfigDecl, static k => new EgoStorytellerErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "incident_template":
                    Upsert(s.IncidentTemplates, EgoIncidentTemplateErcConfig.FromConfigDecl, static k => new EgoIncidentTemplateErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "dungeon_relic":
                    Upsert(s.DungeonRelics, EgoDungeonRelicErcConfig.FromConfigDecl, static k => new EgoDungeonRelicErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "dungeon_mystery":
                    Upsert(s.DungeonMysteries, EgoDungeonMysteryErcConfig.FromConfigDecl, static k => new EgoDungeonMysteryErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "dungeon_enemy":
                    Upsert(s.DungeonEnemies, EgoDungeonEnemyErcConfig.FromConfigDecl, static k => new EgoDungeonEnemyErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "shop_pack":
                    Upsert(s.ShopPacks, EgoShopPackErcConfig.FromConfigDecl, static k => new EgoShopPackErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "shop_tier":
                {
                    var probe = EgoShopTierErcConfig.FromConfigDecl(cfg, defaults);
                    int level = probe.ResolvedLevel(s.ShopTiers.Count + 1);
                    probe.Level = level;
                    if (level <= 0) break;
                    if (s.ShopTiers.TryGetValue(level, out var existing))
                    {
                        existing.Cfg.ApplyConfigEntries(cfg.Entries);
                        existing.Cfg.Level = level;
                        existing.Cfg.SourceFile = filePath;
                        existing.Raw.AddRange(cfg.Entries);
                    }
                    else
                    {
                        probe.SourceFile = filePath;
                        s.ShopTiers[level] = (probe, [.. (defaults ?? []), .. cfg.Entries]);
                    }
                    break;
                }
                case "shop_facility":
                    Upsert(s.ShopFacilities, EgoShopFacilityErcConfig.FromConfigDecl, static k => new EgoShopFacilityErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "shop_customer":
                    Upsert(s.ShopCustomers, EgoShopCustomerErcConfig.FromConfigDecl, static k => new EgoShopCustomerErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "duel_wager":
                    UpsertOrdered(s.DuelWagers, EgoDuelWagerErcConfig.FromConfigDecl, static k => new EgoDuelWagerErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "card_spirit":
                    Upsert(s.CardSpirits, EgoCardSpiritErcConfig.FromConfigDecl, static k => new EgoCardSpiritErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "material_combo":
                    Upsert(s.MaterialCombos,
                        static (decl, defs) =>
                        {
                            var m = EgoMaterialComboErcConfig.FromConfigDecl(decl, defs);
                            if (defs is not null) m.ApplyIntListEntries(defs);
                            m.ApplyIntListEntries(decl.Entries);
                            return m;
                        },
                        static k => new EgoMaterialComboErcConfig { Key = k },
                        static (c, e) => { var list = e as IReadOnlyList<ConfigEntry> ?? e.ToList(); c.ApplyConfigEntries(list); c.ApplyIntListEntries(list); },
                        static c => c.ResolvedId,
                        static (c, f) => c.SourceFile = f);
                    break;
                case "cosmetic":
                    UpsertOrdered(s.Cosmetics, EgoCosmeticErcConfig.FromConfigDecl, static k => new EgoCosmeticErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (c, f) => c.SourceFile = f);
                    break;
                case "solo_gate":
                    UpsertOrdered(s.SoloGates,
                        static (decl, defs) =>
                        {
                            var g = EgoSoloGateErcConfig.FromConfigDecl(decl, defs);
                            if (defs is not null) g.ApplyIntListEntries(defs);
                            g.ApplyIntListEntries(decl.Entries);
                            return g;
                        },
                        static k => new EgoSoloGateErcConfig { Key = k },
                        static (c, e) => { var list = e as IReadOnlyList<ConfigEntry> ?? e.ToList(); c.ApplyConfigEntries(list); c.ApplyIntListEntries(list); },
                        static c => c.ResolvedId,
                        static (c, f) => c.SourceFile = f);
                    break;
                case "solo_node":
                    UpsertOrdered(s.SoloNodes, EgoSoloNodeErcConfig.FromConfigDecl, static k => new EgoSoloNodeErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "ui_theme":
                    UpsertOrdered(s.UiThemes, EgoUiThemeErcConfig.FromConfigDecl, static k => new EgoUiThemeErcConfig { Key = k },
                        static (c, entries) =>
                        {
                            // 父主题与各级 Mod 按色值键叠加，单个 set_colors 不清空其它颜色。
                            foreach (var e in entries)
                            {
                                if (!string.Equals(e.Key, "colors", StringComparison.OrdinalIgnoreCase)) { c.ApplyConfigEntries([e]); continue; }
                                var inherited = new Dictionary<string, string>(c.Colors, StringComparer.OrdinalIgnoreCase);
                                c.ApplyConfigEntries([e]);
                                foreach (var pair in c.Colors) inherited[pair.Key] = pair.Value;
                                c.Colors = inherited;
                            }
                        }, static c => c.Key, static (_, _) => { });
                    break;
                case "field_economy":
                    Upsert(s.FieldEconomies, FieldEconomyConfig.FromConfigDecl, static k => new FieldEconomyConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "field_visitor":
                    Upsert(s.FieldVisitors, FieldVisitorConfig.FromConfigDecl, static k => new FieldVisitorConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "npc_schedule":
                    Upsert(s.NpcSchedules, NpcScheduleConfig.FromConfigDecl, static k => new NpcScheduleConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (c, path) => c.SourcePath = path);
                    break;
                case "npc_simulation":
                    Upsert(s.NpcSimulation, NpcSimulationConfig.FromConfigDecl, static k => new NpcSimulationConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (c, path) => c.SourcePath = path);
                    break;
                case "duel_defaults":
                    Upsert(s.DuelSettings, DuelDefaultsConfig.FromConfigDecl, static k => new DuelDefaultsConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "vn_scene":
                    Upsert(s.DialogueScenes, DialogueSceneConfig.FromConfigDecl, static k => new DialogueSceneConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "ui_text":
                    Upsert(s.Texts, EgoUiTextErcConfig.FromConfigDecl, static k => new EgoUiTextErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "ui_entry":
                    UpsertOrdered(s.UiEntries, EgoUiEntryErcConfig.FromConfigDecl, static k => new EgoUiEntryErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (_, _) => { });
                    break;
                case "mission":
                    UpsertOrdered(s.Missions, EgoMissionErcConfig.FromConfigDecl, static k => new EgoMissionErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "schema_category":
                    UpsertOrdered(s.SchemaCategories, EgoSchemaCategoryErcConfig.FromConfigDecl, static k => new EgoSchemaCategoryErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => string.IsNullOrWhiteSpace(c.Key) ? "" : $"{c.Domain}:{c.Key}", static (c, f) => c.SourceFile = f);
                    break;
                case "talent":
                    UpsertOrdered(s.Talents, EgoTalentErcConfig.FromConfigDecl, static k => new EgoTalentErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (c, f) => c.SourceFile = f);
                    break;
                case "ability":
                    UpsertOrdered(s.Abilities, EgoAbilitySchemaErcConfig.FromConfigDecl, static k => new EgoAbilitySchemaErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.Key, static (c, f) => c.SourceFile = f);
                    break;
                case "chara_stat":
                    UpsertOrdered(s.Stats, EgoStatSchemaErcConfig.FromConfigDecl, static k => new EgoStatSchemaErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => string.IsNullOrWhiteSpace(c.Key) ? "" : $"{c.Domain}:{c.Key}", static (c, f) => c.SourceFile = f);
                    break;
                case "field_tile":
                    UpsertOrdered(s.FieldTiles, EgoFieldTileErcConfig.FromConfigDecl, static k => new EgoFieldTileErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
                case "field_reaction":
                    Upsert(s.FieldReactions, EgoFieldReactionErcConfig.FromConfigDecl, static k => new EgoFieldReactionErcConfig { Key = k },
                        static (c, e) => c.ApplyConfigEntries(e), static c => c.ResolvedId, static (c, f) => c.SourceFile = f);
                    break;
            }
        }
    }

    // =========================================================================
    // EraScript .erc Clean Round-Trip Serializer (Studio Open-World Map Editor)
    // =========================================================================

    public static string FormatWorldErc(
        IReadOnlyList<EraCityDef> cities,
        IReadOnlyList<EraDistrictDef> districts,
        IReadOnlyList<EraRoomDef> rooms)
    {
        var sb = new StringBuilder(8192);
        sb.AppendLine("// ============================================================================");
        sb.AppendLine("// EgoPro Open-World Map Definition (EraScript .erc · Xmake Scope DSL)");
        sb.AppendLine("// Authored & Hot-Reloadable via EgoPro Studio Open-World Map Editor.");
        sb.AppendLine("// Mods may add new cities/districts/rooms or override any entry by ID.");
        sb.AppendLine("// ============================================================================");
        sb.AppendLine();
        return sb.Append(FormatMapDeclarations(cities, districts, rooms)).ToString();
    }

    internal static string FormatMapDeclarations(
        IReadOnlyList<EraCityDef> cities,
        IReadOnlyList<EraDistrictDef> districts,
        IReadOnlyList<EraRoomDef> rooms)
    {
        var sb = new StringBuilder();
        void Coordinates(float x, float y)
        {
            if (x >= 0f) sb.AppendLine(FormattableString.Invariant($"    set_node_x({x:R})"));
            if (y >= 0f) sb.AppendLine(FormattableString.Invariant($"    set_node_y({y:R})"));
        }

        foreach (EraCityDef c in cities.OrderBy(static x => x.SortOrder).ThenBy(static x => x.CityId, StringComparer.Ordinal))
        {
            sb.AppendLine($"city({Quote(c.CityId)})");
            sb.AppendLine($"    set_name({Quote(c.Name)})");
            sb.AppendLine($"    set_subtitle({Quote(c.Subtitle)})");
            sb.AppendLine($"    set_region({Quote(c.RegionTag)})");
            sb.AppendLine($"    set_accent({Quote(c.AccentHex)})");
            sb.AppendLine($"    set_icon({Quote(c.IconKey)})");
            sb.AppendLine($"    set_travel_minutes({c.TravelMinutes})");
            sb.AppendLine($"    set_grid_x({c.GridX})");
            sb.AppendLine($"    set_grid_y({c.GridY})");
            Coordinates(c.NodeX, c.NodeY);
            if (c.ResolvedLinks.Count > 0)
                sb.AppendLine($"    set_links([{string.Join(", ", c.ResolvedLinks.Select(Quote))}])");
            sb.AppendLine($"    set_order({c.SortOrder})");
            sb.AppendLine($"    set_desc({Quote(c.Description)})");
            sb.AppendLine();
        }

        foreach (EraDistrictDef d in districts.OrderBy(static x => x.CityId, StringComparer.Ordinal).ThenBy(static x => x.SortOrder).ThenBy(static x => x.DistrictId, StringComparer.Ordinal))
        {
            sb.AppendLine($"district({Quote(d.DistrictId)})");
            sb.AppendLine($"    set_city({Quote(d.CityId)})");
            sb.AppendLine($"    set_name({Quote(d.Name)})");
            sb.AppendLine($"    set_subtitle({Quote(d.Subtitle)})");
            sb.AppendLine($"    set_accent({Quote(d.AccentHex)})");
            sb.AppendLine($"    set_background({Quote(d.BackgroundKey)})");
            sb.AppendLine($"    set_grid_x({d.GridX})");
            sb.AppendLine($"    set_grid_y({d.GridY})");
            Coordinates(d.NodeX, d.NodeY);
            if (d.ResolvedLinks.Count > 0)
                sb.AppendLine($"    set_links([{string.Join(", ", d.ResolvedLinks.Select(Quote))}])");
            sb.AppendLine($"    set_entry_room({Quote(d.EntryRoomId)})");
            sb.AppendLine($"    set_order({d.SortOrder})");
            sb.AppendLine();
        }

        foreach (EraRoomDef r in rooms.OrderBy(static x => x.DistrictId, StringComparer.Ordinal).ThenBy(static x => x.RoomId, StringComparer.Ordinal))
        {
            sb.AppendLine($"room({Quote(r.RoomId)})");
            sb.AppendLine($"    set_district({Quote(r.DistrictId)})");
            sb.AppendLine($"    set_name({Quote(r.Name)})");
            sb.AppendLine($"    set_desc({Quote(r.Description)})");
            sb.AppendLine($"    set_grid_x({r.GridX})");
            sb.AppendLine($"    set_grid_y({r.GridY})");
            Coordinates(r.NodeX, r.NodeY);
            if (r.ResolvedLinks.Count > 0)
                sb.AppendLine($"    set_links([{string.Join(", ", r.ResolvedLinks.Select(Quote))}])");
            sb.AppendLine($"    set_marker({Quote(string.IsNullOrEmpty(r.MarkerGlyph) ? "." : r.MarkerGlyph)})");
            if (!string.IsNullOrWhiteSpace(r.PoiKind))
                sb.AppendLine($"    set_poi_kind({Quote(r.PoiKind)})");
            if (r.CanSleep) sb.AppendLine("    set_can_sleep(true)");
            if (r.HasShop) sb.AppendLine("    set_has_shop(true)");
            if (r.IsTransitHub) sb.AppendLine("    set_is_transit_hub(true)");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    public static void SaveWorldErc(
        string filePath,
        IReadOnlyList<EraCityDef> cities,
        IReadOnlyList<EraDistrictDef> districts,
        IReadOnlyList<EraRoomDef> rooms)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, FormatWorldErc(cities, districts, rooms), new UTF8Encoding(false));
    }

    private static string Quote(string? value)
    {
        string s = (value ?? "")
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
        return $"\"{s}\"";
    }
}
