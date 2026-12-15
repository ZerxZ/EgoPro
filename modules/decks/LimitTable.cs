using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace EgoPro.Decks;

/// <summary>仅表示一张外部限张表的明列项。白名单之外的卡不允许加入，但不扩写成禁卡条目。</summary>
public sealed record LimitTable(string Name, bool Whitelist, ImmutableDictionary<int, int> Entries)
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const int MaxTables = 256;
    public const int MaxRows = 100_000;

    public int Limit(int code) => Entries.GetValueOrDefault(code, Whitelist ? 0 : 3);

    /// <summary>按原文件顺序解析 lflist.conf，整份通过才返回。未知指令不能当作无限制跳过。</summary>
    public static IReadOnlyList<LimitTable> Parse(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > MaxBytes || Encoding.UTF8.GetByteCount(text) > MaxBytes)
            throw new InvalidDataException("禁限表为空或超过大小限制");

        var tables = new List<LimitTable>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = ImmutableDictionary.CreateBuilder<int, int>();
        string? name = null;
        bool whitelist = false;
        int lineNumber = 0, rows = 0;
        foreach (var raw in text.AsSpan().TrimStart('\uFEFF').EnumerateLines())
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Contains('\0')) throw InvalidLine();
            if (line.IsEmpty || line[0] == '#' || line.StartsWith("--")) continue;
            if (line[0] == '!')
            {
                if (name != null) Finish();
                var title = line[1..].Trim();
                if (title.Length is 0 or > 128 || tables.Count >= MaxTables) throw InvalidLine();
                name = title.ToString();
                if (name.Any(char.IsControl) || !names.Add(name)) throw InvalidLine();
                whitelist = false;
                entries.Clear();
                continue;
            }

            if (name == null) throw InvalidLine();
            int comment = line.IndexOf('#');
            if (comment >= 0) line = line[..comment].TrimEnd();
            comment = line.IndexOf("--");
            if (comment >= 0) line = line[..comment].TrimEnd();
            if (line.Equals("$whitelist", StringComparison.OrdinalIgnoreCase))
            {
                whitelist = true;
                continue;
            }

            rows++;
            int split = line.IndexOfAny(' ', '\t');
            if (split <= 0 || rows > MaxRows ||
                !int.TryParse(line[..split], NumberStyles.None, CultureInfo.InvariantCulture, out int code) || code <= 0 ||
                !int.TryParse(line[split..].TrimStart(), NumberStyles.None, CultureInfo.InvariantCulture, out int limit) ||
                limit is < 0 or > 3) throw InvalidLine();
            entries[code] = entries.TryGetValue(code, out var previous) ? Math.Min(limit, previous) : limit;
        }
        Finish();
        return tables.AsReadOnly();

        void Finish()
        {
            if (name == null || entries.Count == 0) throw InvalidLine();
            tables.Add(new LimitTable(name, whitelist, entries.ToImmutable()));
        }

        InvalidDataException InvalidLine() => new($"lflist.conf 第 {lineNumber} 行或所在分表无效");
    }
}
