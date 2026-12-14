namespace EgoPro.Backend.AlterSphere;

public sealed record NeighborhoodNode(string Id, int X, int Y, string[] Links, AlterSphereCellSnapshot? Site, bool Reachable);

/// <summary>住家在中心四格之间，不占用存档的建筑位。空地只能延伸一段路，不能穿过空地继续探索。</summary>
public static class Neighborhood
{
    public static IReadOnlyList<NeighborhoodNode> Build(AlterSphereSnapshot map)
    {
        const string home = "home";
        var tiles = map.Cells.ToDictionary(c => (c.X, c.Y));
        var links = new Dictionary<string, List<string>> { [home] = [] };
        var occupied = new HashSet<string>();
        static string Id(int x, int y) => $"{x},{y}";
        void Join(string a, string b)
        {
            links[a].Add(b);
            links[b].Add(a);
        }
        foreach (var c in map.Cells)
        {
            var key = Id(c.X, c.Y);
            links[key] = [];
            if (c.HasTile) occupied.Add(key);
        }
        int cx = Math.Max(0, map.Width / 2 - 1), cy = Math.Max(0, map.Height / 2 - 1);
        foreach (var c in map.Cells)
        {
            var key = Id(c.X, c.Y);
            if (c.X >= cx && c.X <= cx + 1 && c.Y >= cy && c.Y <= cy + 1) Join(home, key);
            foreach (var next in new[] { (c.X + 1, c.Y), (c.X, c.Y + 1) })
                if (tiles.TryGetValue(next, out var neighbor) && (c.HasTile || neighbor.HasTile))
                    Join(key, Id(neighbor.X, neighbor.Y));
        }
        var seen = new HashSet<string> { home };
        var pending = new Queue<string>();
        pending.Enqueue(home);
        while (pending.TryDequeue(out var here))
            foreach (var to in links[here])
                if (seen.Add(to) && occupied.Contains(to)) pending.Enqueue(to);
        // 旧存档的孤立建筑可回收、移动，连通后恢复探索。
        var result = new List<NeighborhoodNode> { new(home, cx * 2 + 1, cy * 2 + 1, [.. links[home]], null, true) };
        foreach (var c in map.Cells)
        {
            var key = Id(c.X, c.Y);
            if (!c.HasTile && !seen.Contains(key)) continue;
            var adjacent = links[key].Where(other => other == home || occupied.Contains(other) || seen.Contains(other));
            result.Add(new(key, c.X * 2, c.Y * 2, [.. adjacent], c, seen.Contains(key)));
        }
        return result;
    }
}
