using EgoPro.Decks;
using EgoPro.Profiles;

namespace EgoPro.Lobby;

/// <summary>表目录由本次大厅会话共享。每份草稿单独选择，序号 0 始终使用内容包原始限制。</summary>
public sealed class WorkshopTables
{
    private readonly List<LimitTable> _tables = [];
    public bool FileError { get; }
    public IEnumerable<string> Names => _tables.Select(t => t.Name);
    public int IndexOf(DeckDraft draft) => draft.Table == null ? 0 : _tables.IndexOf(draft.Table) + 1;

    internal WorkshopTables(RecipeFiles files)
    {
        try
        {
            if (files.ReadLimitFile(LimitTable.MaxBytes) is { } source)
                _tables.AddRange(LimitTable.Parse(source));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Text.DecoderFallbackException)
        {
            FileError = true;
        }
    }

    internal string? Select(DeckDraft draft, int index)
    {
        if (index < 0 || index > _tables.Count) return "error.stale";
        draft.SelectTable(index == 0 ? null : _tables[index - 1]);
        return null;
    }

    internal string? Import(DeckDraft draft, string source)
    {
        IReadOnlyList<LimitTable> incoming;
        try { incoming = LimitTable.Parse(source); }
        catch (InvalidDataException) { return "error.rules_invalid"; }
        if (incoming.Any(t => Names.Contains(t.Name, StringComparer.OrdinalIgnoreCase))) return "error.rules_duplicate";
        // 限制反复粘贴的会话总量，在提交之前一次检查整批。
        if (incoming.Count + _tables.Count > LimitTable.MaxTables ||
            incoming.Concat(_tables).Sum(t => t.Entries.Count) > LimitTable.MaxRows) return "error.rules_capacity";
        _tables.AddRange(incoming);
        draft.SelectTable(incoming[0]);
        return null;
    }
}
