using System.Collections.ObjectModel;
using System.Globalization;

namespace EgoPro.Backend.Spine;

/// <summary>
/// Pure C# BYOD metadata descriptor for one external Spine asset (card summon cut-in, VN portrait, or lobby wallpaper).
/// Contains zero Godot types and zero copyrighted assets.
/// </summary>
public sealed record SpineAssetDescriptor(
    string Key,
    int? CardId,
    string SkeletonPath,
    string AtlasPath,
    string TexturesBaseDirectory,
    bool IsBinary,
    IReadOnlyDictionary<string, string> ImageRemap,
    string SourceKind,
    string? PreferredAnimation = null,
    string? PreferredSkin = null,
    float Scale = 1.0f)
{
    private static readonly string[] FallbackImageExtensions = [".webp", ".png", ".jpg", ".jpeg", ".ktx"];

    /// <summary>
    /// Resolves an atlas page reference (commonly <c>*.png</c>) to an actual image file on disk (<c>*.webp</c>/<c>*.png</c>/etc.)
    /// using 4-tier fallback: explicit <see cref="ImageRemap"/> → exact path → extension swap → case-insensitive stem scan.
    /// </summary>
    public string? ResolveImageFilePath(string atlasPageName)
    {
        if (string.IsNullOrWhiteSpace(atlasPageName))
            return null;

        var normalizedPage = atlasPageName.Replace('\\', '/').Trim();
        var fileNameOnly = Path.GetFileName(normalizedPage);
        var atlasDir = Path.GetDirectoryName(AtlasPath) ?? TexturesBaseDirectory;

        // Tier 1: explicit remap from spine.toml [spine.img]
        if (ImageRemap.Count > 0)
        {
            if (TryLookupRemap(normalizedPage, out var mapped) ||
                TryLookupRemap(fileNameOnly, out mapped))
            {
                var resolved = TryResolveCandidatePath(mapped, TexturesBaseDirectory, atlasDir);
                if (resolved is not null)
                    return resolved;
            }
        }

        // Tier 2: direct relative/absolute path match
        var direct = TryResolveCandidatePath(normalizedPage, atlasDir, TexturesBaseDirectory);
        if (direct is not null)
            return direct;

        // Tier 3: swap extension (.png -> .webp / .png / .jpg ...)
        var stem = Path.GetFileNameWithoutExtension(fileNameOnly);
        var subDir = Path.GetDirectoryName(normalizedPage);
        foreach (var ext in FallbackImageExtensions)
        {
            var swapped = string.IsNullOrEmpty(subDir) ? stem + ext : Path.Combine(subDir, stem + ext);
            var resolved = TryResolveCandidatePath(swapped, atlasDir, TexturesBaseDirectory);
            if (resolved is not null)
                return resolved;
        }

        // Tier 4: case-insensitive stem scan inside atlas directory
        if (!string.IsNullOrWhiteSpace(atlasDir) && Directory.Exists(atlasDir))
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(atlasDir))
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), stem, StringComparison.OrdinalIgnoreCase) &&
                        IsSupportedImageExtension(Path.GetExtension(file)))
                    {
                        return Path.GetFullPath(file);
                    }
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private bool TryLookupRemap(string key, out string mapped)
    {
        if (ImageRemap.TryGetValue(key, out mapped!))
            return !string.IsNullOrWhiteSpace(mapped);

        foreach (var kv in ImageRemap)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                mapped = kv.Value;
                return !string.IsNullOrWhiteSpace(mapped);
            }
        }

        mapped = string.Empty;
        return false;
    }

    private static string? TryResolveCandidatePath(string candidate, string primaryBase, string secondaryBase)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return null;

        var clean = candidate.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar).Trim();
        if (Path.IsPathRooted(clean) && File.Exists(clean))
            return Path.GetFullPath(clean);

        if (!string.IsNullOrWhiteSpace(primaryBase))
        {
            var p1 = Path.Combine(primaryBase, clean);
            if (File.Exists(p1))
                return Path.GetFullPath(p1);
        }

        if (!string.IsNullOrWhiteSpace(secondaryBase) &&
            !string.Equals(secondaryBase, primaryBase, StringComparison.OrdinalIgnoreCase))
        {
            var p2 = Path.Combine(secondaryBase, clean);
            if (File.Exists(p2))
                return Path.GetFullPath(p2);
        }

        return null;
    }

    private static bool IsSupportedImageExtension(string ext)
    {
        foreach (var candidate in FallbackImageExtensions)
        {
            if (string.Equals(ext, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Lightweight zero-dependency TOML parser supporting both YGOPro3's <c>[[spine]]</c> + <c>[spine.img]</c>
/// array-of-tables format and keyed <c>[spine.&lt;id&gt;]</c> + <c>[spine.&lt;id&gt;.img]</c> tables.
/// </summary>
public static class SpineTomlParser
{
    private sealed class MutableEntry
    {
        public string Key = string.Empty;
        public string Skeleton = string.Empty;
        public string Atlas = string.Empty;
        public string? Animation;
        public string? Skin;
        public float Scale = 1.0f;
        public Dictionary<string, string> Img = new(StringComparer.OrdinalIgnoreCase);
    }

    public static List<SpineAssetDescriptor> ParseFile(string tomlPath, string texturesBaseDir)
    {
        if (string.IsNullOrWhiteSpace(tomlPath) || !File.Exists(tomlPath))
            return [];
        return Parse(File.ReadAllText(tomlPath), texturesBaseDir, "spine.toml");
    }

    public static List<SpineAssetDescriptor> Parse(
        string tomlContent,
        string texturesBaseDir,
        string sourceKind = "spine.toml")
    {
        var entries = new List<MutableEntry>();
        var keyedLookup = new Dictionary<string, MutableEntry>(StringComparer.OrdinalIgnoreCase);
        MutableEntry? current = null;
        var inImgTable = false;

        using var reader = new StringReader(tomlContent ?? string.Empty);
        string? rawLine;
        while ((rawLine = reader.ReadLine()) is not null)
        {
            var line = StripComment(rawLine).Trim();
            if (line.Length == 0)
                continue;

            // Array of tables: [[spine]]
            if (line.StartsWith("[[", StringComparison.Ordinal) && line.EndsWith("]]", StringComparison.Ordinal))
            {
                var header = line.Substring(2, line.Length - 4).Trim();
                if (string.Equals(header, "spine", StringComparison.OrdinalIgnoreCase))
                {
                    current = new MutableEntry();
                    entries.Add(current);
                    inImgTable = false;
                }
                else
                {
                    current = null;
                    inImgTable = false;
                }
                continue;
            }

            // Standard table: [spine.img] or [spine.<id>] or [spine.<id>.img]
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var header = line.Substring(1, line.Length - 2).Trim();
                if (string.Equals(header, "spine.img", StringComparison.OrdinalIgnoreCase))
                {
                    inImgTable = current is not null;
                    continue;
                }

                if (header.StartsWith("spine.", StringComparison.OrdinalIgnoreCase))
                {
                    var rest = header.Substring("spine.".Length);
                    if (rest.EndsWith(".img", StringComparison.OrdinalIgnoreCase))
                    {
                        var idKey = Unquote(rest.Substring(0, rest.Length - ".img".Length).Trim());
                        current = GetOrCreateKeyed(entries, keyedLookup, idKey);
                        inImgTable = true;
                        continue;
                    }

                    var tableKey = Unquote(rest.Trim());
                    current = GetOrCreateKeyed(entries, keyedLookup, tableKey);
                    inImgTable = false;
                    continue;
                }

                current = null;
                inImgTable = false;
                continue;
            }

            if (current is null)
                continue;

            if (!TrySplitKeyValue(line, out var rawKey, out var rawVal))
                continue;

            var key = Unquote(rawKey.Trim());
            var val = Unquote(rawVal.Trim());

            if (inImgTable)
            {
                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(val))
                    current.Img[key] = val;
                continue;
            }

            if (string.Equals(key, "id", StringComparison.OrdinalIgnoreCase))
                current.Key = val;
            else if (string.Equals(key, "skeleton", StringComparison.OrdinalIgnoreCase))
                current.Skeleton = val;
            else if (string.Equals(key, "atlas", StringComparison.OrdinalIgnoreCase))
                current.Atlas = val;
            else if (string.Equals(key, "animation", StringComparison.OrdinalIgnoreCase))
                current.Animation = val;
            else if (string.Equals(key, "skin", StringComparison.OrdinalIgnoreCase))
                current.Skin = val;
            else if (string.Equals(key, "scale", StringComparison.OrdinalIgnoreCase) &&
                     float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedScale) &&
                     parsedScale > 0f)
                current.Scale = parsedScale;
        }

        var results = new List<SpineAssetDescriptor>(entries.Count);
        var normalizedBase = string.IsNullOrWhiteSpace(texturesBaseDir) ? string.Empty : Path.GetFullPath(texturesBaseDir);

        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.Key) ||
                string.IsNullOrWhiteSpace(e.Skeleton) ||
                string.IsNullOrWhiteSpace(e.Atlas))
            {
                continue;
            }

            var skelPath = ResolvePath(normalizedBase, e.Skeleton);
            var atlasPath = ResolvePath(normalizedBase, e.Atlas);
            var isBinary = skelPath.EndsWith(".skel", StringComparison.OrdinalIgnoreCase)
                || skelPath.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase);
            int? cardId = int.TryParse(e.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedId) && parsedId > 0
                ? parsedId
                : null;

            results.Add(new SpineAssetDescriptor(
                Key: e.Key,
                CardId: cardId,
                SkeletonPath: skelPath,
                AtlasPath: atlasPath,
                TexturesBaseDirectory: normalizedBase,
                IsBinary: isBinary,
                ImageRemap: new ReadOnlyDictionary<string, string>(e.Img),
                SourceKind: sourceKind,
                PreferredAnimation: e.Animation,
                PreferredSkin: e.Skin,
                Scale: e.Scale));
        }

        return results;
    }

    private static MutableEntry GetOrCreateKeyed(
        List<MutableEntry> list,
        Dictionary<string, MutableEntry> lookup,
        string key)
    {
        if (!lookup.TryGetValue(key, out var entry))
        {
            entry = new MutableEntry { Key = key };
            lookup[key] = entry;
            list.Add(entry);
        }
        return entry;
    }

    private static string ResolvePath(string baseDir, string relOrAbs)
    {
        var clean = relOrAbs.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar).Trim();
        if (Path.IsPathRooted(clean) || string.IsNullOrWhiteSpace(baseDir))
            return clean;
        return Path.GetFullPath(Path.Combine(baseDir, clean));
    }

    private static string StripComment(string line)
    {
        var inDouble = false;
        var inSingle = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '\\' && inDouble && i + 1 < line.Length)
            {
                i++;
                continue;
            }
            if (ch == '"' && !inSingle) inDouble = !inDouble;
            else if (ch == '\'' && !inDouble) inSingle = !inSingle;
            else if (ch == '#' && !inDouble && !inSingle)
                return line.Substring(0, i);
        }
        return line;
    }

    private static bool TrySplitKeyValue(string line, out string key, out string val)
    {
        var inDouble = false;
        var inSingle = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '\\' && inDouble && i + 1 < line.Length)
            {
                i++;
                continue;
            }
            if (ch == '"' && !inSingle) inDouble = !inDouble;
            else if (ch == '\'' && !inDouble) inSingle = !inSingle;
            else if (ch == '=' && !inDouble && !inSingle)
            {
                key = line.Substring(0, i);
                val = line.Substring(i + 1);
                return true;
            }
        }
        key = string.Empty;
        val = string.Empty;
        return false;
    }

    private static string Unquote(string s)
    {
        if (s.Length >= 2)
        {
            if (s[0] == '"' && s[^1] == '"')
                return s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            if (s[0] == '\'' && s[^1] == '\'')
                return s.Substring(1, s.Length - 2);
        }
        return s;
    }
}

/// <summary>
/// Pure C# BYOD catalog indexing all external Spine assets discovered from <c>config/spine.toml</c>,
/// <c>textures/spine/&lt;id&gt;/</c>, <c>mods/&lt;id&gt;/assets/spine/</c>, or developer-mounted BYOD roots.
/// </summary>
public sealed class SpineAssetCatalog
{
    public static SpineAssetCatalog Empty { get; } = new();

    private readonly Dictionary<string, SpineAssetDescriptor> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, SpineAssetDescriptor> _byCardId = new();
    private readonly List<SpineAssetDescriptor> _ordered = new();
    private readonly List<string> _scannedRoots = new();

    public int Count => _ordered.Count;
    public IReadOnlyList<SpineAssetDescriptor> Entries => _ordered;
    public IReadOnlyList<string> ScannedRoots => _scannedRoots;

    public bool TryGetByKey(string key, out SpineAssetDescriptor? descriptor)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            descriptor = null;
            return false;
        }
        return _byKey.TryGetValue(key.Trim(), out descriptor);
    }

    public bool TryGetByCardId(int cardId, int alias, out SpineAssetDescriptor? descriptor)
    {
        if (cardId > 0 && _byCardId.TryGetValue(cardId, out descriptor))
            return true;
        if (alias > 0 && _byCardId.TryGetValue(alias, out descriptor))
            return true;
        descriptor = null;
        return false;
    }

    public bool TryGetByCardId(int cardId, out SpineAssetDescriptor? descriptor)
        => TryGetByCardId(cardId, 0, out descriptor);

    /// <summary>
    /// Resolves a VN / character portrait Spine asset by character key (exact key, <c>chara_</c>/<c>vn_</c>/<c>portrait_</c> prefix),
    /// gracefully falling back to the character's bound <paramref name="primaryCardId"/> when available.
    /// </summary>
    public bool TryGetByCharacterKey(string? characterKey, int primaryCardId, out SpineAssetDescriptor? descriptor)
    {
        if (!string.IsNullOrWhiteSpace(characterKey))
        {
            var key = characterKey.Trim();
            if (_byKey.TryGetValue(key, out descriptor))
                return true;
            if (_byKey.TryGetValue("chara_" + key, out descriptor))
                return true;
            if (_byKey.TryGetValue("vn_" + key, out descriptor))
                return true;
            if (_byKey.TryGetValue("portrait_" + key, out descriptor))
                return true;
        }

        if (primaryCardId > 0 && TryGetByCardId(primaryCardId, 0, out descriptor))
            return true;

        descriptor = null;
        return false;
    }

    public bool HasCard(int cardId, int alias = 0)
        => (cardId > 0 && _byCardId.ContainsKey(cardId)) || (alias > 0 && _byCardId.ContainsKey(alias));

    public void Register(SpineAssetDescriptor descriptor, bool overwrite = false)
    {
        if (string.IsNullOrWhiteSpace(descriptor.Key))
            return;

        if (_byKey.ContainsKey(descriptor.Key))
        {
            if (!overwrite)
                return;
            var idx = _ordered.FindIndex(d => string.Equals(d.Key, descriptor.Key, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _ordered[idx] = descriptor;
        }
        else
        {
            _ordered.Add(descriptor);
        }

        _byKey[descriptor.Key] = descriptor;
        if (descriptor.CardId is { } cid && cid > 0)
            _byCardId[cid] = descriptor;
    }

    /// <summary>
    /// Scans a BYOD root directory (supporting YGOPro3 layout <c>config/spine.toml</c> + <c>textures/spine/</c>,
    /// standalone <c>spine.toml</c>, and raw subdirectory layout <c>&lt;id&gt;/*.json + *.atlas</c>).
    /// </summary>
    public int ScanRoot(string rootDir, bool overwrite = false)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
            return 0;

        var fullRoot = Path.GetFullPath(rootDir);
        if (!_scannedRoots.Contains(fullRoot, StringComparer.OrdinalIgnoreCase))
            _scannedRoots.Add(fullRoot);

        var added = 0;

        // 1) Check YGOPro3-style config/spine.toml + textures/spine/
        var configToml = Path.Combine(fullRoot, "config", "spine.toml");
        var texturesSpineDir = Path.Combine(fullRoot, "textures", "spine");
        if (File.Exists(configToml))
        {
            var baseDir = Directory.Exists(texturesSpineDir) ? texturesSpineDir : fullRoot;
            added += LoadTomlInternal(configToml, baseDir, "spine.toml", overwrite);
        }

        // 2) Check root-level spine.toml
        var rootToml = Path.Combine(fullRoot, "spine.toml");
        if (File.Exists(rootToml))
        {
            var baseDir = Directory.Exists(texturesSpineDir)
                ? texturesSpineDir
                : (Directory.Exists(Path.Combine(fullRoot, "spine")) ? Path.Combine(fullRoot, "spine") : fullRoot);
            added += LoadTomlInternal(rootToml, baseDir, "spine.toml", overwrite);
        }

        // 3) Directory scan fallback for raw BYOD folders / mods without spine.toml
        string[] candidateSubDirs =
        [
            texturesSpineDir,
            Path.Combine(fullRoot, "spine"),
            Path.Combine(fullRoot, "spine", "characters"),
            Path.Combine(fullRoot, "assets", "spine"),
            Path.Combine(fullRoot, "assets", "spine", "characters"),
            Path.Combine(fullRoot, "MonsterCutin"),
            fullRoot,
        ];

        foreach (var dir in candidateSubDirs)
        {
            if (Directory.Exists(dir))
                added += ScanLooseDirectory(dir, "directory_scan", overwrite);
        }

        // 4) Open Mod layout: mods/<mod_id>/assets/spine/ or mods/<mod_id>/spine/ (plus optional spine.toml)
        var modsDir = Path.Combine(fullRoot, "mods");
        if (Directory.Exists(modsDir))
        {
            try
            {
                foreach (var modDir in Directory.EnumerateDirectories(modsDir))
                {
                    var modToml = Path.Combine(modDir, "assets", "spine", "spine.toml");
                    var modAssetsSpine = Path.Combine(modDir, "assets", "spine");
                    if (File.Exists(modToml))
                        added += LoadTomlInternal(modToml, modAssetsSpine, "mod_toml", overwrite: true);

                    if (Directory.Exists(modAssetsSpine))
                        added += ScanLooseDirectory(modAssetsSpine, "mod_spine", overwrite: true);

                    var modAssetsChars = Path.Combine(modAssetsSpine, "characters");
                    if (Directory.Exists(modAssetsChars))
                        added += ScanLooseDirectory(modAssetsChars, "mod_spine_chara", overwrite: true);

                    var modPlainSpine = Path.Combine(modDir, "spine");
                    if (Directory.Exists(modPlainSpine))
                        added += ScanLooseDirectory(modPlainSpine, "mod_spine", overwrite: true);
                }
            }
            catch
            {
            }
        }

        return added;
    }

    public static SpineAssetCatalog Discover(
        string? externalRoot,
        IEnumerable<string>? extraRoots = null,
        bool allowDevExternalAutoDetect = true)
    {
        var catalog = new SpineAssetCatalog();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryScan(string? dir, bool overwrite = false)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return;
            var full = Path.GetFullPath(dir);
            if (!visited.Add(full))
                return;
            try { catalog.ScanRoot(full, overwrite); }
            catch { }
        }

        // Priority 1: Explicit env override EGOPRO_SPINE_DIR
        TryScan(Environment.GetEnvironmentVariable("EGOPRO_SPINE_DIR"));

        // Priority 2: Mounted BYOD external root
        TryScan(externalRoot);

        // Priority 3: Extra roots (e.g., portable external_data/, project mods/<id>/assets/spine/)
        if (extraRoots is not null)
        {
            foreach (var r in extraRoots)
                TryScan(r);
        }

        // Priority 4: Local developer BYOD test directories (gitignored, never bundled)
        if (allowDevExternalAutoDetect)
        {
            string[] probeBases =
            [
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory,
            ];
            foreach (var probe in probeBases)
            {
                var cur = probe;
                for (var depth = 0; depth < 6 && !string.IsNullOrWhiteSpace(cur); depth++)
                {
                    TryScan(Path.Combine(cur, "external_data", "spine"));
                    TryScan(Path.Combine(cur, ".external", "YGOPro3_Spine"));
                    var parent = Directory.GetParent(cur);
                    cur = parent?.FullName ?? string.Empty;
                }
            }
        }

        return catalog;
    }

    private int LoadTomlInternal(string tomlPath, string texturesBaseDir, string sourceKind, bool overwrite)
    {
        var parsed = SpineTomlParser.ParseFile(tomlPath, texturesBaseDir);
        var added = 0;
        foreach (var item in parsed)
        {
            if (!File.Exists(item.SkeletonPath) || !File.Exists(item.AtlasPath))
                continue;
            var before = _ordered.Count;
            Register(item, overwrite);
            if (_ordered.Count > before)
                added++;
        }
        return added;
    }

    private int ScanLooseDirectory(string dir, string sourceKind, bool overwrite)
    {
        var added = 0;
        try
        {
            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                var folderName = Path.GetFileName(sub);
                if (string.IsNullOrWhiteSpace(folderName) || folderName.StartsWith('.'))
                    continue;
                if (!overwrite && _byKey.ContainsKey(folderName))
                    continue;

                var atlas = FindFirstFile(sub, ".atlas");
                if (atlas is null)
                    continue;

                var skel = FindFirstFile(sub, ".skel")
                    ?? FindFirstFile(sub, ".json");
                if (skel is null)
                    continue;

                var isBinary = skel.EndsWith(".skel", StringComparison.OrdinalIgnoreCase);
                int? cardId = int.TryParse(folderName, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cid) && cid > 0
                    ? cid
                    : null;

                var desc = new SpineAssetDescriptor(
                    Key: folderName,
                    CardId: cardId,
                    SkeletonPath: Path.GetFullPath(skel),
                    AtlasPath: Path.GetFullPath(atlas),
                    TexturesBaseDirectory: Path.GetFullPath(sub),
                    IsBinary: isBinary,
                    ImageRemap: ReadOnlyDictionary<string, string>.Empty,
                    SourceKind: sourceKind);

                var before = _ordered.Count;
                Register(desc, overwrite);
                if (_ordered.Count > before)
                    added++;
            }
        }
        catch
        {
        }
        return added;
    }

    private static string? FindFirstFile(string dir, string extension)
    {
        foreach (var file in Directory.EnumerateFiles(dir))
        {
            if (file.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                return file;
        }
        return null;
    }
}
