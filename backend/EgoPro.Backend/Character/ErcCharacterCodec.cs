using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EraScript;
using EraScript.Ast;
using EraScript.Parsing;
using EraScript.Semantics;

namespace EgoPro.Backend;

/// <summary>
/// <c>.erc</c> 角色声明块（<c>chara &lt;key&gt; { ... }</c>）与 <see cref="ErcCharacterRecord"/> 之间的双向编解码与静态校验器。
/// 100% 复用上游 <see cref="EraCompiler"/> / <see cref="EraParser"/> AST，严守玩家身份分离与四性别规范。
/// </summary>
public static partial class ErcCharacterCodec
{
    private static readonly Regex s_validIdentRegex = BuildValidIdentRegex();

    private static readonly HashSet<string> s_knownHandledFields = new(StringComparer.Ordinal)
    {
        "id", "category", "name", "call_name", "nickname", "title", "gender",
        "height_cm", "height", "origin", "work", "color", "bio", "desc",
        "card", "cards", "sync_monster_gender", "deck", "decks", "windbot_dialog",
        "base", "favor", "talents", "add_talents", "traits", "add_traits",
        "abl", "abilities", "exp", "experiences", "mark", "marks",
        "relations", "tags", "cflag",
        "portrait_pack", "avatar", "portrait", "expr_portraits", "expressions", "outfits", "schedule",
    };

    public static bool IsValidCharacterKey(string? key, out string error)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            error = "角色标识 Key 不能为空（示例：starlight_aria）。";
            return false;
        }

        string k = key.Trim();
        if (string.Equals(k, "player", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(k, "self", StringComparison.OrdinalIgnoreCase))
        {
            error = "角色标识不能使用保留字 'player' 或 'self'（玩家永远是独立身份「玩家」，不可绑定为固定 NPC）。";
            return false;
        }

        if (!s_validIdentRegex.IsMatch(k))
        {
            error = $"角色标识 '{k}' 非法：请使用半角英文字母或下划线开头的 snake_case 标识符（仅含 a-z、A-Z、0-9、_）。";
            return false;
        }

        error = "";
        return true;
    }

    /// <summary>
    /// 从任意 <c>.erc</c> 源码中提取自定义 <c>talent</c> 定义，供编辑器动态合并白名单。
    /// </summary>
    public static IReadOnlyList<EraTalentDefinition> ParseCustomTalentsFromSource(string source, string filePath)
    {
        var list = new List<EraTalentDefinition>();
        (EraScriptFile? ast, _) = EraParser.Parse(source, EnsureErcPath(filePath));
        if (ast is null)
            return list;

        foreach (var decl in ast.Declarations)
        {
            if (decl is ConfigDecl cfg && string.Equals(cfg.Kind, "talent", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(cfg.Key))
            {
                list.Add(HostTypeCatalog.ParseTalentDefinitionFromConfig(cfg));
            }
        }

        return list;
    }

    /// <summary>
    /// 解析单个 <c>.erc</c> 文件内的全部 <c>chara</c> 实体块（自动合并同文件顶层 <c>defaults</c> 并从父目录推导缺省分类）。
    /// </summary>
    public static (IReadOnlyList<ErcCharacterRecord> Characters, IReadOnlyList<ErcDiagnosticItem> Diagnostics) ParseCharactersFromSource(
        string source,
        string filePath,
        IEnumerable<EraTalentDefinition>? extraTalents = null,
        bool isReadOnlyModSource = false)
    {
        string normalizedPath = EnsureErcPath(filePath);
        var catalog = ErcCharacterSchemaCatalog.CreateConfiguredHostCatalog(extraTalents);
        var compiler = new EraCompiler(catalog);
        var compiled = compiler.Compile(source, normalizedPath, useCache: false);

        var diags = compiled.Diagnostics
            .Select(static d => new ErcDiagnosticItem(d.Code, d.Severity.ToString(), d.Span.Line, d.Span.Column, d.Message))
            .ToList();

        EraScriptFile? ast = compiled.Ast;
        if (ast is null)
            (ast, _) = EraParser.Parse(source, normalizedPath, catalog);

        if (ast is null)
            return ([], diags);

        var includes = new List<string>();
        var defaultEntries = new List<ConfigEntry>();
        var configBlocks = new List<ConfigDecl>();

        foreach (var decl in ast.Declarations)
        {
            switch (decl)
            {
                case IncludeDecl inc:
                    includes.Add(inc.Path);
                    break;
                case DefaultsDecl def when def.TargetKind is null || string.Equals(def.TargetKind, "chara", StringComparison.OrdinalIgnoreCase):
                    defaultEntries.AddRange(def.Entries);
                    break;
                case ConfigDecl cfg:
                    configBlocks.Add(cfg);
                    break;
            }
        }

        var charaBlocks = configBlocks
            .Where(static c => string.Equals(c.Kind, "chara", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(c.Key))
            .ToList();

        bool isSharedFile = configBlocks.Count > 1;
        string folderCategory = InferCategoryFromPath(filePath);
        var results = new List<ErcCharacterRecord>(charaBlocks.Count);

        foreach (var cfg in charaBlocks)
        {
            var merged = new List<ConfigEntry>(defaultEntries.Count + cfg.Entries.Count);
            merged.AddRange(defaultEntries);
            merged.AddRange(cfg.Entries);

            var rec = BuildRecordFromEntries(cfg.Key!, merged, filePath, folderCategory, includes, isReadOnlyModSource, isSharedFile);
            results.Add(rec);
        }

        return (results, diags);
    }

    /// <summary>
    /// 将 <see cref="ErcCharacterRecord"/> 序列化为结构清晰、带 6 大归类分节注释的标准 <c>.erc</c> 源码。
    /// </summary>
    public static string EmitSource(ErcCharacterRecord c)
    {
        var sb = new StringBuilder();
        var catMeta = ErcCharacterSchemaCatalog.GetCharacterCategory(c.Category);

        sb.Append("// EgoPro 角色档案 (.erc · Xmake 风格作用域 DSL) — 归类：").Append(catMeta.Label).Append(" (").Append(catMeta.Key).AppendLine(")");
        sb.AppendLine("// 遵循 EraScript 静态配置规范：半角标点、稳定英文 Key、统一四性别体系");
        sb.AppendLine();

        var cleanIncludes = c.Includes.Where(static s => !string.IsNullOrWhiteSpace(s)).Select(static s => Quote(s.Trim())).ToList();
        if (cleanIncludes.Count > 0)
        {
            sb.Append("includes(").Append(string.Join(", ", cleanIncludes)).AppendLine(")");
            sb.AppendLine();
        }

        string safeKey = string.IsNullOrWhiteSpace(c.Key) ? "new_chara" : c.Key.Trim();
        sb.Append("chara(").Append(Quote(safeKey)).AppendLine(")");

        // --- 1. 基础档案与归类 ---
        sb.AppendLine("    // [1. 基础档案与归类]");
        if (c.Id > 0)
            sb.Append("    set_id(").Append(c.Id.ToString(CultureInfo.InvariantCulture)).AppendLine(")");
        sb.Append("    set_category(").Append(Quote(catMeta.Key)).AppendLine(")");
        sb.Append("    set_name(").Append(Quote(string.IsNullOrWhiteSpace(c.Name) ? c.Key : c.Name.Trim())).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.CallName))
            sb.Append("    set_call_name(").Append(Quote(c.CallName.Trim())).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.Nickname))
            sb.Append("    set_nickname(").Append(Quote(c.Nickname.Trim())).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.Title))
            sb.Append("    set_title(").Append(Quote(c.Title.Trim())).AppendLine(")");
        sb.Append("    set_gender(").Append(Quote(c.Gender.ToKey())).AppendLine(")");
        if (c.HeightCm > 0)
            sb.Append("    set_height_cm(").Append(FormatDouble(c.HeightCm)).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.Origin))
            sb.Append("    set_origin(").Append(Quote(c.Origin.Trim())).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.ColorHex))
            sb.Append("    set_color(").Append(Quote(NormalizeHexColor(c.ColorHex))).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(c.Bio))
            sb.Append("    set_bio(").Append(Quote(c.Bio.Trim())).AppendLine(")");

        // --- 2. 卡牌与决斗联动 ---
        var validCards = c.CardCodes.Where(static x => x > 0).Distinct().ToList();
        bool hasDuelSection = validCards.Count > 0 || !string.IsNullOrWhiteSpace(c.PrimaryDeck) ||
                              c.ExtraDecks.Count > 0 || !string.IsNullOrWhiteSpace(c.WindBotDialog);
        if (hasDuelSection)
        {
            sb.AppendLine();
            sb.AppendLine("    // [2. 卡牌与决斗联动]");
            if (validCards.Count > 0)
            {
                sb.Append("    set_card([").Append(string.Join(", ", validCards.Select(static x => x.ToString(CultureInfo.InvariantCulture)))).AppendLine("])");
                sb.Append("    set_sync_monster_gender(").Append(c.SyncMonsterGender ? "true" : "false").AppendLine(")");
            }
            if (!string.IsNullOrWhiteSpace(c.PrimaryDeck))
                sb.Append("    set_deck(").Append(Quote(c.PrimaryDeck.Trim())).AppendLine(")");
            var extraDecks = c.ExtraDecks.Where(static d => !string.IsNullOrWhiteSpace(d)).Select(static d => d.Trim()).Distinct().ToList();
            if (extraDecks.Count > 0)
                sb.Append("    set_decks([").Append(string.Join(", ", extraDecks.Select(Quote))).AppendLine("])");
            if (!string.IsNullOrWhiteSpace(c.WindBotDialog))
                sb.Append("    set_windbot_dialog(").Append(Quote(c.WindBotDialog.Trim())).AppendLine(")");
        }

        // --- 3. 基础数值池与分类特质 ---
        sb.AppendLine();
        sb.AppendLine("    // [3. 基础数值池与分类特质]");
        if (c.BaseStats.Count > 0)
        {
            var basePairs = OrderBaseStats(c.BaseStats)
                .Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {kv.Value.ToString(CultureInfo.InvariantCulture)}");
            sb.Append("    set_base({ ").Append(string.Join(", ", basePairs)).AppendLine(" })");
        }
        if (c.InitialFavor != 0)
            sb.Append("    set_favor(").Append(c.InitialFavor.ToString(CultureInfo.InvariantCulture)).AppendLine(")");

        var talentLines = BuildFormattedTalentEntries(c);
        if (talentLines.Count > 0)
        {
            foreach (string line in talentLines)
                sb.Append("    ").AppendLine(line);
        }

        // --- 4. 能力等级 (0–9 : F~Ex) ---
        var nonZeroAbls = OrderAbilities(c.Abilities).Where(static kv => kv.Value != 0).ToList();
        if (nonZeroAbls.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    // [4. 能力等级 (0-9 : F~Ex)]");
            var ablPairs = nonZeroAbls.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {Math.Clamp(kv.Value, 0, 9)}");
            sb.Append("    set_abl({ ").Append(string.Join(", ", ablPairs)).AppendLine(" })");
        }

        // --- 5. 经验、刻印、角色相性与标记 ---
        var nonZeroExp = c.Experiences.Where(static kv => kv.Value > 0).OrderBy(static kv => kv.Key, StringComparer.Ordinal).ToList();
        var nonZeroMarks = c.Marks.Where(static kv => kv.Value > 0).OrderBy(static kv => kv.Key, StringComparer.Ordinal).ToList();
        var nonDefaultRels = c.Relations.Where(static kv => !string.IsNullOrWhiteSpace(kv.Key) && kv.Value > 0 && kv.Value != 100)
            .OrderBy(static kv => kv.Key, StringComparer.Ordinal).ToList();
        var cleanTags = c.Tags.Where(static t => !string.IsNullOrWhiteSpace(t)).Select(static t => t.Trim()).Distinct().ToList();
        var cleanFlags = c.CFlags.Where(static kv => !string.IsNullOrWhiteSpace(kv.Key)).OrderBy(static kv => kv.Key, StringComparer.Ordinal).ToList();

        if (nonZeroExp.Count > 0 || nonZeroMarks.Count > 0 || nonDefaultRels.Count > 0 || cleanTags.Count > 0 || cleanFlags.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    // [5. 经验、刻印、角色相性与标记]");
            if (nonZeroExp.Count > 0)
            {
                var pairs = nonZeroExp.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {kv.Value.ToString(CultureInfo.InvariantCulture)}");
                sb.Append("    set_exp({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
            if (nonZeroMarks.Count > 0)
            {
                var pairs = nonZeroMarks.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {Math.Clamp(kv.Value, 0, 3)}");
                sb.Append("    set_mark({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
            if (nonDefaultRels.Count > 0)
            {
                var pairs = nonDefaultRels.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {kv.Value.ToString(CultureInfo.InvariantCulture)}");
                sb.Append("    set_relations({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
            if (cleanTags.Count > 0)
                sb.Append("    set_tags([").Append(string.Join(", ", cleanTags.Select(Quote))).AppendLine("])");
            if (cleanFlags.Count > 0)
            {
                var pairs = cleanFlags.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key)}: {FormatFlagLiteralOrRaw(kv.Value)}");
                sb.Append("    set_cflag({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
        }

        // --- 6. 立绘差分与行动日程 ---
        var cleanExprs = c.Expressions.Where(static e => !string.IsNullOrWhiteSpace(e)).Select(static e => e.Trim()).Distinct().ToList();
        var cleanExprPortraits = c.ExpressionPortraits
            .Where(static kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .OrderBy(static kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var cleanOutfits = c.Outfits.Where(static o => !string.IsNullOrWhiteSpace(o)).Select(static o => o.Trim()).Distinct().ToList();
        var cleanSched = c.Schedule.Where(static kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value)).ToList();

        if (!string.IsNullOrWhiteSpace(c.PortraitPack) || !string.IsNullOrWhiteSpace(c.AvatarPath) ||
            !string.IsNullOrWhiteSpace(c.PortraitPath) || cleanExprPortraits.Count > 0 ||
            cleanExprs.Count > 0 || cleanOutfits.Count > 0 || cleanSched.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    // [6. 立绘差分与行动日程]");
            if (!string.IsNullOrWhiteSpace(c.PortraitPack))
                sb.Append("    set_portrait_pack(").Append(Quote(c.PortraitPack.Trim().Replace('\\', '/'))).AppendLine(")");
            if (!string.IsNullOrWhiteSpace(c.AvatarPath))
                sb.Append("    set_avatar(").Append(Quote(c.AvatarPath.Trim().Replace('\\', '/'))).AppendLine(")");
            if (!string.IsNullOrWhiteSpace(c.PortraitPath))
                sb.Append("    set_portrait(").Append(Quote(c.PortraitPath.Trim().Replace('\\', '/'))).AppendLine(")");
            if (cleanExprPortraits.Count > 0)
            {
                var pairs = cleanExprPortraits.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key.Trim())}: {Quote(kv.Value.Trim().Replace('\\', '/'))}");
                sb.Append("    set_expr_portraits({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
            if (cleanExprs.Count > 0)
                sb.Append("    set_expressions([").Append(string.Join(", ", cleanExprs.Select(Quote))).AppendLine("])");
            if (cleanOutfits.Count > 0)
                sb.Append("    set_outfits([").Append(string.Join(", ", cleanOutfits.Select(Quote))).AppendLine("])");
            if (cleanSched.Count > 0)
            {
                var pairs = cleanSched.Select(static kv => $"{FormatIdentifierOrQuoted(kv.Key.Trim())}: {Quote(kv.Value.Trim())}");
                sb.Append("    set_schedule({ ").Append(string.Join(", ", pairs)).AppendLine(" })");
            }
        }

        // --- 无损保留扩展字段 ---
        if (c.PreservedRawFields.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    // [扩展自定义字段]");
            foreach (var (k, rawVal) in c.PreservedRawFields)
            {
                if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(rawVal) && s_validIdentRegex.IsMatch(k))
                    sb.Append("    set_").Append(k).Append('(').Append(rawVal).AppendLine(")");
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// 对角色记录及生成的 <c>.erc</c> 源码执行 <see cref="EraCompiler"/> + EgoPro 领域双重校验。
    /// </summary>
    public static IReadOnlyList<ErcDiagnosticItem> ValidateRecord(
        ErcCharacterRecord record,
        IEnumerable<EraTalentDefinition>? extraTalents = null)
    {
        var list = new List<ErcDiagnosticItem>();

        if (!IsValidCharacterKey(record.Key, out string keyErr))
            list.Add(new ErcDiagnosticItem("EGO001", "Error", 1, 1, keyErr));

        if (string.IsNullOrWhiteSpace(record.Name))
            list.Add(new ErcDiagnosticItem("EGO002", "Warning", 1, 1, "建议填写角色正式名称（name），当前为空将回退使用标识 Key。"));

        string virtualPath = string.IsNullOrWhiteSpace(record.SourceFilePath)
            ? $"data/characters/{record.Category}/{record.Key}.erc"
            : EnsureErcPath(record.SourceFilePath);

        string emitted = EmitSource(record);
        var catalog = ErcCharacterSchemaCatalog.CreateConfiguredHostCatalog(extraTalents);
        var compiler = new EraCompiler(catalog);
        var compiled = compiler.Compile(emitted, virtualPath, useCache: false);

        foreach (var d in compiled.Diagnostics)
            list.Add(new ErcDiagnosticItem(d.Code, d.Severity.ToString(), d.Span.Line, d.Span.Column, d.Message));

        return list;
    }

    // =========================================================================
    // AST -> Record Deserialization Helpers
    // =========================================================================

    private static ErcCharacterRecord BuildRecordFromEntries(
        string key,
        IReadOnlyList<ConfigEntry> entries,
        string filePath,
        string fallbackCategory,
        List<string> includes,
        bool isReadOnlyMod,
        bool isSharedFile)
    {
        var rec = new ErcCharacterRecord
        {
            SourceFilePath = filePath,
            IsReadOnlyModSource = isReadOnlyMod,
            IsSharedMultiBlockFile = isSharedFile,
            Key = key,
            Category = fallbackCategory,
            Name = key,
            Includes = [.. includes],
        };
        rec.BaseStats.Clear();
        rec.Expressions.Clear();

        bool explicitGender = false;

        foreach (var e in entries)
        {
            switch (e.Key)
            {
                case "id" when TryReadConstInt(e.Value, out int idVal):
                    rec.Id = idVal;
                    break;
                case "category" when TryReadString(e.Value, out string catStr):
                    rec.Category = ErcCharacterSchemaCatalog.GetCharacterCategory(catStr).Key;
                    break;
                case "name" when TryReadString(e.Value, out string nm):
                    rec.Name = nm;
                    break;
                case "call_name" when TryReadString(e.Value, out string cn):
                    rec.CallName = cn;
                    break;
                case "nickname" when TryReadString(e.Value, out string nn):
                    rec.Nickname = nn;
                    break;
                case "title" when TryReadString(e.Value, out string tt):
                    rec.Title = tt;
                    break;
                case "gender" when TryReadString(e.Value, out string gStr):
                    rec.Gender = EraGenderRules.Parse(gStr, EraGender.Genderless);
                    explicitGender = true;
                    break;
                case "height_cm" or "height" when TryReadDouble(e.Value, out double hVal):
                    rec.HeightCm = hVal;
                    break;
                case "origin" or "work" when TryReadString(e.Value, out string orig):
                    rec.Origin = orig;
                    break;
                case "color" when TryReadString(e.Value, out string col):
                    rec.ColorHex = col;
                    break;
                case "bio" or "desc" when TryReadString(e.Value, out string bio):
                    rec.Bio = bio;
                    break;

                case "card" or "cards":
                    rec.CardCodes.Clear();
                    if (TryReadConstInt(e.Value, out int singleCard) && singleCard > 0)
                    {
                        rec.CardCodes.Add(singleCard);
                    }
                    else if (e.Value is ArrayLiteralExpr cardArr)
                    {
                        foreach (var el in cardArr.Elements)
                        {
                            if (!el.IsSpread && TryReadConstInt(el.Expression, out int cc) && cc > 0 && !rec.CardCodes.Contains(cc))
                                rec.CardCodes.Add(cc);
                        }
                    }
                    break;

                case "sync_monster_gender" when e.Value is BoolLiteralExpr syncB:
                    rec.SyncMonsterGender = syncB.Value;
                    break;
                case "deck" when TryReadString(e.Value, out string dk):
                    rec.PrimaryDeck = dk;
                    break;
                case "decks" when e.Value is ArrayLiteralExpr dkArr:
                    rec.ExtraDecks = ReadStringArray(dkArr);
                    break;
                case "windbot_dialog" when TryReadString(e.Value, out string wb):
                    rec.WindBotDialog = wb;
                    break;

                case "base" when e.Value is ObjectLiteralExpr baseObj:
                    foreach (var be in baseObj.Entries)
                    {
                        if (!be.IsSpread && be.Key is { } bk && TryReadConstInt(be.Value, out int bv))
                            rec.BaseStats[bk] = bv;
                    }
                    break;

                case "favor" when TryReadConstInt(e.Value, out int fav):
                    rec.InitialFavor = fav;
                    break;

                case "talents" or "add_talents" or "traits" or "add_traits":
                    ReadTalentEntries(e.Value, rec, ref explicitGender);
                    break;

                case "abl" or "abilities" when e.Value is ObjectLiteralExpr ablObj:
                    foreach (var ae in ablObj.Entries)
                    {
                        if (!ae.IsSpread && ae.Key is { } ak && TryReadConstInt(ae.Value, out int av))
                            rec.Abilities[ak] = Math.Clamp(av, 0, 9);
                    }
                    break;

                case "exp" or "experiences" when e.Value is ObjectLiteralExpr expObj:
                    foreach (var xe in expObj.Entries)
                    {
                        if (!xe.IsSpread && xe.Key is { } xk && TryReadLong(xe.Value, out long xv))
                            rec.Experiences[xk] = Math.Max(0L, xv);
                    }
                    break;

                case "mark" or "marks" when e.Value is ObjectLiteralExpr mkObj:
                    foreach (var me in mkObj.Entries)
                    {
                        if (!me.IsSpread && me.Key is { } mk && TryReadConstInt(me.Value, out int mv))
                            rec.Marks[mk] = Math.Clamp(mv, 0, 3);
                    }
                    break;

                case "relations" when e.Value is ObjectLiteralExpr relObj:
                    foreach (var re in relObj.Entries)
                    {
                        if (!re.IsSpread && re.Key is { } rk && TryReadConstInt(re.Value, out int rv))
                            rec.Relations[rk] = rv;
                    }
                    break;

                case "tags" when e.Value is ArrayLiteralExpr tagArr:
                    rec.Tags = ReadStringArray(tagArr);
                    break;

                case "cflag" when e.Value is ObjectLiteralExpr cfObj:
                    foreach (var ce in cfObj.Entries)
                    {
                        if (!ce.IsSpread && ce.Key is not null)
                            rec.CFlags[ce.Key] = FormatAstExpr(ce.Value);
                    }
                    break;

                case "portrait_pack" when TryReadString(e.Value, out string pp):
                    rec.PortraitPack = pp;
                    break;
                case "avatar" when TryReadString(e.Value, out string avp):
                    rec.AvatarPath = avp;
                    break;
                case "portrait" when TryReadString(e.Value, out string ptp):
                    rec.PortraitPath = ptp;
                    break;
                case "expr_portraits" when e.Value is ObjectLiteralExpr epObj:
                    foreach (var ep in epObj.Entries)
                    {
                        if (!ep.IsSpread && !string.IsNullOrWhiteSpace(ep.Key) && TryReadString(ep.Value, out string epPath))
                            rec.ExpressionPortraits[ep.Key.Trim()] = epPath.Trim().Replace('\\', '/');
                    }
                    break;
                case "expressions" when e.Value is ArrayLiteralExpr exprArr:
                    rec.Expressions = ReadStringArray(exprArr);
                    break;
                case "outfits" when e.Value is ArrayLiteralExpr outArr:
                    rec.Outfits = ReadStringArray(outArr);
                    break;
                case "schedule" when e.Value is ObjectLiteralExpr schObj:
                    foreach (var se in schObj.Entries)
                    {
                        if (!se.IsSpread && se.Key is not null && TryReadString(se.Value, out string sv))
                            rec.Schedule[se.Key] = sv;
                    }
                    break;

                default:
                    if (!s_knownHandledFields.Contains(e.Key))
                        rec.PreservedRawFields[e.Key] = FormatAstExpr(e.Value);
                    break;
            }
        }

        if (rec.BaseStats.Count == 0)
        {
            rec.BaseStats["stamina"] = 1200;
            rec.BaseStats["energy"] = 1000;
            rec.BaseStats["sanity"] = 100;
        }
        if (rec.Expressions.Count == 0)
            rec.Expressions.AddRange(["normal", "smile", "surprised", "serious"]);

        return rec;
    }

    private static void ReadTalentEntries(EraExpr expr, ErcCharacterRecord rec, ref bool explicitGender)
    {
        if (expr is ArrayLiteralExpr arr)
        {
            foreach (var el in arr.Elements)
            {
                if (el.IsSpread || !TryReadString(el.Expression, out string tk))
                    continue;
                if (TryConsumeLegacyGenderTrait(tk, rec, ref explicitGender))
                    continue;

                var meta = ErcCharacterSchemaCatalog.FindTalent(tk);
                if (meta is null || meta.Kind == EraTalentKind.Bool)
                    rec.BoolTalents.Add(tk);
                else if (meta.Kind == EraTalentKind.Graded)
                    rec.GradedTalents[tk] = Math.Clamp(1, meta.Min, meta.Max);
                else if (meta.Kind == EraTalentKind.Enum && meta.EnumValues is { Count: > 0 })
                    rec.EnumTalents[tk] = meta.EnumValues[0];
            }
        }
        else if (expr is ObjectLiteralExpr obj)
        {
            foreach (var item in obj.Entries)
            {
                if (item.IsSpread || string.IsNullOrWhiteSpace(item.Key))
                    continue;
                string k = item.Key;
                if (TryConsumeLegacyGenderTrait(k, rec, ref explicitGender))
                    continue;

                var meta = ErcCharacterSchemaCatalog.FindTalent(k);
                if (item.Value is BoolLiteralExpr bv)
                {
                    if (bv.Value) rec.BoolTalents.Add(k);
                    else rec.BoolTalents.Remove(k);
                }
                else if (TryReadConstInt(item.Value, out int iv))
                {
                    if (meta is { Kind: EraTalentKind.Graded })
                        rec.GradedTalents[k] = Math.Clamp(iv, meta.Min, meta.Max);
                    else
                        rec.GradedTalents[k] = iv;
                }
                else if (TryReadString(item.Value, out string sv))
                {
                    rec.EnumTalents[k] = sv;
                }
                else
                {
                    rec.CustomTalentRaw[k] = FormatAstExpr(item.Value);
                }
            }
        }
    }

    private static bool TryConsumeLegacyGenderTrait(string token, ErcCharacterRecord rec, ref bool explicitGender)
    {
        string low = token.Trim().ToLowerInvariant();
        if (low is "male" or "female" or "futanari" or "genderless")
        {
            if (!explicitGender)
            {
                rec.Gender = EraGenderRules.Parse(low, EraGender.Genderless);
                explicitGender = true;
            }
            return true;
        }
        return false;
    }

    private static List<string> BuildFormattedTalentEntries(ErcCharacterRecord c)
    {
        var lines = new List<string>();
        var emittedKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cat in ErcCharacterSchemaCatalog.TalentCategories)
        {
            var catCalls = new List<string>();
            foreach (var meta in ErcCharacterSchemaCatalog.Talents.Where(t => t.CategoryKey == cat.Key))
            {
                switch (meta.Kind)
                {
                    case EraTalentKind.Bool:
                        if (c.BoolTalents.Contains(meta.Key))
                        {
                            catCalls.Add($"set_talent({Quote(meta.Key)}, true)");
                            emittedKeys.Add(meta.Key);
                        }
                        break;

                    case EraTalentKind.Graded:
                        if (c.GradedTalents.TryGetValue(meta.Key, out int gv) && gv != meta.DefaultInt)
                        {
                            int clamped = Math.Clamp(gv, meta.Min, meta.Max);
                            catCalls.Add($"set_talent({Quote(meta.Key)}, {clamped.ToString(CultureInfo.InvariantCulture)})");
                            emittedKeys.Add(meta.Key);
                        }
                        break;

                    case EraTalentKind.Enum:
                        if (c.EnumTalents.TryGetValue(meta.Key, out string? ev) &&
                            !string.IsNullOrWhiteSpace(ev) &&
                            !string.Equals(ev, meta.DefaultEnum, StringComparison.Ordinal))
                        {
                            catCalls.Add($"set_talent({Quote(meta.Key)}, {Quote(ev)})");
                            emittedKeys.Add(meta.Key);
                        }
                        break;
                }
            }

            if (catCalls.Count > 0)
            {
                lines.Add($"// [{cat.Label}]");
                lines.AddRange(catCalls);
            }
        }

        // Preserve custom non-catalog talents without losing user authoring
        var extras = new List<string>();
        foreach (string bk in c.BoolTalents.OrderBy(static s => s, StringComparer.Ordinal))
        {
            if (emittedKeys.Add(bk))
                extras.Add($"set_talent({Quote(bk)}, true)");
        }
        foreach (var (gk, gv) in c.GradedTalents.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            if (emittedKeys.Add(gk))
                extras.Add($"set_talent({Quote(gk)}, {gv.ToString(CultureInfo.InvariantCulture)})");
        }
        foreach (var (ek, ev) in c.EnumTalents.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            if (emittedKeys.Add(ek) && !string.IsNullOrWhiteSpace(ev))
                extras.Add($"set_talent({Quote(ek)}, {Quote(ev)})");
        }
        foreach (var (rk, rv) in c.CustomTalentRaw.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            if (emittedKeys.Add(rk) && !string.IsNullOrWhiteSpace(rv))
                extras.Add($"set_talent({Quote(rk)}, {rv})");
        }

        if (extras.Count > 0)
        {
            lines.Add("// [扩展自定义特质]");
            lines.AddRange(extras);
        }

        return lines;
    }

    private static IEnumerable<KeyValuePair<string, int>> OrderBaseStats(Dictionary<string, int> dict)
    {
        var yielded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var meta in ErcCharacterSchemaCatalog.BaseStats)
        {
            if (dict.TryGetValue(meta.Key, out int v))
            {
                yielded.Add(meta.Key);
                yield return new KeyValuePair<string, int>(meta.Key, v);
            }
        }
        foreach (var kv in dict.OrderBy(static x => x.Key, StringComparer.Ordinal))
        {
            if (yielded.Add(kv.Key))
                yield return kv;
        }
    }

    private static IEnumerable<KeyValuePair<string, int>> OrderAbilities(Dictionary<string, int> dict)
    {
        var yielded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var meta in ErcCharacterSchemaCatalog.Abilities)
        {
            if (dict.TryGetValue(meta.Key, out int v))
            {
                yielded.Add(meta.Key);
                yield return new KeyValuePair<string, int>(meta.Key, v);
            }
        }
        foreach (var kv in dict.OrderBy(static x => x.Key, StringComparer.Ordinal))
        {
            if (yielded.Add(kv.Key))
                yield return kv;
        }
    }

    private static string InferCategoryFromPath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "card_spirit";
        string norm = filePath.Replace('\\', '/');
        string[] parts = norm.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (int i = parts.Length - 2; i >= 0; i--)
        {
            foreach (var cat in ErcCharacterSchemaCatalog.CharacterCategories)
            {
                if (string.Equals(parts[i], cat.Key, StringComparison.OrdinalIgnoreCase))
                    return cat.Key;
            }
        }
        return "card_spirit";
    }

    private static string EnsureErcPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "character.erc";
        return path.EndsWith(".erc", StringComparison.OrdinalIgnoreCase) ? path : path + ".erc";
    }

    private static string NormalizeHexColor(string raw)
    {
        string s = raw.Trim();
        if (!s.StartsWith('#'))
            s = "#" + s;
        return s;
    }

    private static bool TryReadString(EraExpr expr, out string value)
    {
        if (expr is StringLiteralExpr s)
        {
            value = s.Value;
            return true;
        }
        if (expr is IdentExpr id)
        {
            value = id.Name;
            return true;
        }
        value = "";
        return false;
    }

    private static bool TryReadConstInt(EraExpr expr, out int value)
    {
        if (expr is IntLiteralExpr il) { value = (int)il.Value; return true; }
        if (expr is UnaryExpr { Operator: "-", Operand: IntLiteralExpr neg }) { value = (int)-neg.Value; return true; }
        if (expr is UnaryExpr { Operator: "+", Operand: IntLiteralExpr pos }) { value = (int)pos.Value; return true; }
        value = 0;
        return false;
    }

    private static bool TryReadDouble(EraExpr expr, out double value)
    {
        if (expr is FloatLiteralExpr fl) { value = fl.Value; return true; }
        if (expr is UnaryExpr { Operator: "-", Operand: FloatLiteralExpr nfl }) { value = -nfl.Value; return true; }
        if (expr is IntLiteralExpr il) { value = il.Value; return true; }
        if (TryReadConstInt(expr, out int iv)) { value = iv; return true; }
        value = 0;
        return false;
    }

    private static bool TryReadLong(EraExpr expr, out long value)
    {
        if (expr is IntLiteralExpr il) { value = il.Value; return true; }
        if (TryReadConstInt(expr, out int iv)) { value = iv; return true; }
        value = 0;
        return false;
    }

    private static List<string> ReadStringArray(ArrayLiteralExpr arr)
    {
        var list = new List<string>();
        foreach (var el in arr.Elements)
        {
            if (!el.IsSpread && TryReadString(el.Expression, out string s) && !string.IsNullOrWhiteSpace(s))
                list.Add(s);
        }
        return list;
    }

    private static string FormatAstExpr(EraExpr expr) => expr switch
    {
        StringLiteralExpr s => Quote(s.Value),
        IntLiteralExpr i => i.Value.ToString(CultureInfo.InvariantCulture),
        FloatLiteralExpr f => FormatDouble(f.Value),
        BoolLiteralExpr b => b.Value ? "true" : "false",
        NullLiteralExpr => "null",
        IdentExpr id => id.Name,
        UnaryExpr u => $"{u.Operator}{FormatAstExpr(u.Operand)}",
        BinaryExpr b => $"{FormatAstExpr(b.Left)} {b.Operator} {FormatAstExpr(b.Right)}",
        ArrayLiteralExpr arr => $"[{string.Join(", ", arr.Elements.Select(e => e.IsSpread ? $"...{FormatAstExpr(e.Expression)}" : FormatAstExpr(e.Expression)))}]",
        ObjectLiteralExpr obj => $"{{ {string.Join(", ", obj.Entries.Select(e => e.IsSpread ? $"...{FormatAstExpr(e.Value)}" : $"{e.Key}: {FormatAstExpr(e.Value)}"))} }}",
        _ => "null",
    };

    private static string FormatFlagLiteralOrRaw(string raw)
    {
        string t = raw.Trim();
        if (t is "true" or "false" or "null")
            return t;
        if (long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
            double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            return t;
        if (t.Length >= 2 && t[0] == '"' && t[^1] == '"')
            return t;
        return Quote(t);
    }

    private static string FormatDouble(double d)
    {
        if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Truncate(d) == d && Math.Abs(d) < 1e15)
            return ((long)d).ToString(CultureInfo.InvariantCulture);
        return d.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatIdentifierOrQuoted(string key) =>
        s_validIdentRegex.IsMatch(key) ? key : Quote(key);

    private static string Quote(string s) =>
        "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t") + "\"";

    [GeneratedRegex("^[a-zA-Z_][a-zA-Z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex BuildValidIdentRegex();
}
