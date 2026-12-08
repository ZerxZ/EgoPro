using System.Text.Json;

namespace EgoPro.Backend;

/// <summary>
/// 通用化决斗皮肤与外部 UI/棋盘贴图描述（BYOD 只读挂载，零内置版权素材）。
/// 支持三类外部目录规范自动探测：
/// 1) EgoPro 通用皮肤包：<c>skins/&lt;theme&gt;/duel_skin.json</c>
/// 2) 标准 YGOPro / KoishiPro / MyCard 贴图目录：<c>textures/bg.jpg</c>、<c>textures/cover.jpg</c>、<c>textures/cover2.jpg</c>、<c>textures/unknown.jpg</c>、<c>textures/field-transparent2.png</c>
/// 3) 本机 MDPro3 或用户自导出的外部皮肤目录：<c>Picture/Mat/</c>、<c>Picture/UI/</c>、<c>skins/</c>
/// </summary>
public sealed record DuelSkinProfile(
    string SkinName,
    string SourceKind,
    string? MatTexturePath,
    string? CardBackPath,
    string? OpponentCardBackPath,
    string? UnknownCardPath,
    string? FieldOverlayPath,
    string? DeckBgPath,
    string? MenuBgPath,
    string? PhaseOrbTexturePath,
    string? SelfAccentHex,
    string? OppAccentHex)
{
    public static DuelSkinProfile BuiltInDefault => new(
        SkinName: "EgoPro Default (Master Duel Ergonomic)",
        SourceKind: "builtin_procedural",
        MatTexturePath: null,
        CardBackPath: null,
        OpponentCardBackPath: null,
        UnknownCardPath: null,
        FieldOverlayPath: null,
        DeckBgPath: null,
        MenuBgPath: null,
        PhaseOrbTexturePath: null,
        SelfAccentHex: "#56CFE1",
        OppAccentHex: "#F4845F");

    public bool HasCustomAssets =>
        !string.IsNullOrWhiteSpace(MatTexturePath) ||
        !string.IsNullOrWhiteSpace(CardBackPath) ||
        !string.IsNullOrWhiteSpace(OpponentCardBackPath) ||
        !string.IsNullOrWhiteSpace(PhaseOrbTexturePath);

    /// <summary>
    /// 按优先级（外部项目 skins/ → 外部素材根 skins/ → YGOPro textures/ → MDPro3 Picture/）只读探测皮肤贴图。
    /// 任何损坏或缺失均 Fail-Soft 平滑回退到程序化默认材质。
    /// </summary>
    public static DuelSkinProfile Discover(string? externalRoot, string? fallbackCardBackPath, string? projectRoot = null)
    {
        IEnumerable<string> roots = string.IsNullOrWhiteSpace(externalRoot)
            ? Array.Empty<string>()
            : [externalRoot];
        return Discover(roots, fallbackCardBackPath, projectRoot);
    }

    /// <summary>
    /// 多来源 BYOD 皮肤探测：按顺序遍历全部已挂载来源目录（排在前面的来源优先命中）。
    /// </summary>
    public static DuelSkinProfile Discover(
        IEnumerable<string>? externalRoots,
        string? fallbackCardBackPath,
        string? projectRoot = null)
    {
        string skinName = BuiltInDefault.SkinName;
        string sourceKind = BuiltInDefault.SourceKind;
        string? matPath = null;
        string? cardBack = fallbackCardBackPath;
        string? oppCardBack = null;
        string? unknownCard = null;
        string? fieldOverlay = null;
        string? deckBg = null;
        string? menuBg = null;
        string? phaseOrb = null;
        string selfHex = BuiltInDefault.SelfAccentHex!;
        string oppHex = BuiltInDefault.OppAccentHex!;

        var searchRoots = new List<string>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void TryAddRoot(string? r)
        {
            if (string.IsNullOrWhiteSpace(r) || !Directory.Exists(r))
                return;
            string full = Path.GetFullPath(r);
            if (seenRoots.Add(full))
                searchRoots.Add(full);
        }

        TryAddRoot(projectRoot);
        if (externalRoots is not null)
        {
            foreach (string r in externalRoots)
                TryAddRoot(r);
        }

        string? firstExternalRoot = searchRoots.FirstOrDefault(r =>
            string.IsNullOrWhiteSpace(projectRoot) || !r.Equals(Path.GetFullPath(projectRoot), StringComparison.OrdinalIgnoreCase));

        // 1. 优先读取通用皮肤清单 duel_skin.json（支持 <root>/skins/duel_skin.json 或 <root>/skins/<name>/duel_skin.json）
        foreach (string root in searchRoots)
        {
            string skinsDir = Path.Combine(root, "skins");
            if (!Directory.Exists(skinsDir))
                continue;

            string? manifestPath = FindFirstSkinManifest(skinsDir);
            if (manifestPath is not null)
            {
                TryApplySkinManifest(
                    manifestPath,
                    ref skinName, ref sourceKind,
                    ref matPath, ref cardBack, ref oppCardBack,
                    ref unknownCard, ref fieldOverlay, ref deckBg, ref menuBg, ref phaseOrb,
                    ref selfHex, ref oppHex);
                break;
            }
        }

        // 2. 自动兼容标准 YGOPro textures/ 与 MDPro3 Picture/ 散图目录
        foreach (string root in searchRoots)
        {
            matPath ??= FindFirstImage(root,
                "skins/mat.png", "skins/mat.jpg", "skins/bg_duel.png", "skins/bg_duel.jpg",
                "textures/bg_duel.jpg", "textures/bg_duel.png", "textures/bg.jpg", "textures/bg.png",
                "Picture/Mat/mat.png", "Picture/Mat/mat.jpg", "Picture/Background/duel.png", "Picture/Background/duel.jpg");

            cardBack ??= FindFirstImage(root,
                "skins/card_back.png", "skins/card_back.jpg", "skins/cover.png",
                "textures/cover.jpg", "textures/cover.png",
                "Picture/CardBack/cover.png", "Picture/cover.png");

            oppCardBack ??= FindFirstImage(root,
                "skins/opp_card_back.png", "skins/cover2.png",
                "textures/cover2.jpg", "textures/cover2.png");

            unknownCard ??= FindFirstImage(root,
                "skins/unknown.png", "textures/unknown.jpg", "textures/unknown.png");

            fieldOverlay ??= FindFirstImage(root,
                "skins/field.png",
                "textures/field-transparent2.png", "textures/field-transparent3.png",
                "textures/field2.png", "textures/field3.png", "textures/field.png");

            deckBg ??= FindFirstImage(root,
                "skins/bg_deck.jpg", "skins/bg_deck.png", "textures/bg_deck.jpg", "textures/bg_deck.png");

            menuBg ??= FindFirstImage(root,
                "skins/bg_menu.jpg", "skins/bg_menu.png", "textures/bg_menu.jpg", "textures/bg_menu.png");

            phaseOrb ??= FindFirstImage(root,
                "skins/phase_orb.png", "Picture/UI/phase_orb.png", "textures/phase_orb.png");
        }

        oppCardBack ??= cardBack;

        if (sourceKind == BuiltInDefault.SourceKind &&
            (!string.IsNullOrWhiteSpace(matPath) || !string.IsNullOrWhiteSpace(cardBack) || !string.IsNullOrWhiteSpace(fieldOverlay)))
        {
            skinName = !string.IsNullOrWhiteSpace(firstExternalRoot) && Directory.Exists(Path.Combine(firstExternalRoot, "textures"))
                ? "YGOPro Textures Skin"
                : "External BYOD Skin";
            sourceKind = "external_byod";
        }

        return new DuelSkinProfile(
            skinName, sourceKind,
            matPath, cardBack, oppCardBack, unknownCard, fieldOverlay, deckBg, menuBg, phaseOrb,
            selfHex, oppHex);
    }

    private static string? FindFirstSkinManifest(string skinsDir)
    {
        string direct = Path.Combine(skinsDir, "duel_skin.json");
        if (File.Exists(direct))
            return direct;

        try
        {
            foreach (string sub in Directory.EnumerateDirectories(skinsDir).OrderBy(static d => d, StringComparer.OrdinalIgnoreCase))
            {
                string candidate = Path.Combine(sub, "duel_skin.json");
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        catch
        {
        }

        return null;
    }

    private static void TryApplySkinManifest(
        string manifestPath,
        ref string skinName,
        ref string sourceKind,
        ref string? matPath,
        ref string? cardBack,
        ref string? oppCardBack,
        ref string? unknownCard,
        ref string? fieldOverlay,
        ref string? deckBg,
        ref string? menuBg,
        ref string? phaseOrb,
        ref string selfHex,
        ref string oppHex)
    {
        try
        {
            string baseDir = Path.GetDirectoryName(manifestPath) ?? "";
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            JsonElement root = doc.RootElement;

            if (root.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(n.GetString()))
                skinName = n.GetString()!.Trim();
            else
                skinName = Path.GetFileName(baseDir);

            sourceKind = "skin_manifest";

            matPath = ResolveRelativeFile(baseDir, ReadStr(root, "mat_texture") ?? ReadStr(root, "mat")) ?? matPath;
            cardBack = ResolveRelativeFile(baseDir, ReadStr(root, "card_back") ?? ReadStr(root, "sleeve")) ?? cardBack;
            oppCardBack = ResolveRelativeFile(baseDir, ReadStr(root, "opp_card_back") ?? ReadStr(root, "cover2")) ?? oppCardBack;
            unknownCard = ResolveRelativeFile(baseDir, ReadStr(root, "unknown_card")) ?? unknownCard;
            fieldOverlay = ResolveRelativeFile(baseDir, ReadStr(root, "field_overlay")) ?? fieldOverlay;
            deckBg = ResolveRelativeFile(baseDir, ReadStr(root, "deck_bg")) ?? deckBg;
            menuBg = ResolveRelativeFile(baseDir, ReadStr(root, "menu_bg")) ?? menuBg;
            phaseOrb = ResolveRelativeFile(baseDir, ReadStr(root, "phase_orb")) ?? phaseOrb;

            string? sh = ReadStr(root, "self_accent");
            if (!string.IsNullOrWhiteSpace(sh)) selfHex = sh;
            string? oh = ReadStr(root, "opp_accent");
            if (!string.IsNullOrWhiteSpace(oh)) oppHex = oh;
        }
        catch
        {
            // 非法 JSON 静默回退
        }
    }

    private static string? ReadStr(JsonElement root, string key)
        => root.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString()?.Trim() : null;

    private static string? ResolveRelativeFile(string baseDir, string? rel)
    {
        if (string.IsNullOrWhiteSpace(rel))
            return null;
        string candidate = Path.IsPathRooted(rel) ? rel : Path.GetFullPath(Path.Combine(baseDir, rel));
        if (!Path.IsPathRooted(rel))
        {
            string fullBase = Path.GetFullPath(baseDir);
            if (!candidate.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase))
                return null;
        }
        return File.Exists(candidate) ? candidate : null;
    }

    private static string? FindFirstImage(string root, params string[] relativePaths)
    {
        foreach (string rel in relativePaths)
        {
            string p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(p))
                return Path.GetFullPath(p);
        }
        return null;
    }
}
