using System.Text;
using EraScript.Semantics;

namespace EgoPro.Backend;

public sealed record ErcSaveResult(
    bool Success,
    string SavedFilePath,
    string Message,
    IReadOnlyList<ErcDiagnosticItem> Diagnostics);

/// <summary>
/// 纯 C# <c>.erc</c> 角色编辑器工作区管理服务（零 Godot 耦合）：
/// <list type="bullet">
///   <item>按 <c>characters/&lt;category&gt;/&lt;key&gt;.erc</c> 归类组织角色配置，同时兼容单文件多角色与 <c>mods/*/data/</c> 只读扫描；</item>
///   <item>保存前自动执行 <see cref="ErcCharacterCodec.ValidateRecord"/> 编译期静态校验，防止写入语法损坏文件；</item>
///   <item>自动同步导出 <c>schemas/chara_talents.erc</c>，并将角色绑定的卡号性别实时同步至 <see cref="EraMonsterGenderRegistry"/>。</item>
/// </list>
/// </summary>
public sealed class ErcCharacterWorkspaceService
{
    private readonly object _sync = new();
    private readonly EraMonsterGenderRegistry _monsterGenders;
    private readonly EgoProWorkspaceLocator? _workspace;
    private string _writableDataRoot;
    private readonly List<ErcCharacterRecord> _characters = [];
    private readonly List<EraTalentDefinition> _customTalents = [];
    private readonly Dictionary<string, IReadOnlyList<ErcDiagnosticItem>> _fileDiagnostics = new(StringComparer.OrdinalIgnoreCase);

    public ErcCharacterWorkspaceService(
        string writableDataRoot,
        EraMonsterGenderRegistry monsterGenders,
        EgoProWorkspaceLocator? workspace = null)
    {
        _writableDataRoot = Path.GetFullPath(writableDataRoot);
        _monsterGenders = monsterGenders;
        _workspace = workspace;
        ReloadAll();
    }

    public string WritableDataRoot
    {
        get { lock (_sync) return _writableDataRoot; }
    }

    public string CharactersRoot
    {
        get { lock (_sync) return Path.Combine(_writableDataRoot, "characters"); }
    }

    public string TalentSchemaFilePath
    {
        get { lock (_sync) return Path.Combine(_writableDataRoot, "schemas", "chara_talents.erc"); }
    }

    public IReadOnlyList<EraTalentDefinition> CustomTalents
    {
        get { lock (_sync) return [.. _customTalents]; }
    }

    public IReadOnlyList<ErcCharacterRecord> GetAllCharacters()
    {
        lock (_sync)
            return _characters.Select(static c => c.Clone()).ToList();
    }

    public ErcCharacterRecord? FindByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;
        lock (_sync)
        {
            var hit = _characters.FirstOrDefault(c => string.Equals(c.Key, key.Trim(), StringComparison.Ordinal));
            return hit?.Clone();
        }
    }

    /// <summary>
    /// 切换自定义外部工程或 <c>data/</c> 目录（若传入工程根目录含 <c>data/</c> 子目录或 <c>egopro.project.json</c>，自动定位到其 <c>data/</c>）。
    /// </summary>
    public void SetCustomDataDirectory(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return;

        string full = Path.GetFullPath(targetPath.Trim());
        if (File.Exists(Path.Combine(full, EgoProWorkspaceLocator.ManifestFileName)) ||
            Directory.Exists(Path.Combine(full, "data")))
        {
            full = Path.Combine(full, "data");
        }

        lock (_sync)
        {
            _writableDataRoot = full;
        }
        ReloadAll();
    }

    public int ReloadAll()
    {
        lock (_sync)
        {
            _characters.Clear();
            _customTalents.Clear();
            _fileDiagnostics.Clear();

            var candidateFiles = new List<(string FullPath, bool ReadOnlyMod)>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void CollectErcFrom(string dir, bool readOnlyMod)
            {
                if (!Directory.Exists(dir))
                    return;
                foreach (string f in Directory.EnumerateFiles(dir, "*.erc", SearchOption.AllDirectories)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string full = Path.GetFullPath(f);
                    if (seenPaths.Add(full))
                        candidateFiles.Add((full, readOnlyMod));
                }
            }

            CollectErcFrom(_writableDataRoot, readOnlyMod: false);

            if (_workspace is not null)
            {
                foreach (string df in _workspace.EnumerateDataFiles())
                {
                    if (!df.EndsWith(".erc", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string full = Path.GetFullPath(df);
                    if (seenPaths.Add(full))
                    {
                        bool isInsideWritable = IsWritable(full);
                        candidateFiles.Add((full, ReadOnlyMod: !isInsideWritable));
                    }
                }
            }

            // Pass 1: Discover custom `talent` definitions across all .erc files
            var builtInKeys = ErcCharacterSchemaCatalog.Talents
                .Select(static t => t.Key)
                .ToHashSet(StringComparer.Ordinal);
            var seenCustomTalent = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (path, _) in candidateFiles)
            {
                try
                {
                    string src = File.ReadAllText(path, Encoding.UTF8);
                    foreach (var td in ErcCharacterCodec.ParseCustomTalentsFromSource(src, path))
                    {
                        if (!builtInKeys.Contains(td.Key) && seenCustomTalent.Add(td.Key))
                            _customTalents.Add(td);
                    }
                }
                catch
                {
                }
            }

            // 工作台以当前编辑目录为准。外部定义只补充可参考和复制的角色。
            var byKey = new Dictionary<string, ErcCharacterRecord>(StringComparer.Ordinal);
            foreach (var (path, readOnlyMod) in candidateFiles)
            {
                try
                {
                    string src = File.ReadAllText(path, Encoding.UTF8);
                    var (parsed, diags) = ErcCharacterCodec.ParseCharactersFromSource(src, path, _customTalents, readOnlyMod);
                    if (diags.Count > 0)
                        _fileDiagnostics[path] = diags;
                    foreach (var c in parsed)
                    {
                        if (readOnlyMod && byKey.TryGetValue(c.Key, out var current) && !current.IsReadOnlyModSource)
                            continue;
                        byKey[c.Key] = c;
                    }
                }
                catch (Exception ex)
                {
                    _fileDiagnostics[path] =
                    [
                        new ErcDiagnosticItem("IO001", "Error", 1, 1, $"读取文件失败：{ex.Message}"),
                    ];
                }
            }

            var categoryOrder = ErcCharacterSchemaCatalog.CharacterCategories
                .Select((c, idx) => (c.Key, idx))
                .ToDictionary(static x => x.Key, static x => x.idx, StringComparer.OrdinalIgnoreCase);

            _characters.AddRange(byKey.Values
                .OrderBy(c => categoryOrder.TryGetValue(c.Category, out int ord) ? ord : 99)
                .ThenBy(static c => c.Id <= 0 ? int.MaxValue : c.Id)
                .ThenBy(static c => c.Key, StringComparer.Ordinal));

            SyncCharacterCardGendersLocked();
            return _characters.Count;
        }
    }

    public ErcCharacterRecord CreateNewDraft(string category = "card_spirit", string? preferredKey = null)
    {
        lock (_sync)
        {
            string catKey = ErcCharacterSchemaCatalog.GetCharacterCategory(category).Key;
            int nextId = NextAvailableIdLocked();
            string baseKey = !string.IsNullOrWhiteSpace(preferredKey) ? preferredKey.Trim() : $"chara_{nextId}";
            string uniqueKey = MakeUniqueKeyLocked(baseKey);
            var catMeta = ErcCharacterSchemaCatalog.GetCharacterCategory(catKey);

            var draft = new ErcCharacterRecord
            {
                Key = uniqueKey,
                Id = nextId,
                Category = catKey,
                Name = $"新{catMeta.Label}{nextId}",
                CallName = "",
                Title = $"{catMeta.Label}档案",
                Gender = EraGender.Genderless,
                HeightCm = 162,
                Origin = "原创篇章",
                ColorHex = catMeta.AccentHex,
                Bio = "使用 .erc 角色编辑器创建的原创角色档案。",
                InitialFavor = 0,
            };

            if (catKey == "card_spirit")
                draft.BoolTalents.Add("card_spirit");
            else if (catKey == "partner")
                draft.BoolTalents.Add("tag_partner");

            draft.GradedTalents["duel_rank"] = 1;
            draft.Abilities["duel_skill"] = 2;
            draft.Abilities["communication"] = 1;
            draft.Schedule["morning"] = "duel_plaza";
            draft.Schedule["afternoon"] = "card_shop";
            draft.Schedule["evening"] = "starlight_cafe";
            draft.Schedule["night"] = "player_room";

            return draft;
        }
    }

    public ErcCharacterRecord? DuplicateCharacter(string sourceKey)
    {
        lock (_sync)
        {
            var src = _characters.FirstOrDefault(c => string.Equals(c.Key, sourceKey, StringComparison.Ordinal));
            if (src is null)
                return null;

            var copy = src.Clone();
            copy.SourceFilePath = "";
            copy.IsReadOnlyModSource = false;
            copy.IsSharedMultiBlockFile = false;
            copy.Id = NextAvailableIdLocked();
            copy.Key = MakeUniqueKeyLocked($"{src.Key}_copy");
            copy.Name = $"{src.Name} (副本)";
            return copy;
        }
    }

    private bool IsWritable(string file)
    {
        string relative = Path.GetRelativePath(_writableDataRoot, file);
        return !Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public ErcSaveResult SaveCharacter(ErcCharacterRecord record, string? previousKey = null, string? previousFilePath = null)
    {
        lock (_sync)
        {
            var diags = ErcCharacterCodec.ValidateRecord(record, _customTalents);
            if (diags.Any(static d => d.IsError))
            {
                string firstErr = diags.First(static d => d.IsError).Message;
                return new ErcSaveResult(false, "", $"校验未通过：{firstErr}", diags);
            }

            if (string.IsNullOrWhiteSpace(previousFilePath) && !string.IsNullOrWhiteSpace(record.SourceFilePath))
            {
                previousFilePath = record.SourceFilePath;
                previousKey ??= record.Key;
            }

            // Reject accidental collision with another existing character when renaming Key
            if (!string.Equals(previousKey, record.Key, StringComparison.OrdinalIgnoreCase) &&
                _characters.Any(c => string.Equals(c.Key, record.Key, StringComparison.OrdinalIgnoreCase)))
            {
                var dupDiag = new ErcDiagnosticItem("ERA228", "Error", 1, 1, $"角色标识 '{record.Key}' 已存在于工作区中，请更换唯一标识。");
                return new ErcSaveResult(false, "", dupDiag.Message, [dupDiag, .. diags]);
            }

            string catKey = ErcCharacterSchemaCatalog.GetCharacterCategory(record.Category).Key;
            record.Category = catKey;

            string? previous = string.IsNullOrWhiteSpace(previousFilePath) ? null : Path.GetFullPath(previousFilePath);
            string targetFile = Path.Combine(_writableDataRoot, "characters", catKey, $"{record.Key}.erc");
            string content = ErcCharacterCodec.EmitSource(record);
            bool shared = false;
            try
            {
                if (previous is not null)
                {
                    if (!IsWritable(previous) || record.IsReadOnlyModSource)
                        return new(false, "", "该文件属于只读项目。请先复制角色，或切换到对应的编辑范围。", diags);
                    if (!File.Exists(previous)) return new(false, "", "原角色文件已移动，请重新加载。", diags);
                    string original = File.ReadAllText(previous, Encoding.UTF8);
                    var parsed = ErcCharacterCodec.ParseCharactersFromSource(original, previous, _customTalents);
                    var before = parsed.Characters.FirstOrDefault(c => c.Key == (previousKey ?? record.Key));
                    if (before is null) return new(false, "", "原文件中没有找到该角色，请重新加载。", diags);
                    shared = before.IsSharedMultiBlockFile;
                    if (shared || (before.Category == record.Category && before.Key == record.Key))
                        targetFile = previous;
                    content = ErcCharacterDocument.Update(original, previous, before, record);
                }
                bool moved = !string.Equals(previous, targetFile, StringComparison.OrdinalIgnoreCase);
                if (moved && File.Exists(targetFile))
                    return new(false, "", "目标文件已存在，未覆盖该文件。", diags);
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                EnsureTalentSchemaExportedLocked();
                ErcDocumentFile.Write(targetFile, content);
                if (moved && previous is not null && !shared) File.Delete(previous);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return new(false, "", $"角色保存失败：{ex.Message}", diags);
            }

            record.SourceFilePath = targetFile;
            record.IsReadOnlyModSource = false;
            record.IsSharedMultiBlockFile = shared;

            ReloadAll();
            return new ErcSaveResult(true, targetFile, $"已保存 {record.Name} ({record.Key}.erc) 并热更新怪兽性别联动", diags);
        }
    }

    public (bool Success, string Message) DeleteCharacter(string key)
    {
        lock (_sync)
        {
            var hit = _characters.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.Ordinal));
            if (hit is null)
                return (false, $"未找到角色 '{key}'。");
            if (hit.IsReadOnlyModSource)
                return (false, $"角色 '{hit.Name}' 来自只读外部 Mod 目录，无法直接删除原文件。");
            if (hit.IsSharedMultiBlockFile)
                return (false, $"角色 '{hit.Name}' 位于多实体合集文件（{Path.GetFileName(hit.SourceFilePath)}），请先复制为独立文件后再清理合集。");

            if (!string.IsNullOrWhiteSpace(hit.SourceFilePath) && File.Exists(hit.SourceFilePath))
            {
                File.Delete(hit.SourceFilePath);
            }

            ReloadAll();
            return (true, $"已删除角色档案 {hit.Name} ({key})。");
        }
    }

    public string ExportTalentSchemaFile()
    {
        lock (_sync)
        {
            EnsureTalentSchemaExportedLocked();
            return Path.Combine(_writableDataRoot, "schemas", "chara_talents.erc");
        }
    }

    private void EnsureTalentSchemaExportedLocked()
    {
        string schemaDir = Path.Combine(_writableDataRoot, "schemas");
        Directory.CreateDirectory(schemaDir);
        string schemaPath = Path.Combine(schemaDir, "chara_talents.erc");
        if (!File.Exists(schemaPath))
        {
            File.WriteAllText(
                schemaPath,
                ErcCharacterSchemaCatalog.EmitStandardTalentSchemaErc(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }

    private void SyncCharacterCardGendersLocked()
    {
        if (_workspace is not null)
            _monsterGenders.ReloadFromDataFiles(_workspace.EnumerateDataFiles());

        foreach (var c in _characters)
        {
            if (!c.SyncMonsterGender || c.CardCodes.Count == 0)
                continue;
            foreach (int code in c.CardCodes)
            {
                if (code > 0)
                    _monsterGenders.SetMonsterGenderOverride(code, c.Gender);
            }
        }
    }

    private int NextAvailableIdLocked()
    {
        int max = 1000;
        foreach (var c in _characters)
        {
            if (c.Id > max)
                max = c.Id;
        }
        return max + 1;
    }

    private string MakeUniqueKeyLocked(string rawBase)
    {
        string clean = new string(rawBase.Select(static ch => char.IsAsciiLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray()).Trim('_');
        if (string.IsNullOrEmpty(clean) || char.IsAsciiDigit(clean[0]))
            clean = "chara_" + clean;
        if (string.Equals(clean, "player", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(clean, "self", StringComparison.OrdinalIgnoreCase))
            clean = "npc_" + clean;

        if (!_characters.Any(c => string.Equals(c.Key, clean, StringComparison.OrdinalIgnoreCase)))
            return clean;

        for (int n = 2; n < 10000; n++)
        {
            string cand = $"{clean}_{n}";
            if (!_characters.Any(c => string.Equals(c.Key, cand, StringComparison.OrdinalIgnoreCase)))
                return cand;
        }

        return $"{clean}_{Guid.NewGuid().ToString("N")[..6]}";
    }
}
