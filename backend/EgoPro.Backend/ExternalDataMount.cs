using System.Collections.Concurrent;
using System.IO.Compression;
using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed record DeckOptionInfo(
    string Id,
    string DisplayName,
    string SourceKind,
    string? FilePath,
    string? WindBotExecutorHint);

public sealed record ExternalArchiveImportResult(
    bool Success,
    string DestinationPath,
    int CdbCount,
    int ScriptCount,
    int ArtCount,
    string Message);

public sealed record ExternalFolderInspection(
    bool IsValid,
    string NormalizedRoot,
    string ClientKind,
    int DatabaseCount,
    int ArchiveCount,
    int ArtDirCount,
    int SoundDirCount,
    int DeckCount,
    string Summary);

/// <summary>
/// BYOD（Bring Your Own Data）外部数据挂载器。
/// 支持只读挂载本机 <c>MDPro3</c>、标准 <c>YGOPro / YGOPro2 / KoishiPro / EDOPro</c> 目录或便携 <c>external_data/</c>，
/// 同时支持懒解压读取 <c>.ypk/.zip</c> 扩展包内的 <c>.cdb</c>、Lua 脚本与 <c>pics/</c> 卡图、卡背与音效目录，
/// 绝不向本仓库拷贝任何第三方受版权保护素材；未挂载外部目录时平滑回退到 <see cref="OriginalStarlightPack"/>。
/// </summary>
public sealed class ExternalDataMount : IDisposable
{
    private readonly string _tempWorkDir;
    private readonly List<string> _databasePaths = new();
    private readonly List<string> _scriptArchives = new();
    private readonly List<string> _scriptDirectories = new();
    private readonly List<string> _banlistPaths = new();
    private readonly List<string> _artDirs = new();
    private readonly List<string> _fieldArtDirs = new();
    private readonly List<string> _closeupDirs = new();
    private readonly List<string> _soundDirs = new();
    private readonly List<DeckOptionInfo> _playerDecks = new();
    private readonly List<DeckOptionInfo> _botDecks = new();
    private readonly Dictionary<int, (string ArchivePath, string EntryFullName)> _archiveArtIndex = new();
    private readonly ConcurrentDictionary<int, string> _extractedArchiveArtCache = new();
    private readonly ConcurrentDictionary<int, string?> _resolvedArtPathCache = new();
    private readonly object _zipLock = new();
    private readonly Dictionary<string, ZipArchive> _openArtArchives = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public ExternalDataMount(
        string? explicitRoot = null,
        string locale = "zh-CN",
        bool allowAutoDetect = true,
        string? extraExpansionsDir = null,
        string? tempWorkRoot = null)
    {
        Locale = string.IsNullOrWhiteSpace(locale) ? "zh-CN" : locale.Trim();
        _tempWorkDir = ResolveTempWorkDir(tempWorkRoot);

        MountedRoot = DetectExternalRoot(explicitRoot, allowAutoDetect);
        RegisterBuiltInOriginalDecks();

        if (!string.IsNullOrWhiteSpace(MountedRoot) && Directory.Exists(MountedRoot))
        {
            DetectedClientKind = DetectClientKind(MountedRoot);
            try { ScanExternalDirectory(MountedRoot); }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        // 支持叠加挂载便携 external_data/expansions/ 中用户单独导入的 .ypk/.zip 卡包（不修改原 MDPro3/YGOPro 目录）
        if (!string.IsNullOrWhiteSpace(extraExpansionsDir) && Directory.Exists(extraExpansionsDir))
        {
            try
            {
                string fullExtra = Path.GetFullPath(extraExpansionsDir);
                if (string.IsNullOrWhiteSpace(MountedRoot) ||
                    !fullExtra.StartsWith(Path.GetFullPath(MountedRoot), StringComparison.OrdinalIgnoreCase))
                {
                    ScanExpansionsDirectory(fullExtra);
                    if (string.IsNullOrWhiteSpace(MountedRoot) && (_databasePaths.Count > 0 || _scriptArchives.Count > 0))
                    {
                        MountedRoot = Path.GetDirectoryName(fullExtra) ?? fullExtra;
                        DetectedClientKind = "外部扩展包 (.ypk/.zip)";
                    }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        try { Skin = DuelSkinProfile.Discover(MountedRoot, CardBackPath); }
        catch { Skin = DuelSkinProfile.BuiltInDefault; }
        CardBackPath ??= Skin.CardBackPath;
        try { Audio = DuelAudioCatalog.Discover(_soundDirs); }
        catch { Audio = DuelAudioCatalog.Empty; }
        try { SpineCatalog = Spine.SpineAssetCatalog.Discover(MountedRoot); }
        catch { SpineCatalog = Spine.SpineAssetCatalog.Empty; }
    }

    private static string ResolveTempWorkDir(string? explicitRoot)
    {
        string[] candidates =
        [
            explicitRoot ?? string.Empty,
            Path.Combine(Path.GetTempPath(), "EgoPro", "runtime-work"),
            Path.Combine(AppContext.BaseDirectory, ".egopro-runtime-work"),
        ];
        foreach (string c in candidates)
        {
            if (string.IsNullOrWhiteSpace(c))
                continue;
            try
            {
                string full = Path.GetFullPath(c);
                Directory.CreateDirectory(full);
                return full;
            }
            catch
            {
            }
        }
        return Path.Combine(Path.GetTempPath(), "EgoPro", "runtime-work");
    }

    public void Dispose()
    {
        lock (_zipLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            foreach (ZipArchive zip in _openArtArchives.Values)
            {
                try { zip.Dispose(); } catch { }
            }
            _openArtArchives.Clear();
        }
    }

    /// <summary>
    /// 在 Android FUSE 共享存储（如 <c>/storage/emulated/0/YGOMobile/cards.cdb</c>）上直接由 SQLite 只读打开大库既慢又容易触发 WAL <c>-shm</c> 权限错误；
    /// 自动将其按文件大小+修改时间缓存一份到应用内部高速缓存目录后交给 SQLite 打开，零拷贝重复、毫秒级查询。
    /// </summary>
    public IReadOnlyList<string> PrepareSafeLocalDatabasePaths()
    {
        if (_databasePaths.Count == 0)
            return [];

        bool forceCache = OperatingSystem.IsAndroid();
        string cacheDir = Path.Combine(_tempWorkDir, "cdb-cache");
        var resolved = new List<string>(_databasePaths.Count);

        foreach (string dbPath in _databasePaths)
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                continue;

            bool isSharedExternalStorage = forceCache &&
                (dbPath.StartsWith("/storage/", StringComparison.OrdinalIgnoreCase) ||
                 dbPath.StartsWith("/sdcard/", StringComparison.OrdinalIgnoreCase));

            if (!isSharedExternalStorage)
            {
                resolved.Add(dbPath);
                continue;
            }

            try
            {
                Directory.CreateDirectory(cacheDir);
                var fi = new FileInfo(dbPath);
                string stem = Path.GetFileNameWithoutExtension(dbPath);
                string pathHash = unchecked((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(dbPath)).ToString("x8");
                string cachedPath = Path.Combine(cacheDir, $"{stem}_{pathHash}_{fi.Length}_{fi.LastWriteTimeUtc.Ticks}.cdb");
                if (!File.Exists(cachedPath) || new FileInfo(cachedPath).Length != fi.Length)
                {
                    string tmpCopy = cachedPath + ".tmp";
                    File.Copy(dbPath, tmpCopy, overwrite: true);
                    File.Move(tmpCopy, cachedPath, overwrite: true);
                }
                resolved.Add(cachedPath);
            }
            catch
            {
                // 缓存复制失败时平滑回退到直读原路径
                resolved.Add(dbPath);
            }
        }

        return resolved;
    }

    public string Locale { get; }
    public string? MountedRoot { get; }
    public string DetectedClientKind { get; private set; } = "内置原创星光卡包";
    public string? CardBackPath { get; private set; }
    public string? StringsConfPath { get; private set; }
    public string? SinglePuzzleDirectory { get; private set; }
    public string? ReplayDirectory { get; private set; }
    public int SinglePuzzleCount { get; private set; }
    public int PackDeckCount { get; private set; }
    public DuelSkinProfile Skin { get; private set; } = DuelSkinProfile.BuiltInDefault;
    public DuelAudioCatalog Audio { get; private set; } = DuelAudioCatalog.Empty;
    public Spine.SpineAssetCatalog SpineCatalog { get; private set; } = Spine.SpineAssetCatalog.Empty;

    /// <summary>
    /// 增量扫描额外外部项目目录或 <c>mods/</c> 根目录中的 Spine 素材（例如外置 EraScript 工程的 <c>mods/&lt;id&gt;/assets/spine/</c>）。
    /// </summary>
    public int ScanAdditionalSpineRoot(string? rootDir, bool overwrite = true)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
            return 0;
        if (ReferenceEquals(SpineCatalog, Spine.SpineAssetCatalog.Empty))
            SpineCatalog = new Spine.SpineAssetCatalog();
        try { return SpineCatalog.ScanRoot(rootDir, overwrite); }
        catch { return 0; }
    }
    public bool HasExternalData => !string.IsNullOrWhiteSpace(MountedRoot) && (_databasePaths.Count > 0 || _scriptArchives.Count > 0 || _scriptDirectories.Count > 0 || _artDirs.Count > 0 || _archiveArtIndex.Count > 0);
    public string TempWorkingRoot => _tempWorkDir;

    public IReadOnlyList<string> DatabasePaths => _databasePaths;
    public IReadOnlyList<string> ScriptArchives => _scriptArchives;
    public IReadOnlyList<string> ScriptDirectories => _scriptDirectories;
    public IReadOnlyList<string> BanlistPaths => _banlistPaths;
    public IReadOnlyList<string> ArtDirectories => _artDirs;
    public IReadOnlyList<string> FieldArtDirectories => _fieldArtDirs;
    public IReadOnlyList<string> SoundDirectories => _soundDirs;
    public int ArchiveArtEntryCount => _archiveArtIndex.Count;
    public IReadOnlyList<DeckOptionInfo> PlayerDecks => _playerDecks;
    public IReadOnlyList<DeckOptionInfo> BotDecks => _botDecks;

    public string? ResolveCardArtPath(int code, int alias = 0)
    {
        if (code <= 0)
            return null;

        if (_resolvedArtPathCache.TryGetValue(code, out string? cachedPath))
            return cachedPath;

        string? resolved = FindImageInDirs(_artDirs, code)
            ?? TryResolveArchiveArt(code);

        if (resolved is null && alias > 0)
        {
            resolved = FindImageInDirs(_artDirs, alias)
                ?? TryResolveArchiveArt(alias);
        }

        _resolvedArtPathCache[code] = resolved;
        return resolved;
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

    /// <summary>
    /// 解析场地魔法专属棋盘背景图（标准 YGOPro <c>pics/field/&lt;code&gt;.jpg</c> 或 MDPro3 <c>Picture/Field/</c>）。
    /// </summary>
    public string? ResolveFieldArtPath(int code, int alias = 0)
    {
        if (code <= 0 || _fieldArtDirs.Count == 0)
            return null;

        string? direct = FindImageInDirs(_fieldArtDirs, code);
        if (direct is not null)
            return direct;

        return alias > 0 ? FindImageInDirs(_fieldArtDirs, alias) : null;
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

    private static readonly object s_ydkWriteLock = new();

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
        lock (s_ydkWriteLock)
        {
            File.WriteAllLines(fullPath, lines);
        }
        return fullPath;
    }

    /// <summary>
    /// 将 Android SAF 文件夹选择器返回的 <c>content://com.android.externalstorage.documents/tree/primary%3A...</c>
    /// URI 解码为真实文件系统路径（如 <c>/storage/emulated/0/YGOMobile</c>），供 <c>System.IO</c> 与 SQLite 只读挂载。
    /// </summary>
    public static string TryConvertAndroidContentUriToPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return rawPath;

        string trimmed = rawPath.Trim().Trim('"');
        if (!trimmed.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        string decoded;
        try { decoded = Uri.UnescapeDataString(trimmed); }
        catch { decoded = trimmed; }

        // 常见格式：
        // content://com.android.externalstorage.documents/tree/primary:YGOMobile
        // content://com.android.externalstorage.documents/tree/primary:YGOMobile/document/primary:YGOMobile
        int primaryIdx = decoded.LastIndexOf("primary:", StringComparison.OrdinalIgnoreCase);
        if (primaryIdx >= 0)
        {
            string rel = decoded[(primaryIdx + "primary:".Length)..].Trim('/');
            return string.IsNullOrEmpty(rel)
                ? "/storage/emulated/0"
                : "/storage/emulated/0/" + rel;
        }

        // 外置 SD 卡卷 ID：.../tree/XXXX-XXXX:YGOMobile
        int treeIdx = decoded.LastIndexOf("/tree/", StringComparison.OrdinalIgnoreCase);
        if (treeIdx >= 0)
        {
            string tail = decoded[(treeIdx + "/tree/".Length)..];
            int docIdx = tail.IndexOf("/document/", StringComparison.OrdinalIgnoreCase);
            if (docIdx >= 0)
                tail = tail[(docIdx + "/document/".Length)..];

            int colon = tail.IndexOf(':');
            if (colon > 0)
            {
                string volume = tail[..colon].Trim('/');
                string rel = tail[(colon + 1)..].Trim('/');
                if (!string.IsNullOrWhiteSpace(volume))
                {
                    return string.IsNullOrEmpty(rel)
                        ? $"/storage/{volume}"
                        : $"/storage/{volume}/{rel}";
                }
            }
        }

        return trimmed;
    }

    /// <summary>
    /// 规范化用户通过文件夹选择器点选的目录：支持 Android SAF <c>content://</c> 解码，
    /// 若用户误选了 <c>Data/</c>、<c>Expansions/</c>、<c>scripts/</c>、<c>conf/</c> 或 <c>pics/</c> 子目录，自动上探一层识别根目录。
    /// </summary>
    public static string NormalizeSelectedRoot(string selectedPath)
    {
        string converted = TryConvertAndroidContentUriToPath(selectedPath);
        if (converted.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            return converted;

        string full = Path.GetFullPath(converted);
        if (!Directory.Exists(full))
            return full;

        string name = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (name.Equals("Data", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Expansions", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("pics", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Picture", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Deck", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("script", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("scripts", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("conf", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("fonts", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("textures", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("sound", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("WindBot", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("single", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("replay", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("pack", StringComparison.OrdinalIgnoreCase))
        {
            string? parent = Path.GetDirectoryName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrWhiteSpace(parent) && Directory.Exists(parent) && LooksLikeCardDataDir(parent))
                return Path.GetFullPath(parent);
        }

        return full;
    }

    /// <summary>
    /// 校验并预览本机外部目录是否包含有效的 MDPro3 / YGOPro 素材。
    /// </summary>
    public static ExternalFolderInspection InspectExternalFolder(string rawPath, string locale = "zh-CN")
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return new ExternalFolderInspection(false, "", "", 0, 0, 0, 0, 0, "目录路径为空。");

        string normalized;
        try { normalized = NormalizeSelectedRoot(rawPath); }
        catch (Exception ex) { return new ExternalFolderInspection(false, rawPath, "", 0, 0, 0, 0, 0, $"路径无效：{ex.Message}"); }

        if (!Directory.Exists(normalized))
            return new ExternalFolderInspection(false, normalized, "", 0, 0, 0, 0, 0, $"目录不存在：{normalized}");

        if (!LooksLikeCardDataDir(normalized))
        {
            return new ExternalFolderInspection(
                false,
                normalized,
                "未识别",
                0, 0, 0, 0, 0,
                "该目录中未检测到 MDPro3（Data/、Picture/、Expansions/）或 YGOPro（cards.cdb、pics/、expansions/、deck/）结构。");
        }

        using var probe = new ExternalDataMount(explicitRoot: normalized, locale: locale, allowAutoDetect: false);
        int userDecks = probe.PlayerDecks.Count(static d => d.SourceKind is "external_user" or "external_ai");
        string scriptInfo = probe.ScriptDirectories.Count > 0 && probe.ScriptArchives.Count > 0
            ? $"脚本目录 {probe.ScriptDirectories.Count} + 扩展包 {probe.ScriptArchives.Count}"
            : (probe.ScriptDirectories.Count > 0
                ? $"散装脚本目录 {probe.ScriptDirectories.Count}"
                : $"扩展/脚本包 {probe.ScriptArchives.Count}");
        string artInfo = probe.ArchiveArtEntryCount > 0
            ? $"卡图包 {probe.ArchiveArtEntryCount}张" + (probe.ArtDirectories.Count > 0 ? $" + 目录 {probe.ArtDirectories.Count}" : "")
            : $"卡图目录 {probe.ArtDirectories.Count}";
        string audioInfo = probe.Audio.SfxCount > 0 || probe.Audio.BgmCount > 0
            ? $" · 音效 {probe.Audio.SfxCount}/BGM {probe.Audio.BgmCount}"
            : "";
        string summary = $"已识别 {probe.DetectedClientKind}：数据库 {probe.DatabasePaths.Count} · {scriptInfo} · {artInfo}{audioInfo} · 卡组 {userDecks}";
        return new ExternalFolderInspection(
            true,
            normalized,
            probe.DetectedClientKind,
            probe.DatabasePaths.Count,
            probe.ScriptArchives.Count + probe.ScriptDirectories.Count,
            probe.ArtDirectories.Count + (probe.ArchiveArtEntryCount > 0 ? 1 : 0),
            probe.SoundDirectories.Count,
            userDecks,
            summary);
    }

    /// <summary>
    /// 安全导入单个 YGOPro / MDPro3 <c>.ypk</c> 或 <c>.zip</c> 卡包到便携目录 <c>external_data/expansions/</c>（绝不改动原客户端目录，拦截路径穿越）。
    /// </summary>
    public static ExternalArchiveImportResult ImportExternalArchive(string sourceArchivePath, string targetExternalDataRoot)
    {
        if (string.IsNullOrWhiteSpace(sourceArchivePath) || !File.Exists(sourceArchivePath))
            return new ExternalArchiveImportResult(false, "", 0, 0, 0, $"卡包文件不存在：{sourceArchivePath}");

        string ext = Path.GetExtension(sourceArchivePath);
        if (!ext.Equals(".ypk", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return new ExternalArchiveImportResult(false, "", 0, 0, 0, "仅支持导入 .ypk 或 .zip 格式的 YGOPro / MDPro3 扩展包。");

        int cdbCount = 0;
        int scriptCount = 0;
        int artCount = 0;
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(sourceArchivePath);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string norm = entry.FullName.Replace('\\', '/');
                if (norm.StartsWith('/') || norm.Contains("../", StringComparison.Ordinal) || norm.Equals("..", StringComparison.Ordinal))
                    return new ExternalArchiveImportResult(false, "", 0, 0, 0, $"检测到不安全的压缩包路径（路径穿越）：{entry.FullName}");

                if (norm.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase)) cdbCount++;
                else if (norm.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)) scriptCount++;
                else if (TryParseArtCardCode(norm, out _)) artCount++;
            }
        }
        catch (Exception ex)
        {
            return new ExternalArchiveImportResult(false, "", 0, 0, 0, $"读取压缩包失败：{ex.Message}");
        }

        if (cdbCount == 0 && scriptCount == 0 && artCount == 0)
            return new ExternalArchiveImportResult(false, "", 0, 0, 0, "该压缩包中未检测到 .cdb 卡库、.lua 脚本或 pics 卡图。");

        string expDir = Path.Combine(Path.GetFullPath(targetExternalDataRoot), "expansions");
        Directory.CreateDirectory(expDir);
        string destPath = Path.Combine(expDir, Path.GetFileName(sourceArchivePath));
        File.Copy(sourceArchivePath, destPath, overwrite: true);

        return new ExternalArchiveImportResult(
            true,
            destPath,
            cdbCount,
            scriptCount,
            artCount,
            $"已导入扩展包 {Path.GetFileName(destPath)}（卡库 {cdbCount} · 脚本 {scriptCount} · 卡图 {artCount}）");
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

        // 1. 卡片数据库：优先 Data/locales/<locale>/cards.cdb 或 locales/<locale>/cards.cdb，回退根目录 cards.cdb
        string[] localeCandidates = [Locale, "zh-CN", "zh-TW", "ja-JP", "en-US"];
        foreach (string loc in localeCandidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string mdCdb = Path.Combine(fullRoot, "Data", "locales", loc, "cards.cdb");
            if (CanOpenFileForRead(mdCdb))
            {
                AddUnique(_databasePaths, mdCdb);
                break;
            }
            string locCdb = Path.Combine(fullRoot, "locales", loc, "cards.cdb");
            if (CanOpenFileForRead(locCdb))
            {
                AddUnique(_databasePaths, locCdb);
                break;
            }
        }

        string rootCdb = Path.Combine(fullRoot, "cards.cdb");
        if (_databasePaths.Count == 0 && CanOpenFileForRead(rootCdb))
            AddUnique(_databasePaths, rootCdb);

        // 2. Expansions / expansions 目录（含散装 .cdb 与 .ypk/.zip 内的 .cdb + 脚本 + pics 卡图）
        string[] expDirs =
        [
            Path.Combine(fullRoot, "Expansions"),
            Path.Combine(fullRoot, "expansions"),
        ];
        foreach (string expDir in expDirs.Distinct(s_pathComparer))
            ScanExpansionsDirectory(expDir);

        // 3. 基础脚本压缩包与脚本目录（兼容 MDPro3 Data/script.zip、YGOPro script/ 以及 YGOMobile scripts/ + scripts/*.zip）
        string[] baseScriptZips =
        [
            Path.Combine(fullRoot, "Data", "script.zip"),
            Path.Combine(fullRoot, "Data", "scripts.zip"),
            Path.Combine(fullRoot, "scripts", "scripts.zip"),
            Path.Combine(fullRoot, "scripts", "script.zip"),
            Path.Combine(fullRoot, "script.zip"),
            Path.Combine(fullRoot, "scripts.zip"),
        ];
        foreach (string sz in baseScriptZips)
        {
            if (CanOpenFileForRead(sz))
                AddUnique(_scriptArchives, sz);
        }

        // YGOMobile 的 scripts/ 目录内可能存放额外 .zip/.ypk 脚本包或 script/ 子目录或散装 .lua
        string pluralScriptsDir = Path.Combine(fullRoot, "scripts");
        if (Directory.Exists(pluralScriptsDir))
        {
            try
            {
                foreach (string sz in Directory.EnumerateFiles(pluralScriptsDir, "*.*", SearchOption.TopDirectoryOnly)
                             .Where(static p => p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".ypk", StringComparison.OrdinalIgnoreCase))
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (CanOpenFileForRead(sz))
                        AddUnique(_scriptArchives, sz);
                }

                string nestedScript = Path.Combine(pluralScriptsDir, "script");
                if (HasAnyReadableFile(nestedScript, "*.lua"))
                    AddUnique(_scriptDirectories, nestedScript);
                if (HasAnyReadableFile(pluralScriptsDir, "*.lua"))
                    AddUnique(_scriptDirectories, pluralScriptsDir);
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        string rootScriptDir = Path.Combine(fullRoot, "script");
        if (HasAnyReadableFile(rootScriptDir, "*.lua"))
            AddUnique(_scriptDirectories, rootScriptDir);

        // 根目录 / Data / pics 目录可选 pics.zip（支持 YGOMobile/YGOPro 将卡图打包为单个 pics.zip 免解压懒读取）
        foreach (string pzip in new[]
        {
            Path.Combine(fullRoot, "pics.zip"),
            Path.Combine(fullRoot, "Data", "pics.zip"),
            Path.Combine(fullRoot, "pics", "pics.zip"),
        })
        {
            if (CanOpenFileForRead(pzip))
                IndexArchiveArtEntries(pzip);
        }

        string rootPicsDir = Path.Combine(fullRoot, "pics");
        if (Directory.Exists(rootPicsDir))
        {
            try
            {
                foreach (string pz in Directory.EnumerateFiles(rootPicsDir, "*.zip", SearchOption.TopDirectoryOnly))
                    IndexArchiveArtEntries(pz);
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        // 4. 禁限卡表（兼容 MDPro3 Data/、YGOPro 根目录、YGOMobile conf/）
        string[] banCandidates =
        [
            Path.Combine(fullRoot, "Data", "lflist.conf"),
            Path.Combine(fullRoot, "conf", "lflist.conf"),
            Path.Combine(fullRoot, "lflist.conf"),
            Path.Combine(fullRoot, "expansions", "lflist.conf"),
        ];
        foreach (string ban in banCandidates)
        {
            if (File.Exists(ban))
                AddUnique(_banlistPaths, ban);
        }

        // 5. 外部卡图、透明立绘、卡背与音效目录（仅记录实际可读的目录供前端按需流式读取，不拷贝）
        string[] artCandidates =
        [
            Path.Combine(fullRoot, "Picture", "DIY"),
            Path.Combine(fullRoot, "Picture", "Art2"),
            Path.Combine(fullRoot, "Picture", "Art"),
            Path.Combine(fullRoot, "Picture", "Card"),
            Path.Combine(fullRoot, "pics"),
        ];
        foreach (string dir in artCandidates)
        {
            if (HasAnyReadableFile(dir, "*.*"))
                AddUnique(_artDirs, dir);
        }

        string[] closeupCandidates =
        [
            Path.Combine(fullRoot, "Picture", "Closeup"),
            Path.Combine(fullRoot, "pics", "closeup"),
            Path.Combine(fullRoot, "closeup"),
        ];
        foreach (string dir in closeupCandidates)
        {
            if (Directory.Exists(dir))
                AddUnique(_closeupDirs, dir);
        }

        string[] fieldArtCandidates =
        [
            Path.Combine(fullRoot, "pics", "field"),
            Path.Combine(fullRoot, "expansions", "pics", "field"),
            Path.Combine(fullRoot, "Expansions", "pics", "field"),
            Path.Combine(fullRoot, "Picture", "Field"),
        ];
        foreach (string dir in fieldArtCandidates)
        {
            if (Directory.Exists(dir))
                AddUnique(_fieldArtDirs, dir);
        }

        // 标准 YGOPro / YGOMobile 扩展资源：strings.conf（含 conf/strings.conf）、single/*.lua 残局、replay/、pack/*.ydk
        foreach (string sc in new[]
        {
            Path.Combine(fullRoot, "strings.conf"),
            Path.Combine(fullRoot, "conf", "strings.conf"),
            Path.Combine(fullRoot, "Data", "locales", Locale, "strings.conf"),
        })
        {
            if (File.Exists(sc))
            {
                StringsConfPath = Path.GetFullPath(sc);
                break;
            }
        }

        string singleDir = Path.Combine(fullRoot, "single");
        if (Directory.Exists(singleDir))
        {
            SinglePuzzleDirectory = Path.GetFullPath(singleDir);
            try { SinglePuzzleCount = Directory.EnumerateFiles(singleDir, "*.lua", SearchOption.TopDirectoryOnly).Count(); }
            catch { SinglePuzzleCount = 0; }
        }

        string replayDir = Path.Combine(fullRoot, "replay");
        if (Directory.Exists(replayDir))
            ReplayDirectory = Path.GetFullPath(replayDir);

        string packDir = Path.Combine(fullRoot, "pack");
        if (Directory.Exists(packDir))
        {
            try { PackDeckCount = Directory.EnumerateFiles(packDir, "*.ydk", SearchOption.TopDirectoryOnly).Count(); }
            catch { PackDeckCount = 0; }
        }

        CardBackPath ??= FindCardBackImage(fullRoot);

        string[] soundCandidates =
        [
            Path.Combine(fullRoot, "Sound"),
            Path.Combine(fullRoot, "sound"),
            Path.Combine(fullRoot, "Data", "Sound"),
        ];
        foreach (string dir in soundCandidates)
        {
            if (Directory.Exists(dir))
                AddUnique(_soundDirs, dir);
        }

        // 6. 玩家卡组（Deck/*.ydk）与 WindBot AI 卡组（兼容 MDPro3 / YGOPro / YGOMobile 小写 windbot/）
        string[] playerDeckDirs =
        [
            Path.Combine(fullRoot, "Deck"),
            Path.Combine(fullRoot, "deck"),
        ];
        foreach (string deckDir in playerDeckDirs.Distinct(s_pathComparer))
        {
            if (!Directory.Exists(deckDir))
                continue;

            var ydks = new List<string>();
            try
            {
                ydks.AddRange(Directory.EnumerateFiles(deckDir, "*.ydk", SearchOption.TopDirectoryOnly));
                foreach (string subDeckDir in Directory.EnumerateDirectories(deckDir))
                {
                    try { ydks.AddRange(Directory.EnumerateFiles(subDeckDir, "*.ydk", SearchOption.TopDirectoryOnly)); }
                    catch (UnauthorizedAccessException) { }
                    catch (IOException) { }
                }
                ydks.Sort(static (a, b) => string.Compare(Path.GetFileNameWithoutExtension(a), Path.GetFileNameWithoutExtension(b), StringComparison.OrdinalIgnoreCase));
            }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }

            foreach (string ydk in ydks)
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

        // 解析 YGOPro / YGOMobile bot.conf（DeckKey -> 显示名，精准映射 WindBot AI 名称与执行器）
        string botConfPath = File.Exists(Path.Combine(fullRoot, "bot.conf"))
            ? Path.Combine(fullRoot, "bot.conf")
            : Path.Combine(fullRoot, "conf", "bot.conf");
        Dictionary<string, string> botDisplayNames = ParseYgoProBotConf(botConfPath);

        string[] windbotDeckDirs =
        [
            Path.Combine(fullRoot, "Data", "Windbot", "Decks"),
            Path.Combine(fullRoot, "WindBot", "Decks"),
            Path.Combine(fullRoot, "WindBot", "decks"),
            Path.Combine(fullRoot, "windbot", "Decks"),
            Path.Combine(fullRoot, "windbot", "decks"),
            Path.Combine(fullRoot, "windbot"),
        ];
        foreach (string wbDir in windbotDeckDirs.Distinct(s_pathComparer))
        {
            if (!Directory.Exists(wbDir))
                continue;

            IEnumerable<string> ydks;
            try
            {
                ydks = Directory.EnumerateFiles(wbDir, "*.ydk", SearchOption.TopDirectoryOnly)
                    .OrderBy(static p => Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }

            foreach (string ydk in ydks)
            {
                string stem = Path.GetFileNameWithoutExtension(ydk).Trim();
                if (string.IsNullOrWhiteSpace(stem))
                    continue;

                string cleanLabel = stem.StartsWith("AI_", StringComparison.OrdinalIgnoreCase) ? stem[3..] : stem;
                string displayLabel = botDisplayNames.TryGetValue(cleanLabel, out string? botCnName) && !string.IsNullOrWhiteSpace(botCnName)
                    ? $"{botCnName} ({cleanLabel})"
                    : cleanLabel;

                var aiOption = new DeckOptionInfo(
                    $"ai:{stem}",
                    $"[WindBot] {displayLabel}",
                    "external_ai",
                    Path.GetFullPath(ydk),
                    cleanLabel);

                _botDecks.Add(aiOption);
                _playerDecks.Add(new DeckOptionInfo(
                    $"ai_preset:{stem}",
                    $"[预组] {displayLabel}",
                    "external_ai",
                    Path.GetFullPath(ydk),
                    cleanLabel));
            }
        }
    }

    private static Dictionary<string, string> ParseYgoProBotConf(string botConfPath)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(botConfPath))
            return map;

        try
        {
            string? pendingTitle = null;
            foreach (string rawLine in File.ReadLines(botConfPath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                if (line.StartsWith('!'))
                {
                    pendingTitle = line[1..].Trim();
                    continue;
                }

                if (pendingTitle is not null && line.Contains("Deck=", StringComparison.OrdinalIgnoreCase))
                {
                    int idx = line.IndexOf("Deck=", StringComparison.OrdinalIgnoreCase);
                    string rest = line[(idx + 5)..].TrimStart();
                    int end = rest.IndexOfAny([' ', '\t']);
                    string deckKey = (end >= 0 ? rest[..end] : rest).Trim().Trim('\'', '"');
                    if (!string.IsNullOrWhiteSpace(deckKey) &&
                        !deckKey.Equals("Lucky", StringComparison.OrdinalIgnoreCase) &&
                        !pendingTitle.StartsWith("随机-", StringComparison.Ordinal))
                    {
                        map.TryAdd(deckKey, pendingTitle);
                    }
                    pendingTitle = null;
                }
            }
        }
        catch
        {
            // 非法 bot.conf 静默降级
        }

        return map;
    }

    private void ScanExpansionsDirectory(string expDir)
    {
        if (!Directory.Exists(expDir))
            return;

        string ypkCdbCacheDir = Path.Combine(_tempWorkDir, "ypk-cdb-cache");
        try { Directory.CreateDirectory(ypkCdbCacheDir); } catch { }

        try
        {
            foreach (string cdb in Directory.EnumerateFiles(expDir, "*.cdb", SearchOption.TopDirectoryOnly)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                AddUnique(_databasePaths, cdb);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        string expScriptDir = Path.Combine(expDir, "script");
        if (Directory.Exists(expScriptDir))
            AddUnique(_scriptDirectories, expScriptDir);

        string expPicsDir = Path.Combine(expDir, "pics");
        if (Directory.Exists(expPicsDir))
            AddUnique(_artDirs, expPicsDir);

        try
        {
            foreach (string archive in Directory.EnumerateFiles(expDir, "*.*", SearchOption.TopDirectoryOnly)
                         .Where(static p => p.EndsWith(".ypk", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string fullArchive = Path.GetFullPath(archive);
                AddUnique(_scriptArchives, fullArchive);
                TryExtractArchiveCdbsAndIndexArt(fullArchive, ypkCdbCacheDir);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private void TryExtractArchiveCdbsAndIndexArt(string archivePath, string cacheDir)
    {
        try
        {
            FileInfo fi = new(archivePath);
            string archiveTag = $"{Path.GetFileNameWithoutExtension(archivePath)}_{fi.Length}";
            using ZipArchive zip = ZipFile.OpenRead(archivePath);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (entry.Length <= 0)
                    continue;

                if (entry.FullName.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase))
                {
                    string safeEntryName = Path.GetFileName(entry.FullName);
                    if (string.IsNullOrWhiteSpace(safeEntryName))
                        continue;

                    string outPath = Path.Combine(cacheDir, $"{archiveTag}_{safeEntryName}");
                    if (!File.Exists(outPath) || new FileInfo(outPath).Length != entry.Length)
                        entry.ExtractToFile(outPath, overwrite: true);

                    AddUnique(_databasePaths, outPath);
                }
                else if (TryParseArtCardCode(entry.FullName, out int code))
                {
                    _archiveArtIndex[code] = (archivePath, entry.FullName);
                }
            }
        }
        catch
        {
            // 非法或损坏的外部压缩包静默跳过，绝不阻断启动（Fail-Soft）
        }
    }

    private ZipArchive? GetOrOpenCachedArchiveLocked(string archivePath)
    {
        if (_disposed || string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
            return null;

        if (_openArtArchives.TryGetValue(archivePath, out ZipArchive? cached))
            return cached;

        try
        {
            ZipArchive opened = ZipFile.OpenRead(archivePath);
            _openArtArchives[archivePath] = opened;
            return opened;
        }
        catch
        {
            return null;
        }
    }

    private void IndexArchiveArtEntries(string archivePath)
    {
        try
        {
            lock (_zipLock)
            {
                ZipArchive? zip = GetOrOpenCachedArchiveLocked(archivePath);
                if (zip is null)
                    return;

                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (entry.Length > 0 && TryParseArtCardCode(entry.FullName, out int code))
                        _archiveArtIndex.TryAdd(code, (archivePath, entry.FullName));
                }
            }
        }
        catch
        {
        }
    }

    private string? TryResolveArchiveArt(int code)
    {
        if (_extractedArchiveArtCache.TryGetValue(code, out string? cached) && File.Exists(cached))
            return cached;

        if (!_archiveArtIndex.TryGetValue(code, out (string ArchivePath, string EntryFullName) hit))
            return null;

        try
        {
            string artCacheDir = Path.Combine(_tempWorkDir, "ypk-art-cache");
            Directory.CreateDirectory(artCacheDir);
            string ext = Path.GetExtension(hit.EntryFullName);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
            string outPath = Path.Combine(artCacheDir, $"{code}{ext}");

            lock (_zipLock)
            {
                ZipArchive? zip = GetOrOpenCachedArchiveLocked(hit.ArchivePath);
                ZipArchiveEntry? entry = zip?.GetEntry(hit.EntryFullName);
                if (entry is null)
                    return null;

                if (!File.Exists(outPath) || new FileInfo(outPath).Length != entry.Length)
                    entry.ExtractToFile(outPath, overwrite: true);
            }

            _extractedArchiveArtCache[code] = outPath;
            return outPath;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryParseArtCardCode(string entryFullName, out int code)
    {
        code = 0;
        string norm = entryFullName.Replace('\\', '/');
        string ext = Path.GetExtension(norm);
        if (!ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // 只匹配 pics/、Picture/Art/ 或根目录下的纯数字卡号图片
        bool inArtFolder = norm.StartsWith("pics/", StringComparison.OrdinalIgnoreCase) ||
                           norm.Contains("/pics/", StringComparison.OrdinalIgnoreCase) ||
                           norm.StartsWith("Picture/", StringComparison.OrdinalIgnoreCase) ||
                           !norm.Contains('/');
        if (!inArtFolder || norm.Contains("/thumbnail/", StringComparison.OrdinalIgnoreCase))
            return false;

        string stem = Path.GetFileNameWithoutExtension(norm);
        return int.TryParse(stem, out code) && code > 0;
    }

    private static string? FindCardBackImage(string fullRoot)
    {
        string[] directFiles =
        [
            Path.Combine(fullRoot, "textures", "cover.jpg"),
            Path.Combine(fullRoot, "textures", "cover.png"),
            Path.Combine(fullRoot, "textures", "cover2.jpg"),
            Path.Combine(fullRoot, "textures", "cover2.png"),
            Path.Combine(fullRoot, "Picture", "CardBack", "cover.png"),
            Path.Combine(fullRoot, "Picture", "CardBack", "cover.jpg"),
        ];
        foreach (string f in directFiles)
        {
            if (File.Exists(f))
                return Path.GetFullPath(f);
        }

        string cardBackDir = Path.Combine(fullRoot, "Picture", "CardBack");
        if (Directory.Exists(cardBackDir))
        {
            try
            {
                string? first = Directory.EnumerateFiles(cardBackDir)
                    .FirstOrDefault(static p =>
                        p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith(".webp", StringComparison.OrdinalIgnoreCase));
                if (first is not null)
                    return Path.GetFullPath(first);
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return null;
    }

    private static string DetectClientKind(string root)
    {
        if (Directory.Exists(Path.Combine(root, "Data", "locales")) ||
            Directory.Exists(Path.Combine(root, "Picture", "Art")))
            return "MDPro3";
        if (File.Exists(Path.Combine(root, "cards.cdb")) &&
            (Directory.Exists(Path.Combine(root, "scripts")) ||
             Directory.Exists(Path.Combine(root, "conf")) ||
             File.Exists(Path.Combine(root, "pics.zip")) ||
             File.Exists(Path.Combine(root, "pack.db.sql"))))
            return "YGOMobile";
        if (File.Exists(Path.Combine(root, "YGOPro.exe")) ||
            (File.Exists(Path.Combine(root, "cards.cdb")) && Directory.Exists(Path.Combine(root, "script")) && Directory.Exists(Path.Combine(root, "textures"))))
            return "YGOPro (标准客户端)";
        if (File.Exists(Path.Combine(root, "cards.cdb")) || Directory.Exists(Path.Combine(root, "pics")))
            return "YGOPro / YGOPro2";
        return "外部 BYOD 数据";
    }

    private static readonly StringComparer s_pathComparer =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

    private static readonly StringComparison s_pathComparison =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    private static void AddUnique(List<string> list, string path)
    {
        string full = Path.GetFullPath(path);
        if (!list.Any(existing => existing.Equals(full, s_pathComparison)))
            list.Add(full);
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

    /// <summary>
    /// 快速判断是否存在任意可读的外部卡库/扩展包目录（仅做轻量路径探测，不解析 ZIP 或 SQLite，供 Android 后台启动预检）。
    /// </summary>
    public static bool HasReadableExternalCandidate(string? explicitRoot, bool allowAutoDetect, string? extraExpansionsDir = null)
    {
        if (DetectExternalRoot(explicitRoot, allowAutoDetect) is not null)
            return true;

        if (!string.IsNullOrWhiteSpace(extraExpansionsDir) && Directory.Exists(extraExpansionsDir))
        {
            try
            {
                if (Directory.EnumerateFiles(extraExpansionsDir, "*.*", SearchOption.TopDirectoryOnly)
                    .Any(static p => p.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase) ||
                                     p.EndsWith(".ypk", StringComparison.OrdinalIgnoreCase) ||
                                     p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return false;
    }

    private static string? DetectExternalRoot(string? explicitRoot, bool allowAutoDetect)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            string norm = NormalizeSelectedRoot(explicitRoot);
            if (Directory.Exists(norm))
                return norm;
        }

        if (!allowAutoDetect)
            return null;

        string? envRoot = Environment.GetEnvironmentVariable("EGOPRO_EXTERNAL_DATA");
        string localAppDataYgoPro = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YGOPro");
        string[] candidates =
        [
            envRoot ?? string.Empty,
            Path.Combine(AppContext.BaseDirectory, "external_data"),
            Path.Combine(Directory.GetCurrentDirectory(), "external_data"),
            // Android 常见 BYOD / YGOMobile / YGOPro / MDPro3 共享存储路径
            "/storage/emulated/0/EgoPro/external_data",
            "/storage/emulated/0/YGOMobile",
            "/storage/emulated/0/ygocore",
            "/storage/emulated/0/YGOPro",
            "/storage/emulated/0/MDPro3",
            "/storage/emulated/0/Documents/YGOMobile",
            "/storage/emulated/0/Android/data/cn.garymb.ygomobile/files/ygocore",
            "/storage/emulated/0/Android/data/org.egopro.launcher/files/external_data",
            @"C:\Game\MDPro3",
            localAppDataYgoPro,
            @"C:\YGOPro",
            @"D:\YGOPro",
        ];

        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;
            try
            {
                if (!Directory.Exists(candidate))
                    continue;
                if (LooksLikeCardDataDir(candidate) && HasReadablePayload(candidate))
                    return Path.GetFullPath(candidate);
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return null;
    }

    /// <summary>
    /// 真实以只读模式打开文件并读取首字节，彻底规避 Android 11+ FUSE 上仅调用 <c>File.Exists()</c>（POSIX <c>stat</c>）
    /// 在未授予「所有文件访问权限」时产生假阳性的问题。
    /// </summary>
    public static bool CanOpenFileForRead(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        try
        {
            if (!File.Exists(path))
                return false;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length > 0)
                _ = fs.ReadByte();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool HasAnyReadableFile(string dir, string searchPattern = "*")
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            return false;

        try
        {
            int checkedCount = 0;
            foreach (string file in Directory.EnumerateFiles(dir, searchPattern, SearchOption.TopDirectoryOnly))
            {
                if (CanOpenFileForRead(file))
                    return true;
                if (++checkedCount >= 8)
                    break;
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        return false;
    }

    /// <summary>
    /// 校验目录内至少存在一个真正可 <c>open()+read()</c> 的游戏数据文件（排除 Android 11+ 未授予「所有文件访问权限」时
    /// 仅可见空子目录、媒体图片或 <c>stat()</c> 假阳性的情况）。
    /// </summary>
    public static bool HasReadablePayload(string dir, bool requireNonMediaPayload = false)
    {
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        bool strictNonMedia = requireNonMediaPayload || OperatingSystem.IsAndroid();
        try
        {
            string[] coreFiles =
            [
                Path.Combine(dir, "cards.cdb"),
                Path.Combine(dir, "pics.zip"),
                Path.Combine(dir, "scripts.zip"),
                Path.Combine(dir, "script.zip"),
                Path.Combine(dir, "Data", "script.zip"),
                Path.Combine(dir, "Data", "scripts.zip"),
                Path.Combine(dir, "scripts", "scripts.zip"),
                Path.Combine(dir, "scripts", "script.zip"),
                Path.Combine(dir, "Data", "locales", "zh-CN", "cards.cdb"),
                Path.Combine(dir, "Data", "locales", "zh-TW", "cards.cdb"),
                Path.Combine(dir, "Data", "locales", "en-US", "cards.cdb"),
                Path.Combine(dir, "Data", "locales", "ja-JP", "cards.cdb"),
                Path.Combine(dir, "locales", "zh-CN", "cards.cdb"),
                Path.Combine(dir, "locales", "zh-TW", "cards.cdb"),
                Path.Combine(dir, "locales", "en-US", "cards.cdb"),
                Path.Combine(dir, "locales", "ja-JP", "cards.cdb"),
            ];
            foreach (string core in coreFiles)
            {
                if (CanOpenFileForRead(core))
                    return true;
            }

            // 非媒体核心子目录：必须真正能打开其中的 .cdb / .ypk / .zip / .lua / .ydk 文件
            string[] dataSubDirs =
            [
                Path.Combine(dir, "expansions"),
                Path.Combine(dir, "Expansions"),
                Path.Combine(dir, "scripts"),
                Path.Combine(dir, "script"),
                Path.Combine(dir, "deck"),
                Path.Combine(dir, "Deck"),
            ];
            foreach (string sub in dataSubDirs)
            {
                if (HasAnyReadableFile(sub, "*"))
                    return true;
            }

            // 仅在桌面端允许纯松散卡图目录；Android 11+ Scoped Storage 下 pics/ 中的媒体图片即使无所有文件权限也可能被列举，严禁将其作为权限假阳性
            if (!strictNonMedia)
            {
                string[] mediaSubDirs =
                [
                    Path.Combine(dir, "pics"),
                    Path.Combine(dir, "Picture", "Art"),
                    Path.Combine(dir, "Picture", "Card"),
                ];
                foreach (string sub in mediaSubDirs)
                {
                    if (HasAnyReadableFile(sub, "*"))
                        return true;
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }

        return false;
    }

    public static bool LooksLikeCardDataDir(string dir) =>
        File.Exists(Path.Combine(dir, "cards.cdb")) ||
        File.Exists(Path.Combine(dir, "pics.zip")) ||
        File.Exists(Path.Combine(dir, "scripts.zip")) ||
        Directory.Exists(Path.Combine(dir, "Data")) ||
        Directory.Exists(Path.Combine(dir, "Picture")) ||
        Directory.Exists(Path.Combine(dir, "pics")) ||
        Directory.Exists(Path.Combine(dir, "scripts")) ||
        Directory.Exists(Path.Combine(dir, "conf")) ||
        Directory.Exists(Path.Combine(dir, "Expansions")) ||
        Directory.Exists(Path.Combine(dir, "expansions")) ||
        Directory.Exists(Path.Combine(dir, "Deck")) ||
        Directory.Exists(Path.Combine(dir, "deck"));
}
