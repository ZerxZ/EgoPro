namespace EgoPro.Backend.AlterSphere;

/// <summary>
/// EgoAlterSphere 无状态幂等重算引擎（纯 C# 静态管线，零副作用、零 Godot 依赖）：
/// <list type="number">
///   <item>重置全部格子派生状态（从空快照推导，绝不残留上一轮共鸣/反应/吸引角色）；</item>
///   <item>计算正交 4 邻接同属性连通块（≥ 2 初阶共鸣、≥ 3 领域共鸣，斜向绝不连通）；</item>
///   <item>扫描全部正交相邻格对匹配 6+ 组跨场地融合/冲突反应，按显式 <see cref="AlterSphereReactionDef.Priority"/> 降序生效；</item>
///   <item>结合地块标签、激活反应、时间段刷新原创/Mod 客串角色驻留，并输出前后变更 <see cref="AlterSphereRecalcDiff"/>。</item>
/// </list>
/// </summary>
public static class AlterSphereRecalcEngine
{
	private static readonly (int Dx, int Dy)[] s_orthogonalDirs =
	[
		(1, 0),
		(-1, 0),
		(0, 1),
		(0, -1),
	];

	private static readonly (int Dx, int Dy)[] s_forwardPairDirs =
	[
		(1, 0),
		(0, 1),
	];

	public static AlterSphereSnapshot Recalculate(
		AlterSphereSaveData state,
		AlterSphereCatalog catalog,
		int revision,
		string statusMessage,
		AlterSphereSnapshot? previousSnapshot = null,
		Func<AlterSpherePlacedTile, AlterSphereTileDef, AlterSphereResonanceTier, IReadOnlyList<AlterSphereActiveReaction>, (int DpDelta, int RepDelta, int ProsperityDelta)>? scriptYieldAdjuster = null)
	{
		int width = Math.Clamp(state.Width, 2, 8);
		int height = Math.Clamp(state.Height, 2, 8);

		// ---------------------------------------------------------------------
		// Step 1: Clean-slate reset — index placed tiles strictly by (X, Y)
		// ---------------------------------------------------------------------
		var tileByCoord = new Dictionary<(int X, int Y), (AlterSpherePlacedTile Tile, AlterSphereTileDef Def)>();
		foreach (AlterSpherePlacedTile placed in state.PlacedTiles)
		{
			if (placed.X < 0 || placed.X >= width || placed.Y < 0 || placed.Y >= height)
				continue;
			if (!catalog.TryGetTile(placed.TileDefId, out AlterSphereTileDef? def) || def is null)
				continue;
			tileByCoord[(placed.X, placed.Y)] = (placed, def);
		}

		var claimedToday = new HashSet<string>(state.SameDayClaimedInstanceIds, StringComparer.OrdinalIgnoreCase);

		// Per-cell clean derived accumulators
		var cellResonance = new Dictionary<(int X, int Y), AlterSphereResonanceGroup>();
		var cellReactions = new Dictionary<(int X, int Y), List<AlterSphereActiveReaction>>();
		var cellAttracted = new Dictionary<(int X, int Y), List<AlterSphereAttractedCharacter>>();
		foreach (var coord in tileByCoord.Keys)
		{
			cellReactions[coord] = [];
			cellAttracted[coord] = [];
		}

		// ---------------------------------------------------------------------
		// Step 2: Orthogonal same-attribute connected components (BFS)
		//         size >= 2 => InitialResonance, size >= 3 => DomainResonance
		// ---------------------------------------------------------------------
		var resonanceGroups = new List<AlterSphereResonanceGroup>();
		var visited = new HashSet<(int X, int Y)>();
		int groupSeq = 1;

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				var start = (x, y);
				if (visited.Contains(start) || !tileByCoord.TryGetValue(start, out var startEntry))
					continue;

				AlterSphereAttribute targetAttr = startEntry.Def.Attribute;
				var component = new List<(int X, int Y)>();
				var queue = new Queue<(int X, int Y)>();
				visited.Add(start);
				queue.Enqueue(start);

				while (queue.Count > 0)
				{
					var cur = queue.Dequeue();
					component.Add(cur);
					foreach (var (dx, dy) in s_orthogonalDirs)
					{
						var next = (cur.X + dx, cur.Y + dy);
						if (visited.Contains(next))
							continue;
						if (tileByCoord.TryGetValue(next, out var nextEntry) && nextEntry.Def.Attribute == targetAttr)
						{
							visited.Add(next);
							queue.Enqueue(next);
						}
					}
				}

				if (component.Count < 2)
					continue;

				component.Sort(static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
				AlterSphereResonanceTier tier = component.Count >= 3
					? AlterSphereResonanceTier.Domain
					: AlterSphereResonanceTier.Initial;
				int yieldPct = tier == AlterSphereResonanceTier.Domain ? 45 : 20;
				int atkBonus = tier == AlterSphereResonanceTier.Domain ? 350 : 150;
				string attrLabel = AlterSphereFormatters.GetAttributeLabel(targetAttr);
				string envTitle = tier == AlterSphereResonanceTier.Domain
					? $"{attrLabel}属性领域共鸣 ({component.Count}连)"
					: $"{attrLabel}属性初阶共鸣 ({component.Count}连)";
				string duelSummary = tier == AlterSphereResonanceTier.Domain
					? $"{attrLabel}属性怪兽 ATK/DEF +{atkBonus}，领域产出 +{yieldPct}%"
					: $"{attrLabel}属性怪兽 ATK/DEF +{atkBonus}，区域产出 +{yieldPct}%";

				var group = new AlterSphereResonanceGroup(
					GroupId: $"res_{targetAttr.ToString().ToLowerInvariant()}_{groupSeq++}",
					Attribute: targetAttr,
					Tier: tier,
					Cells: component,
					EnvModifierTitle: envTitle,
					DuelModifierSummary: duelSummary,
					YieldBonusPercent: yieldPct,
					AttributeAtkBonus: atkBonus);

				resonanceGroups.Add(group);
				foreach (var coord in component)
					cellResonance[coord] = group;
			}
		}

		// ---------------------------------------------------------------------
		// Step 3: Cross-field adjacent Fusion / Conflict reactions (Priority DESC)
		// ---------------------------------------------------------------------
		IReadOnlyList<AlterSphereReactionDef> orderedReactionDefs = catalog.GetOrderedReactions();
		var allActiveReactions = new List<AlterSphereActiveReaction>();

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				var coordA = (x, y);
				if (!tileByCoord.TryGetValue(coordA, out var entryA))
					continue;

				foreach (var (dx, dy) in s_forwardPairDirs)
				{
					var coordB = (x + dx, y + dy);
					if (!tileByCoord.TryGetValue(coordB, out var entryB))
						continue;

					foreach (AlterSphereReactionDef rxDef in orderedReactionDefs)
					{
						if (!MatchesPair(entryA.Def.Tags, entryB.Def.Tags, rxDef.RequiredTagA, rxDef.RequiredTagB))
							continue;

						var active = new AlterSphereActiveReaction(
							ReactionId: rxDef.Id,
							Name: rxDef.Name,
							Kind: rxDef.Kind,
							Priority: rxDef.Priority,
							CellA: coordA,
							CellB: coordB,
							TileNameA: entryA.Def.Name,
							TileNameB: entryB.Def.Name,
							AccentHex: rxDef.AccentHex,
							DuelRuleId: rxDef.DuelRuleId,
							DuelRuleSummary: rxDef.DuelRuleSummary,
							ExplorationEffectSummary: rxDef.ExplorationEffectSummary,
							DpBonusDelta: rxDef.DpBonusDelta,
							RepBonusDelta: rxDef.RepBonusDelta,
							ProsperityBonusDelta: rxDef.ProsperityBonusDelta,
							HazardDelta: rxDef.HazardDelta);

						allActiveReactions.Add(active);
						cellReactions[coordA].Add(active);
						cellReactions[coordB].Add(active);
					}
				}
			}
		}

		// Strictly enforce Priority DESC, then ReactionId ASC, then coordinates
		static int CompareReactions(AlterSphereActiveReaction a, AlterSphereActiveReaction b)
		{
			int cmp = b.Priority.CompareTo(a.Priority);
			if (cmp != 0) return cmp;
			cmp = string.Compare(a.ReactionId, b.ReactionId, StringComparison.Ordinal);
			if (cmp != 0) return cmp;
			cmp = a.CellA.Y.CompareTo(b.CellA.Y);
			if (cmp != 0) return cmp;
			return a.CellA.X.CompareTo(b.CellA.X);
		}

		allActiveReactions.Sort(CompareReactions);
		foreach (List<AlterSphereActiveReaction> list in cellReactions.Values)
			list.Sort(CompareReactions);

		// ---------------------------------------------------------------------
		// Step 4: Character Attraction (Original + Mod/Guest) + Derived Economy
		// ---------------------------------------------------------------------
		IReadOnlyList<AlterSphereCharacterAttractionDef> allAttractions = catalog.GetAllAttractions();
		var bestCellForCharacter = new Dictionary<string, (AlterSphereAttractedCharacter Chara, (int X, int Y) Coord)>(StringComparer.OrdinalIgnoreCase);

		foreach (var kv in tileByCoord)
		{
			var coord = kv.Key;
			AlterSphereTileDef def = kv.Value.Def;
			List<AlterSphereActiveReaction> activeRx = cellReactions[coord];
			AlterSphereResonanceGroup? resGroup = cellResonance.GetValueOrDefault(coord);

			// Collect effective tags = cell tags + neighbor tags + active reaction attraction tags
			var localTags = new HashSet<string>(def.Tags, StringComparer.OrdinalIgnoreCase);
			var neighborTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var (dx, dy) in s_orthogonalDirs)
			{
				if (tileByCoord.TryGetValue((coord.X + dx, coord.Y + dy), out var nb))
				{
					foreach (string t in nb.Def.Tags)
						neighborTags.Add(t);
				}
			}
			var reactionTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (AlterSphereActiveReaction rx in activeRx)
			{
				if (catalog.Reactions.TryGetValue(rx.ReactionId, out AlterSphereReactionDef? rxDef))
				{
					foreach (string rt in rxDef.AttractedCharacterTags)
						reactionTags.Add(rt);
				}
			}

			foreach (AlterSphereCharacterAttractionDef attrDef in allAttractions)
			{
				int score = 0;
				string reason = "";

				if (def.AttractedCharacterIds.Contains(attrDef.CharacterId, StringComparer.OrdinalIgnoreCase))
				{
					score += 45;
					reason = $"偏好「{def.Name}」";
				}

				int directTagHits = attrDef.PreferredTags.Count(t => localTags.Contains(t));
				if (directTagHits > 0)
				{
					score += directTagHits * 30;
					if (string.IsNullOrEmpty(reason))
						reason = $"契合地形标签({def.Name})";
				}

				int rxTagHits = attrDef.PreferredTags.Count(t => reactionTags.Contains(t));
				if (rxTagHits > 0 && activeRx.Count > 0)
				{
					score += rxTagHits * 25;
					reason = $"受「{activeRx[0].Name}」吸引";
				}

				int nbTagHits = attrDef.PreferredTags.Count(t => neighborTags.Contains(t));
				if (nbTagHits > 0 && score > 0)
				{
					score += nbTagHits * 10;
				}

				if (attrDef.PreferredAttributes.Contains(def.Attribute))
				{
					score += resGroup is { Tier: AlterSphereResonanceTier.Domain } ? 22
						: resGroup is { Tier: AlterSphereResonanceTier.Initial } ? 14 : 6;
				}

				// Minimum threshold so unrelated characters don't crowd every tile
				if (score < 30)
					continue;

				bool preferredSlot = attrDef.ActiveTimeSlots.Count == 0 || attrDef.ActiveTimeSlots.Contains(state.TimeSlot);
				if (preferredSlot)
					score += 12;

				var candidate = new AlterSphereAttractedCharacter(
					CharacterId: attrDef.CharacterId,
					DisplayName: attrDef.DisplayName,
					Title: attrDef.Title,
					AccentHex: attrDef.AccentHex,
					IsGuestOrMod: attrDef.IsGuestOrMod,
					AffinityScore: score,
					ReasonSummary: string.IsNullOrEmpty(reason) ? attrDef.SynergyNote : reason,
					IsPreferredTimeSlot: preferredSlot,
					PreferredDeckId: attrDef.PreferredDeckId);

				cellAttracted[coord].Add(candidate);

				if (!bestCellForCharacter.TryGetValue(attrDef.CharacterId, out var prevBest) ||
				    score > prevBest.Chara.AffinityScore)
				{
					bestCellForCharacter[attrDef.CharacterId] = (candidate, coord);
				}
			}

			cellAttracted[coord].Sort(static (a, b) =>
			{
				int cmp = b.AffinityScore.CompareTo(a.AffinityScore);
				return cmp != 0 ? cmp : string.Compare(a.CharacterId, b.CharacterId, StringComparison.Ordinal);
			});

			// Keep top 4 attracted visitors per tile for crisp 2D readability
			if (cellAttracted[coord].Count > 4)
				cellAttracted[coord].RemoveRange(4, cellAttracted[coord].Count - 4);
		}

		// ---------------------------------------------------------------------
		// Step 5: Assemble immutable cell snapshots & economy totals
		// ---------------------------------------------------------------------
		var cellSnapshots = new List<AlterSphereCellSnapshot>(width * height);
		int totalProsperity = 0;
		int totalProjectedDp = 0;
		int totalProjectedRep = 0;
		int totalPendingDp = 0;
		int totalPendingRep = 0;

		bool hasStormEye = allActiveReactions.Any(static r => string.Equals(r.ReactionId, AlterSphereCatalog.ReactionStormEye, StringComparison.OrdinalIgnoreCase));
		string weatherCycleLabel = hasStormEye
			? ((state.CycleIndex % 2 == 0) ? "风暴海眼 · 涡流爆发期" : "风暴海眼 · 晴空加速期")
			: $"{AlterSphereFormatters.GetTimeSlotLabel(state.TimeSlot)} · 星域稳定";

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				var coord = (x, y);
				if (!tileByCoord.TryGetValue(coord, out var entry))
				{
					cellSnapshots.Add(new AlterSphereCellSnapshot(
						X: x,
						Y: y,
						HasTile: false,
						InstanceId: "",
						TileDefId: "",
						TileName: "",
						TileSubtitle: "",
						Attribute: AlterSphereAttribute.Light,
						FacilityKind: AlterSphereFacilityKind.Sanctuary,
						AccentHex: "#334155",
						IconKey: "",
						Level: 0,
						Progress: 0,
						IsLocked: false,
						LockReason: "",
						IsDimensionalMerged: false,
						PendingYieldDp: 0,
						PendingYieldRep: 0,
						ClaimedDailyPlacementToday: false,
						ResonanceTier: AlterSphereResonanceTier.None,
						ResonanceGroupId: "",
						ResonanceClusterSize: 0,
						ProjectedDpYield: 0,
						ProjectedRepYield: 0,
						ProjectedProsperity: 0,
						EffectiveHazardLevel: 0,
						Tags: [],
						ActiveReactions: [],
						DuelRuleHookIds: [],
						AttractedCharacters: [],
						AssignedNpcIds: []));
					continue;
				}

				AlterSpherePlacedTile placed = entry.Tile;
				AlterSphereTileDef def = entry.Def;
				AlterSphereResonanceGroup? res = cellResonance.GetValueOrDefault(coord);
				AlterSphereResonanceTier tier = res?.Tier ?? AlterSphereResonanceTier.None;
				List<AlterSphereActiveReaction> rxList = cellReactions[coord];

				// Level, Dimensional Merge, Duty NPC, Resonance, and Reaction multipliers
				double levelMult = 1.0 + Math.Max(0, placed.Level - 1) * 0.20 + (placed.IsDimensionalMerged ? 0.35 : 0.0);
				double resMult = 1.0 + (res?.YieldBonusPercent ?? 0) / 100.0;
				double dutyMult = 1.0 + Math.Min(2, placed.AssignedNpcIds.Count) * 0.20;
				double combinedMult = levelMult * resMult * dutyMult;

				int rxDp = 0;
				int rxRep = 0;
				int rxProsp = 0;
				int rxHazard = 0;
				var hookIds = new List<string>(rxList.Count + 2);
				if (!string.IsNullOrWhiteSpace(def.DuelFieldHookId))
					hookIds.Add(def.DuelFieldHookId);
				if (tier != AlterSphereResonanceTier.None)
					hookIds.Add($"resonance_{def.Attribute.ToString().ToLowerInvariant()}_{tier.ToString().ToLowerInvariant()}");

				foreach (AlterSphereActiveReaction rx in rxList)
				{
					rxDp += rx.DpBonusDelta;
					rxRep += rx.RepBonusDelta;
					rxProsp += rx.ProsperityBonusDelta;
					rxHazard += rx.HazardDelta;
					if (!string.IsNullOrWhiteSpace(rx.DuelRuleId) && !hookIds.Contains(rx.DuelRuleId, StringComparer.OrdinalIgnoreCase))
						hookIds.Add(rx.DuelRuleId);
				}

				int scriptDp = 0, scriptRep = 0, scriptProsp = 0;
				if (scriptYieldAdjuster is not null)
				{
					(scriptDp, scriptRep, scriptProsp) = scriptYieldAdjuster(placed, def, tier, rxList);
				}

				int projDp = Math.Max(0, (int)Math.Round(def.BaseDpYield * combinedMult) + rxDp + scriptDp);
				int projRep = Math.Max(0, (int)Math.Round(def.BaseRepYield * combinedMult) + rxRep + scriptRep);
				int projProsp = Math.Max(0, (int)Math.Round(def.BaseProsperity * levelMult) + rxProsp + scriptProsp + (tier == AlterSphereResonanceTier.Domain ? 12 : tier == AlterSphereResonanceTier.Initial ? 5 : 0));
				int effHazard = Math.Clamp(def.HazardLevel + rxHazard, 0, 6);

				totalProsperity += projProsp;
				totalProjectedDp += projDp;
				totalProjectedRep += projRep;
				totalPendingDp += placed.PendingYieldDp;
				totalPendingRep += placed.PendingYieldRep;

				cellSnapshots.Add(new AlterSphereCellSnapshot(
					X: x,
					Y: y,
					HasTile: true,
					InstanceId: placed.InstanceId,
					TileDefId: def.Id,
					TileName: def.Name,
					TileSubtitle: def.Subtitle,
					Attribute: def.Attribute,
					FacilityKind: def.FacilityKind,
					AccentHex: def.AccentHex,
					IconKey: def.IconKey,
					Level: placed.Level,
					Progress: placed.Progress,
					IsLocked: placed.IsLocked,
					LockReason: placed.LockReason,
					IsDimensionalMerged: placed.IsDimensionalMerged,
					PendingYieldDp: placed.PendingYieldDp,
					PendingYieldRep: placed.PendingYieldRep,
					ClaimedDailyPlacementToday: claimedToday.Contains(placed.InstanceId),
					ResonanceTier: tier,
					ResonanceGroupId: res?.GroupId ?? "",
					ResonanceClusterSize: res?.Cells.Count ?? 1,
					ProjectedDpYield: projDp,
					ProjectedRepYield: projRep,
					ProjectedProsperity: projProsp,
					EffectiveHazardLevel: effHazard,
					Tags: def.Tags,
					ActiveReactions: rxList,
					DuelRuleHookIds: hookIds,
					AttractedCharacters: cellAttracted[coord],
					AssignedNpcIds: placed.AssignedNpcIds.ToList()));
			}
		}

		// Build hand card snapshots
		var handSnapshots = new List<AlterSphereHandCardSnapshot>(state.HandCards.Count);
		foreach (AlterSphereTileCardInstance card in state.HandCards)
		{
			if (!catalog.TryGetTile(card.TileDefId, out AlterSphereTileDef? def) || def is null)
				continue;
			handSnapshots.Add(new AlterSphereHandCardSnapshot(
				InstanceId: card.InstanceId,
				TileDefId: def.Id,
				Name: def.Name,
				Subtitle: def.Subtitle,
				Attribute: def.Attribute,
				FacilityKind: def.FacilityKind,
				AccentHex: def.AccentHex,
				IconKey: def.IconKey,
				Level: card.Level,
				Progress: card.Progress,
				IsPinned: card.IsPinned,
				IsDimensionalMerged: card.IsDimensionalMerged,
				ClaimedDailyPlacementToday: claimedToday.Contains(card.InstanceId),
				BaseDpYield: def.BaseDpYield,
				BaseRepYield: def.BaseRepYield,
				BaseProsperity: def.BaseProsperity,
				Tags: def.Tags,
				Description: def.Description));
		}

		var allAttracted = bestCellForCharacter.Values
			.Select(static v => v.Chara)
			.OrderByDescending(static c => c.AffinityScore)
			.ThenBy(static c => c.CharacterId, StringComparer.Ordinal)
			.ToList();

		bool rescueAvailable = state.SoftlockRescueDayClaimed < state.Day ||
		                       state.HandCards.Count == 0 ||
		                       tileByCoord.Count <= 1;

		int xpToNext = CalcXpToNextLevel(state.ReconstructionLevel);
		AlterSphereDebtLedgerSnapshot debtLedger = BuildDebtLedgerSnapshot(state);

		var draftSnapshot = new AlterSphereSnapshot(
			Revision: revision,
			Width: width,
			Height: height,
			Day: state.Day,
			TimeSlot: state.TimeSlot,
			TimeSlotLabel: AlterSphereFormatters.GetTimeSlotLabel(state.TimeSlot),
			CycleIndex: state.CycleIndex,
			ReconstructionLevel: state.ReconstructionLevel,
			ReconstructionXp: state.ReconstructionXp,
			ReconstructionXpToNext: xpToNext,
			TotalProsperity: totalProsperity,
			TotalProjectedDpYield: totalProjectedDp,
			TotalProjectedRepYield: totalProjectedRep,
			TotalPendingDpYield: totalPendingDp,
			TotalPendingRepYield: totalPendingRep,
			PlacedTileCount: tileByCoord.Count,
			SupportGraceStacks: state.SupportGraceStacks,
			ConsecutiveDefeats: state.ConsecutiveDefeats,
			EmergencyRescueAvailable: rescueAvailable,
			ActiveWeatherCycleLabel: weatherCycleLabel,
			Cells: cellSnapshots,
			HandCards: handSnapshots,
			ResonanceGroups: resonanceGroups,
			ActiveReactions: allActiveReactions,
			AllAttractedCharacters: allAttracted,
			LastDiff: AlterSphereRecalcDiff.Empty,
			LastStatusMessage: statusMessage,
			ManagementMode: state.ManagementMode,
			ManagementModeLabel: AlterSphereFormatters.GetManagementModeLabel(state.ManagementMode),
			DebtLedger: debtLedger);

		AlterSphereRecalcDiff diff = previousSnapshot is null
			? AlterSphereRecalcDiff.Empty
			: ComputeDiff(previousSnapshot, draftSnapshot);

		return draftSnapshot with { LastDiff = diff };
	}

	public static AlterSphereDebtLedgerSnapshot BuildDebtLedgerSnapshot(AlterSphereSaveData state)
	{
		long initial = state.InitialDebtDp > 0 ? state.InitialDebtDp : AlterSphereSaveData.DefaultInitialDebtDp;
		long accruedInterest = Math.Max(0L, state.AccruedInterestDp);
		long totalOwed = initial + accruedInterest;
		long paidMgmt = Math.Max(0L, state.PaidViaManagementDp);
		long paidDuel = Math.Max(0L, state.PaidViaDuelBountyDp);
		long paidExp = Math.Max(0L, state.PaidViaExplorationDp);
		long paidBond = Math.Max(0L, state.PaidViaBondCommissionDp);
		long paidWallet = Math.Max(0L, state.PaidViaDirectWalletDp);
		long totalPaid = Math.Min(totalOwed, paidMgmt + paidDuel + paidExp + paidBond + paidWallet);
		long remaining = Math.Max(0L, totalOwed - totalPaid);
		double ratio = totalOwed > 0 ? Math.Clamp(totalPaid / (double)totalOwed, 0.0, 1.0) : 1.0;

		int stage = ComputeDebtMilestoneStage(ratio, remaining == 0);
		int effectiveStage = Math.Max(state.DebtMilestoneStage, stage);

		string primaryRoute = ResolvePrimaryRouteLabel(paidMgmt, paidDuel, paidExp, paidBond, paidWallet);
		int nextColDay = state.NextCollectionDay > 0 ? state.NextCollectionDay : AlterSphereSaveData.DebtCycleDays;
		int daysUntil = Math.Max(0, nextColDay - Math.Max(1, state.Day));

		return new AlterSphereDebtLedgerSnapshot(
			InitialDebtDp: initial,
			RemainingDebtDp: remaining,
			TotalPaidDp: totalPaid,
			ProgressRatio: ratio,
			IsDebtCleared: remaining == 0,
			MilestoneStage: effectiveStage,
			MilestoneLabel: AlterSphereFormatters.GetDebtMilestoneLabel(effectiveStage),
			PaidViaManagementDp: paidMgmt,
			PaidViaDuelBountyDp: paidDuel,
			PaidViaExplorationDp: paidExp,
			PaidViaBondCommissionDp: paidBond,
			PaidViaDirectWalletDp: paidWallet,
			PrimaryRouteLabel: primaryRoute,
			NextCollectionDay: nextColDay,
			DaysUntilCollection: daysUntil,
			MonthlyCollectionCount: Math.Max(0, state.MonthlyCollectionCount),
			InterestRolloverCount: Math.Max(0, state.InterestRolloverCount),
			AccruedInterestDp: accruedInterest,
			MonthlyMinimumDueDp: Math.Max(0L, state.MonthlyMinimumDueDp),
			MonthlyBillDuePending: state.MonthlyBillDuePending && remaining > 0,
			LastCollectionSummary: state.LastCollectionSummary ?? "");
	}

	public static int ComputeDebtMilestoneStage(double ratio, bool cleared)
	{
		if (cleared || ratio >= 1.0) return 5;
		if (ratio >= 0.50) return 4;
		if (ratio >= 0.25) return 3;
		if (ratio >= 0.10) return 2;
		if (ratio >= 0.01) return 1;
		return 0;
	}

	private static string ResolvePrimaryRouteLabel(long mgmt, long duel, long exp, long bond, long wallet)
	{
		long total = mgmt + duel + exp + bond + wallet;
		if (total <= 0)
			return "自由选路（尚未还债）";

		(string Label, long Value)[] routes =
		[
			("箱庭经营流", mgmt),
			("打牌赏金流", duel),
			("探索淘金流", exp),
			("Gal 羁绊委托流", bond),
			("钱包直还", wallet),
		];
		(string Label, long Value) top = routes[0];
		int activeRoutes = 0;
		for (int i = 0; i < routes.Length; i++)
		{
			if (routes[i].Value > 0)
				activeRoutes++;
			if (routes[i].Value > top.Value)
				top = routes[i];
		}

		// If multiple routes each contribute meaningfully and top doesn't dominate (> 55%), label as hybrid
		if (activeRoutes >= 2 && top.Value * 100L < total * 55L)
			return "多路线自由混合";
		return top.Label;
	}

	public static AlterSphereRecalcDiff ComputeDiff(AlterSphereSnapshot before, AlterSphereSnapshot after)
	{
		var beforeByCoord = before.Cells.ToDictionary(static c => (c.X, c.Y));
		var afterByCoord = after.Cells.ToDictionary(static c => (c.X, c.Y));

		var changedCells = new List<(int X, int Y)>();
		var resonanceChanges = new List<string>();
		var summaryLines = new List<string>();

		foreach (var kv in afterByCoord)
		{
			var coord = kv.Key;
			AlterSphereCellSnapshot next = kv.Value;
			beforeByCoord.TryGetValue(coord, out AlterSphereCellSnapshot? prev);

			bool tileChanged = prev is null ||
			                   prev.HasTile != next.HasTile ||
			                   !string.Equals(prev.InstanceId, next.InstanceId, StringComparison.OrdinalIgnoreCase) ||
			                   prev.Level != next.Level ||
			                   prev.IsLocked != next.IsLocked;
			bool resChanged = prev is null || prev.ResonanceTier != next.ResonanceTier;
			bool rxChanged = prev is null || !SequenceEqualsIgnoreCase(
				prev.ActiveReactions.Select(static r => r.ReactionId),
				next.ActiveReactions.Select(static r => r.ReactionId));
			bool npcChanged = prev is null || !SequenceEqualsIgnoreCase(
				prev.AttractedCharacters.Select(static c => c.CharacterId),
				next.AttractedCharacters.Select(static c => c.CharacterId));

			if (tileChanged || resChanged || rxChanged || npcChanged)
				changedCells.Add(coord);

			if (resChanged && next.HasTile)
			{
				string prevTier = prev?.ResonanceTier.ToString() ?? "None";
				resonanceChanges.Add($"({coord.X},{coord.Y}) {next.TileName}: {prevTier} -> {next.ResonanceTier}");
			}
		}

		// Reaction diff (by ReactionId + sorted pair signature, plus reaction ID summary)
		var prevRxIds = before.ActiveReactions.Select(static r => r.ReactionId).Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var nextRxIds = after.ActiveReactions.Select(static r => r.ReactionId).Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);

		var gainedRx = nextRxIds.Except(prevRxIds, StringComparer.OrdinalIgnoreCase).OrderBy(static s => s, StringComparer.Ordinal).ToList();
		var lostRx = prevRxIds.Except(nextRxIds, StringComparer.OrdinalIgnoreCase).OrderBy(static s => s, StringComparer.Ordinal).ToList();

		// Character arrival/departure diff
		var prevChars = before.AllAttractedCharacters.Select(static c => c.CharacterId).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var nextChars = after.AllAttractedCharacters.Select(static c => c.CharacterId).ToHashSet(StringComparer.OrdinalIgnoreCase);

		var arrivedChars = nextChars.Except(prevChars, StringComparer.OrdinalIgnoreCase).OrderBy(static s => s, StringComparer.Ordinal).ToList();
		var departedChars = prevChars.Except(nextChars, StringComparer.OrdinalIgnoreCase).OrderBy(static s => s, StringComparer.Ordinal).ToList();

		int prospDelta = after.TotalProsperity - before.TotalProsperity;
		int dpDelta = after.TotalProjectedDpYield - before.TotalProjectedDpYield;
		int repDelta = after.TotalProjectedRepYield - before.TotalProjectedRepYield;

		foreach (string rxId in gainedRx)
		{
			AlterSphereActiveReaction? rx = after.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, rxId, StringComparison.OrdinalIgnoreCase));
			if (rx is not null)
				summaryLines.Add($"⚡ 触发反应「{rx.Name}」(P{rx.Priority})：{rx.TileNameA} × {rx.TileNameB}");
		}
		foreach (string rxId in lostRx)
		{
			AlterSphereActiveReaction? rx = before.ActiveReactions.FirstOrDefault(r => string.Equals(r.ReactionId, rxId, StringComparison.OrdinalIgnoreCase));
			if (rx is not null)
				summaryLines.Add($"⊘ 断开反应「{rx.Name}」");
		}
		if (arrivedChars.Count > 0)
		{
			string names = string.Join("、", arrivedChars.Select(id => after.AllAttractedCharacters.FirstOrDefault(c => c.CharacterId == id)?.DisplayName ?? id));
			summaryLines.Add($"✦ 新吸引驻留：{names}");
		}
		if (departedChars.Count > 0)
		{
			string names = string.Join("、", departedChars.Select(id => before.AllAttractedCharacters.FirstOrDefault(c => c.CharacterId == id)?.DisplayName ?? id));
			summaryLines.Add($"↘ 离开星域：{names}");
		}
		if (prospDelta != 0 || dpDelta != 0)
		{
			summaryLines.Add($"📊 繁荣 {(prospDelta >= 0 ? "+" : "")}{prospDelta} · 周期DP {(dpDelta >= 0 ? "+" : "")}{dpDelta}");
		}

		changedCells.Sort(static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

		return new AlterSphereRecalcDiff(
			ChangedCells: changedCells,
			GainedReactionIds: gainedRx,
			LostReactionIds: lostRx,
			ResonanceChanges: resonanceChanges,
			ArrivedCharacterIds: arrivedChars,
			DepartedCharacterIds: departedChars,
			TotalProsperityDelta: prospDelta,
			TotalProjectedDpDelta: dpDelta,
			TotalProjectedRepDelta: repDelta,
			SummaryLines: summaryLines);
	}

	public static int CalcXpToNextLevel(int level) => 100 + Math.Max(0, level - 1) * 60;

	private static bool MatchesPair(IReadOnlyList<string> tagsA, IReadOnlyList<string> tagsB, string reqA, string reqB)
	{
		if (string.IsNullOrWhiteSpace(reqA) || string.IsNullOrWhiteSpace(reqB))
			return false;
		bool aHas1 = tagsA.Contains(reqA, StringComparer.OrdinalIgnoreCase);
		bool bHas2 = tagsB.Contains(reqB, StringComparer.OrdinalIgnoreCase);
		if (aHas1 && bHas2)
			return true;

		bool aHas2 = tagsA.Contains(reqB, StringComparer.OrdinalIgnoreCase);
		bool bHas1 = tagsB.Contains(reqA, StringComparer.OrdinalIgnoreCase);
		return aHas2 && bHas1;
	}

	private static bool SequenceEqualsIgnoreCase(IEnumerable<string> a, IEnumerable<string> b)
	{
		var listA = a.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase).ToList();
		var listB = b.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase).ToList();
		if (listA.Count != listB.Count) return false;
		for (int i = 0; i < listA.Count; i++)
		{
			if (!string.Equals(listA[i], listB[i], StringComparison.OrdinalIgnoreCase))
				return false;
		}
		return true;
	}
}
