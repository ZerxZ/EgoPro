using System.Text;
using EgoPro.Backend.Content;
using EraScript.Semantics;

namespace EgoPro.Backend;

/// <summary>
/// EgoPro <c>.erc</c> 角色编辑器标准归类元数据目录（纯 C# 无头模型，零 Godot 耦合，100% 由 <c>data/schema/characters/ + data/schema/cast_traits/</c> 及启用 Mod 动态驱动）：
/// <list type="bullet">
///   <item>角色大类归档、5 大特质分类目录、全量三态 <c>talent</c> 定义（直接映射 <see cref="EraTalentDefinition"/> 供 <c>EraCompiler</c> 静态类型校验）；</item>
///   <item>能力分类与 0–9 级 <c>F ~ Ex</c> 等级色阶评估器；</item>
///   <item>标准基础池、经验、刻印、表情差分白名单与四时段日程槽位，支持热重载实时更新。</item>
/// </list>
/// </summary>
public static class ErcCharacterSchemaCatalog
{
    public sealed record CategoryMeta(
        string Key,
        string Label,
        string ShortBadge,
        string Description,
        string AccentHex);

    public sealed record GradeBadge(
        string Rank,
        string ColorHex);

    public sealed record TalentMeta(
        string Key,
        string CategoryKey,
        string Name,
        string Description,
        EraTalentKind Kind,
        int Min = 0,
        int Max = 1,
        int DefaultInt = 0,
        string DefaultEnum = "",
        IReadOnlyList<string>? EnumValues = null,
        IReadOnlyDictionary<string, string>? ValueLabels = null,
        bool HideWhenDefault = true);

    public sealed record AbilityMeta(
        string Key,
        string GroupKey,
        string Name,
        string Description,
        int MaxLevel = 9);

    public sealed record NamedStatMeta(
        string Key,
        string Name,
        string Description,
        int DefaultValue = 0,
        int MaxValue = 999999);

    private sealed class ResolvedSchemaCache
    {
        public required EraGameContentSnapshot SourceSnapshot { get; init; }
        public required IReadOnlyList<CategoryMeta> CharacterCategories { get; init; }
        public required IReadOnlyList<CategoryMeta> TalentCategories { get; init; }
        public required IReadOnlyList<TalentMeta> Talents { get; init; }
        public required IReadOnlyList<CategoryMeta> AbilityGroups { get; init; }
        public required IReadOnlyList<AbilityMeta> Abilities { get; init; }
        public required IReadOnlyList<NamedStatMeta> BaseStats { get; init; }
        public required IReadOnlyList<NamedStatMeta> Experiences { get; init; }
        public required IReadOnlyList<NamedStatMeta> Marks { get; init; }
        public required IReadOnlyList<string> StandardExpressions { get; init; }
        public required IReadOnlyList<(string Key, string Label, string DefaultPlace)> ScheduleSlots { get; init; }
    }

    private static readonly object s_gate = new();
    private static ResolvedSchemaCache? s_cache;

    private static ResolvedSchemaCache GetCache()
    {
        EraGameContentSnapshot current = EraGameContentRegistry.GetOrLoadDefault();
        lock (s_gate)
        {
            if (s_cache is not null && ReferenceEquals(s_cache.SourceSnapshot, current))
                return s_cache;

            s_cache = BuildFromSnapshot(current);
            return s_cache;
        }
    }

    private static ResolvedSchemaCache BuildFromSnapshot(EraGameContentSnapshot snap)
    {
        var charaCats = snap.SchemaCategories
            .Where(static c => c.Domain == "chara")
            .Select(static c => new CategoryMeta(c.Id, c.Label, c.ShortBadge, c.Description, c.AccentHex))
            .ToList();
        if (charaCats.Count == 0)
            charaCats.Add(new CategoryMeta("card_spirit", "卡片精灵", "精灵", "角色默认分类", "#6AE0FF"));

        var talentCats = snap.SchemaCategories
            .Where(static c => c.Domain == "talent")
            .Select(static c => new CategoryMeta(c.Id, c.Label, c.ShortBadge, c.Description, c.AccentHex))
            .ToList();
        if (talentCats.Count == 0)
            talentCats.Add(new CategoryMeta("mind", "精神与性格", "精神", "特质默认分类", "#C084FC"));

        var abilityGroups = snap.SchemaCategories
            .Where(static c => c.Domain == "ability")
            .Select(static c => new CategoryMeta(c.Id, c.Label, c.ShortBadge, c.Description, c.AccentHex))
            .ToList();
        if (abilityGroups.Count == 0)
            abilityGroups.Add(new CategoryMeta("duel_abl", "决斗与战术能力", "决斗", "能力默认分类", "#6AE0FF"));

        var talents = snap.TalentSchemas
            .Select(static t => new TalentMeta(
                Key: t.Key,
                CategoryKey: t.CategoryKey,
                Name: t.Name,
                Description: t.Description,
                Kind: t.Kind switch
                {
                    "graded" => EraTalentKind.Graded,
                    "enum" => EraTalentKind.Enum,
                    _ => EraTalentKind.Bool,
                },
                Min: t.Min,
                Max: t.Max,
                DefaultInt: t.DefaultInt,
                DefaultEnum: t.DefaultEnum,
                EnumValues: t.Values,
                ValueLabels: t.Labels,
                HideWhenDefault: t.HideWhenDefault))
            .ToList();

        var abilities = snap.AbilitySchemas
            .Select(static a => new AbilityMeta(a.Key, a.GroupKey, a.Name, a.Description, a.MaxLevel))
            .ToList();

        var baseStats = snap.StatSchemas
            .Where(static s => s.Domain == "base")
            .Select(static s => new NamedStatMeta(s.Key, s.Name, s.Description, s.DefaultValue, s.MaxValue))
            .ToList();
        if (baseStats.Count == 0)
            baseStats.Add(new NamedStatMeta("stamina", "体力上限", "基础体力池", 1200, 99999));

        var exps = snap.StatSchemas
            .Where(static s => s.Domain == "exp")
            .Select(static s => new NamedStatMeta(s.Key, s.Name, s.Description, s.DefaultValue, s.MaxValue))
            .ToList();

        var marks = snap.StatSchemas
            .Where(static s => s.Domain == "mark")
            .Select(static s => new NamedStatMeta(s.Key, s.Name, s.Description, s.DefaultValue, s.MaxValue))
            .ToList();

        var exprs = snap.StatSchemas
            .Where(static s => s.Domain == "expression")
            .Select(static s => s.Key)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (exprs.Count == 0)
            exprs.AddRange(["normal", "smile", "surprised", "serious"]);

        var schedules = snap.StatSchemas
            .Where(static s => s.Domain == "schedule")
            .Select(static s => (s.Key, s.Name, string.IsNullOrWhiteSpace(s.DefaultPlace) ? "duel_plaza" : s.DefaultPlace))
            .ToList();
        if (schedules.Count == 0)
            schedules.Add(("morning", "清晨 (Morning)", "duel_plaza"));

        return new ResolvedSchemaCache
        {
            SourceSnapshot = snap,
            CharacterCategories = charaCats,
            TalentCategories = talentCats,
            Talents = talents,
            AbilityGroups = abilityGroups,
            Abilities = abilities,
            BaseStats = baseStats,
            Experiences = exps,
            Marks = marks,
            StandardExpressions = exprs,
            ScheduleSlots = schedules,
        };
    }

    public static IReadOnlyList<CategoryMeta> CharacterCategories => GetCache().CharacterCategories;
    public static IReadOnlyList<CategoryMeta> TalentCategories => GetCache().TalentCategories;
    public static IReadOnlyList<TalentMeta> Talents => GetCache().Talents;
    public static IReadOnlyList<CategoryMeta> AbilityGroups => GetCache().AbilityGroups;
    public static IReadOnlyList<AbilityMeta> Abilities => GetCache().Abilities;
    public static IReadOnlyList<NamedStatMeta> BaseStats => GetCache().BaseStats;
    public static IReadOnlyList<NamedStatMeta> Experiences => GetCache().Experiences;
    public static IReadOnlyList<NamedStatMeta> Marks => GetCache().Marks;
    public static IReadOnlyList<string> StandardExpressions => GetCache().StandardExpressions;
    public static IReadOnlyList<(string Key, string Label, string DefaultPlace)> ScheduleSlots => GetCache().ScheduleSlots;

    public static CategoryMeta GetCharacterCategory(string? key)
    {
        var cats = CharacterCategories;
        if (!string.IsNullOrWhiteSpace(key))
        {
            for (int i = 0; i < cats.Count; i++)
            {
                if (string.Equals(cats[i].Key, key.Trim(), StringComparison.OrdinalIgnoreCase))
                    return cats[i];
            }
        }
        return cats[0];
    }

    public static GradeBadge EvaluateAbilityGrade(int level) => Math.Clamp(level, 0, 9) switch
    {
        0 => new("F", "#6C829D"),
        1 => new("E", "#6AE0FF"),
        2 => new("D", "#6CF2C2"),
        3 => new("C", "#D0FA24"),
        4 => new("B", "#F2CE74"),
        5 => new("A", "#FF9A5A"),
        6 => new("S", "#FF6B9E"),
        7 => new("SS", "#C084FC"),
        8 => new("SSS", "#FFD700"),
        _ => new("Ex", "#FF4D6D"),
    };

    public static GradeBadge EvaluateFavorGrade(int favor)
    {
        if (favor >= 100000) return new("Ex", "#FF4D6D");
        if (favor >= 50000) return new("SSS", "#FFD700");
        if (favor >= 10000) return new("SS", "#C084FC");
        if (favor >= 5000) return new("S", "#FF6B9E");
        if (favor >= 3000) return new("A", "#FF9A5A");
        if (favor >= 1500) return new("B", "#F2CE74");
        if (favor >= 1000) return new("C", "#D0FA24");
        if (favor >= 500) return new("D", "#6CF2C2");
        if (favor >= 100) return new("E", "#6AE0FF");
        return new("F", "#6C829D");
    }

    public static TalentMeta? FindTalent(string key)
    {
        var talents = Talents;
        for (int i = 0; i < talents.Count; i++)
        {
            if (string.Equals(talents[i].Key, key, StringComparison.Ordinal))
                return talents[i];
        }
        return null;
    }

    public static AbilityMeta? FindAbility(string key)
    {
        var abilities = Abilities;
        for (int i = 0; i < abilities.Count; i++)
        {
            if (string.Equals(abilities[i].Key, key, StringComparison.Ordinal))
                return abilities[i];
        }
        return null;
    }

    public static string FormatTalentValueLabel(TalentMeta meta, int gradedValue)
    {
        string key = gradedValue.ToString();
        if (meta.ValueLabels is not null && meta.ValueLabels.TryGetValue(key, out string? label))
            return label;
        return gradedValue > 0 ? $"+{gradedValue}" : key;
    }

    public static string FormatTalentEnumLabel(TalentMeta meta, string enumValue)
    {
        if (meta.ValueLabels is not null && meta.ValueLabels.TryGetValue(enumValue, out string? label))
            return label;
        return enumValue;
    }

    public static EraTalentDefinition ToEraTalentDefinition(TalentMeta m) => new(
        m.Key,
        m.Kind,
        m.Kind == EraTalentKind.Graded ? m.Min : null,
        m.Kind == EraTalentKind.Graded ? m.Max : null,
        m.Kind switch
        {
            EraTalentKind.Graded => m.DefaultInt,
            EraTalentKind.Enum => m.DefaultEnum,
            _ => false,
        },
        m.EnumValues,
        m.Name,
        m.CategoryKey,
        m.ValueLabels,
        false);

    /// <summary>
    /// 构建预注册全部 <c>data/schema/*.erc</c> 与启用 Mod <c>talent</c> Schema 的 <see cref="HostTypeCatalog"/>，
    /// 使 <c>EraCompiler</c> 对角色 <c>.erc</c> 执行完整的 <c>ERA207</c> / <c>ERA222</c> 编译期校验。
    /// </summary>
    public static HostTypeCatalog CreateConfiguredHostCatalog(IEnumerable<EraTalentDefinition>? extraTalents = null)
    {
        var catalog = HostTypeCatalog.CreateDefault();
        var talents = Talents;
        for (int i = 0; i < talents.Count; i++)
            catalog.RegisterTalent(ToEraTalentDefinition(talents[i]));

        if (extraTalents is not null)
        {
            foreach (var extra in extraTalents)
                catalog.RegisterTalent(extra);
        }

        return catalog;
    }

    /// <summary>
    /// 生成标准归类 <c>chara_talents.erc</c> 声明文件文本（仅使用上游 <c>EraCompiler</c> 内置 <c>EraTalentConfig</c> 标准动词），
    /// 供外部项目通过 <c>EraWorkspace</c> 独立编译共享同一套特质定义。
    /// </summary>
    public static string EmitStandardTalentSchemaErc()
    {
        var sb = new StringBuilder();
        sb.AppendLine("// EgoPro 标准归类角色特质定义表 (chara_talents.erc)");
        sb.AppendLine("// 由人物角色编辑器自动同步自 data/schema/characters/ + data/schema/cast_traits/ 及已启用 Mod");

        var cats = TalentCategories;
        var talents = Talents;
        var emitted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cat in cats)
        {
            var group = talents.Where(x => x.CategoryKey == cat.Key).ToList();
            if (group.Count == 0) continue;

            sb.AppendLine();
            sb.Append("// ==================== [").Append(cat.Key).Append("] ").Append(cat.Label).AppendLine(" ====================");
            foreach (var t in group)
            {
                if (!emitted.Add(t.Key)) continue;
                EmitSingleTalentBlock(sb, t);
            }
        }

        foreach (var t in talents)
        {
            if (emitted.Add(t.Key))
                EmitSingleTalentBlock(sb, t);
        }

        return sb.ToString();
    }

    private static void EmitSingleTalentBlock(StringBuilder sb, TalentMeta t)
    {
        sb.Append("talent(").Append(Quote(t.Key)).AppendLine(")");
        sb.Append("    set_name(").Append(Quote(t.Name)).AppendLine(")");
        sb.Append("    set_category(").Append(Quote(t.CategoryKey)).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(t.Description))
            sb.Append("    set_desc(").Append(Quote(t.Description)).AppendLine(")");
        string kindStr = t.Kind switch
        {
            EraTalentKind.Graded => "graded",
            EraTalentKind.Enum => "enum",
            _ => "bool",
        };
        sb.Append("    set_kind(").Append(Quote(kindStr)).AppendLine(")");
        if (t.Kind == EraTalentKind.Graded)
        {
            sb.Append("    set_range(").Append(t.Min).Append(", ").Append(t.Max).AppendLine(")");
            sb.Append("    set_default(").Append(t.DefaultInt).AppendLine(")");
        }
        else if (t.Kind == EraTalentKind.Enum && t.EnumValues is { Count: > 0 })
        {
            sb.Append("    set_values([").Append(string.Join(", ", t.EnumValues.Select(Quote))).AppendLine("])");
            sb.Append("    set_default(").Append(Quote(t.DefaultEnum)).AppendLine(")");
        }
        else
        {
            sb.AppendLine("    set_default(false)");
        }

        if (t.ValueLabels is { Count: > 0 })
        {
            var pairs = t.ValueLabels.Select(kv => $"{Quote(kv.Key)}: {Quote(kv.Value)}");
            sb.Append("    set_labels({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
        }
        sb.AppendLine();
    }

    private static string Quote(string s) =>
        "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
