using System.IO.Compression;
using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed record DeckOptionInfo(
    string Id,
    string DisplayName,
    string SourceKind,
    string? FilePath,
    string? WindBotExecutorHint);

/// <summary>
/// BYOD（Bring Your Own Data）外部数据挂载器。
/// 支持自动识别并只读挂载本机 <c>MDPro3</c> 目录（如 <c>C:\Game\MDPro3</c>）、标准 YGOPro 目录或 <c>external_data/</c>，
/// 绝不向本仓库拷贝任何第三方受版权保护素材；未检测到外部目录时平滑回退到 <see cref="OriginalStarlightPack"/>。
/// </summary>
public sealed class ExternalDataMount
{
    private readonly string _tempWorkDir;
    private readonly List<string> _databasePaths = new();
    private readonly List<string> _scriptArchives = new();
    private readonly List<string> _scriptDirectories = new();
    private readonly List<string> _banlistPaths = new();
    private readonly List<string> _artDirs = new();
    private readonly List<string> _closeupDirs = new();
    private readonly List<DeckOptionInfo> _playerDecks = new();
    private readonly List<DeckOptionInfo> _botDecks = new();

    public ExternalDataMount(string? explicitRoot = null, string locale = "zh-CN")
    {
        Locale = string.IsNullOrWhiteSpace(locale) ? "zh-CN" : locale.Trim();
        _tempWorkDir = Path.Combine(Path.GetTempPath(), "EgoPro", "runtime-work");
        Directory.CreateDirectory(_tempWorkDir);

        MountedRoot = DetectExternalRoot(explicitRoot);
        RegisterBuiltInOriginalDecks();

        if (!string.IsNullOrWhiteSpace(MountedRoot) && Directory.Exists(MountedRoot))
            ScanExternalDirectory(MountedRoot);
    }

    public string Locale { get; }
    public string? MountedRoot { get; }
    public bool HasExternalData => !string.IsNullOrWhiteSpace(MountedRoot) && _databasePaths.Count > 0;
    public string TempWorkingRoot => _tempWorkDir;

    public IReadOnlyList<string> DatabasePaths => _databasePaths;
    public IReadOnlyList<string> ScriptArchives => _scriptArchives;
    public IReadOnlyList<string> ScriptDirectories => _scriptDirectories;
    public IReadOnlyList<string> BanlistPaths => _banlistPaths;
    public IReadOnlyList<DeckOptionInfo> PlayerDecks => _playerDecks;
    public IReadOnlyList<DeckOptionInfo> BotDecks => _botDecks;

    public string? ResolveCardArtPath(int code, int alias = 0)
    {
        if (code <= 0)
            return null;

        string? direct = FindImageInDirs(_artDirs, code);
        if (direct is not null)
            return direct;

        return alias > 0 ? FindImageInDirs(_artDirs, alias) : null;
    }

    public string? ResolveCloseupPath(int code, int alias = 0)
    {
        if (code <= 0)
            return null;

        string? direct = FindImageInDirs(_closeupDirs, code);
        if (direct is not null)
            return direct;

        return alias > 0 ? FindImageInDirs(_closeupDirs, alias) : null;
    }

    public YdkDeckData LoadDeckData(string? deckIdOrPath, bool forBot)
    {
        IReadOnlyList<DeckOptionInfo> pool = forBot ? _botDecks : _playerDecks;
        DeckOptionInfo? match = null;

        if (!string.IsNullOrWhiteSpace(deckIdOrPath))
        {
            match = pool.FirstOrDefault(d =>
                        string.Equals(d.Id, deckIdOrPath, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(d.DisplayName, deckIdOrPath, StringComparison.OrdinalIgnoreCase))
                    ?? _playerDecks.Concat(_botDecks).FirstOrDefault(d =>
                        string.Equals(d.Id, deckIdOrPath, StringComparison.OrdinalIgnoreCase));

            if (match is null && File.Exists(deckIdOrPath))
                return YdkSerializer.LoadFile(deckIdOrPath);
        }

        match ??= pool.FirstOrDefault();
        if (match?.FilePath is not null && File.Exists(match.FilePath))
            return YdkSerializer.LoadFile(match.FilePath);

        return forBot
            ? OriginalStarlightPack.CreateLeonVanguardDeck()
            : OriginalStarlightPack.CreateAriaStarterDeck();
    }

    public string MaterializeTempYdk(YdkDeckData data, string fileStem)
    {
        string safeStem = string.Concat(fileStem.Where(static ch => char.IsLetterOrDigit(ch) || ch is '_' or '-'));
        if (string.IsNullOrWhiteSpace(safeStem))
            safeStem = "temp_deck";

        string deckDir = Path.Combine(_tempWorkDir, "decks");
        Directory.CreateDirectory(deckDir);
        string fullPath = Path.Combine(deckDir, safeStem + ".ydk");

        List<string> lines = ["#created by EgoPro", "#main"];
        lines.AddRange(data.Main.Select(static c => c.ToString()));
        lines.Add("#extra");
        lines.AddRange(data.Extra.Select(static c => c.ToString()));
        lines.Add("!side");
        lines.AddRange(data.Side.Select(static c => c.ToString()));
        File.WriteAllLines(fullPath, lines);
        return fullPath;
    }

    private void RegisterBuiltInOriginalDecks()
    {
        string ariaPath = MaterializeTempYdk(OriginalStarlightPack.CreateAriaStarterDeck(), "Starlight_Aria");
        string leonPath = MaterializeTempYdk(OriginalStarlightPack.CreateLeonVanguardDeck(), "Vanguard_Leon");

        _playerDecks.Add(new DeckOptionInfo(
            "builtin:starlight_aria",
            "★ 星光魔导·艾莉娅（原创演示）",
            "builtin",
            ariaPath,
            "Lucky"));
        _playerDecks.Add(new DeckOptionInfo(
            "builtin:vanguard_leon",
            "★ 苍雷战骑·雷欧（原创演示）",
            "builtin",
            leonPath,
            "Lucky"));

        _botDecks.Add(new DeckOptionInfo(
            "builtin:vanguard_leon",
            "★ 雷欧 · 苍雷战骑（原创 AI）",
            "builtin",
            leonPath,
            "Lucky"));
        _botDecks.Add(new DeckOptionInfo(
            "builtin:starlight_aria",
            "★ 艾莉娅 · 星光魔导（原创 AI）",
            "builtin",
            ariaPath,
            "Lucky"));
    }

    private void ScanExternalDirectory(string root)
    {
        string fullRoot = Path.GetFullPath(root);

        // 1. 卡片数据库：优先 MDPro3 Data/locales/<locale>/cards.cdb，回退 zh-CN / en-US / 根目录 cards.cdb
        string[] localeCandidates = [Locale, "zh-CN", "zh-TW", "ja-JP", "en-US"];
        foreach (string loc in localeCandidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string mdCdb = Path.Combine(fullRoot, "Data", "locales", loc, "cards.cdb");
            if (File.Exists(mdCdb))
            {
                _databasePaths.Add(mdCdb);
                break;
            }
        }

        string rootCdb = Path.Combine(fullRoot, "cards.cdb");
        if (_databasePaths.Count == 0 && File.Exists(rootCdb))
            _databasePaths.Add(rootCdb);

        // 2. Expansions / expansions 目录（含散装 .cdb 与 .ypk/.zip 内的 .cdb + 脚本压缩包）
        string[] expDirs =
        [
            Path.Combine(fullRoot, "Expansions"),
            Path.Combine(fullRoot, "expansions"),
        ];
        string ypkCdbCacheDir = Path.Combine(_tempWorkDir, "ypk-cdb-cache");
        Directory.CreateDirectory(ypkCdbCacheDir);

        foreach (string expDir in expDirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(expDir))
                continue;

            foreach (string cdb in Directory.EnumerateFiles(expDir, "*.cdb", SearchOption.TopDirectoryOnly).OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                _databasePaths.Add(Path.GetFullPath(cdb));

            string expScriptDir = Path.Combine(expDir, "script");
            if (Directory.Exists(expScriptDir))
                _scriptDirectories.Add(expScriptDir);

            foreach (string archive in Directory.EnumerateFiles(expDir, "*.*", SearchOption.TopDirectoryOnly)
                         .Where(static p => p.EndsWith(".ypk", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                _scriptArchives.Add(Path.GetFullPath(archive));
                TryExtractArchiveCdbsToTemp(archive, ypkCdbCacheDir);
            }
        }

        // 3. 基础脚本压缩包（MDPro3 Data/script.zip 排在 Expansions/*.ypk 之后，让扩展包脚本优先覆盖）
        string mdScriptZip = Path.Combine(fullRoot, "Data", "script.zip");
        if (File.Exists(mdScriptZip))
            _scriptArchives.Add(mdScriptZip);

        string rootScriptZip = Path.Combine(fullRoot, "script.zip");
        if (File.Exists(rootScriptZip))
            _scriptArchives.Add(rootScriptZip);

        string rootScriptDir = Path.Combine(fullRoot, "script");
        if (Directory.Exists(rootScriptDir))
            _scriptDirectories.Add(rootScriptDir);

        // 4. 禁限卡表
        string[] banCandidates =
        [
            Path.Combine(fullRoot, "Data", "lflist.conf"),
            Path.Combine(fullRoot, "lflist.conf"),
        ];
        foreach (string ban in banCandidates)
        {
            if (File.Exists(ban))
                _banlistPaths.Add(ban);
        }

        // 5. 外部卡图与透明立绘目录（仅记录路径供前端按需流式读取，不拷贝）
        string[] artCandidates =
        [
            Path.Combine(fullRoot, "Picture", "DIY"),
            Path.Combine(fullRoot, "Picture", "Art2"),
            Path.Combine(fullRoot, "Picture", "Art"),
            Path.Combine(fullRoot, "pics"),
        ];
        foreach (string dir in artCandidates)
        {
            if (Directory.Exists(dir))
                _artDirs.Add(dir);
        }

        string closeupDir = Path.Combine(fullRoot, "Picture", "Closeup");
        if (Directory.Exists(closeupDir))
            _closeupDirs.Add(closeupDir);

        // 6. 玩家卡组（Deck/*.ydk）与 WindBot AI 卡组（Data/Windbot/Decks/*.ydk）
        string[] playerDeckDirs =
        [
            Path.Combine(fullRoot, "Deck"),
            Path.Combine(fullRoot, "deck"),
        ];
        foreach (string deckDir in playerDeckDirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(deckDir))
                continue;

            foreach (string ydk in Directory.EnumerateFiles(deckDir, "*.ydk", SearchOption.AllDirectories)
                         .OrderBy(static p => Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase))
            {
                string stem = Path.GetFileNameWithoutExtension(ydk).Trim();
                if (string.IsNullOrWhiteSpace(stem))
                    continue;

                _playerDecks.Insert(0, new DeckOptionInfo(
                    $"user:{stem}",
                    $"[玩家卡组] {stem}",
                    "external_user",
                    Path.GetFullPath(ydk),
                    stem));
            }
        }

        string[] windbotDeckDirs =
        [
            Path.Combine(fullRoot, "Data", "Windbot", "Decks"),
            Path.Combine(fullRoot, "WindBot", "Decks"),
        ];
        foreach (string wbDir in windbotDeckDirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(wbDir))
                continue;

            foreach (string ydk in Directory.EnumerateFiles(wbDir, "*.ydk", SearchOption.TopDirectoryOnly)
                         .OrderBy(static p => Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase))
            {
                string stem = Path.GetFileNameWithoutExtension(ydk).Trim();
                if (string.IsNullOrWhiteSpace(stem))
                    continue;

                string cleanLabel = stem.StartsWith("AI_", StringComparison.OrdinalIgnoreCase) ? stem[3..] : stem;
                var aiOption = new DeckOptionInfo(
                    $"ai:{stem}",
                    $"[WindBot] {cleanLabel}",
                    "external_ai",
                    Path.GetFullPath(ydk),
                    stem);

                _botDecks.Add(aiOption);
                // 也允许玩家直接选用 AI 预组卡组快速开打！
                _playerDecks.Add(new DeckOptionInfo(
                    $"ai_preset:{stem}",
                    $"[预组] {cleanLabel}",
                    "external_ai",
                    Path.GetFullPath(ydk),
                    stem));
            }
        }
    }

    private void TryExtractArchiveCdbsToTemp(string archivePath, string cacheDir)
    {
        try
        {
            FileInfo fi = new(archivePath);
            string archiveTag = $"{Path.GetFileNameWithoutExtension(archivePath)}_{fi.Length}";
            using ZipArchive zip = ZipFile.OpenRead(archivePath);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase) || entry.Length <= 0)
                    continue;

                string safeEntryName = Path.GetFileName(entry.FullName);
                if (string.IsNullOrWhiteSpace(safeEntryName))
                    continue;

                string outPath = Path.Combine(cacheDir, $"{archiveTag}_{safeEntryName}");
                if (!File.Exists(outPath) || new FileInfo(outPath).Length != entry.Length)
                    entry.ExtractToFile(outPath, overwrite: true);

                _databasePaths.Add(outPath);
            }
        }
        catch
        {
            // 非法或损坏的外部压缩包静默跳过，绝不阻断启动（Fail-Soft）
        }
    }

    private static string? FindImageInDirs(List<string> dirs, int code)
    {
        string s = code.ToString();
        string[] exts = [".png", ".jpg", ".jpeg", ".webp"];
        foreach (string dir in dirs)
        {
            foreach (string ext in exts)
            {
                string path = Path.Combine(dir, s + ext);
                if (File.Exists(path))
                    return path;
            }
        }

        return null;
    }

    private static string? DetectExternalRoot(string? explicitRoot)
    {
        string? envRoot = Environment.GetEnvironmentVariable("EGOPRO_EXTERNAL_DATA");
        string[] candidates =
        [
            explicitRoot ?? string.Empty,
            envRoot ?? string.Empty,
            Path.Combine(AppContext.BaseDirectory, "external_data"),
            @"C:\RiderProject\EgoPro\external_data",
            @"C:\Game\MDPro3",
        ];

        foreach (string candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }
}
