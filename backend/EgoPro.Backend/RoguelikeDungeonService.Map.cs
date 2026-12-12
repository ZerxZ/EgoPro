using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	private static bool IsNodeReachableInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		if (!run.IsActive || run.IsCompleted || run.IsFailed || !string.IsNullOrEmpty(run.PendingEventKind))
			return false;
		if (node.Cleared || (!string.IsNullOrEmpty(run.ActiveDuelNodeId) && node.NodeId != run.ActiveDuelNodeId))
			return false;

		if (string.IsNullOrEmpty(run.CurrentNodeId))
			return node.Floor == 0;

		DungeonNodeState? cur = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, run.CurrentNodeId, StringComparison.Ordinal));
		if (cur is null || !cur.Cleared)
			return false;

		return cur.NextNodeIds.Contains(node.NodeId, StringComparer.Ordinal);
	}

	/// <summary>
	/// Generates a 15-floor × 6-column planar non-crossing Slay-the-Spire-style ascending DAG:
	/// <list type="bullet">
	///   <item>Floor 0: 3–4 starting <see cref="DungeonNodeKind.NormalDuel"/> entry nodes;</item>
	///   <item>Floor 7 (8th floor): synchronized <see cref="DungeonNodeKind.Treasure"/> chest floor;</item>
	///   <item>Floor 13 (14th floor): synchronized <see cref="DungeonNodeKind.RestSite"/> campfire floor;</item>
	///   <item>Floor 14 (15th floor): single central <see cref="DungeonNodeKind.BossDuel"/> crowning the top of the scroll;</item>
	///   <item>Guaranteed <see cref="DungeonNodeKind.Merchant"/> nodes + organic per-node X/Y jitter with zero crossing edges.</item>
	/// </list>
	/// </summary>
	private List<DungeonNodeState> GenerateBranchingMap(Random rng)
	{
		int normalFloors = TotalFloors - 1; // Floors 0..13
		bool[,] active = new bool[normalFloors, ColumnsPerFloor];
		var edges = new HashSet<(int Floor, int FromCol, int ToCol)>();

		// Pick 4 spread starting columns on Floor 0 (or 5 walkers merging across 6 columns)
		int[] startCols = rng.Next(2) == 0 ? [0, 2, 3, 5] : [1, 2, 4, 5];
		int walkerCount = 6;
		for (int w = 0; w < walkerCount; w++)
		{
			int col = w < startCols.Length ? startCols[w] : startCols[rng.Next(startCols.Length)];
			active[0, col] = true;

			for (int f = 0; f < normalFloors - 1; f++)
			{
				var candidates = new List<int>(3);
				for (int dc = -1; dc <= 1; dc++)
				{
					int nc = col + dc;
					if (nc < 0 || nc >= ColumnsPerFloor)
						continue;
					// Planar non-crossing constraint: forbid (col -> nc) if an opposite diagonal crosses it!
					if (dc == 1 && edges.Contains((f, col + 1, col)))
						continue;
					if (dc == -1 && edges.Contains((f, col - 1, col)))
						continue;
					candidates.Add(nc);
				}

				int nextCol = candidates.Count > 0 ? candidates[rng.Next(candidates.Count)] : col;
				edges.Add((f, col, nextCol));
				active[f + 1, nextCol] = true;
				col = nextCol;
			}
		}

		// Double-check non-crossing helper for extra tactical branch opportunities
		for (int f = 0; f < normalFloors - 1; f++)
		{
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				if (!active[f, c]) continue;
				if (rng.Next(100) >= 34) continue;

				int dc = rng.Next(2) == 0 ? -1 : 1;
				int nc = c + dc;
				if (nc < 0 || nc >= ColumnsPerFloor || !active[f + 1, nc])
					continue;
				if (dc == 1 && edges.Contains((f, c + 1, c)))
					continue;
				if (dc == -1 && edges.Contains((f, c - 1, c)))
					continue;
				edges.Add((f, c, nc));
			}
		}

		var normalEnemies = _enemies.Where(static e => e.Tier.Equals("normal", StringComparison.OrdinalIgnoreCase)).ToList();
		var eliteEnemies = _enemies.Where(static e => e.Tier.Equals("elite", StringComparison.OrdinalIgnoreCase)).ToList();
		var bossEnemies = _enemies.Where(static e => e.Tier.Equals("boss", StringComparison.OrdinalIgnoreCase)).ToList();
		if (normalEnemies.Count == 0) normalEnemies = [new EraDungeonEnemyDef("norm_fallback", "normal", _content.UiText("dungeon.enemy.normal"), _content.UiText("dungeon.enemy.normal_node"), "builtin:vanguard_leon")];
		if (eliteEnemies.Count == 0) eliteEnemies = [new EraDungeonEnemyDef("elite_fallback", "elite", _content.UiText("dungeon.enemy.elite"), _content.UiText("dungeon.enemy.elite_node"), "builtin:ego_resonance")];
		if (bossEnemies.Count == 0) bossEnemies = [new EraDungeonEnemyDef("boss_fallback", "boss", _content.UiText("dungeon.enemy.boss"), _content.UiText("dungeon.enemy.boss_node"), "builtin:ego_resonance")];

		var grid = new DungeonNodeState?[TotalFloors, ColumnsPerFloor];
		var nodes = new List<DungeonNodeState>(56);
		bool hasEarlyMerchant = false;
		bool hasLateMerchant = false;

		for (int f = 0; f < normalFloors; f++)
		{
			var activeColsOnFloor = new List<int>(ColumnsPerFloor);
			for (int c = 0; c < ColumnsPerFloor; c++)
			{
				if (active[f, c])
					activeColsOnFloor.Add(c);
			}

			int forcedMerchantCol = -1;
			if (f == 4 && !hasEarlyMerchant && activeColsOnFloor.Count > 0)
				forcedMerchantCol = activeColsOnFloor[rng.Next(activeColsOnFloor.Count)];
			if (f == 10 && !hasLateMerchant && activeColsOnFloor.Count > 0)
				forcedMerchantCol = activeColsOnFloor[rng.Next(activeColsOnFloor.Count)];

			foreach (int c in activeColsOnFloor)
			{
				DungeonNodeKind kind = c == forcedMerchantCol
					? DungeonNodeKind.Merchant
					: PickNodeKindForFloor(f, c, rng);

				if (kind == DungeonNodeKind.Merchant)
				{
					if (f <= 6) hasEarlyMerchant = true;
					else hasLateMerchant = true;
				}

				string opp = "";
				string enemyId = "";
				string deck = "";
				string title = FormatNodeTitle(kind);
				if (kind == DungeonNodeKind.NormalDuel)
				{
					EraDungeonEnemyDef pick = normalEnemies[rng.Next(normalEnemies.Count)];
					enemyId = pick.Id;
					opp = pick.Name;
					deck = pick.BotDeckId;
					title = pick.NodeTitle;
				}
				else if (kind == DungeonNodeKind.EliteDuel)
				{
					EraDungeonEnemyDef pick = eliteEnemies[rng.Next(eliteEnemies.Count)];
					enemyId = pick.Id;
					opp = pick.Name;
					deck = pick.BotDeckId;
					title = pick.NodeTitle;
				}

				float baseX = 0.11f + (c / (float)(ColumnsPerFloor - 1)) * 0.78f;
				float jitterX = ((float)rng.NextDouble() * 2f - 1f) * 0.034f;
				float jitterY = f == 0 ? 0f : ((float)rng.NextDouble() * 2f - 1f) * 0.17f;

				var node = new DungeonNodeState
				{
					NodeId = $"f{f}_c{c}",
					Floor = f,
					Column = c,
					NormalizedX = Math.Clamp(baseX + jitterX, 0.075f, 0.925f),
					JitterY = jitterY,
					Kind = kind,
					Title = title,
					EnemyId = enemyId,
					OpponentName = opp,
					BotDeckId = deck,
				};
				grid[f, c] = node;
				nodes.Add(node);
			}
		}

		// Floor 14: Single Crowning Apex Boss
		EraDungeonEnemyDef bossDef = bossEnemies[rng.Next(bossEnemies.Count)];
		var boss = new DungeonNodeState
		{
			NodeId = $"f{TotalFloors - 1}_c2",
			Floor = TotalFloors - 1,
			Column = 2,
			NormalizedX = 0.50f,
			JitterY = 0f,
			Kind = DungeonNodeKind.BossDuel,
			EnemyId = bossDef.Id,
			Title = bossDef.NodeTitle,
			OpponentName = bossDef.Name,
			BotDeckId = bossDef.BotDeckId,
		};
		grid[TotalFloors - 1, 2] = boss;
		nodes.Add(boss);

		// Wire edges for Floors 0..12 -> 1..13
		foreach ((int f, int fromC, int toC) in edges.OrderBy(static e => e.Floor).ThenBy(static e => e.FromCol).ThenBy(static e => e.ToCol))
		{
			DungeonNodeState? src = grid[f, fromC];
			DungeonNodeState? dst = grid[f + 1, toC];
			if (src is not null && dst is not null && !src.NextNodeIds.Contains(dst.NodeId, StringComparer.Ordinal))
				src.NextNodeIds.Add(dst.NodeId);
		}

		// Connect all Floor 13 Pre-Boss Campfires directly into Floor 14 Apex Boss
		for (int c = 0; c < ColumnsPerFloor; c++)
		{
			if (grid[normalFloors - 1, c] is { } preBossNode)
				preBossNode.NextNodeIds.Add(boss.NodeId);
		}

		return nodes;
	}

	private static DungeonNodeKind PickNodeKindForFloor(int floor, int col, Random rng)
	{
		if (floor == 0)
			return DungeonNodeKind.NormalDuel;
		if (floor == TreasureFloorIndex)
			return DungeonNodeKind.Treasure;
		if (floor == PreBossRestFloorIndex)
			return DungeonNodeKind.RestSite;

		int roll = rng.Next(100);
		if (floor >= 3 && floor != PreBossRestFloorIndex - 1 && roll < 17)
			return DungeonNodeKind.EliteDuel;
		if (roll < 52)
			return DungeonNodeKind.NormalDuel;
		if (roll < 74)
			return DungeonNodeKind.MysteryEvent;
		if (floor >= 2 && roll < 87)
			return DungeonNodeKind.Merchant;
		if (floor >= 3 && floor != PreBossRestFloorIndex - 1)
			return DungeonNodeKind.RestSite;

		return (col & 1) == 0 ? DungeonNodeKind.NormalDuel : DungeonNodeKind.MysteryEvent;
	}

	private static void EnsureNodeCoordinatesHydrated(RoguelikeDungeonRun? run)
	{
		if (run is null || run.Nodes.Count == 0)
			return;

		int maxCol = Math.Max(2, run.Nodes.Max(static n => n.Column));
		int maxFloor = Math.Max(1, run.Nodes.Max(static n => n.Floor));
		foreach (DungeonNodeState n in run.Nodes)
		{
			if (n.Kind == DungeonNodeKind.BossDuel || n.Floor == maxFloor)
			{
				n.NormalizedX = 0.50f;
				continue;
			}
			if (n.NormalizedX is <= 0.01f or >= 0.99f || MathF.Abs(n.NormalizedX - 0.5f) < 0.0001f && n.Column != maxCol / 2)
			{
				n.NormalizedX = Math.Clamp(0.12f + (n.Column / (float)Math.Max(1, maxCol)) * 0.76f, 0.08f, 0.92f);
			}
		}
	}

	private static string FormatSeedCode(int seed) =>
		$"STR-{Math.Abs((long)seed):X6}";

	private string FormatNodeTitle(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => _content.UiText("dungeon.node.normal"),
		DungeonNodeKind.EliteDuel => _content.UiText("dungeon.node.elite"),
		DungeonNodeKind.RestSite => _content.UiText("dungeon.node.rest"),
		DungeonNodeKind.Treasure => _content.UiText("dungeon.node.treasure"),
		DungeonNodeKind.MysteryEvent => _content.UiText("dungeon.node.mystery"),
		DungeonNodeKind.Merchant => _content.UiText("dungeon.node.merchant"),
		DungeonNodeKind.BossDuel => _content.UiText("dungeon.node.boss"),
		_ => _content.UiText("dungeon.node.default"),
	};

	private string FormatNodeGlyph(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => _content.UiText("dungeon.glyph.normal"),
		DungeonNodeKind.EliteDuel => _content.UiText("dungeon.glyph.elite"),
		DungeonNodeKind.RestSite => _content.UiText("dungeon.glyph.rest"),
		DungeonNodeKind.Treasure => _content.UiText("dungeon.glyph.treasure"),
		DungeonNodeKind.MysteryEvent => _content.UiText("dungeon.glyph.mystery"),
		DungeonNodeKind.Merchant => _content.UiText("dungeon.glyph.merchant"),
		DungeonNodeKind.BossDuel => _content.UiText("dungeon.glyph.boss"),
		_ => _content.UiText("dungeon.glyph.default"),
	};

	private static string FormatNodeAccent(DungeonNodeKind kind) => kind switch
	{
		DungeonNodeKind.NormalDuel => "#38BDF8",
		DungeonNodeKind.EliteDuel => "#F43F5E",
		DungeonNodeKind.RestSite => "#10B981",
		DungeonNodeKind.Treasure => "#F59E0B",
		DungeonNodeKind.MysteryEvent => "#C084FC",
		DungeonNodeKind.Merchant => "#A3E635",
		DungeonNodeKind.BossDuel => "#FBBF24",
		_ => "#64748B",
	};
}
