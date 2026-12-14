namespace EgoPro.Backend;

/// <summary>
/// 通用化外部 BYOD 音效与动态 BGM 目录索引（纯路径映射，零内置版权音频）。
/// 完整适配标准 YGOPro（<c>sound/*.wav</c> + <c>sound/BGM/{duel,advantage,disadvantage,win,lose,menu,deck}/</c>）
/// 以及 MDPro3（<c>Sound/</c>）音频目录；未挂载外部音频时返回空索引、静默降级。
/// </summary>
public sealed class DuelAudioCatalog
{
    public static DuelAudioCatalog Empty { get; } = new(
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase));

    private static readonly string[] SupportedSfxExts = [".wav", ".ogg", ".mp3"];
    private static readonly string[] SupportedBgmExts = [".mp3", ".ogg", ".wav"];

    private static readonly (string Key, string[] FileStems)[] KnownSfxMap =
    [
        ("summon", ["summon"]),
        ("specialsummon", ["specialsummon", "spsummon"]),
        ("activate", ["activate", "chain"]),
        ("attack", ["attack"]),
        ("directattack", ["directattack"]),
        ("damage", ["damage"]),
        ("gainlp", ["gainlp", "recover"]),
        ("destroyed", ["destroyed"]),
        ("banished", ["banished"]),
        ("draw", ["draw"]),
        ("set", ["set"]),
        ("flip", ["flip"]),
        ("phase", ["phase"]),
        ("nextturn", ["nextturn", "turn"]),
        ("shuffle", ["shuffle"]),
        ("button", ["button", "menu"]),
        ("cardpick", ["cardpick"]),
        ("carddrop", ["carddrop"]),
        ("equip", ["equip"]),
        ("reveal", ["reveal"]),
        ("coinflip", ["coinflip"]),
        ("diceroll", ["diceroll"]),
        ("addcounter", ["addcounter"]),
        ("removecounter", ["removecounter"]),
        ("token", ["token"]),
        ("info", ["info"]),
    ];

    private static readonly string[] KnownBgmMoods =
    [
        "duel", "advantage", "disadvantage", "win", "lose", "menu", "deck",
    ];

    public DuelAudioCatalog(
        IReadOnlyDictionary<string, string> sfxPaths,
        IReadOnlyDictionary<string, IReadOnlyList<string>> bgmByMood)
    {
        SfxPaths = sfxPaths;
        BgmByMood = bgmByMood;
    }

    public IReadOnlyDictionary<string, string> SfxPaths { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BgmByMood { get; }
    public int SfxCount => SfxPaths.Count;
    public int BgmCount => BgmByMood.Values.Sum(static list => list.Count);

    public static DuelAudioCatalog Discover(IEnumerable<string> soundDirectories)
    {
        var sfx = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var bgm = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (string rawDir in soundDirectories)
        {
            if (string.IsNullOrWhiteSpace(rawDir) || !Directory.Exists(rawDir))
                continue;

            string dir = Path.GetFullPath(rawDir);

            // 1. 扫描根目录音效（YGOPro sound/*.wav 或 MDPro3 Sound/*.wav）
            foreach (var (key, stems) in KnownSfxMap)
            {
                if (sfx.ContainsKey(key))
                    continue;

                foreach (string stem in stems)
                {
                    string? found = FindAudioFile(dir, stem, SupportedSfxExts);
                    if (found is not null)
                    {
                        sfx[key] = found;
                        break;
                    }
                }
            }

            // 2. 扫描 BGM 分类子目录（YGOPro sound/BGM/{duel,advantage,disadvantage,win,lose,menu,deck}/ 或 Sound/BGM/）
            string[] bgmRoots =
            [
                Path.Combine(dir, "BGM"),
                Path.Combine(dir, "bgm"),
            ];
            foreach (string bgmRoot in bgmRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(bgmRoot))
                    continue;

                foreach (string mood in KnownBgmMoods)
                {
                    string moodDir = Path.Combine(bgmRoot, mood);
                    if (!Directory.Exists(moodDir))
                        continue;

                    if (!bgm.TryGetValue(mood, out List<string>? tracks))
                    {
                        tracks = new List<string>();
                        bgm[mood] = tracks;
                    }

                    foreach (string file in Directory.EnumerateFiles(moodDir, "*.*", SearchOption.TopDirectoryOnly)
                                 .Where(static p => SupportedBgmExts.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
                                 .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                    {
                        string full = Path.GetFullPath(file);
                        if (!tracks.Contains(full, StringComparer.OrdinalIgnoreCase))
                            tracks.Add(full);
                    }
                }
            }
        }

        var readonlyBgm = bgm.ToDictionary(
            static kv => kv.Key,
            static kv => (IReadOnlyList<string>)kv.Value,
            StringComparer.OrdinalIgnoreCase);
        return new DuelAudioCatalog(sfx, readonlyBgm);
    }

    private static string? FindAudioFile(string dir, string stem, string[] extensions)
    {
        foreach (string ext in extensions)
        {
            string candidate = Path.Combine(dir, stem + ext);
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }
}
