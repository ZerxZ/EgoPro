namespace EgoPro.Backend;

public sealed record ErcDiagnosticItem(
    string Code,
    string Severity, // "Error" | "Warning" | "Info"
    int Line,
    int Column,
    string Message)
{
    public bool IsError => string.Equals(Severity, "Error", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 单个 <c>.erc</c> 角色档案的内存可编辑模型（按 6 大归类组织，支持无损往返 <c>.erc</c> 源码）。
/// </summary>
public sealed class ErcCharacterRecord
{
    // Source metadata
    public string SourceFilePath { get; set; } = "";
    public bool IsReadOnlyModSource { get; set; }
    public bool IsSharedMultiBlockFile { get; set; }

    // 1. 基础档案与归类 (Identity & Category)
    public string Key { get; set; } = "starlight_novice";
    public int Id { get; set; } = 1001;
    public string Category { get; set; } = "card_spirit";
    public string Name { get; set; } = "新角色";
    public string CallName { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string Title { get; set; } = "";
    public EraGender Gender { get; set; } = EraGender.Genderless;
    public double HeightCm { get; set; }
    public string Origin { get; set; } = "";
    public string ColorHex { get; set; } = "#6AE0FF";
    public string Bio { get; set; } = "";

    // 2. 卡牌与决斗联动 (OCG Card & Duel Binding)
    public List<int> CardCodes { get; set; } = [];
    public bool SyncMonsterGender { get; set; } = true;
    public string PrimaryDeck { get; set; } = "";
    public List<string> ExtraDecks { get; set; } = [];
    public string WindBotDialog { get; set; } = "";

    // 3. 基础数值池、初始好感与分类特质 (Base Pool & Categorized Talents)
    public Dictionary<string, int> BaseStats { get; set; } = new(StringComparer.Ordinal)
    {
        ["stamina"] = 1200,
        ["energy"] = 1000,
        ["sanity"] = 100,
    };
    public int InitialFavor { get; set; }
    public HashSet<string> BoolTalents { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> GradedTalents { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> EnumTalents { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> CustomTalentRaw { get; set; } = new(StringComparer.Ordinal);

    // 4. 能力等级 (Abilities 0–9 -> F~Ex)
    public Dictionary<string, int> Abilities { get; set; } = new(StringComparer.Ordinal);

    // 5. 经验、刻印、角色相性与标记 (Experience, Marks, Relations, Tags & CFlags)
    public Dictionary<string, long> Experiences { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Marks { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Relations { get; set; } = new(StringComparer.Ordinal);
    public List<string> Tags { get; set; } = [];
    public Dictionary<string, string> CFlags { get; set; } = new(StringComparer.Ordinal);

    // 6. 立绘差分与四时段日程 (Visuals & Schedule)
    public string PortraitPack { get; set; } = "";
    public string AvatarPath { get; set; } = "";
    public string PortraitPath { get; set; } = "";
    public Dictionary<string, string> ExpressionPortraits { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Expressions { get; set; } = ["normal", "smile", "surprised", "serious"];
    public List<string> Outfits { get; set; } = [];
    public Dictionary<string, string> Schedule { get; set; } = new(StringComparer.Ordinal);

    // 无损保留项（顶层 include 与手写高级字段/方法钩子）
    public List<string> Includes { get; set; } = [];
    public Dictionary<string, string> PreservedRawFields { get; set; } = new(StringComparer.Ordinal);

    public string EffectiveCallName =>
        !string.IsNullOrWhiteSpace(CallName) ? CallName : Name;

    public int PrimaryCardCode =>
        CardCodes.Count > 0 ? CardCodes[0] : 0;

    /// <summary>
    /// 按表情名解析最匹配的立绘路径（精确表情图 → <c>normal</c> 表情图 → 全身默认立绘 → 头像）。
    /// </summary>
    public string ResolvePortraitPathForExpression(string? expression)
    {
        if (!string.IsNullOrWhiteSpace(expression) &&
            ExpressionPortraits.TryGetValue(expression.Trim(), out string? exact) &&
            !string.IsNullOrWhiteSpace(exact))
            return exact;

        if (ExpressionPortraits.TryGetValue("normal", out string? norm) && !string.IsNullOrWhiteSpace(norm))
            return norm;

        if (!string.IsNullOrWhiteSpace(PortraitPath))
            return PortraitPath;

        return AvatarPath ?? "";
    }

    public ErcCharacterRecord Clone()
    {
        return new ErcCharacterRecord
        {
            SourceFilePath = SourceFilePath,
            IsReadOnlyModSource = IsReadOnlyModSource,
            IsSharedMultiBlockFile = IsSharedMultiBlockFile,
            Key = Key,
            Id = Id,
            Category = Category,
            Name = Name,
            CallName = CallName,
            Nickname = Nickname,
            Title = Title,
            Gender = Gender,
            HeightCm = HeightCm,
            Origin = Origin,
            ColorHex = ColorHex,
            Bio = Bio,
            CardCodes = [.. CardCodes],
            SyncMonsterGender = SyncMonsterGender,
            PrimaryDeck = PrimaryDeck,
            ExtraDecks = [.. ExtraDecks],
            WindBotDialog = WindBotDialog,
            BaseStats = new Dictionary<string, int>(BaseStats, StringComparer.Ordinal),
            InitialFavor = InitialFavor,
            BoolTalents = new HashSet<string>(BoolTalents, StringComparer.Ordinal),
            GradedTalents = new Dictionary<string, int>(GradedTalents, StringComparer.Ordinal),
            EnumTalents = new Dictionary<string, string>(EnumTalents, StringComparer.Ordinal),
            CustomTalentRaw = new Dictionary<string, string>(CustomTalentRaw, StringComparer.Ordinal),
            Abilities = new Dictionary<string, int>(Abilities, StringComparer.Ordinal),
            Experiences = new Dictionary<string, long>(Experiences, StringComparer.Ordinal),
            Marks = new Dictionary<string, int>(Marks, StringComparer.Ordinal),
            Relations = new Dictionary<string, int>(Relations, StringComparer.Ordinal),
            Tags = [.. Tags],
            CFlags = new Dictionary<string, string>(CFlags, StringComparer.Ordinal),
            PortraitPack = PortraitPack,
            AvatarPath = AvatarPath,
            PortraitPath = PortraitPath,
            ExpressionPortraits = new Dictionary<string, string>(ExpressionPortraits, StringComparer.OrdinalIgnoreCase),
            Expressions = [.. Expressions],
            Outfits = [.. Outfits],
            Schedule = new Dictionary<string, string>(Schedule, StringComparer.Ordinal),
            Includes = [.. Includes],
            PreservedRawFields = new Dictionary<string, string>(PreservedRawFields, StringComparer.Ordinal),
        };
    }
}
