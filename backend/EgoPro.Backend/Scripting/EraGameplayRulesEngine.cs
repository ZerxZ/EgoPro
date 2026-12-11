using EgoPro.Backend.Content;
using EraScript;
using EraScript.Attributes;
using EraScript.CodeGen;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// 统一探测与枚举外部 <c>scripts/</c> 及启用 Mod <c>mods/&lt;id&gt;/scripts/</c> 下的 <c>.ers</c> / <c>.erk</c> 脚本文件。
/// 保证无论是通过 <see cref="DuelBackendService"/> 启动还是独立无头单元测试构造服务，均自动挂载外置脚本并在Mod拓扑序下支持覆写。
/// </summary>
public static class EraScriptFileLocator
{
    public static string? ProbeDefaultScriptsDirectory()
    {
        string cwd = "";
        try { cwd = Directory.GetCurrentDirectory(); } catch { }

        string[] candidates =
        [
            !string.IsNullOrWhiteSpace(cwd) && !EraGameContentRegistry.IsProtectedSystemRoot(cwd) ? Path.Combine(cwd, "scripts") : "",
            !string.IsNullOrWhiteSpace(AppContext.BaseDirectory) && !EraGameContentRegistry.IsProtectedSystemRoot(AppContext.BaseDirectory) ? Path.Combine(AppContext.BaseDirectory, "scripts") : "",
        ];

        foreach (string c in candidates)
        {
            if (HasAnyEraScripts(c))
                return Path.GetFullPath(c);
        }

        string? cur = (AppContext.BaseDirectory ?? "").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
        {
            if (EraGameContentRegistry.IsProtectedSystemRoot(cur))
                break;

            string probe = Path.Combine(cur, "scripts");
            if (HasAnyEraScripts(probe))
                return Path.GetFullPath(probe);

            try { cur = Directory.GetParent(cur)?.FullName; }
            catch { break; }
        }

        return null;
    }

    public static IReadOnlyList<string> DiscoverScriptFiles(EgoProWorkspaceLocator? workspace = null)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void CollectFromDir(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || EraGameContentRegistry.IsProtectedSystemRoot(dir))
                return;

            try
            {
                if (!Directory.Exists(dir))
                    return;

                foreach (string path in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                             .Where(IsEraScriptOrKojo)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string full = Path.GetFullPath(path);
                    if (seen.Add(full))
                        files.Add(full);
                }
            }
            catch
            {
            }
        }

        CollectFromDir(ProbeDefaultScriptsDirectory());

        if (workspace is not null)
        {
            foreach (string path in workspace.EnumerateEraScriptFiles())
            {
                if (!File.Exists(path) || !IsEraScriptOrKojo(path))
                    continue;
                string full = Path.GetFullPath(path);
                if (seen.Add(full))
                    files.Add(full);
            }
        }

        return files;
    }

    public static bool IsEraScriptOrKojo(string path) =>
        path.EndsWith(".ers", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".erk", StringComparison.OrdinalIgnoreCase);

    private static bool HasAnyEraScripts(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || EraGameContentRegistry.IsProtectedSystemRoot(dir))
            return false;
        try
        {
            return Directory.Exists(dir) &&
                   Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories).Any(IsEraScriptOrKojo);
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>旗舰卡店脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraShopScriptHost
{
    int ShopLevel { get; }
    int Coins { get; }
    int Reputation { get; }
    int StaffCount { get; }
    int GetFacilityLevel(string facilityId);
}

/// <summary>EraScript <c>Shop.*</c> 卡店经营查询模块（Roslyn 零反射源生成）。</summary>
[EraModule("Shop")]
public sealed partial class EraShopApiModule
{
    private readonly IEraShopScriptHost? _host;
    public EraShopApiModule(IEraShopScriptHost? host = null) => _host = host;

    public int GetShopLevel() => _host?.ShopLevel ?? 1;
    public int GetCoins() => _host?.Coins ?? 0;
    public int GetReputation() => _host?.Reputation ?? 0;
    public int GetStaffCount() => _host?.StaffCount ?? 0;
    public int GetFacilityLevel(string facilityId) => _host?.GetFacilityLevel(facilityId) ?? 0;
}

/// <summary>星轨肉鸽迷宫塔脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraDungeonScriptHost
{
    int CurrentLp { get; }
    int MaxLp { get; }
    int CurrentFloor { get; }
    int BattlesWon { get; }
    int PurgesUsed { get; }
    double TotalDpMultiplier { get; }

    int HealLp(int amount);
    int DamageLp(int amount, int minFloorLp = 500);
    int AddMaxLp(int delta, int healNow = 0);
    int GrantDp(int baseDp, int rep = 3, string rarity = "R", string reason = "");
    string GrantRandomCard(int salt = 0, int baseDp = 0, int rep = 0, string rarity = "SR", string reason = "");
    string PurgeRandomCard();
    string TryGrantRandomRelic();
    void SetOutcomeMessage(string message);
}

/// <summary>EraScript <c>Dungeon.*</c> 迷宫塔奇遇与数值状态模块（Roslyn 零反射源生成）。</summary>
[EraModule("Dungeon")]
public sealed partial class EraDungeonApiModule
{
    private readonly IEraDungeonScriptHost? _host;
    public EraDungeonApiModule(IEraDungeonScriptHost? host = null) => _host = host;

    public int GetLp() => _host?.CurrentLp ?? 8000;
    public int GetMaxLp() => _host?.MaxLp ?? 8000;
    public int GetFloor() => _host?.CurrentFloor ?? 0;
    public int GetBattlesWon() => _host?.BattlesWon ?? 0;
    public int GetPurgesUsed() => _host?.PurgesUsed ?? 0;
    public double GetDpMult() => _host?.TotalDpMultiplier ?? 1.0;

    public int HealLp(int amount) => _host?.HealLp(amount) ?? 8000;
    public int DamageLp(int amount, int minFloorLp = 500) => _host?.DamageLp(amount, minFloorLp) ?? 500;
    public int AddMaxLp(int delta, int healNow = 0) => _host?.AddMaxLp(delta, healNow) ?? 8000;
    public int GrantDp(int baseDp, int rep = 3, string rarity = "R", string reason = "") =>
        _host?.GrantDp(baseDp, rep, rarity, reason) ?? baseDp;
    public string GrantRandomCard(int salt = 0, int baseDp = 0, int rep = 0, string rarity = "SR", string reason = "") =>
        _host?.GrantRandomCard(salt, baseDp, rep, rarity, reason) ?? "";
    public string PurgeRandomCard() => _host?.PurgeRandomCard() ?? "";
    public string TryGrantRandomRelic() => _host?.TryGrantRandomRelic() ?? "";
    public void SetOutcomeMessage(string message) => _host?.SetOutcomeMessage(message);
}

/// <summary>决斗联动桥脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraDuelBridgeScriptHost
{
    string PlayerName { get; }
    string CardName { get; }
    int CardCode { get; }
    int CardAtk { get; }
    int CalloutPick { get; }
    int DamageAmount { get; }
    int RemainingLp { get; }
    bool IsSelfSide { get; }
    string Archetype { get; }
}

/// <summary>EraScript <c>DuelBridge.*</c> 决斗召唤/战损特写上下文模块（Roslyn 零反射源生成）。</summary>
[EraModule("DuelBridge")]
public sealed partial class EraDuelBridgeApiModule
{
    private readonly IEraDuelBridgeScriptHost? _host;
    public EraDuelBridgeApiModule(IEraDuelBridgeScriptHost? host = null) => _host = host;

    public string GetPlayerName() => _host?.PlayerName ?? EraGenderRules.DefaultPlayerName;
    public string GetCardName() => _host?.CardName ?? "";
    public int GetCardCode() => _host?.CardCode ?? 0;
    public int GetCardAtk() => _host?.CardAtk ?? 0;
    public int GetCalloutPick() => _host?.CalloutPick ?? 0;
    public int GetDamageAmount() => _host?.DamageAmount ?? 0;
    public int GetRemainingLp() => _host?.RemainingLp ?? 8000;
    public bool IsSelfSide() => _host?.IsSelfSide ?? true;
    public string GetArchetype() => _host?.Archetype ?? "energetic";
}

/// <summary>EgoAlterSphere 自由改图与跨场地反应脚本宿主接口（零 Godot 依赖）。</summary>
public interface IEraAlterSphereScriptHost
{
    int GridWidth { get; }
    int GridHeight { get; }
    int CurrentDay { get; }
    string CurrentTimeSlot { get; }
    int CycleIndex { get; }
    int TotalProsperity { get; }
    int PlacedTileCount { get; }
    int ActiveReactionCount { get; }
    int ReconstructionLevel { get; }
    int SupportGraceStacks { get; }
    long RemainingDebtDp { get; }
    double DebtProgressPercent { get; }
    string ManagementModeKey { get; }
    bool IsMonthlyBillDue { get; }
    int NextCollectionDay { get; }
    long AccruedInterestDp { get; }
    int InterestRolloverCount { get; }

    string GetTileIdAt(int x, int y);
    bool HasReactionActive(string reactionId);
    string GetResonanceTierAt(int x, int y);
    int GetAttractedCountAt(int x, int y);
    bool GrantTileCard(string tileDefId);
    bool SetTileLocked(int x, int y, bool locked, string reason);
    long CreditDebtRepaymentFromScript(long amountDp, string routeKey, string reason);
    string ResolveMonthlyBillFromScript(string reliefKey);
    bool RegisterDynamicReaction(
        string id,
        string name,
        string kindKey,
        int priority,
        string tagA,
        string tagB,
        string duelRuleId,
        string duelSummary,
        int dpBonus,
        int repBonus,
        int prosperityBonus);
}

/// <summary>EraScript <c>AlterSphere.*</c> 虚空星域自由改图与跨场地反应模块（Roslyn 零反射源生成）。</summary>
[EraModule("AlterSphere")]
public sealed partial class EraAlterSphereApiModule
{
    private readonly IEraAlterSphereScriptHost? _host;
    public EraAlterSphereApiModule(IEraAlterSphereScriptHost? host = null) => _host = host;

    public int GetWidth() => _host?.GridWidth ?? 4;
    public int GetHeight() => _host?.GridHeight ?? 4;
    public int GetDay() => _host?.CurrentDay ?? 1;
    public string GetTimeSlot() => _host?.CurrentTimeSlot ?? "morning";
    public int GetCycle() => _host?.CycleIndex ?? 1;
    public int GetProsperity() => _host?.TotalProsperity ?? 0;
    public int GetPlacedCount() => _host?.PlacedTileCount ?? 0;
    public int GetReactionCount() => _host?.ActiveReactionCount ?? 0;
    public int GetReconLevel() => _host?.ReconstructionLevel ?? 1;
    public int GetSupportGrace() => _host?.SupportGraceStacks ?? 0;
    public double GetRemainingDebt() => _host?.RemainingDebtDp ?? 200_000_000.0;
    public double GetDebtProgressPercent() => _host?.DebtProgressPercent ?? 0.0;
    public string GetManagementMode() => _host?.ManagementModeKey ?? "optional_standard";
    public bool IsMonthlyBillDue() => _host?.IsMonthlyBillDue ?? false;
    public int GetNextCollectionDay() => _host?.NextCollectionDay ?? 30;
    public double GetAccruedInterest() => _host?.AccruedInterestDp ?? 0.0;
    public int GetRolloverCount() => _host?.InterestRolloverCount ?? 0;
    public string ResolveMonthlyBill(string reliefKey = "rollover") =>
        _host?.ResolveMonthlyBillFromScript(reliefKey) ?? "";

    public string GetTileAt(int x, int y) => _host?.GetTileIdAt(x, y) ?? "";
    public bool HasReaction(string reactionId) => _host?.HasReactionActive(reactionId) ?? false;
    public string GetResonanceAt(int x, int y) => _host?.GetResonanceTierAt(x, y) ?? "none";
    public int GetAttractedCountAt(int x, int y) => _host?.GetAttractedCountAt(x, y) ?? 0;
    public bool GrantTileCard(string tileDefId) => _host?.GrantTileCard(tileDefId) ?? false;
    public bool SetTileLocked(int x, int y, bool locked, string reason = "脚本锁定") =>
        _host?.SetTileLocked(x, y, locked, reason) ?? false;
    public double CreditDebtRepayment(int amountDp, string routeKey = "bond_commission", string reason = "脚本委托减免") =>
        _host?.CreditDebtRepaymentFromScript(amountDp, routeKey, reason) ?? 0.0;
    public bool RegisterReaction(
        string id,
        string name,
        string kindKey,
        int priority,
        string tagA,
        string tagB,
        string duelRuleId,
        string duelSummary,
        int dpBonus = 30,
        int repBonus = 8,
        int prosperityBonus = 10) =>
        _host?.RegisterDynamicReaction(id, name, kindKey, priority, tagA, tagB, duelRuleId, duelSummary, dpBonus, repBonus, prosperityBonus) ?? false;
}

/// <summary>
/// 统一所有 <see cref="EraRuntime"/> 实例的编译期类型目录（<see cref="HostTypeCatalog"/>）与四性别角色符号表注册，
/// 确保全工作区 <c>scripts/**/*.ers</c> 与 <c>scripts/**/*.erk</c> 在世界、卡店、迷宫、决斗特写与 VN 剧场中共享单一权威静态类型契约。
/// </summary>
public static class EraScriptCatalogRegistrar
{
    private static readonly (string Id, string Name, EraGender Gender, string Accent)[] s_anchorCharacters =
    [
        ("aria", "星辉导师 · 艾莉亚", EraGender.Female, "#38E1FF"),
        ("leon", "星辉前锋 · 雷欧", EraGender.Male, "#38BDF8"),
        ("challenger_leo", "学院王牌 · 雷欧", EraGender.Male, "#E68BB8"),
        ("mira", "星轨司书 · 米拉", EraGender.Female, "#A78BFA"),
        ("ren", "全息牌匠 · 莲", EraGender.Futanari, "#F472B6"),
        ("craft_ren", "工坊牌匠 · 莲", EraGender.Male, "#E6C682"),
        ("architect_milo", "空间设计师 · 米洛", EraGender.Male, "#4ADEB8"),
        ("shion", "滨水歌者 · 汐音", EraGender.Female, "#68D3E8"),
        ("poet_lin", "观景亭词人 · 凛", EraGender.Female, "#D89CE6"),
        ("scout_kairo", "星轨学者 · 凯洛", EraGender.Genderless, "#9EA8FF"),
        ("serena", "夜幕占星师 · 塞蕾娜", EraGender.Female, "#C084FC"),
        ("kohaku", "星光见习生 · 琥珀", EraGender.Female, "#FB923C"),
        ("noah", "棱镜剑士 · 诺亚", EraGender.Male, "#34D399"),
        ("iris", "星光司书 · 鸢尾", EraGender.Female, "#60A5FA"),
        ("marina", "极光领航员 · 玛丽娜", EraGender.Female, "#22D3EE"),
        ("kai", "海市商豪 · 凯恩", EraGender.Male, "#FBBF24"),
        ("celestia", "浮城首席 · 塞莱丝蒂雅", EraGender.Female, "#E879F9"),
        ("spirit_amber", "卡灵 · 星光见习生 琥珀", EraGender.Genderless, "#FBBF24"),
        ("spirit_iris", "卡灵 · 星光司书 鸢尾", EraGender.Genderless, "#A78BFA"),
        ("spirit_ego_observer", "卡灵 · Ego 初醒观测者", EraGender.Genderless, "#38BDF8"),
        ("spirit_ego_dragon", "卡灵 · Ego 终焉箱庭龙", EraGender.Genderless, "#E6C682"),
        ("duel_tactician", "星轨战术共振", EraGender.Genderless, "#38E1FF"),
    ];

    public static void ConfigureSharedCatalog(HostTypeCatalog catalog)
    {
        catalog.AddTalents("male", "female", "futanari", "genderless");
        EraBuiltInKojo.RegisterCommonStageGlobalsIfMissing(catalog);

        EraWorldApiModule.RegisterToCatalog(catalog);
        EraCharaApiModule.RegisterToCatalog(catalog);
        EraStoryApiModule.RegisterToCatalog(catalog);
        EraCardsApiModule.RegisterToCatalog(catalog);
        EraShopApiModule.RegisterToCatalog(catalog);
        EraDungeonApiModule.RegisterToCatalog(catalog);
        EraDuelBridgeApiModule.RegisterToCatalog(catalog);
        EraAlterSphereApiModule.RegisterToCatalog(catalog);

        if (catalog.NamedTypes.TryGetValue("Chara", out EraType? existingChara) &&
            existingChara is HostObjectType hostChara)
        {
            var members = new Dictionary<string, EraType>(hostChara.Members, StringComparer.Ordinal)
            {
                ["gender"] = EraType.String,
                ["gender_label"] = EraType.String,
                ["accent"] = EraType.String,
            };
            var expressions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (hostChara.AllowedExpressions is not null)
                expressions.UnionWith(hostChara.AllowedExpressions);
            foreach (string expr in EraVnTheaterEngine.ExtendedVnExpressions)
                expressions.Add(expr);

            var extendedChara = new HostObjectType(
                "Chara",
                members,
                IsCharacter: true,
                AllowedExpressions: expressions);
            catalog.RegisterType("Chara", extendedChara);
            catalog.RegisterGlobal("player", extendedChara);
            catalog.RegisterGlobal("self", extendedChara);
            catalog.RegisterGlobal("target", extendedChara);
        }

        RegisterSharedGlobals(catalog);
    }

    public static void RegisterSharedGlobals(HostTypeCatalog catalog)
    {
        catalog.RegisterGlobal("player_name", EraType.String);
        catalog.RegisterGlobal("player_gender", EraType.Any);
        catalog.RegisterGlobal("player_honorific", EraType.String);
        catalog.RegisterGlobal("player_close_title", EraType.String);
        catalog.RegisterGlobal("player_sibling_title", EraType.String);
        catalog.RegisterGlobal("player_duelist_sibling", EraType.String);
        catalog.RegisterGlobal("player_tease_title", EraType.String);
        catalog.RegisterGlobal("player_pronoun", EraType.String);
        catalog.RegisterGlobal("dp", EraType.Int);
        catalog.RegisterGlobal("rep", EraType.Int);
        catalog.RegisterGlobal("reputation", EraType.Int);
        catalog.RegisterGlobal("stamina", EraType.Int);
        catalog.RegisterGlobal("spirit", EraType.Int);
        catalog.RegisterGlobal("day", EraType.Int);
        catalog.RegisterGlobal("room", EraType.String);
        catalog.RegisterGlobal("room_name", EraType.String);
        catalog.RegisterGlobal("district", EraType.String);
        catalog.RegisterGlobal("city", EraType.String);
        catalog.RegisterGlobal("time_slot", EraType.String);
        catalog.RegisterGlobal("favor", EraType.Int);
        catalog.RegisterGlobal("talk_stage", EraType.Int);
        catalog.RegisterGlobal("target_id", EraType.String);
        catalog.RegisterGlobal("target_name", EraType.String);
        catalog.RegisterGlobal("target_short_name", EraType.String);
        catalog.RegisterGlobal("gift_cost", EraType.Int);
        catalog.RegisterGlobal("duel_won", EraType.Bool);
        catalog.RegisterGlobal("duel_turns", EraType.Int);
        catalog.RegisterGlobal("duel_bond_gain", EraType.Int);

        // Duel callout context globals
        catalog.RegisterGlobal("card_name", EraType.String);
        catalog.RegisterGlobal("card_code", EraType.Int);
        catalog.RegisterGlobal("card_atk", EraType.Int);
        catalog.RegisterGlobal("callout_pick", EraType.Int);
        catalog.RegisterGlobal("damage_amount", EraType.Int);
        catalog.RegisterGlobal("remaining_lp", EraType.Int);
        catalog.RegisterGlobal("is_self_side", EraType.Bool);
        catalog.RegisterGlobal("spirit_arch", EraType.String);

        // Stage & localization helpers
        catalog.RegisterGlobal("duel", EraType.Any);
        catalog.RegisterGlobal("monster_gender", EraType.Any);
        catalog.RegisterGlobal("also_say", EraType.Any);
        catalog.RegisterGlobal("wait", EraType.Any);
        catalog.RegisterGlobal("cue", EraType.Any);
        catalog.RegisterGlobal("show_cg", EraType.Any);
        catalog.RegisterGlobal("hide_cg", EraType.Any);
        catalog.RegisterGlobal("unlock_cg", EraType.Any);
        catalog.RegisterGlobal("has_cg", EraType.Any);
        catalog.RegisterGlobal("tr", EraType.Any);
        catalog.RegisterGlobal("t", EraType.Any);
        catalog.RegisterGlobal("current_locale", EraType.Any);
        catalog.RegisterGlobal("vn_spine_cue", EraType.Any);
    }

    public static void InstallDefaultCharacterCast(
        EraRuntime rt,
        EraPlayerProfile? playerProfile = null,
        EraGameContentSnapshot? content = null,
        HashSet<string>? registeredIds = null,
        IReadOnlyList<EraCharaDef>? extraCharacters = null)
    {
        registeredIds ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        EraPlayerProfile profile = playerProfile ?? new EraPlayerProfile();
        string pName = string.IsNullOrWhiteSpace(profile.Name) ? EraGenderRules.DefaultPlayerName : profile.Name.Trim();
        if (registeredIds.Add("player"))
        {
            LuaTable playerTbl = CreateCharaLuaTable("player", pName, profile.Gender, 0, 100, "#FBBF24");
            rt.SetCharacter("player", playerTbl);
            rt.SetCharacter("self", playerTbl);
            registeredIds.Add("self");
        }

        if (extraCharacters is { Count: > 0 })
        {
            foreach (EraCharaDef ch in extraCharacters)
            {
                if (string.IsNullOrWhiteSpace(ch.Id) || !IsValidEraIdentifier(ch.Id) || !registeredIds.Add(ch.Id))
                    continue;
                rt.SetCharacter(ch.Id, CreateCharaLuaTable(ch.Id, ch.Name, ch.Gender, ch.StartFavor * 5, ch.StartMood, ch.AccentHex));
            }
        }

        EraGameContentSnapshot resolved = content ?? EraGameContentRegistry.GetOrLoadDefault();
        foreach (EraCharaDef ch in resolved.Characters)
        {
            if (string.IsNullOrWhiteSpace(ch.Id) || !IsValidEraIdentifier(ch.Id) || !registeredIds.Add(ch.Id))
                continue;
            rt.SetCharacter(ch.Id, CreateCharaLuaTable(ch.Id, ch.Name, ch.Gender, ch.StartFavor * 5, ch.StartMood, ch.AccentHex));
        }

        foreach (var (id, name, gender, accent) in s_anchorCharacters)
        {
            if (!registeredIds.Add(id))
                continue;
            rt.SetCharacter(id, CreateCharaLuaTable(id, name, gender, 120, 80, accent));
        }

        if (!registeredIds.Contains("target"))
        {
            LuaValue ariaVal = rt.GetGlobal("aria");
            if (ariaVal.Type == LuaValueType.Table)
                rt.SetCharacter("target", ariaVal);
        }

        // Seed default primitive globals so top-level expressions never hit nil
        rt.SetGlobal("player_name", pName);
        SyncPlayerGenderGlobals(rt, profile.Gender);
        rt.SetGlobal("dp", 0);
        rt.SetGlobal("rep", 0);
        rt.SetGlobal("reputation", 0);
        rt.SetGlobal("stamina", 100);
        rt.SetGlobal("spirit", 100);
        rt.SetGlobal("day", 1);
        rt.SetGlobal("room", "city_hall");
        rt.SetGlobal("room_name", "星辉决斗大厅");
        rt.SetGlobal("district", "dist_starlight_city");
        rt.SetGlobal("city", "city_starlight");
        rt.SetGlobal("time_slot", "清晨");
        rt.SetGlobal("favor", 120);
        rt.SetGlobal("talk_stage", 0);
        rt.SetGlobal("target_id", "aria");
        rt.SetGlobal("target_name", "星辉导师 · 艾莉亚");
        rt.SetGlobal("target_short_name", "艾莉亚");
        rt.SetGlobal("gift_cost", 60);
        rt.SetGlobal("duel_won", true);
        rt.SetGlobal("duel_turns", 1);
        rt.SetGlobal("duel_bond_gain", 32);
        rt.SetGlobal("card_name", "");
        rt.SetGlobal("card_code", 0);
        rt.SetGlobal("card_atk", 0);
        rt.SetGlobal("callout_pick", 0);
        rt.SetGlobal("damage_amount", 0);
        rt.SetGlobal("remaining_lp", 8000);
        rt.SetGlobal("is_self_side", true);
        rt.SetGlobal("spirit_arch", "energetic");
    }

    public static void SyncPlayerGenderGlobals(EraRuntime rt, EraGender gender)
    {
        EraGenderHonorifics h = gender.GetHonorifics();
        rt.SetGlobal("player_gender", gender.ToKey());
        rt.SetGlobal("player_honorific", h.Formal);
        rt.SetGlobal("player_close_title", h.Close);
        rt.SetGlobal("player_sibling_title", h.Sibling);
        rt.SetGlobal("player_duelist_sibling", h.DuelistSibling);
        rt.SetGlobal("player_tease_title", h.Tease);
        rt.SetGlobal("player_pronoun", h.Pronoun);
    }

    public static LuaTable CreateCharaLuaTable(
        string key,
        string name,
        EraGender gender,
        int favor,
        int mood,
        string accentHex) =>
        new()
        {
            ["key"] = key,
            ["name"] = name,
            ["call_name"] = name,
            ["gender"] = gender.ToKey(),
            ["gender_label"] = gender.ToDisplayName(),
            ["favor"] = favor,
            ["mood"] = mood,
            ["accent"] = accentHex,
        };

    public static bool IsValidEraIdentifier(string id)
    {
        if (string.IsNullOrEmpty(id))
            return false;
        char first = id[0];
        if (!(char.IsAsciiLetter(first) || first == '_'))
            return false;
        for (int i = 1; i < id.Length; i++)
        {
            char c = id[i];
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
                return false;
        }
        return true;
    }

    public static string ExpandNamedPlaceholders(EraRuntime rt, string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{'))
            return text;

        var sb = new System.Text.StringBuilder(text.Length + 16);
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '{' && (i == 0 || text[i - 1] != '$'))
            {
                int close = text.IndexOf('}', i + 1);
                if (close > i + 1)
                {
                    string key = text[(i + 1)..close];
                    if (IsValidEraIdentifier(key))
                    {
                        string lookup = string.Equals(key, "player", StringComparison.OrdinalIgnoreCase)
                            ? "player_name"
                            : key;
                        LuaValue val = rt.GetGlobal(lookup);
                        if (TryFormatPlaceholderValue(val, out string formatted))
                        {
                            sb.Append(formatted);
                            i = close + 1;
                            continue;
                        }
                    }
                }
            }
            sb.Append(text[i]);
            i++;
        }
        return sb.ToString();
    }

    private static bool TryFormatPlaceholderValue(LuaValue val, out string formatted)
    {
        if (val.TryRead<string>(out string? s) && s is not null)
        {
            formatted = s;
            return true;
        }
        if (val.TryRead<double>(out double d))
        {
            long rounded = (long)Math.Round(d);
            formatted = Math.Abs(d - rounded) < 1e-6
                ? rounded.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }
        if (val.TryRead<bool>(out bool b))
        {
            formatted = b ? "true" : "false";
            return true;
        }
        if (val.TryRead<LuaTable>(out LuaTable? tbl) && tbl is not null &&
            tbl["name"].TryRead<string>(out string? name) && !string.IsNullOrWhiteSpace(name))
        {
            formatted = name;
            return true;
        }
        formatted = "";
        return false;
    }

    public static LuaValue[] MarshalArgs(object?[] args)
    {
        if (args.Length == 0)
            return [];
        var luaArgs = new LuaValue[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            luaArgs[i] = args[i] switch
            {
                null => LuaValue.Nil,
                string s => s,
                int iv => iv,
                long lv => lv,
                float fv => (double)fv,
                double dv => dv,
                bool bv => bv,
                _ => args[i]!.ToString() ?? "",
            };
        }
        return luaArgs;
    }
}

/// <summary>
/// 纯 C# 通用数值公式与 <c>.erk</c> 决斗特写规则沙箱（供 <see cref="PlayerCardShopService"/>、
/// <see cref="RoguelikeDungeonService"/> 与 <see cref="EraDuelBridgeService"/> 委托执行外置 <c>.ers</c> / <c>.erk</c> 逻辑）。
/// </summary>
public sealed class EraGameplayRulesEngine : IDisposable
{
    private readonly object _sync = new();
    private readonly EraShopApiModule _shopApi;
    private readonly EraDungeonApiModule _dungeonApi;
    private readonly EraDuelBridgeApiModule _duelBridgeApi;
    private readonly EraAlterSphereApiModule _alterSphereApi;
    private readonly List<string> _stagedLines = [];

    private EraRuntime _runtime;
    private EraCompileResult _guardResetChunk;
    private readonly Dictionary<string, List<LuaFunction>> _exportedFunctions = new(StringComparer.OrdinalIgnoreCase);
    private int _loadedScriptCount;
    private string _lastError = "";
    private bool _disposed;

    public EraGameplayRulesEngine(
        IEraShopScriptHost? shopHost = null,
        IEraDungeonScriptHost? dungeonHost = null,
        IEraDuelBridgeScriptHost? duelBridgeHost = null,
        IReadOnlyList<string>? initialScriptPaths = null,
        IEraAlterSphereScriptHost? alterSphereHost = null)
    {
        _shopApi = new EraShopApiModule(shopHost);
        _dungeonApi = new EraDungeonApiModule(dungeonHost);
        _duelBridgeApi = new EraDuelBridgeApiModule(duelBridgeHost);
        _alterSphereApi = new EraAlterSphereApiModule(alterSphereHost);
        (_runtime, _guardResetChunk) = CreateSandboxedRuntime();

        IReadOnlyList<string> resolvedPaths = initialScriptPaths ?? EraScriptFileLocator.DiscoverScriptFiles();
        if (resolvedPaths.Count > 0)
            ReloadScripts(resolvedPaths);
    }

    public int LoadedScriptCount { get { lock (_sync) return _loadedScriptCount; } }
    public string LastError { get { lock (_sync) return _lastError; } }

    public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths)
    {
        lock (_sync)
        {
            if (_disposed)
                return (false, 0, "Disposed");

            var (next, nextReset) = CreateSandboxedRuntime();
            var nextExports = new Dictionary<string, List<LuaFunction>>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            try
            {
                foreach (string path in scriptPaths)
                {
                    if (!File.Exists(path) || !EraScriptFileLocator.IsEraScriptOrKojo(path))
                        continue;
                    string src = File.ReadAllText(path);
                    var (_, retVals) = next.ExecuteAsync(src, path, throwOnCompileErrors: true).GetAwaiter().GetResult();
                    CollectExportedFunctions(retVals, nextExports);
                    count++;
                }
            }
            catch (Exception ex)
            {
                next.Dispose();
                _lastError = ex.Message;
                return (false, _loadedScriptCount, ex.Message);
            }

            EraRuntime old = _runtime;
            _runtime = next;
            _guardResetChunk = nextReset;
            _exportedFunctions.Clear();
            foreach (var kv in nextExports)
                _exportedFunctions[kv.Key] = kv.Value;
            _loadedScriptCount = count;
            _lastError = "";
            old.Dispose();
            return (true, count, "");
        }
    }

    public (bool Success, string Error) ExecuteSource(string source, string virtualPath = "inline_rules.ers")
    {
        lock (_sync)
        {
            if (_disposed)
                return (false, "Disposed");
            try
            {
                var (_, retVals) = _runtime.ExecuteAsync(source, virtualPath, throwOnCompileErrors: true).GetAwaiter().GetResult();
                CollectExportedFunctions(retVals, _exportedFunctions);
                _loadedScriptCount++;
                _lastError = "";
                return (true, "");
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                return (false, ex.Message);
            }
        }
    }

    public bool TryInvokeInt(string functionName, out int result, params object?[] args)
    {
        result = 0;
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        if (ret.TryRead<double>(out double d))
        {
            result = (int)Math.Round(d);
            return true;
        }
        return false;
    }

    public bool TryInvokeDouble(string functionName, out double result, params object?[] args)
    {
        result = 0;
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        return ret.TryRead<double>(out result);
    }

    public bool TryInvokeString(string functionName, out string result, params object?[] args)
    {
        result = "";
        if (!TryInvokeTopFunction(functionName, out LuaValue ret, args))
            return false;
        if (ret.TryRead<string>(out string? s) && s is not null)
        {
            result = s;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 按后加载 Mod 优先顺序（逆序）调用规则处理函数；一旦某脚本返回 <c>true</c> 即视为已接管处理并停止回退。
    /// </summary>
    public bool TryInvokeBoolRule(string functionName, params object?[] args)
    {
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? list = ResolveFunctionChainLocked(functionName);
            if (list is null || list.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    LuaValue[] ret = _runtime.State.CallAsync(list[i], luaArgs).AsTask().GetAwaiter().GetResult();
                    if (ret.Length > 0 && ret[0].TryRead<bool>(out bool handled) && handled)
                        return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _lastError = $"{functionName}: {ex.Message}";
                return false;
            }
        }
    }

    /// <summary>
    /// 依次尝试触发候选 <c>.erk</c> <c>@EVENT</c> 钩子并返回捕获的首句台词文本（专供决斗召唤/重创三层口上零硬编码解析）。
    /// </summary>
    public string? TryInvokeKojoSayLine(IReadOnlyList<string> candidateEventNames, Action<EraRuntime>? configureGlobals = null)
    {
        if (candidateEventNames.Count == 0)
            return null;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return null;

            try
            {
                configureGlobals?.Invoke(_runtime);
                foreach (string eventName in candidateEventNames)
                {
                    if (string.IsNullOrWhiteSpace(eventName))
                        continue;

                    _stagedLines.Clear();
                    _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                    int invoked = _runtime.Hooks.InvokeAsync(
                        _runtime.State,
                        "Event",
                        args: [],
                        predicate: entry => entry.PositionalArgs.Count > 0 &&
                                            entry.PositionalArgs[0].TryRead<string>(out string? ev) &&
                                            string.Equals(ev, eventName, StringComparison.OrdinalIgnoreCase),
                        stopOnHandled: true).GetAwaiter().GetResult();

                    if (invoked > 0 && _stagedLines.Count > 0)
                        return _stagedLines[0];
                }
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
            }
            return null;
        }
    }

    private bool TryInvokeTopFunction(string functionName, out LuaValue result, params object?[] args)
    {
        result = LuaValue.Nil;
        if (string.IsNullOrWhiteSpace(functionName))
            return false;

        lock (_sync)
        {
            if (_disposed || _loadedScriptCount == 0)
                return false;

            List<LuaFunction>? list = ResolveFunctionChainLocked(functionName);
            if (list is null || list.Count == 0)
                return false;

            try
            {
                _runtime.ExecuteCompiledAsync(_guardResetChunk, "<hook_guard_reset>.ers").GetAwaiter().GetResult();
                LuaValue[] luaArgs = EraScriptCatalogRegistrar.MarshalArgs(args);
                LuaValue[] ret = _runtime.State.CallAsync(list[^1], luaArgs).AsTask().GetAwaiter().GetResult();
                if (ret.Length == 0)
                    return false;
                result = ret[0];
                return result.Type != LuaValueType.Nil;
            }
            catch (Exception ex)
            {
                _lastError = $"{functionName}: {ex.Message}";
                return false;
            }
        }
    }

    private List<LuaFunction>? ResolveFunctionChainLocked(string functionName)
    {
        if (_exportedFunctions.TryGetValue(functionName, out List<LuaFunction>? exported) && exported.Count > 0)
            return exported;

        if (_runtime.State.Environment.TryGetValue(functionName, out LuaValue fnVal) &&
            fnVal.TryRead<LuaFunction>(out LuaFunction? globalFn) && globalFn is not null)
        {
            return [globalFn];
        }

        return null;
    }

    private static void CollectExportedFunctions(LuaValue[] retVals, Dictionary<string, List<LuaFunction>> target)
    {
        if (retVals.Length == 0 || !retVals[0].TryRead<LuaTable>(out LuaTable? exports) || exports is null)
            return;
        foreach (KeyValuePair<LuaValue, LuaValue> kv in exports)
        {
            if (kv.Key.TryRead<string>(out string? name) && !string.IsNullOrWhiteSpace(name) &&
                kv.Value.TryRead<LuaFunction>(out LuaFunction? fn) && fn is not null)
            {
                if (!target.TryGetValue(name, out List<LuaFunction>? list))
                {
                    list = [];
                    target[name] = list;
                }
                list.Add(fn);
            }
        }
    }

    private (EraRuntime Runtime, EraCompileResult GuardReset) CreateSandboxedRuntime()
    {
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: 2026)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 120_000, ExecutionTimeout: TimeSpan.FromSeconds(5)));

        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt);

        _shopApi.InstallToLua(rt.State);
        _dungeonApi.InstallToLua(rt.State);
        _duelBridgeApi.InstallToLua(rt.State);
        _alterSphereApi.InstallToLua(rt.State);

        rt.UseSayHandler((req, _) =>
        {
            if (!string.IsNullOrWhiteSpace(req.Text))
                _stagedLines.Add(EraScriptCatalogRegistrar.ExpandNamedPlaceholders(rt, req.Text.Trim()));
            return ValueTask.CompletedTask;
        });
        rt.RegisterFunction("nar", (ctx, _) =>
        {
            if (ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
                _stagedLines.Add(EraScriptCatalogRegistrar.ExpandNamedPlaceholders(rt, s.Trim()));
            return ValueTask.FromResult(ctx.Return(true));
        });

        EraCompileResult resetChunk = rt.Compiler.Compile(
            "return nil",
            "<hook_guard_reset>.ers",
            emitOptions: EraEmitOptions.ForTarget(LuaTarget.Lua52, emitSandboxGuard: false));

        return (rt, resetChunk);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            _runtime.Dispose();
        }
    }
}
