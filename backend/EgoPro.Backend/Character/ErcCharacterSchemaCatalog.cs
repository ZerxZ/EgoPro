using System.Text;
using EraScript.Semantics;

namespace EgoPro.Backend;

/// <summary>
/// EgoPro <c>.erc</c> 角色编辑器标准归类元数据目录（纯 C# 无头模型，零 Godot 耦合）：
/// <list type="bullet">
///   <item>角色大类归档（卡片精灵 / 决斗者 / 同行搭档 / 宿敌首领 / 日常居民）；</item>
///   <item>5 大特质（<c>talent</c>）分类目录（身体形态 / 精神性格 / 羁绊关系 / 专长技艺 / 世界观特殊），直接映射 <see cref="EraTalentDefinition"/> 供 <c>EraCompiler</c> 静态类型校验；</item>
///   <item>3 大能力（<c>abl</c>）分类与 0–9 级 <c>F ~ Ex</c> 等级色阶评估器；</item>
///   <item>标准经验（<c>exp</c>）、刻印（<c>mark</c>）、表情差分白名单（<c>expressions</c>）与四时段日程槽位（<c>schedule</c>）。</item>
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

    // =========================================================================
    // 1. 角色归类大类（决定列表分组与 characters/<category>/<key>.erc 目录归档）
    // =========================================================================

    public static IReadOnlyList<CategoryMeta> CharacterCategories { get; } =
    [
        new("card_spirit", "卡片精灵", "精灵", "由怪兽卡投影或实体化的伙伴与精灵化身", "#6AE0FF"),
        new("duelist", "决斗者", "牌手", "活跃于学园、街区或赛场的决斗者角色", "#D0FA24"),
        new("partner", "同行搭档", "搭档", "可编入 2v2 双打或日常结伴探索的核心同伴", "#6CF2C2"),
        new("rival", "宿敌与首领", "强敌", "篇章试炼首领、竞争对手或高难挑战者", "#F06256"),
        new("npc", "日常居民", "居民", "卡店店长、工坊技师与世界观日常交互角色", "#F2CE74"),
    ];

    public static CategoryMeta GetCharacterCategory(string? key)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            for (int i = 0; i < CharacterCategories.Count; i++)
            {
                if (string.Equals(CharacterCategories[i].Key, key.Trim(), StringComparison.OrdinalIgnoreCase))
                    return CharacterCategories[i];
            }
        }
        return CharacterCategories[0];
    }

    // =========================================================================
    // 2. 特质（Talent）5 大归类目录
    // =========================================================================

    public static IReadOnlyList<CategoryMeta> TalentCategories { get; } =
    [
        new("body", "身体与形态", "身体", "体型、恢复、感官特征与种族外貌构造", "#6AE0FF"),
        new("mind", "精神与性格", "精神", "决斗意志、待人态度、作息习惯与心理倾向", "#C084FC"),
        new("relation", "羁绊与关系", "关系", "亲密阶段、搭档默契倾向与同行定位", "#FF85B3"),
        new("skill", "专长与技艺", "专长", "决斗段位、魔导素养、机械工程与交涉博学", "#D0FA24"),
        new("special", "世界观特殊", "特殊", "精灵现界、形态解放、街区人气等特殊设定", "#F2CE74"),
    ];

    public static IReadOnlyList<TalentMeta> Talents { get; } =
    [
        // --- [body] 身体与形态 ---
        GradedTalent("body_size", "body", "体型规格", "角色整体身高与体格印象", -3, 5, 0, new Dictionary<string, string>
        {
            ["-3"] = "掌心微型", ["-2"] = "小巧袖珍", ["-1"] = "娇小纤细", ["0"] = "标准体格",
            ["1"] = "修长高挑", ["2"] = "高大健朗", ["3"] = "魁梧巨躯", ["4"] = "巨兽级", ["5"] = "超巨型",
        }, hideDefault: false),
        GradedTalent("recovery", "body", "体力恢复", "日常休息后的体力与精力回复效率", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "慢速恢复", ["0"] = "正常恢复", ["1"] = "快速恢复",
        }),
        GradedTalent("learning", "body", "领悟速度", "学习新战术与生活技能的成长快慢", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "大器晚成", ["0"] = "正常领悟", ["1"] = "举一反三",
        }),
        GradedTalent("appearance", "body", "外貌气场", "给人的第一眼外貌与风度印象", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "低调朴素", ["0"] = "端庄自然", ["1"] = "光彩夺目",
        }),
        GradedTalent("horns", "body", "角部特征", "龙族/魔族/幻想种等头部角饰特征", -1, 2, 0, new Dictionary<string, string>
        {
            ["-1"] = "折角痕迹", ["0"] = "无角", ["1"] = "轻巧单/软角", ["2"] = "威严双角",
        }),
        GradedTalent("animal_ears", "body", "耳部特征", "精灵尖耳或兽耳形态特征", 0, 2, 0, new Dictionary<string, string>
        {
            ["0"] = "常规人耳", ["1"] = "灵动兽耳", ["2"] = "修长精灵耳",
        }),
        GradedTalent("wings", "body", "羽翼特征", "背部羽翼、机械翼或魔力光翼", -1, 2, 0, new Dictionary<string, string>
        {
            ["-1"] = "受损单翼", ["0"] = "无翼", ["1"] = "单对双翼", ["2"] = "多对辉翼",
        }),
        GradedTalent("tail", "body", "尾部特征", "龙尾、兽尾或机械尾构造", 0, 2, 0, new Dictionary<string, string>
        {
            ["0"] = "无尾", ["1"] = "自然尾部", ["2"] = "灵巧长尾",
        }),
        GradedTalent("rideable", "body", "搭乘与同调", "机甲/坐骑/合体支援特性", 0, 2, 0, new Dictionary<string, string>
        {
            ["0"] = "不可搭乘", ["1"] = "可同乘同行", ["2"] = "可装甲合体",
        }),
        BoolTalent("charm", "body", "天生魅力", "举手投足自然吸引周围目光的亲和力"),
        BoolTalent("nimble_hands", "body", "灵巧双手", "擅长精细洗切牌、手工制作与器物操作"),
        BoolTalent("sun_blessed", "body", "日光亲和", "白昼户外活动时精神饱满"),
        BoolTalent("moon_blessed", "body", "月光亲和", "夜晚与静谧环境下状态更佳"),

        // --- [mind] 精神与性格 ---
        GradedTalent("duel_will", "mind", "决斗意志", "面对强敌与逆境牌局时的求胜心态", -1, 2, 0, new Dictionary<string, string>
        {
            ["-1"] = "佛系避战", ["0"] = "平常心态", ["1"] = "好胜专注", ["2"] = "决斗狂热",
        }),
        GradedTalent("attitude", "mind", "待人态度", "与玩家日常交谈时的语气与直率程度", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "口是心非(傲娇)", ["0"] = "温和自然", ["1"] = "坦率直球",
        }),
        GradedTalent("courage", "mind", "胆色气魄", "遭遇突发事件或高危赌注时的胆量", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "谨慎怕生", ["0"] = "沉稳常人", ["1"] = "果敢无畏",
        }),
        GradedTalent("social_style", "mind", "社交倾向", "人际交往中的主动程度", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "内敛慢热", ["0"] = "随和适中", ["1"] = "外向热络",
        }),
        GradedTalent("pride", "mind", "自尊心", "自我要求与矜持程度", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "谦逊温和", ["0"] = "不卑不亢", ["1"] = "高傲自信",
        }),
        GradedTalent("shame", "mind", "羞耻感", "被夸奖或亲近互动时的脸皮薄厚", -1, 1, 0, new Dictionary<string, string>
        {
            ["-1"] = "极易害羞", ["0"] = "自然大方", ["1"] = "泰然自若",
        }),
        EnumTalent("routine", "mind", "作息习惯", "日常最活跃的时间规律", "day",
            ["day", "night_owl", "indoors", "sleepless"],
            new Dictionary<string, string>
            {
                ["day"] = "白昼规律",
                ["night_owl"] = "夜间活跃",
                ["indoors"] = "室内宅居",
                ["sleepless"] = "无需睡眠",
            }),
        GradedTalent("cleanliness", "mind", "整洁偏好", "对环境整洁度的敏感程度", -1, 2, 0, new Dictionary<string, string>
        {
            ["-1"] = "随性不羁", ["0"] = "常规整洁", ["1"] = "喜爱干净", ["2"] = "完美洁癖",
        }),
        BoolTalent("loyal", "mind", "笃定忠诚", "一旦认可同伴便绝不轻言背弃"),
        BoolTalent("curious", "mind", "旺盛好奇", "对未知卡包、遗迹与新鲜事物充满探索欲"),
        BoolTalent("calm_mind", "mind", "明镜止水", "面对连锁压制与突发状况依然保持冷静推演"),

        // --- [relation] 羁绊与关系 ---
        GradedTalent("bond_stage", "relation", "羁绊阶段", "当前与玩家建立的初始关系深度", 0, 3, 0, new Dictionary<string, string>
        {
            ["0"] = "初识相逢", ["1"] = "信赖好感", ["2"] = "深厚恋慕", ["3"] = "宿命缔约",
        }),
        EnumTalent("coop_style", "relation", "双打协同风格", "在 2v2 Tag Force 双打与同行任务中的战术倾向", "balanced",
            ["balanced", "vanguard", "support", "solo"],
            new Dictionary<string, string>
            {
                ["balanced"] = "攻守均衡",
                ["vanguard"] = "强攻开路",
                ["support"] = "留场护航",
                ["solo"] = "独立节奏",
            }),
        BoolTalent("tag_partner", "relation", "契约搭档", "可随时受邀作为双打固定搭档出战"),
        BoolTalent("devoted", "relation", "一心同体", "在关键决斗时刻会触发专属声援与护主口上"),
        BoolTalent("mentor", "relation", "战术导师", "擅长复盘牌局并指导构筑思路"),

        // --- [skill] 专长与技艺 ---
        GradedTalent("duel_rank", "skill", "决斗者段位", "综合实牌经验与赛场实力定位", -1, 6, 1, new Dictionary<string, string>
        {
            ["-1"] = "规则初学", ["0"] = "娱乐牌手", ["1"] = "新锐决斗者", ["2"] = "熟练决斗者",
            ["3"] = "精英决斗者", ["4"] = "专家决斗者", ["5"] = "大师决斗者", ["6"] = "传奇决斗者",
        }, hideDefault: false),
        GradedTalent("rhetoric_talent", "skill", "交涉话术", "言语沟通、商业议价与气氛调动水准", -1, 4, 0, new Dictionary<string, string>
        {
            ["-1"] = "笨嘴拙舌", ["0"] = "日常交流", ["1"] = "能言善道", ["2"] = "交涉行家", ["3"] = "雄辩名家", ["4"] = "言灵大师",
        }),
        GradedTalent("lore_talent", "skill", "博学知识", "对卡池历史、古籍与世界传说的掌握深度", -1, 4, 0, new Dictionary<string, string>
        {
            ["-1"] = "迷糊健忘", ["0"] = "基础常识", ["1"] = "博闻好学", ["2"] = "考据学者", ["3"] = "博学顾问", ["4"] = "活体图鉴",
        }),
        GradedTalent("magic_talent", "skill", "魔导素养", "操控星辉与魔法阵式的天赋层级", 0, 4, 0, new Dictionary<string, string>
        {
            ["0"] = "无魔力感应", ["1"] = "魔导见习", ["2"] = "正式术师", ["3"] = "高阶魔导师", ["4"] = "星辉大魔导",
        }),
        GradedTalent("mech_talent", "skill", "机械工程", "维护决斗盘、构装体与精密机械的技艺", 0, 4, 0, new Dictionary<string, string>
        {
            ["0"] = "无机械经验", ["1"] = "见习技工", ["2"] = "熟练技师", ["3"] = "首席工程师", ["4"] = "机巧巨匠",
        }),
        GradedTalent("stage_talent", "skill", "舞台表现", "歌唱、演艺与娱乐决斗演出功底", 0, 4, 0, new Dictionary<string, string>
        {
            ["0"] = "无演出经验", ["1"] = "业余爱好", ["2"] = "舞台新星", ["3"] = "人气主角", ["4"] = "传奇巨星",
        }),
        GradedTalent("luck_talent", "skill", "抽卡运势", "绝境神抽与随机事件判定的直觉气运", -1, 3, 0, new Dictionary<string, string>
        {
            ["-1"] = "卡手体质", ["0"] = "平顺运势", ["1"] = "吉星轻照", ["2"] = "逆转神抽", ["3"] = "天命眷顾",
        }),

        // --- [special] 世界观特殊 ---
        BoolTalent("card_spirit", "special", "卡片精灵真身", "本源寄宿于卡牌之中，可在决斗召唤时同步现身"),
        BoolTalent("transformable", "special", "形态解放", "拥有升阶、融合或超量进化后的第二姿态"),
        BoolTalent("popular", "special", "街区焦点", "在卡店与广场拥有极高知名度与声望"),
        BoolTalent("ancient_memory", "special", "远古记忆", "保留着旧世代遗迹或星辰传承的记忆碎片"),
        GradedTalent("resummon_able", "special", "现界维持力", "脱离决斗盘全息投影后在现实停留的能力", 0, 2, 0, new Dictionary<string, string>
        {
            ["0"] = "仅限决斗投影", ["1"] = "短时自主现界", ["2"] = "全天候自由现界",
        }),
    ];

    // =========================================================================
    // 3. 能力（Abl 0–9 级）3 大归类目录与 F~Ex 等级评估器
    // =========================================================================

    public static IReadOnlyList<CategoryMeta> AbilityGroups { get; } =
    [
        new("duel_abl", "决斗与战术能力", "决斗", "牌局算力、构筑打磨与逆风翻盘水平（0–9 级）", "#6AE0FF"),
        new("life_abl", "日常与生活技艺", "技艺", "沟通、料理、家务、音乐与运动等日常能力（0–9 级）", "#D0FA24"),
        new("bond_abl", "羁绊与默契维度", "默契", "同行亲密度、双打信任与声援配合度（0–9 级）", "#FF85B3"),
    ];

    public static IReadOnlyList<AbilityMeta> Abilities { get; } =
    [
        // 决斗与战术
        new("duel_skill", "duel_abl", "决斗技术", "场面资源交换与斩杀线计算能力"),
        new("deck_craft", "duel_abl", "卡组构筑", "主副卡组配比与环境针对调校能力"),
        new("chain_sense", "duel_abl", "时点直觉", "读牌、预判盖卡与连锁响应嗅觉"),
        new("comeback", "duel_abl", "逆境抗压", "低 LP 劣势局下的心理稳定与翻盘韧性"),

        // 日常与生活技艺
        new("communication", "life_abl", "话术交流", "日常倾听、表达与化解矛盾的技巧"),
        new("erudition", "life_abl", "文化教养", "学识涵养、礼仪与阅读理解深度"),
        new("cooking", "life_abl", "料理烘焙", "制作便当、茶点与营养餐食的手艺"),
        new("cleaning", "life_abl", "清扫整理", "收纳卡牌、打理房间与工坊的效率"),
        new("music", "life_abl", "音乐韵律", "器乐演奏、歌唱与节奏感"),
        new("photography", "life_abl", "摄影构图", "记录风景、决斗瞬间与视觉审美"),
        new("athletics", "life_abl", "身体运动", "耐力、敏捷与户外行动体能"),

        // 羁绊与默契
        new("intimacy", "bond_abl", "亲密默契", "心意相通程度与日常相处的自然感"),
        new("trust", "bond_abl", "信赖配合", "将后背与关键回合托付给彼此的信任度"),
        new("enthusiasm", "bond_abl", "同行热忱", "主动参与特训、探索与共同行动的积极性"),
        new("support_spirit", "bond_abl", "支援精神", "在场下鼓舞与双打掩护同伴的奉献意识"),
    ];

    // =========================================================================
    // 4. 标准基础池、经验、刻印、表情白名单与四时段日程
    // =========================================================================

    public static IReadOnlyList<NamedStatMeta> BaseStats { get; } =
    [
        new("stamina", "体力上限", "日常行动与长盘决斗消耗的基础体力池", 1200, 99999),
        new("energy", "精力上限", "专注构筑、魔导共鸣与连续对话消耗的精气池", 1000, 99999),
        new("sanity", "理智上限", "面对高压试炼与精神冲击时的稳定度", 100, 9999),
    ];

    public static IReadOnlyList<NamedStatMeta> Experiences { get; } =
    [
        new("duel_exp", "决斗历练", "累计参与正式或练习决斗的场次经验", 0, 999999),
        new("talk_exp", "交谈共鸣", "累计触发日常对话与决斗口上的次数", 0, 999999),
        new("outing_exp", "同行探索", "结伴前往街区、卡店或秘境探索的经历", 0, 999999),
        new("craft_exp", "构筑研讨", "共同调校牌组与复盘战术的累计经验", 0, 999999),
    ];

    public static IReadOnlyList<NamedStatMeta> Marks { get; } =
    [
        new("bond_mark", "羁绊刻印", "见证重要约定或篇章节点后留下的羁绊印记（0–3 阶）", 0, 3),
        new("resonance_mark", "星辉共鸣", "决斗中心灵同调达到顶峰的共鸣阶位（0–3 阶）", 0, 3),
        new("rivalry_mark", "宿敌执念", "强敌交锋后彼此认可的竞争印记（0–3 阶）", 0, 3),
        new("trial_mark", "试炼徽记", "突破高难单人挑战关卡的荣誉阶位（0–3 阶）", 0, 3),
    ];

    public static IReadOnlyList<string> StandardExpressions { get; } =
    [
        "normal", "smile", "happy", "surprised", "shy", "angry", "serious", "sad", "thinking", "proud",
    ];

    public static IReadOnlyList<(string Key, string Label, string DefaultPlace)> ScheduleSlots { get; } =
    [
        ("morning", "清晨 (Morning)", "duel_plaza"),
        ("afternoon", "午后 (Afternoon)", "card_shop"),
        ("evening", "傍晚 (Evening)", "starlight_cafe"),
        ("night", "夜间 (Night)", "player_room"),
    ];

    // =========================================================================
    // 5. 等级评估（0–9 能力 & 好感度 F → Ex）与 HostTypeCatalog 构建
    // =========================================================================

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
        for (int i = 0; i < Talents.Count; i++)
        {
            if (string.Equals(Talents[i].Key, key, StringComparison.Ordinal))
                return Talents[i];
        }
        return null;
    }

    public static AbilityMeta? FindAbility(string key)
    {
        for (int i = 0; i < Abilities.Count; i++)
        {
            if (string.Equals(Abilities[i].Key, key, StringComparison.Ordinal))
                return Abilities[i];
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
    /// 构建预注册全部 5 大分类标准 <c>talent</c> Schema 的 <see cref="HostTypeCatalog"/>，
    /// 使 <c>EraCompiler</c> 对角色 <c>.erc</c> 执行完整的 <c>ERA207</c> / <c>ERA222</c> 编译期校验。
    /// </summary>
    public static HostTypeCatalog CreateConfiguredHostCatalog(IEnumerable<EraTalentDefinition>? extraTalents = null)
    {
        var catalog = HostTypeCatalog.CreateDefault();
        for (int i = 0; i < Talents.Count; i++)
            catalog.RegisterTalent(ToEraTalentDefinition(Talents[i]));

        if (extraTalents is not null)
        {
            foreach (var extra in extraTalents)
                catalog.RegisterTalent(extra);
        }

        return catalog;
    }

    /// <summary>
    /// 生成标准归类 <c>chara_talents.erc</c> 声明文件文本，便于外部项目通过 <c>EraWorkspace</c> 独立编译共享同一套特质定义。
    /// </summary>
    public static string EmitStandardTalentSchemaErc()
    {
        var sb = new StringBuilder();
        sb.AppendLine("// EgoPro 标准归类角色特质定义表 (chara_talents.erc)");
        sb.AppendLine("// 由人物角色编辑器自动维护，供外部 EraWorkspace / EraScript.Studio 共享编译期校验");

        foreach (var cat in TalentCategories)
        {
            sb.AppendLine();
            sb.Append("// ==================== [").Append(cat.Key).Append("] ").Append(cat.Label).AppendLine(" ====================");
            foreach (var t in Talents.Where(x => x.CategoryKey == cat.Key))
            {
                sb.Append("talent ").Append(t.Key).AppendLine(" {");
                sb.Append("    name: ").Append(Quote(t.Name)).AppendLine(",");
                sb.Append("    category: ").Append(Quote(t.CategoryKey)).AppendLine(",");
                string kindStr = t.Kind switch
                {
                    EraTalentKind.Graded => "graded",
                    EraTalentKind.Enum => "enum",
                    _ => "bool",
                };
                sb.Append("    kind: ").Append(Quote(kindStr)).AppendLine(",");
                if (t.Kind == EraTalentKind.Graded)
                {
                    sb.Append("    min: ").Append(t.Min).AppendLine(",");
                    sb.Append("    max: ").Append(t.Max).AppendLine(",");
                    sb.Append("    default: ").Append(t.DefaultInt).AppendLine(",");
                }
                else if (t.Kind == EraTalentKind.Enum && t.EnumValues is { Count: > 0 })
                {
                    sb.Append("    values: [").Append(string.Join(", ", t.EnumValues.Select(Quote))).AppendLine("],");
                    sb.Append("    default: ").Append(Quote(t.DefaultEnum)).AppendLine(",");
                }
                else
                {
                    sb.AppendLine("    default: false,");
                }

                if (t.ValueLabels is { Count: > 0 })
                {
                    var pairs = t.ValueLabels.Select(kv => $"{Quote(kv.Key)}: {Quote(kv.Value)}");
                    sb.Append("    labels: { ").Append(string.Join(", ", pairs)).AppendLine(" },");
                }
                sb.AppendLine("}");
            }
        }

        return sb.ToString();
    }

    private static TalentMeta BoolTalent(string key, string category, string name, string desc) =>
        new(key, category, name, desc, EraTalentKind.Bool);

    private static TalentMeta GradedTalent(
        string key,
        string category,
        string name,
        string desc,
        int min,
        int max,
        int defaultVal,
        IReadOnlyDictionary<string, string> labels,
        bool hideDefault = true) =>
        new(key, category, name, desc, EraTalentKind.Graded, min, max, defaultVal, "", null, labels, hideDefault);

    private static TalentMeta EnumTalent(
        string key,
        string category,
        string name,
        string desc,
        string defaultEnum,
        IReadOnlyList<string> values,
        IReadOnlyDictionary<string, string> labels) =>
        new(key, category, name, desc, EraTalentKind.Enum, 0, 0, 0, defaultEnum, values, labels, HideWhenDefault: false);

    private static string Quote(string s) =>
        "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
