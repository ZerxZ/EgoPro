using EgoPro.Cards;
using Microsoft.Data.Sqlite;

namespace EgoPro.Duel;

/// <summary>仅为本局卡及其原卡保存 aux.Stringid(code, offset) 的可选文本。偏移 0～15 不因空列而移动。</summary>
internal sealed class LocalEffectText(IReadOnlySet<int> selected)
{
    private static readonly string[] Names = [.. Enumerable.Range(1, 16).Select(n => $"str{n}")];
    private readonly Dictionary<int, IReadOnlyList<string>> _labels = [];
    private readonly HashSet<int> _originals = [];
    private readonly List<int> _offsets = [];

    internal IReadOnlyList<string> Get(int code) => _labels.TryGetValue(code, out var labels) ? labels : [];

    internal string Columns(SqliteConnection connection, Dictionary<int, CardData> cards)
    {
        if (selected.Count == 0) return "";
        foreach (int id in selected)
            if (cards.TryGetValue(id, out var card) && card.AlsoCode > 0) _originals.Add(card.AlsoCode);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_table_xinfo('texts')";
        using var columns = command.ExecuteReader();
        var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (columns.Read()) available.Add(columns.GetString(0));

        // SQL 仅拼接内部固定的十六个列名，不使用数据库返回的标识符。
        for (int i = 0; i < Names.Length; i++)
            if (available.Contains(Names[i])) _offsets.Add(i);
        return string.Concat(_offsets.Select(offset => ", " + Names[offset]));
    }

    internal void Read(int id, SqliteDataReader row, ref int budget)
    {
        if (!selected.Contains(id) && !_originals.Contains(id)) return;
        string[]? values = null;
        for (int i = 0; i < _offsets.Count; i++)
        {
            int field = i + 3;
            if (row.IsDBNull(field) || row.GetFieldType(field) != typeof(string)) continue;
            string label = row.GetString(field);
            if (string.IsNullOrWhiteSpace(label) || label.Length > 1024 || label.Contains('\0')) continue;
            budget -= label.Length;
            if (budget < 0) throw new InvalidDataException("卡库提示超出读取上限");
            if (values == null)
            {
                values = new string[Names.Length];
                Array.Fill(values, "");
            }
            values[_offsets[i]] = label;
        }
        if (values != null) _labels.Add(id, Array.AsReadOnly(values));
    }
}
