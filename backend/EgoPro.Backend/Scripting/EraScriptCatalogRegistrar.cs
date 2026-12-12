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
/// 统一所有 <see cref="EraRuntime"/> 实例的编译期类型目录（<see cref="HostTypeCatalog"/>）与四性别角色符号表注册，
/// 确保全工作区 <c>scripts/**/*.ers</c> 与 <c>scripts/**/*.erk</c> 在世界、卡店、迷宫、决斗特写与 VN 剧场中共享单一权威静态类型契约。
/// </summary>
public static class EraScriptCatalogRegistrar
{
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
        catalog.RegisterGlobal("mode_label", EraType.String);
        catalog.RegisterGlobal("starter_deck_label", EraType.String);
        catalog.RegisterGlobal("district_name", EraType.String);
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
        catalog.RegisterGlobal("duel_draw", EraType.Bool);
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

        // 指定工作区的脚本只绑定自己的角色目录。独立运行时才从默认项目查找。
        if (content is null && extraCharacters is null)
            content = EraGameContentRegistry.GetOrLoadDefault();
        var cast = extraCharacters ?? content!.Characters;
        foreach (EraCharaDef ch in cast)
        {
            if (EraCharaDef.IsReservedId(ch.Id) || !IsValidEraIdentifier(ch.Id) || !registeredIds.Add(ch.Id))
                continue;
            var character = CreateCharaLuaTable(ch.Id, ch.Name, ch.Gender, ch.StartFavor * 5, ch.StartMood, ch.AccentHex);
            character["call_name"] = ch.ShortName;
            rt.SetCharacter(ch.Id, character);
        }

        var initial = cast.Where(static ch => !ch.ScriptOnly && !ch.IsCardSpirit && !EraCharaDef.IsReservedId(ch.Id) && IsValidEraIdentifier(ch.Id))
            .MinBy(static ch => ch.SpawnOrder);
        if (!registeredIds.Contains("target"))
        {
            var target = initial is null ? LuaValue.Nil : rt.GetGlobal(initial.Id);
            rt.SetCharacter("target", target.Type == LuaValueType.Table
                ? target : CreateCharaLuaTable("", "", EraGender.Genderless, 0, 0, ""));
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
        rt.SetGlobal("room", content?.Project?.StartRoomId ?? "");
        rt.SetGlobal("room_name", content?.Rooms.FirstOrDefault(r => r.RoomId == content.Project?.StartRoomId)?.Name ?? "");
        rt.SetGlobal("district", content?.Project?.StartDistrictId ?? "");
        rt.SetGlobal("city", content?.Project?.StartCityId ?? "");
        rt.SetGlobal("time_slot", "");
        rt.SetGlobal("favor", (initial?.StartFavor ?? 0) * 5);
        rt.SetGlobal("talk_stage", 0);
        rt.SetGlobal("target_id", initial?.Id ?? "");
        rt.SetGlobal("target_name", initial?.Name ?? "");
        rt.SetGlobal("target_short_name", initial?.ShortName ?? "");
        rt.SetGlobal("gift_cost", 60);
        rt.SetGlobal("duel_won", true);
        rt.SetGlobal("duel_draw", false);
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
