using EgoPro.Cards;

namespace EgoPro.Duel;

/// <summary>按输入次序与来源对应。Count 为本库可构筑张数，Added 为本次合并新增的卡号数。</summary>
public sealed record LocalCardReport(string Status, int Count, int Added);

/// <summary>工坊的一次只读导入。只保留首份卡文和各卡号的有效图片来源。</summary>
public sealed class LocalCardCollection
{
    private const int MaxSources = 16;
    private const int MaxCards = 100_000;
    private const int MaxCharacters = 32 * 1024 * 1024;
    private readonly StringComparer _paths;

    public IReadOnlyList<CardData> Cards { get; }
    public IReadOnlyList<LocalCardReport> Reports { get; }
    // 每个有效来源占一位，避免为每张卡重复分配一组目录。
    private readonly Dictionary<int, int> _owners = [];
    // 同号卡在不同发行批次可能新增系列。保留各桌面客户端确认时的系列值，禁止跨库拼接。
    private readonly Dictionary<int, Dictionary<int, long>> _series = [];
    private readonly List<IReadOnlyList<string>> _folders = [];

    private LocalCardCollection(List<CardData> cards, LocalCardReport[] reports, StringComparer paths)
    {
        Cards = cards.AsReadOnly();
        Reports = Array.AsReadOnly(reports);
        _paths = paths;
    }

    /// <summary>指定 readDocument 时仅接受 Android 授权文档，不回退到本机文件系统。</summary>
    public static LocalCardCollection Load(IReadOnlyList<(string Client, string Path)> sources, CancellationToken token,
        Func<string, CancellationToken, byte[]>? readDocument = null)
    {
        token.ThrowIfCancellationRequested();
        var merged = new List<CardData>();
        var reports = new LocalCardReport[sources.Count];
        var paths = readDocument == null && OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var result = new LocalCardCollection(merged, reports, paths);
        var seen = new Dictionary<string, int>(paths);
        int remaining = MaxCharacters;
        for (int i = 0; i < reports.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (i >= MaxSources)
            {
                reports[i] = new("limit", 0, 0);
                continue;
            }
            try
            {
                var (client, path) = sources[i];
                var source = readDocument == null
                    ? LocalCardSource.Resolve(path, client)
                    : LocalCardSource.ResolveDocument(path, client);
                string key = readDocument == null ? source.Database : Uri.UnescapeDataString(source.Database);
                if (!seen.TryAdd(key, 0))
                {
                    reports[i] = new("duplicate", seen[key], 0);
                    continue;
                }
                var cards = readDocument == null
                    ? LocalCardDatabase.Load(source.Database, token)
                    : LocalCardDatabase.LoadBytes(readDocument(source.Database, token), token);
                seen[key] = cards.Count;
                reports[i] = result.Merge(cards, source.ArtFolders, merged, ref remaining, token);
                if (reports[i].Status == "ok" && client is "mdpro" or "ygopro" or "ygopro2")
                    result._series[result._folders.Count - 1] = cards.ToDictionary(c => c.Id, c => c.Setcode);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                reports[i] = new("missing", 0, 0);
            }
        }
        token.ThrowIfCancellationRequested();
        return result;
    }

    private LocalCardReport Merge(IReadOnlyList<CardData> cards, IReadOnlyList<string> folders,
        List<CardData> merged, ref int remaining, CancellationToken token)
    {
        // 先按新增卡号核算容量，超限时整库跳过，连重号卡的图片来源也不改变。
        int added = 0, characters = 0;
        foreach (var card in cards)
        {
            token.ThrowIfCancellationRequested();
            if (_owners.ContainsKey(card.Id)) continue;
            added++;
            characters += card.Name.Length + (card.Effects.Count == 0 ? 0 : card.Effects[0].Length);
        }
        if (merged.Count + added > MaxCards || characters > remaining)
            return new("limit", cards.Count, 0);

        remaining -= characters;
        int bit = 1 << _folders.Count;
        _folders.Add(folders);
        foreach (var card in cards)
        {
            token.ThrowIfCancellationRequested();
            if (_owners.TryGetValue(card.Id, out int mask)) _owners[card.Id] = mask | bit;
            else
            {
                _owners.Add(card.Id, bit);
                merged.Add(card);
            }
        }
        return new("ok", cards.Count, added);
    }

    // 与 Reports 中状态为 ok 的来源按同一顺序编号，原生对局还要核验当前文件。
    public long? Series(int source, int id) =>
        _series.TryGetValue(source, out var series) && series.TryGetValue(id, out long value) ? value : null;

    // 仅提供候选目录，实际读图仍由宿主逐段复验路径和文件。
    public IReadOnlyList<string> ArtFolders(int code)
    {
        if (!_owners.TryGetValue(code, out int mask)) return [];
        var result = new List<string>();
        for (int i = 0; i < _folders.Count; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            foreach (string path in _folders[i])
                if (!result.Contains(path, _paths)) result.Add(path);
        }
        return result;
    }
}
