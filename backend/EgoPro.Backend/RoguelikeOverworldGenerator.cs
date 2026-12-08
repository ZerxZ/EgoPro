using Troschuetz.Random.Generators;

namespace EgoPro.Backend;

/// <summary>
/// Unbounded Orthogonal <b>Grid-Node</b> Overworld Topology &amp; Roguelike Affix Engine:
/// <list type="bullet">
///   <item><b>Zero 3×3 cap</b>: supports arbitrary N grid-snapped nodes at ANY integer coordinates <c>(GridX, GridY)</c> (e.g. 4×3, 5×4, 8×6, negative/positive);</item>
///   <item>Clean orthogonal corridors ONLY (<c>North/South/East/West</c> right-angle edges) — zero messy crossing diagonal spaghetti;</item>
///   <item>Preserves author-defined EraScript <c>.erc</c> / Studio <c>links</c>, guarantees 100% graph connectivity, and weaves seeded orthogonal shortcuts + daily biome modifiers;</item>
///   <item>Computes exact shortest-path hops (BFS) and Fog-of-War neighbor discovery.</item>
/// </list>
/// Pure C# 14 / .NET 10 — zero Godot dependencies.
/// </summary>
public sealed class RoguelikeOverworldLayout
{
	public sealed record NodeGraphInput(
		string Id,
		int GridX,
		int GridY,
		IReadOnlyList<string> ExplicitLinks);

	public sealed record SectorNode(
		string DistrictId,
		int GridX,
		int GridY,
		bool LinkNorth,
		bool LinkSouth,
		bool LinkEast,
		bool LinkWest,
		string BiomeTag,
		string BiomeAccentHex,
		string MicroGridMask,
		IReadOnlyList<string> ConnectedDistrictIds,
		float NodeX = 0.5f,
		float NodeY = 0.5f);

	public int Seed { get; }
	public IReadOnlyList<SectorNode> Sectors { get; }
	private readonly Dictionary<string, SectorNode> _byDistrictId;

	private RoguelikeOverworldLayout(int seed, List<SectorNode> sectors)
	{
		Seed = seed;
		Sectors = sectors;
		_byDistrictId = sectors.ToDictionary(static s => s.DistrictId, StringComparer.OrdinalIgnoreCase);
	}

	private static readonly (string Tag, string AccentHex)[] s_biomeModifiers =
	[
		("✦ 决斗热度 · DP +25%", "#FBBF24"),
		("⚡ 卡灵共鸣 · 亲和UP", "#38BDF8"),
		("🎁 稀有卡商 · 限时驻扎", "#C084FC"),
		("🛡 治安巡逻 · 安全街区", "#34D399"),
		("🔥 赏金悬赏 · 挑战频发", "#FB7185"),
		("☕ 惬意氛围 · 休整加成", "#60A5FA"),
		("✨ 街区寻宝 · 探索UP", "#2DD4BF"),
		("🏆 锦标赛热 · 口碑+15%", "#F472B6"),
		("⚙ 工坊特惠 · 构筑灵感", "#FB923C"),
		("🌠 星轨加速 · 跨区捷径", "#818CF8"),
	];

	/// <summary>
	/// Generates a 100%-connected unbounded orthogonal Grid-Node topology from integer <c>(GridX, GridY)</c> positions and links.
	/// </summary>
	public static RoguelikeOverworldLayout GenerateFromNodes(
		int seed,
		IReadOnlyList<NodeGraphInput> nodes,
		Func<string, string>? roomMaskProvider = null)
	{
		int safeSeed = seed == 0 ? 202607 : seed;
		var rng = new StandardGenerator(safeSeed);

		var clean = new List<NodeGraphInput>(nodes.Count);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var occupied = new HashSet<(int X, int Y)>();

		foreach (NodeGraphInput n in nodes)
		{
			if (string.IsNullOrWhiteSpace(n.Id) || !seen.Add(n.Id))
				continue;

			// Guarantee no two nodes occupy the exact same integer grid slot
			int gx = n.GridX;
			int gy = n.GridY;
			while (!occupied.Add((gx, gy)))
				gx++;

			clean.Add(n with { GridX = gx, GridY = gy });
		}

		if (clean.Count == 0)
			return new RoguelikeOverworldLayout(safeSeed, []);

		// 1. Build undirected adjacency from explicit links
		var adj = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
		var byId = new Dictionary<string, NodeGraphInput>(StringComparer.OrdinalIgnoreCase);
		foreach (NodeGraphInput n in clean)
		{
			adj[n.Id] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			byId[n.Id] = n;
		}

		foreach (NodeGraphInput n in clean)
		{
			foreach (string target in n.ExplicitLinks)
			{
				if (string.IsNullOrWhiteSpace(target) || string.Equals(target, n.Id, StringComparison.OrdinalIgnoreCase))
					continue;
				if (byId.TryGetValue(target, out NodeGraphInput? dst))
				{
					adj[n.Id].Add(dst.Id);
					adj[dst.Id].Add(n.Id);
				}
			}
		}

		// 2. Guarantee 100% connectivity across all grid nodes (prefers orthogonal Manhattan-1 neighbors first!)
		EnsureGraphConnectivity(clean, adj);

		// 3. Weave 1..2 seeded dynamic orthogonal shortcuts ONLY between orthogonally adjacent grid cells (|dx|+|dy| == 1)
		if (clean.Count >= 4)
		{
			var orthoPairs = new List<(string A, string B)>();
			for (int i = 0; i < clean.Count; i++)
			{
				for (int j = i + 1; j < clean.Count; j++)
				{
					int dist = Manhattan(clean[i], clean[j]);
					if (dist == 1 && !adj[clean[i].Id].Contains(clean[j].Id))
						orthoPairs.Add((clean[i].Id, clean[j].Id));
				}
			}
			for (int i = orthoPairs.Count - 1; i > 0; i--)
			{
				int j = rng.Next(i + 1);
				(orthoPairs[i], orthoPairs[j]) = (orthoPairs[j], orthoPairs[i]);
			}
			int extra = Math.Min(2, orthoPairs.Count);
			for (int k = 0; k < extra; k++)
			{
				adj[orthoPairs[k].A].Add(orthoPairs[k].B);
				adj[orthoPairs[k].B].Add(orthoPairs[k].A);
			}
		}

		// 4. Compute normalized (NodeX, NodeY) from unbounded bounding box & assign shuffled daily biome affixes
		int minGx = clean.Min(static n => n.GridX);
		int maxGx = clean.Max(static n => n.GridX);
		int minGy = clean.Min(static n => n.GridY);
		int maxGy = clean.Max(static n => n.GridY);
		int cols = Math.Max(1, maxGx - minGx + 1);
		int rows = Math.Max(1, maxGy - minGy + 1);

		var biomeIndices = Enumerable.Range(0, s_biomeModifiers.Length).ToList();
		for (int i = biomeIndices.Count - 1; i > 0; i--)
		{
			int j = rng.Next(i + 1);
			(biomeIndices[i], biomeIndices[j]) = (biomeIndices[j], biomeIndices[i]);
		}

		var sectorList = new List<SectorNode>(clean.Count);
		for (int i = 0; i < clean.Count; i++)
		{
			NodeGraphInput n = clean[i];
			List<string> conns = adj[n.Id].OrderBy(static id => id, StringComparer.OrdinalIgnoreCase).ToList();

			bool linkN = false, linkS = false, linkE = false, linkW = false;
			foreach (string cid in conns)
			{
				if (!byId.TryGetValue(cid, out NodeGraphInput? nb)) continue;
				int dx = nb.GridX - n.GridX;
				int dy = nb.GridY - n.GridY;
				if (dx == 0 && dy == -1) linkN = true;
				else if (dx == 0 && dy == 1) linkS = true;
				else if (dx == 1 && dy == 0) linkE = true;
				else if (dx == -1 && dy == 0) linkW = true;
			}

			var (bTag, bHex) = s_biomeModifiers[biomeIndices[i % biomeIndices.Count]];
			string microMask = roomMaskProvider?.Invoke(n.Id) ?? "010111010";
			float normX = Math.Clamp(((n.GridX - minGx) + 0.5f) / cols, 0.05f, 0.95f);
			float normY = Math.Clamp(((n.GridY - minGy) + 0.5f) / rows, 0.05f, 0.95f);

			sectorList.Add(new SectorNode(
				DistrictId: n.Id,
				GridX: n.GridX,
				GridY: n.GridY,
				LinkNorth: linkN,
				LinkSouth: linkS,
				LinkEast: linkE,
				LinkWest: linkW,
				BiomeTag: bTag,
				BiomeAccentHex: bHex,
				MicroGridMask: microMask,
				ConnectedDistrictIds: conns,
				NodeX: normX,
				NodeY: normY));
		}

		return new RoguelikeOverworldLayout(safeSeed, sectorList);
	}

	/// <summary>
	/// Binding-of-Isaac / Dead-Cells-style procedural <b>Organic Roguelike Grid-Room Cluster Generator</b>:
	/// grows an unbounded 16:9-friendly branching orthogonal room grid from the central hub (avoiding ugly 2×2 solid blobs),
	/// connects rooms strictly via 90° orthogonal doorways (<c>|dx|+|dy|==1</c>), braids 1–2 tactical loops, and tags daily modifiers.
	/// </summary>
	public static RoguelikeOverworldLayout GenerateProceduralRoguelikeGrid(
		int seed,
		IReadOnlyList<string> orderedIds,
		Func<string, string>? roomMaskProvider = null)
	{
		var unique = orderedIds
			.Where(static id => !string.IsNullOrWhiteSpace(id))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		int safeSeed = seed == 0 ? 202607 : seed;
		if (unique.Count == 0)
			return new RoguelikeOverworldLayout(safeSeed, []);

		var rng = new StandardGenerator(safeSeed);
		(int Dx, int Dy)[] dirs = [(0, -1), (1, 0), (0, 1), (-1, 0)];

		// Place central hub at (0, 0)
		var coords = new Dictionary<string, (int X, int Y)>(StringComparer.OrdinalIgnoreCase)
		{
			[unique[0]] = (0, 0),
		};
		var gridToId = new Dictionary<(int X, int Y), string> { [(0, 0)] = unique[0] };
		var links = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
		{
			[unique[0]] = [],
		};

		// Keep roguelike cluster pleasantly horizontal (16:9 friendly, e.g. up to 5-6 cols × 4 rows)
		int halfSpanX = Math.Max(2, (int)MathF.Ceiling(unique.Count * 0.30f));
		int halfSpanY = Math.Max(1, (int)MathF.Ceiling(unique.Count * 0.18f));

		for (int idx = 1; idx < unique.Count; idx++)
		{
			string id = unique[idx];
			links[id] = [];

			// First 3 rooms branch directly off central hub (0,0) so hub feels like a real roguelike crossroads!
			var candidates = new List<((int X, int Y) Pos, string ParentId, int Weight)>();
			if (idx <= 3)
			{
				foreach (var (dx, dy) in dirs)
				{
					var pos = (dx, dy);
					if (!gridToId.ContainsKey(pos))
						candidates.Add((pos, unique[0], 10));
				}
			}

			if (candidates.Count == 0)
			{
				// Organic Isaac rule: collect all empty orthogonal frontier cells, strongly preferring cells with ONLY 1 occupied neighbor!
				var seenPos = new HashSet<(int X, int Y)>();
				foreach (var kv in coords)
				{
					string parentId = kv.Key;
					var (px, py) = kv.Value;
					foreach (var (dx, dy) in dirs)
					{
						var pos = (px + dx, py + dy);
						if (gridToId.ContainsKey(pos) || !seenPos.Add(pos))
							continue;
						if (Math.Abs(pos.Item1) > halfSpanX || Math.Abs(pos.Item2) > halfSpanY)
							continue;

						int occupiedNeighbors = 0;
						foreach (var (nx, ny) in dirs)
							if (gridToId.ContainsKey((pos.Item1 + nx, pos.Item2 + ny)))
								occupiedNeighbors++;

						// Avoid 2×2 solid blobs unless no sparse frontier exists
						int weight = occupiedNeighbors == 1 ? 12 : (occupiedNeighbors == 2 ? 2 : 1);
						// Slight horizontal stretch preference for wide 16:9 monitors
						if (Math.Abs(pos.Item1) <= halfSpanX && Math.Abs(pos.Item2) <= 1)
							weight += 2;
						candidates.Add((pos, parentId, weight));
					}
				}
			}

			// Fallback without span clamp if cluster grew very large
			if (candidates.Count == 0)
			{
				foreach (var kv in coords)
				{
					foreach (var (dx, dy) in dirs)
					{
						var pos = (kv.Value.X + dx, kv.Value.Y + dy);
						if (!gridToId.ContainsKey(pos))
						{
							candidates.Add((pos, kv.Key, 1));
							break;
						}
					}
					if (candidates.Count > 0) break;
				}
			}

			// Weighted random pick
			int totalW = candidates.Sum(static c => c.Weight);
			int roll = rng.Next(Math.Max(1, totalW));
			var chosen = candidates[0];
			int acc = 0;
			foreach (var cand in candidates)
			{
				acc += cand.Weight;
				if (roll < acc)
				{
					chosen = cand;
					break;
				}
			}

			coords[id] = chosen.Pos;
			gridToId[chosen.Pos] = id;
			links[id].Add(chosen.ParentId);
			links[chosen.ParentId].Add(id);
		}

		// Shift grid so minGx = 0, minGy = 0 cleanly
		int minX = coords.Values.Min(static p => p.X);
		int minY = coords.Values.Min(static p => p.Y);
		var inputs = new List<NodeGraphInput>(unique.Count);
		foreach (string id in unique)
		{
			var (x, y) = coords[id];
			inputs.Add(new NodeGraphInput(id, x - minX, y - minY, links[id]));
		}

		return GenerateFromNodes(safeSeed, inputs, roomMaskProvider);
	}

	/// <summary>
	/// Backward-compatible overload laying out arbitrary N bare IDs on a tidy integer grid.
	/// </summary>
	public static RoguelikeOverworldLayout Generate(
		int seed,
		IReadOnlyList<string> allDistrictIds,
		Func<string, string>? roomMaskProvider = null)
	{
		var unique = allDistrictIds
			.Where(static id => !string.IsNullOrWhiteSpace(id))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		if (unique.Count == 0)
			return new RoguelikeOverworldLayout(seed == 0 ? 202607 : seed, []);

		int cols = Math.Max(3, (int)MathF.Ceiling(MathF.Sqrt(unique.Count)));
		var inputs = new List<NodeGraphInput>(unique.Count);
		for (int i = 0; i < unique.Count; i++)
			inputs.Add(new NodeGraphInput(unique[i], i % cols, i / cols, []));

		return GenerateFromNodes(seed, inputs, roomMaskProvider);
	}

	private static void EnsureGraphConnectivity(List<NodeGraphInput> nodes, Dictionary<string, HashSet<string>> adj)
	{
		if (nodes.Count <= 1)
			return;

		// Connect any degree-0 node to its closest orthogonal grid neighbor first
		foreach (NodeGraphInput n in nodes)
		{
			if (adj[n.Id].Count == 0)
			{
				NodeGraphInput? closest = nodes
					.Where(other => !other.Id.Equals(n.Id, StringComparison.OrdinalIgnoreCase))
					.OrderBy(other => Manhattan(n, other))
					.FirstOrDefault();
				if (closest is not null)
				{
					adj[n.Id].Add(closest.Id);
					adj[closest.Id].Add(n.Id);
				}
			}
		}

		// Merge any disconnected components using minimum Manhattan distance bridge
		while (true)
		{
			var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			var queue = new Queue<string>();
			visited.Add(nodes[0].Id);
			queue.Enqueue(nodes[0].Id);
			while (queue.Count > 0)
			{
				string cur = queue.Dequeue();
				foreach (string nb in adj[cur])
				{
					if (visited.Add(nb))
						queue.Enqueue(nb);
				}
			}

			if (visited.Count >= nodes.Count)
				break;

			NodeGraphInput? bestA = null;
			NodeGraphInput? bestB = null;
			int bestDist = int.MaxValue;
			foreach (NodeGraphInput a in nodes)
			{
				if (!visited.Contains(a.Id)) continue;
				foreach (NodeGraphInput b in nodes)
				{
					if (visited.Contains(b.Id)) continue;
					int d = Manhattan(a, b);
					if (d < bestDist)
					{
						bestDist = d;
						bestA = a;
						bestB = b;
					}
				}
			}

			if (bestA is null || bestB is null)
				break;
			adj[bestA.Id].Add(bestB.Id);
			adj[bestB.Id].Add(bestA.Id);
		}
	}

	private static int Manhattan(NodeGraphInput a, NodeGraphInput b) =>
		Math.Abs(a.GridX - b.GridX) + Math.Abs(a.GridY - b.GridY);

	public SectorNode? GetSector(string districtId) =>
		_byDistrictId.GetValueOrDefault(districtId);

	/// <summary>Computes exact shortest-path node hops via breadth-first search on the grid-node graph.</summary>
	public int ComputeAStarHops(string fromDistrictId, string toDistrictId)
	{
		if (string.Equals(fromDistrictId, toDistrictId, StringComparison.OrdinalIgnoreCase))
			return 0;
		if (!_byDistrictId.ContainsKey(fromDistrictId) || !_byDistrictId.ContainsKey(toDistrictId))
			return 1;

		var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fromDistrictId };
		var queue = new Queue<(string Id, int Hops)>();
		queue.Enqueue((fromDistrictId, 0));

		while (queue.Count > 0)
		{
			var (cur, hops) = queue.Dequeue();
			if (!_byDistrictId.TryGetValue(cur, out SectorNode? node))
				continue;
			foreach (string next in node.ConnectedDistrictIds)
			{
				if (string.Equals(next, toDistrictId, StringComparison.OrdinalIgnoreCase))
					return hops + 1;
				if (visited.Add(next))
					queue.Enqueue((next, hops + 1));
			}
		}

		return 1;
	}

	/// <summary>Computes discovered nodes (all visited nodes plus every directly connected grid neighbor).</summary>
	public HashSet<string> ComputeDiscoveredSectors(string currentDistrictId, IEnumerable<string> visitedDistrictIds)
	{
		var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		void RevealFrom(string distId)
		{
			if (!_byDistrictId.TryGetValue(distId, out SectorNode? sec))
				return;
			discovered.Add(sec.DistrictId);
			foreach (string conn in sec.ConnectedDistrictIds)
				discovered.Add(conn);
		}

		RevealFrom(currentDistrictId);
		foreach (string v in visitedDistrictIds)
			RevealFrom(v);

		return discovered;
	}
}
