using System.Globalization;
using System.Text;
using EraScript.Ast;
using EraScript.Diagnostics;
using EraScript.Parsing;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

/// <summary>
/// 纯 C# EraScript（<c>.erc</c>）外部内容编译加载器与序列化器（零 Godot 依赖）：
/// <list type="bullet">
///   <item>使用独立上游 <see cref="EraParser"/> 原生解析 <c>game</c>、<c>city</c>、<c>district</c>、<c>room</c>、<c>chara</c>、<c>card</c>、<c>deck</c>、<c>story_event</c> 声明块；</item>
///   <item>按「本体 <c>data/</c> → 启用 Mod 拓扑序 <c>mods/&lt;id&gt;/data/</c>」合并覆盖，后加载 Mod 自动按 ID 覆写或追加新内容；</item>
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

    public static HostTypeCatalog CreateContentCatalog() =>
        HostTypeCatalog.CreateStandalone().RegisterConfigKind(
            "game",
            "city",
            "district",
            "room",
            "chara",
            "card",
            "deck",
            "story_event",
            "command_category",
            "command",
            "storyteller",
            "incident_template",
            "dungeon_relic",
            "dungeon_mystery",
            "dungeon_enemy",
            "shop_pack",
            "shop_tier",
            "shop_facility",
            "shop_customer",
            "mod");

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
    /// 按给定目录顺序编译加载全部 <c>.erc</c> 配置文件（后加载目录中的同 ID 声明块覆盖前序定义）。
    /// </summary>
    public static EraGameContentSnapshot LoadFromDirectories(IEnumerable<string> dataDirectories)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string dir in dataDirectories)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                continue;

            foreach (string file in Directory.EnumerateFiles(dir, "*.erc", SearchOption.AllDirectories)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string full = Path.GetFullPath(file);
                if (seen.Add(full))
                    files.Add(full);
            }
        }

        return LoadFromFiles(files);
    }

    public static EraGameContentSnapshot LoadFromFiles(IEnumerable<string> ercFiles)
    {
        EraProjectDef? project = null;
        var cities = new Dictionary<string, EraCityDef>(StringComparer.OrdinalIgnoreCase);
        var districts = new Dictionary<string, EraDistrictDef>(StringComparer.OrdinalIgnoreCase);
        var rooms = new Dictionary<string, EraRoomDef>(StringComparer.OrdinalIgnoreCase);
        var charas = new Dictionary<string, EraCharaDef>(StringComparer.OrdinalIgnoreCase);
        var cards = new Dictionary<int, EraCardDef>();
        var decks = new Dictionary<string, EraStarterDeckDef>(StringComparer.OrdinalIgnoreCase);
        var stories = new Dictionary<string, EraStoryEventDef>(StringComparer.OrdinalIgnoreCase);
        var cmdCategories = new Dictionary<string, EraCommandCategoryDef>(StringComparer.OrdinalIgnoreCase);
        var commands = new Dictionary<int, EraCommandDef>();
        var storytellers = new Dictionary<string, EraStorytellerDef>(StringComparer.OrdinalIgnoreCase);
        var incidentTemplates = new Dictionary<string, EraIncidentTemplateDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonRelics = new Dictionary<string, EraDungeonRelicDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonMysteries = new Dictionary<string, EraDungeonMysteryDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonEnemies = new Dictionary<string, EraDungeonEnemyDef>(StringComparer.OrdinalIgnoreCase);
        var shopPacks = new Dictionary<string, EraShopPackDef>(StringComparer.OrdinalIgnoreCase);
        var shopTiers = new Dictionary<int, EraShopTierDef>();
        var shopFacilities = new Dictionary<string, EraShopFacilityDef>(StringComparer.OrdinalIgnoreCase);
        var shopCustomers = new Dictionary<string, EraShopCustomerDef>(StringComparer.OrdinalIgnoreCase);
        var loadedFiles = new List<string>();
        var diagnostics = new List<string>();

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
                diagnostics.Add($"[IO] 读取失败 {file}: {ex.Message}");
                continue;
            }

            ParseInto(source, file, ref project, cities, districts, rooms, charas, cards, decks, stories, cmdCategories, commands, storytellers, incidentTemplates, dungeonRelics, dungeonMysteries, dungeonEnemies, shopPacks, shopTiers, shopFacilities, shopCustomers, diagnostics);
            loadedFiles.Add(file);
        }

        return new EraGameContentSnapshot
        {
            Project = project,
            Cities = cities.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList(),
            Districts = districts.Values.OrderBy(static d => d.CityId, StringComparer.Ordinal).ThenBy(static d => d.SortOrder).ThenBy(static d => d.GridY).ThenBy(static d => d.GridX).ToList(),
            Rooms = rooms.Values.OrderBy(static r => r.DistrictId, StringComparer.Ordinal).ThenBy(static r => r.GridY).ThenBy(static r => r.GridX).ToList(),
            Characters = charas.Values.ToList(),
            Cards = cards.Values.OrderBy(static c => c.Id).ToList(),
            StarterDecks = decks.Values.ToList(),
            StoryEvents = stories.Values.ToList(),
            CommandCategories = cmdCategories.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.Id, StringComparer.Ordinal).ToList(),
            Commands = commands.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.Code).ToList(),
            Storytellers = storytellers.Values.ToList(),
            IncidentTemplates = incidentTemplates.Values.ToList(),
            DungeonRelics = dungeonRelics.Values.ToList(),
            DungeonMysteries = dungeonMysteries.Values.ToList(),
            DungeonEnemies = dungeonEnemies.Values.ToList(),
            ShopPacks = shopPacks.Values.ToList(),
            ShopTiers = shopTiers.Values.OrderBy(static t => t.Level).ToList(),
            ShopFacilities = shopFacilities.Values.ToList(),
            ShopCustomers = shopCustomers.Values.ToList(),
            LoadedFiles = loadedFiles,
            Diagnostics = diagnostics,
        };
    }

    public static EraGameContentSnapshot LoadFromSource(string ercSource, string virtualPath = "inline.erc")
    {
        EraProjectDef? project = null;
        var cities = new Dictionary<string, EraCityDef>(StringComparer.OrdinalIgnoreCase);
        var districts = new Dictionary<string, EraDistrictDef>(StringComparer.OrdinalIgnoreCase);
        var rooms = new Dictionary<string, EraRoomDef>(StringComparer.OrdinalIgnoreCase);
        var charas = new Dictionary<string, EraCharaDef>(StringComparer.OrdinalIgnoreCase);
        var cards = new Dictionary<int, EraCardDef>();
        var decks = new Dictionary<string, EraStarterDeckDef>(StringComparer.OrdinalIgnoreCase);
        var stories = new Dictionary<string, EraStoryEventDef>(StringComparer.OrdinalIgnoreCase);
        var cmdCategories = new Dictionary<string, EraCommandCategoryDef>(StringComparer.OrdinalIgnoreCase);
        var commands = new Dictionary<int, EraCommandDef>();
        var storytellers = new Dictionary<string, EraStorytellerDef>(StringComparer.OrdinalIgnoreCase);
        var incidentTemplates = new Dictionary<string, EraIncidentTemplateDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonRelics = new Dictionary<string, EraDungeonRelicDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonMysteries = new Dictionary<string, EraDungeonMysteryDef>(StringComparer.OrdinalIgnoreCase);
        var dungeonEnemies = new Dictionary<string, EraDungeonEnemyDef>(StringComparer.OrdinalIgnoreCase);
        var shopPacks = new Dictionary<string, EraShopPackDef>(StringComparer.OrdinalIgnoreCase);
        var shopTiers = new Dictionary<int, EraShopTierDef>();
        var shopFacilities = new Dictionary<string, EraShopFacilityDef>(StringComparer.OrdinalIgnoreCase);
        var shopCustomers = new Dictionary<string, EraShopCustomerDef>(StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<string>();

        ParseInto(ercSource, virtualPath, ref project, cities, districts, rooms, charas, cards, decks, stories, cmdCategories, commands, storytellers, incidentTemplates, dungeonRelics, dungeonMysteries, dungeonEnemies, shopPacks, shopTiers, shopFacilities, shopCustomers, diagnostics);

        return new EraGameContentSnapshot
        {
            Project = project,
            Cities = cities.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList(),
            Districts = districts.Values.OrderBy(static d => d.CityId, StringComparer.Ordinal).ThenBy(static d => d.SortOrder).ThenBy(static d => d.GridY).ThenBy(static d => d.GridX).ToList(),
            Rooms = rooms.Values.OrderBy(static r => r.DistrictId, StringComparer.Ordinal).ThenBy(static r => r.GridY).ThenBy(static r => r.GridX).ToList(),
            Characters = charas.Values.ToList(),
            Cards = cards.Values.OrderBy(static c => c.Id).ToList(),
            StarterDecks = decks.Values.ToList(),
            StoryEvents = stories.Values.ToList(),
            CommandCategories = cmdCategories.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.Id, StringComparer.Ordinal).ToList(),
            Commands = commands.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.Code).ToList(),
            Storytellers = storytellers.Values.ToList(),
            IncidentTemplates = incidentTemplates.Values.ToList(),
            DungeonRelics = dungeonRelics.Values.ToList(),
            DungeonMysteries = dungeonMysteries.Values.ToList(),
            DungeonEnemies = dungeonEnemies.Values.ToList(),
            ShopPacks = shopPacks.Values.ToList(),
            ShopTiers = shopTiers.Values.OrderBy(static t => t.Level).ToList(),
            ShopFacilities = shopFacilities.Values.ToList(),
            ShopCustomers = shopCustomers.Values.ToList(),
            LoadedFiles = [virtualPath],
            Diagnostics = diagnostics,
        };
    }

    public static string? ProbeDefaultDataDirectory()
    {
        string[] candidates =
        [
            Path.Combine(Directory.GetCurrentDirectory(), "data"),
            Path.Combine(AppContext.BaseDirectory, "data"),
        ];

        foreach (string c in candidates)
        {
            if (Directory.Exists(c) && Directory.EnumerateFiles(c, "*.erc", SearchOption.AllDirectories).Any())
                return Path.GetFullPath(c);
        }

        // Walk upwards up to 8 parents (supports running dotnet test from backend/EgoPro.Backend.Tests/bin/Debug/net10.0)
        string? cur = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
        {
            string probe = Path.Combine(cur, "data");
            if (Directory.Exists(probe) && Directory.EnumerateFiles(probe, "*.erc", SearchOption.AllDirectories).Any())
                return Path.GetFullPath(probe);
            cur = Directory.GetParent(cur)?.FullName;
        }

        return null;
    }

    // =========================================================================
    // EraScript .erc AST Extraction
    // =========================================================================

    private static void ParseInto(
        string source,
        string filePath,
        ref EraProjectDef? project,
        Dictionary<string, EraCityDef> cities,
        Dictionary<string, EraDistrictDef> districts,
        Dictionary<string, EraRoomDef> rooms,
        Dictionary<string, EraCharaDef> charas,
        Dictionary<int, EraCardDef> cards,
        Dictionary<string, EraStarterDeckDef> decks,
        Dictionary<string, EraStoryEventDef> stories,
        Dictionary<string, EraCommandCategoryDef> cmdCategories,
        Dictionary<int, EraCommandDef> commands,
        Dictionary<string, EraStorytellerDef> storytellers,
        Dictionary<string, EraIncidentTemplateDef> incidentTemplates,
        Dictionary<string, EraDungeonRelicDef> dungeonRelics,
        Dictionary<string, EraDungeonMysteryDef> dungeonMysteries,
        Dictionary<string, EraDungeonEnemyDef> dungeonEnemies,
        Dictionary<string, EraShopPackDef> shopPacks,
        Dictionary<int, EraShopTierDef> shopTiers,
        Dictionary<string, EraShopFacilityDef> shopFacilities,
        Dictionary<string, EraShopCustomerDef> shopCustomers,
        List<string> diagnostics)
    {
        var (ast, parseDiags) = EraParser.Parse(source, filePath, s_contentCatalog);
        foreach (EraDiagnostic d in parseDiags)
        {
            if (d.Severity == DiagnosticSeverity.Error)
                diagnostics.Add($"{filePath}({d.Span.Line},{d.Span.Column}): [{d.Code}] {d.Message}");
        }

        if (ast is null)
            return;

        foreach (ConfigDecl cfg in ast.Declarations.OfType<ConfigDecl>())
        {
            string kind = cfg.Kind.Trim().ToLowerInvariant();
            string key = (cfg.Key ?? "").Trim();
            var map = BuildEntryMap(cfg.Entries);

            switch (kind)
            {
                case "game":
                    project = ParseProject(key, map, filePath);
                    break;
                case "city":
                    if (ParseCity(key, map, cities.Count, filePath) is { } city)
                        cities[city.CityId] = city;
                    break;
                case "district":
                    if (ParseDistrict(key, map, districts.Count, filePath) is { } dist)
                        districts[dist.DistrictId] = dist;
                    break;
                case "room":
                    if (ParseRoom(key, map, filePath) is { } room)
                        rooms[room.RoomId] = room;
                    break;
                case "chara":
                    if (ParseChara(key, map, filePath) is { } ch)
                        charas[ch.Id] = ch;
                    break;
                case "card":
                    if (ParseCard(key, map, filePath) is { } card)
                        cards[card.Id] = card;
                    break;
                case "deck":
                    if (ParseDeck(key, map, filePath) is { } deck)
                        decks[deck.Id] = deck;
                    break;
                case "story_event":
                    if (ParseStoryEvent(key, map, filePath) is { } ev)
                        stories[ev.Id] = ev;
                    break;
                case "command_category":
                    if (ParseCommandCategory(key, map, cmdCategories.Count, filePath) is { } cat)
                        cmdCategories[cat.Id] = cat;
                    break;
                case "command":
                    if (ParseCommand(key, map, commands.Count, filePath) is { } cmd)
                        commands[cmd.Code] = cmd;
                    break;
                case "storyteller":
                    if (ParseStoryteller(key, map, filePath) is { } st)
                        storytellers[st.Id] = st;
                    break;
                case "incident_template":
                    if (ParseIncidentTemplate(key, map, filePath) is { } it)
                        incidentTemplates[it.Id] = it;
                    break;
                case "dungeon_relic":
                    if (ParseDungeonRelic(key, map, filePath) is { } rel)
                        dungeonRelics[rel.Id] = rel;
                    break;
                case "dungeon_mystery":
                    if (ParseDungeonMystery(key, map, filePath) is { } mys)
                        dungeonMysteries[mys.Id] = mys;
                    break;
                case "dungeon_enemy":
                    if (ParseDungeonEnemy(key, map, filePath) is { } enm)
                        dungeonEnemies[enm.Id] = enm;
                    break;
                case "shop_pack":
                    if (ParseShopPack(key, map, filePath) is { } pk)
                        shopPacks[pk.Id] = pk;
                    break;
                case "shop_tier":
                    if (ParseShopTier(key, map, shopTiers.Count + 1, filePath) is { } tr)
                        shopTiers[tr.Level] = tr;
                    break;
                case "shop_facility":
                    if (ParseShopFacility(key, map, filePath) is { } fac)
                        shopFacilities[fac.Id] = fac;
                    break;
                case "shop_customer":
                    if (ParseShopCustomer(key, map, filePath) is { } sc)
                        shopCustomers[sc.Id] = sc;
                    break;
            }
        }
    }

    private static Dictionary<string, EraExpr> BuildEntryMap(IReadOnlyList<ConfigEntry> entries)
    {
        var dict = new Dictionary<string, EraExpr>(entries.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries.Count; i++)
            dict[entries[i].Key] = entries[i].Value;
        return dict;
    }

    private static EraProjectDef ParseProject(string key, Dictionary<string, EraExpr> m, string file) =>
        new(
            Id: ReadString(m, "id", string.IsNullOrEmpty(key) ? "egopro_starlight" : key),
            Title: ReadString(m, "title", ReadString(m, "name", "EgoPro")),
            Version: ReadString(m, "version", "1.0.0"),
            Author: ReadString(m, "author", "Creator"),
            Description: ReadString(m, "description", ReadString(m, "desc", "")),
            StartCityId: ReadString(m, "start_city", "city_starlight"),
            StartDistrictId: ReadString(m, "start_district", "dist_starlight_city"),
            StartRoomId: ReadString(m, "start_room", "starlight_duel_hall"),
            DefaultPlayerDeckId: ReadString(m, "default_player_deck", "builtin:ego_resonance"),
            DefaultBotDeckId: ReadString(m, "default_bot_deck", "builtin:vanguard_leon"),
            DefaultLocale: ReadString(m, "default_locale", "zh-CN"),
            SourceFile: file);

    private static EraCityDef? ParseCity(string key, Dictionary<string, EraExpr> m, int fallbackOrder, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        int defaultGx = fallbackOrder switch { 0 => 1, 1 => 2, 2 => 1, _ => fallbackOrder % 4 };
        int defaultGy = fallbackOrder switch { 0 => 1, 1 => 1, 2 => 0, _ => fallbackOrder / 4 };
        int gx = ReadInt(m, "grid_x", defaultGx);
        int gy = ReadInt(m, "grid_y", defaultGy);
        return new EraCityDef(
            CityId: id,
            Name: ReadString(m, "name", id),
            Subtitle: ReadString(m, "subtitle", ""),
            RegionTag: ReadString(m, "region", ReadString(m, "region_tag", "开放都市")),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            IconKey: ReadString(m, "icon", "compass"),
            TravelMinutes: Math.Clamp(ReadInt(m, "travel_minutes", 30), 0, 180),
            Description: ReadString(m, "desc", ReadString(m, "description", "")),
            SortOrder: ReadInt(m, "order", fallbackOrder),
            SourceFile: file,
            NodeX: Math.Clamp(ReadFloat(m, "x", ReadFloat(m, "node_x", (gx + 0.5f) / 3f)), 0.06f, 0.94f),
            NodeY: Math.Clamp(ReadFloat(m, "y", ReadFloat(m, "node_y", (gy + 0.5f) / 2f)), 0.08f, 0.92f),
            Links: ReadLinks(m),
            GridX: gx,
            GridY: gy);
    }

    private static EraDistrictDef? ParseDistrict(string key, Dictionary<string, EraExpr> m, int fallbackOrder, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        int gx = ReadInt(m, "grid_x", fallbackOrder % 3);
        int gy = ReadInt(m, "grid_y", (fallbackOrder / 3) % 3);
        float nx = ReadFloat(m, "x", ReadFloat(m, "node_x", -1f));
        float ny = ReadFloat(m, "y", ReadFloat(m, "node_y", -1f));
        return new EraDistrictDef(
            DistrictId: id,
            CityId: ReadString(m, "city", "city_starlight"),
            Name: ReadString(m, "name", id),
            Subtitle: ReadString(m, "subtitle", ""),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            BackgroundKey: ReadString(m, "background", id),
            GridX: gx,
            GridY: gy,
            EntryRoomId: ReadString(m, "entry_room", ""),
            SortOrder: ReadInt(m, "order", fallbackOrder),
            SourceFile: file,
            NodeX: nx,
            NodeY: ny,
            Links: ReadLinks(m));
    }

    private static EraRoomDef? ParseRoom(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        int gx = ReadInt(m, "grid_x", 1);
        int gy = ReadInt(m, "grid_y", 1);
        float nx = ReadFloat(m, "x", ReadFloat(m, "node_x", -1f));
        float ny = ReadFloat(m, "y", ReadFloat(m, "node_y", -1f));
        return new EraRoomDef(
            RoomId: id,
            DistrictId: ReadString(m, "district", "dist_starlight_city"),
            Name: ReadString(m, "name", id),
            Description: ReadString(m, "desc", ReadString(m, "description", "")),
            GridX: gx,
            GridY: gy,
            MarkerGlyph: ReadString(m, "marker", "."),
            CanSleep: ReadBool(m, "can_sleep", false),
            HasShop: ReadBool(m, "has_shop", false),
            IsTransitHub: ReadBool(m, "is_transit_hub", false),
            SourceFile: file,
            NodeX: nx,
            NodeY: ny,
            Links: ReadLinks(m),
            PoiKind: ReadString(m, "poi_kind", ReadString(m, "poi", "")));
    }

    private static EraCharaDef? ParseChara(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        string name = ReadString(m, "name", id);
        string shortName = ReadString(m, "short_name", name);
        string mono = ReadString(m, "monogram", shortName.Length > 0 ? shortName[..1] : "?");
        EraGender gender = EraGenderRules.Parse(ReadString(m, "gender", "genderless"), EraGender.Genderless);

        return new EraCharaDef(
            Id: id,
            Name: name,
            ShortName: shortName,
            Monogram: mono,
            Title: ReadString(m, "title", "决斗者"),
            Gender: gender,
            AvatarKey: ReadString(m, "avatar", id),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            PreferredDeckId: ReadString(m, "deck", "builtin:starlight_aria"),
            PreferredDeckName: ReadString(m, "deck_name", "星光魔导"),
            HomeCityId: ReadString(m, "home_city", "city_starlight"),
            HomeDistrictId: ReadString(m, "home_district", "dist_starlight_city"),
            HomeRoomId: ReadString(m, "home_room", "starlight_duel_hall"),
            StartFavor: Math.Clamp(ReadInt(m, "favor", 20), 0, 100),
            StartMood: Math.Clamp(ReadInt(m, "mood", 78), 0, 100),
            IsCardSpirit: ReadBool(m, "is_spirit", false),
            LinkedCardCode: ReadInt(m, "card_code", 0),
            UnlockHint: ReadString(m, "unlock_hint", ""),
            Personality: ReadString(m, "personality", "温和理性"),
            Bio: ReadString(m, "bio", ReadString(m, "desc", "")),
            Talents: ReadStringList(m, "talents").Count > 0 ? ReadStringList(m, "talents") : ReadStringList(m, "add_talents"),
            OutfitLabel: ReadString(m, "outfit", "日常常服"),
            KojoScript: ReadString(m, "kojo", ""),
            SourceFile: file);
    }

    private static EraCardDef? ParseCard(string key, Dictionary<string, EraExpr> m, string file)
    {
        int id = ReadInt(m, "id", 0);
        if (id <= 0 && !int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            return null;

        // 遵循 AGENTS.md 第 3.5 节：所有怪兽卡默认无性别，仅显式覆写时改变
        EraGender gender = EraGenderRules.Parse(ReadString(m, "gender", "genderless"), EraGender.Genderless);

        return new EraCardDef(
            Id: id,
            Ot: ReadInt(m, "ot", 4),
            Setcode: ReadLong(m, "setcode", 0),
            Type: ReadInt(m, "type", 0x11),
            Level: ReadInt(m, "level", 0),
            Race: ReadInt(m, "race", 0),
            Attribute: ReadInt(m, "attribute", 0),
            Attack: ReadInt(m, "atk", ReadInt(m, "attack", 0)),
            Defense: ReadInt(m, "def", ReadInt(m, "defense", 0)),
            Name: ReadString(m, "name", $"Card #{id}"),
            Desc: ReadString(m, "desc", ReadString(m, "description", "")),
            Gender: gender,
            EffectScriptFile: ReadString(m, "script", ""),
            SourceFile: file);
    }

    private static EraStarterDeckDef? ParseDeck(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;

        return new EraStarterDeckDef(
            Id: id,
            Title: ReadString(m, "title", ReadString(m, "name", id)),
            ShortTag: ReadString(m, "short_tag", "+600DP"),
            Description: ReadString(m, "desc", ReadString(m, "description", "")),
            BonusStartDp: Math.Max(0, ReadInt(m, "bonus_dp", 600)),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            MainCardCodes: ReadIntList(m, "main"),
            ExtraCardCodes: ReadIntList(m, "extra"),
            SideCardCodes: ReadIntList(m, "side"),
            SourceFile: file);
    }

    private static EraStoryEventDef? ParseStoryEvent(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraStoryEventDef(
            Id: id,
            Title: ReadString(m, "title", id),
            CityId: ReadString(m, "city", ""),
            DistrictId: ReadString(m, "district", ""),
            RoomId: ReadString(m, "room", ""),
            Trigger: ReadString(m, "trigger", "enter_room"),
            RequiredFlag: ReadString(m, "require_flag", ""),
            RequiredFavor: ReadInt(m, "require_favor", 0),
            ScriptFunction: ReadString(m, "handler", ReadString(m, "script_fn", "")),
            Description: ReadString(m, "desc", ""),
            SourceFile: file);
    }

    private static EraCommandCategoryDef? ParseCommandCategory(string key, Dictionary<string, EraExpr> m, int orderFallback, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraCommandCategoryDef(
            Id: id,
            Label: ReadString(m, "label", ReadString(m, "name", id)),
            IconKey: ReadString(m, "icon", "star"),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            SortOrder: ReadInt(m, "order", orderFallback),
            SourceFile: file);
    }

    private static EraCommandDef? ParseCommand(string key, Dictionary<string, EraExpr> m, int orderFallback, string file)
    {
        string id = ReadString(m, "id", key);
        int code = ReadInt(m, "code", 700 + orderFallback);
        if (string.IsNullOrWhiteSpace(id) && code <= 0) return null;
        return new EraCommandDef(
            Id: string.IsNullOrWhiteSpace(id) ? $"cmd_{code}" : id,
            Code: code,
            CategoryId: ReadString(m, "category", "all"),
            Label: ReadString(m, "label", ReadString(m, "name", id)),
            Subtitle: ReadString(m, "subtitle", ""),
            IconKey: ReadString(m, "icon", "sparkles"),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            IsHighlight: ReadBool(m, "highlight", false),
            RequireNpc: ReadBool(m, "require_npc", false),
            RequireShop: ReadBool(m, "require_shop", false),
            RequireSleep: ReadBool(m, "require_sleep", false),
            MinStamina: ReadInt(m, "min_stamina", 0),
            MinDp: ReadInt(m, "min_dp", 0),
            ScriptHook: ReadString(m, "script_hook", ReadString(m, "handler", "")),
            SortOrder: ReadInt(m, "order", 20 + orderFallback),
            SourceFile: file);
    }

    private static EraStorytellerDef? ParseStoryteller(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraStorytellerDef(
            Id: id,
            Name: ReadString(m, "name", id),
            ShortLabel: ReadString(m, "short_label", ReadString(m, "name", id)),
            Subtitle: ReadString(m, "subtitle", ""),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            BaseIntervalSeconds: ReadFloat(m, "base_interval", 46f),
            IntervalVarianceSeconds: ReadFloat(m, "variance", 10f),
            WeightRaid: ReadInt(m, "weight_raid", 20),
            WeightDropPod: ReadInt(m, "weight_drop_pod", 24),
            WeightCaravan: ReadInt(m, "weight_caravan", 20),
            WeightLeagueBounty: ReadInt(m, "weight_bounty", 18),
            WeightMediation: ReadInt(m, "weight_mediation", 18),
            WeightResonance: ReadInt(m, "weight_resonance", 16),
            SourceFile: file);
    }

    private static EraIncidentTemplateDef? ParseIncidentTemplate(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraIncidentTemplateDef(
            Id: id,
            Kind: ReadString(m, "kind", "drop_pod"),
            Title: ReadString(m, "title", id),
            ShortLabel: ReadString(m, "short_label", id),
            Body: ReadString(m, "body", ""),
            Urgency: ReadString(m, "urgency", "neutral_gold"),
            AccentHex: ReadString(m, "accent", "#38E1FF"),
            Actors: ReadStringList(m, "actors"),
            RewardDp: ReadInt(m, "reward_dp", 160),
            RewardReputation: ReadInt(m, "reward_rep", 8),
            RequiresDuel: ReadBool(m, "requires_duel", false),
            BotDeckId: ReadString(m, "bot_deck", "builtin:vanguard_leon"),
            ActionLabel: ReadString(m, "action_label", "前往处理"),
            ScriptHook: ReadString(m, "script_hook", ""),
            SourceFile: file);
    }

    private static EraDungeonRelicDef? ParseDungeonRelic(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonRelicDef(
            Id: id,
            Name: ReadString(m, "name", id),
            Description: ReadString(m, "desc", ReadString(m, "description", "")),
            IconKey: ReadString(m, "icon", "gem"),
            AccentHex: ReadString(m, "accent", "#E6C682"),
            Price: ReadInt(m, "price", 160),
            MaxLpBonus: ReadInt(m, "max_lp_bonus", 0),
            PostWinHeal: ReadInt(m, "post_win_heal", 0),
            StartHandBonus: ReadInt(m, "start_hand_bonus", 0),
            DpBonusMultiplier: ReadFloat(m, "dp_mult", 0f),
            SourceFile: file);
    }

    private static EraDungeonMysteryDef? ParseDungeonMystery(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonMysteryDef(
            Id: id,
            Title: ReadString(m, "title", id),
            Body: ReadString(m, "body", ""),
            OptionALabel: ReadString(m, "option_a", ""),
            OptionBLabel: ReadString(m, "option_b", ""),
            OptionCLabel: ReadString(m, "option_c", ""),
            SourceFile: file);
    }

    private static EraDungeonEnemyDef? ParseDungeonEnemy(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonEnemyDef(
            Id: id,
            Tier: ReadString(m, "tier", "normal"),
            Name: ReadString(m, "name", id),
            NodeTitle: ReadString(m, "title", "常规决斗室"),
            BotDeckId: ReadString(m, "deck", "builtin:vanguard_leon"),
            SourceFile: file);
    }

    private static EraShopPackDef? ParseShopPack(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopPackDef(
            Id: id,
            Name: ReadString(m, "name", id),
            Subtitle: ReadString(m, "subtitle", ""),
            Cost: ReadInt(m, "cost", 80),
            CardsPerPack: ReadInt(m, "cards_per_pack", 5),
            GuaranteedMinRarity: ReadString(m, "min_rarity", "R"),
            AccentHex: ReadString(m, "accent", "#38BDF8"),
            DefaultQuota: ReadInt(m, "default_quota", 8),
            PoolTag: ReadString(m, "pool_tag", "general"),
            SourceFile: file);
    }

    private static EraShopTierDef? ParseShopTier(string key, Dictionary<string, EraExpr> m, int fallbackLevel, string file)
    {
        string id = ReadString(m, "id", key);
        int level = ReadInt(m, "level", fallbackLevel);
        if (level <= 0) return null;
        return new EraShopTierDef(
            Id: string.IsNullOrWhiteSpace(id) ? $"tier_{level}" : id,
            Level: level,
            Title: ReadString(m, "title", $"Lv.{level} 星辉卡店"),
            ShelfCapacity: ReadInt(m, "shelf_capacity", 4),
            MaxCustomers: ReadInt(m, "max_customers", 3),
            UpgradeCost: ReadInt(m, "upgrade_cost", 0),
            RequiredReputation: ReadInt(m, "required_rep", 0),
            PriceToleranceBonus: ReadFloat(m, "price_tolerance", 0f),
            PerkSummary: ReadString(m, "perk", ""),
            SourceFile: file);
    }

    private static EraShopFacilityDef? ParseShopFacility(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopFacilityDef(
            Id: id,
            Name: ReadString(m, "name", id),
            Category: ReadString(m, "category", "店铺设施"),
            Subtitle: ReadString(m, "subtitle", ""),
            IconKey: ReadString(m, "icon", "sparkles"),
            AccentHex: ReadString(m, "accent", "#38BDF8"),
            MaxLevel: ReadInt(m, "max_level", 3),
            BaseCost: ReadInt(m, "base_cost", 280),
            CostStep: ReadInt(m, "cost_step", 340),
            EffectPerLevel: ReadInt(m, "effect_per_level", 6),
            EffectUnit: ReadString(m, "effect_unit", "%"),
            UnlockShopLevel: ReadInt(m, "unlock_shop_level", 1),
            SourceFile: file);
    }

    private static EraShopCustomerDef? ParseShopCustomer(string key, Dictionary<string, EraExpr> m, string file)
    {
        string id = ReadString(m, "id", key);
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopCustomerDef(
            Id: id,
            Label: ReadString(m, "label", id),
            AccentHex: ReadString(m, "accent", "#38BDF8"),
            HairHex: ReadString(m, "hair", "#FDE047"),
            CloakHex: ReadString(m, "cloak", "#1E3A8A"),
            BaseWillingMult: ReadFloat(m, "base_mult", 0.96f),
            MaxWillingMult: ReadFloat(m, "max_mult", 1.24f),
            PatienceSeconds: ReadFloat(m, "patience", 45f),
            BotDeckId: ReadString(m, "bot_deck", "builtin:vanguard_leon"),
            Names: ReadStringList(m, "names"),
            BrowseLines: ReadStringList(m, "browse_lines"),
            SourceFile: file);
    }

    // =========================================================================
    // EraScript .erc Clean Round-Trip Serializer (Studio Open-World Map Editor!)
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
            if (r.ResolvedLinks.Count > 0)
                sb.AppendLine($"    set_links([{string.Join(", ", r.ResolvedLinks.Select(Quote))}])");
            sb.AppendLine($"    set_marker({Quote(string.IsNullOrEmpty(r.MarkerGlyph) ? "." : r.MarkerGlyph)})");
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

    // =========================================================================
    // Low-Level AST Value Readers
    // =========================================================================

    private static string ReadString(Dictionary<string, EraExpr> map, string key, string fallback)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return fallback;
        return expr switch
        {
            StringLiteralExpr s => s.Value,
            IdentExpr id => id.Name,
            IntLiteralExpr iv => iv.Value.ToString(CultureInfo.InvariantCulture),
            _ => fallback,
        };
    }

    private static int ReadInt(Dictionary<string, EraExpr> map, string key, int fallback) =>
        (int)ReadLong(map, key, fallback);

    private static float ReadFloat(Dictionary<string, EraExpr> map, string key, float fallback)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return fallback;
        return expr switch
        {
            FloatLiteralExpr fv => (float)fv.Value,
            IntLiteralExpr iv => iv.Value,
            UnaryExpr { Operator: "-", Operand: FloatLiteralExpr fv } => -(float)fv.Value,
            UnaryExpr { Operator: "-", Operand: IntLiteralExpr iv } => -iv.Value,
            StringLiteralExpr s when float.TryParse(s.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) => parsed,
            _ => fallback,
        };
    }

    private static IReadOnlyList<string> ReadLinks(Dictionary<string, EraExpr> map)
    {
        var list = new List<string>();
        foreach (string k in new[] { "links", "add_links", "connections", "add_connections" })
        {
            foreach (string v in ReadStringList(map, k))
            {
                if (!string.IsNullOrWhiteSpace(v) && !list.Contains(v, StringComparer.OrdinalIgnoreCase))
                    list.Add(v.Trim());
            }
        }
        return list;
    }

    private static long ReadLong(Dictionary<string, EraExpr> map, string key, long fallback)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return fallback;
        return expr switch
        {
            IntLiteralExpr iv => iv.Value,
            FloatLiteralExpr fv => (long)fv.Value,
            UnaryExpr { Operator: "-", Operand: IntLiteralExpr iv } => -iv.Value,
            StringLiteralExpr s when TryParseLongOrHex(s.Value, out long parsed) => parsed,
            _ => fallback,
        };
    }

    private static bool ReadBool(Dictionary<string, EraExpr> map, string key, bool fallback)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return fallback;
        return expr switch
        {
            BoolLiteralExpr b => b.Value,
            IntLiteralExpr iv => iv.Value != 0,
            StringLiteralExpr s => s.Value.Equals("true", StringComparison.OrdinalIgnoreCase),
            _ => fallback,
        };
    }

    private static IReadOnlyList<string> ReadStringList(Dictionary<string, EraExpr> map, string key)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return [];
        return expr switch
        {
            StringLiteralExpr s => [s.Value],
            ArrayLiteralExpr arr => arr.Elements
                .Select(static e => e.Expression)
                .OfType<StringLiteralExpr>()
                .Select(static s => s.Value)
                .ToList(),
            _ => [],
        };
    }

    private static IReadOnlyList<int> ReadIntList(Dictionary<string, EraExpr> map, string key)
    {
        if (!map.TryGetValue(key, out EraExpr? expr))
            return [];
        if (expr is IntLiteralExpr single)
            return [(int)single.Value];
        if (expr is not ArrayLiteralExpr arr)
            return [];

        var list = new List<int>(arr.Elements.Count);
        foreach (ArrayElement el in arr.Elements)
        {
            if (el.Expression is IntLiteralExpr iv)
                list.Add((int)iv.Value);
            else if (el.Expression is StringLiteralExpr s && TryParseLongOrHex(s.Value, out long v))
                list.Add((int)v);
        }
        return list;
    }

    private static bool TryParseLongOrHex(string raw, out long value)
    {
        string s = raw.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return long.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static string SanitizeIdent(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_')
                sb.Append(ch);
            else
                sb.Append('_');
        }
        if (sb.Length == 0 || char.IsDigit(sb[0]))
            sb.Insert(0, '_');
        return sb.ToString();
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
