namespace EgoPro.Decks;

public readonly record struct LimitRow(int Id, int Limit, int Copies);

/// <summary>外表只会收紧原卡限制。同名异画共用配额，附加卡名另占一份对应的配额。</summary>
internal sealed class DraftLimits
{
    private readonly IReadOnlyDictionary<int, DraftCard> _pool;
    private readonly record struct Quota(int[] Shared, int Extra);
    private readonly Dictionary<int, Quota> _keys = [];
    public LimitTable? Table { get; }
    public Dictionary<int, int> Effective { get; } = [];

    public DraftLimits(IReadOnlyDictionary<int, DraftCard> pool, LimitTable? table)
    {
        _pool = pool;
        Table = table;
        if (table == null) return;
        foreach (var group in pool.Values.GroupBy(c => c.Name.Trim().Normalize(), StringComparer.OrdinalIgnoreCase))
        {
            // 同名组无论包含多少个异画，只建一份编号和上限。附加卡名最多占一个独立配额。
            int[] names = [.. group.Select(c => c.Id).Where(table.Entries.ContainsKey)];
            var membership = names.Length > 1 ? names.ToHashSet() : null;
            int groupLimit = names.Length == 0 ? 3 : names.Min(table.Limit);
            foreach (var card in group)
            {
                int extra = card.AlsoCode;
                if (extra <= 0 || !table.Entries.ContainsKey(extra) ||
                    (membership?.Contains(extra) ?? (names.Length == 1 && names[0] == extra))) extra = 0;
                if (names.Length == 0 && extra == 0)
                {
                    if (!table.Whitelist) continue;
                    extra = card.Id;
                }
                _keys[card.Id] = new(names, extra);
                int limit = extra == 0 ? groupLimit : Math.Min(groupLimit, table.Limit(extra));
                Effective[card.Id] = Math.Min(card.Limit, limit);
            }
        }
    }

    private Dictionary<int, int> Usage(DraftRecipe recipe)
    {
        var counts = new Dictionary<int, int>();
        if (Table == null) return counts;
        foreach (int id in recipe.Main.Concat(recipe.Extra).Concat(recipe.Side))
        {
            if (!_keys.TryGetValue(id, out var keys)) continue;
            foreach (int key in keys.Shared) counts[key] = counts.GetValueOrDefault(key) + 1;
            if (keys.Extra != 0) counts[keys.Extra] = counts.GetValueOrDefault(keys.Extra) + 1;
        }
        return counts;
    }

    public int Violations(DraftRecipe recipe) =>
        Table == null ? 0 : Usage(recipe).Count(p => p.Value > Table.Limit(p.Key));

    // 切表后不删卡。逐张修正、换区和排序允许保留旧冲突，但不能加重或新增任何一项。
    public bool Accepts(DraftRecipe next, DraftRecipe? previous)
    {
        if (Table == null) return true;
        Dictionary<int, int>? old = null;
        foreach (var (key, count) in Usage(next))
        {
            if (count <= Table.Limit(key)) continue;
            if (previous == null || count > (old ??= Usage(previous.Value)).GetValueOrDefault(key)) return false;
        }
        return true;
    }

    public int[] Blocked(DraftRecipe recipe)
    {
        if (Table == null) return [];
        var counts = Usage(recipe);
        if (counts.Count == 0) return [];
        var exhausted = counts.Where(p => p.Value >= Table.Limit(p.Key)).Select(p => p.Key).ToHashSet();
        if (exhausted.Count == 0) return [];
        var groups = new Dictionary<int[], bool>();
        var blocked = new List<int>();
        foreach (var (id, quota) in _keys)
        {
            if (Effective[id] <= 0) continue;
            if (!groups.TryGetValue(quota.Shared, out bool full))
                groups[quota.Shared] = full = quota.Shared.Any(exhausted.Contains);
            if (full || exhausted.Contains(quota.Extra)) blocked.Add(id);
        }
        return [.. blocked];
    }

    public IReadOnlyList<LimitRow> Rows(DraftRecipe recipe)
    {
        var copies = recipe.Main.Concat(recipe.Extra).Concat(recipe.Side).CountBy(i => i).ToDictionary();
        var usage = Usage(recipe);
        var ids = new HashSet<int>();
        if (Table != null) ids.UnionWith(Table.Entries.Keys);
        // 白名单外只展开实际投入的卡，不能把整个未授权卡池列作明确禁卡。
        ids.UnionWith(_pool.Values.Where(c => c.Limit < 3 && Table?.Whitelist != true).Select(c => c.Id));
        ids.UnionWith(copies.Keys);
        var rows = new List<LimitRow>();
        foreach (int id in ids)
        {
            int limit = Effective.TryGetValue(id, out int effective) ? effective :
                _pool.TryGetValue(id, out var card) ? card.Limit : Table!.Limit(id);
            if (limit >= 3) continue;
            int count = copies.GetValueOrDefault(id);
            if (Table != null && Table.Limit(id) == limit) count = Math.Max(count, usage.GetValueOrDefault(id));
            rows.Add(new(id, limit, count));
        }
        return [.. rows.OrderByDescending(r => r.Copies > r.Limit).ThenBy(r => r.Limit).ThenBy(r => r.Id)];
    }
}
