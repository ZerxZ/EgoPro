using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	public DungeonLaunchDuelDescriptor? GetPendingLaunchForNode(string nodeId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive)
				return null;
			DungeonNodeState? node = FindPendingDuel(run, nodeId);
			if (node is null)
				return null;
			return BuildLaunchDescriptorInternal(run, node);
		}
	}

	private static DungeonNodeState? FindPendingDuel(RoguelikeDungeonRun run, string nodeId)
	{
		if (string.IsNullOrEmpty(nodeId) || run.ActiveDuelNodeId != nodeId)
			return null;

		var node = run.Nodes.FirstOrDefault(n => n.NodeId == nodeId);
		return node is { Kind: DungeonNodeKind.NormalDuel or DungeonNodeKind.EliteDuel or DungeonNodeKind.BossDuel }
			&& IsNodeReachableInternal(run, node) ? node : null;
	}

	public DungeonActionOutcome RecordDuelResult(string nodeId, bool playerWon, int remainingPlayerLp, int turns)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.duel.absent"), BuildSnapshotInternal());

			string resolvedId = !string.IsNullOrWhiteSpace(nodeId) ? nodeId : run.ActiveDuelNodeId;
			DungeonNodeState? node = FindPendingDuel(run, resolvedId);
			if (node is null)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.duel.invalid"), BuildSnapshotInternal());

			run.ActiveDuelNodeId = "";
			if (!playerWon)
			{
				run.IsActive = false;
				run.IsFailed = true;
				run.CurrentLp = 0;
				int reached = Math.Max(1, node.Floor + 1);
				if (reached > _save.BestFloorReached)
					_save.BestFloorReached = reached;

				int consolation = DungeonValue("calc_dungeon_consolation_dp", 0, 0, 1_000_000, run.BattlesWon);
				run.EarnedDp += consolation;
				_cardShop.GrantStorytellerReward(consolation, DungeonValue("dungeon_reward", 4, 0, 1000, "loss_rep"), 0, CardShopRarity.R, _content.FormatText("dungeon.duel.loss_bill", ("floor", reached)));
				_lastStatusMessage = _content.FormatText("dungeon.duel.loss", ("floor", reached), ("title", node.Title), ("turns", Math.Max(1, turns)), ("dp", consolation));
				AppendRunLog(run, _lastStatusMessage);
				SaveStateSafe();
				return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
			}

			node.Cleared = true;
			run.CurrentNodeId = node.NodeId;
			run.CurrentFloor = node.Floor;
			run.BattlesWon++;
			int floorNum = node.Floor + 1;
			if (floorNum > _save.BestFloorReached)
				_save.BestFloorReached = floorNum;

			int postWinHeal = ComputeTotalPostWinHeal(run);
			int carryLp = remainingPlayerLp > 0 ? Math.Clamp(remainingPlayerLp, 500, run.MaxLp) : Math.Max(500, run.CurrentLp);
			postWinHeal = Math.Clamp(postWinHeal, 0, Math.Max(0, run.MaxLp - carryLp));
			run.CurrentLp = carryLp + postWinHeal;

			float dpMult = ComputeTotalDpMultiplier(run);
			string kind = node.Kind.ToString();
			int baseDp = DungeonValue("calc_dungeon_battle_base_dp", 0, 0, 1_000_000, kind, node.Floor);
			int dpGain = AwardDp(baseDp, dpMult);
			int repGain = DungeonValue("calc_dungeon_battle_rep", 0, 0, 1000, kind);
			int bonusCard = DungeonValue("dungeon_bonus_card", 0, 0, int.MaxValue, kind);
			CardShopRarity bonusRarity = _rulesEngine.TryInvokeString("dungeon_bonus_rarity", out string rarity, kind)
				&& Enum.TryParse(rarity, true, out CardShopRarity parsed) && Enum.IsDefined(parsed)
				? parsed : CardShopRarity.R;
			string bonusNote = bonusCard > 0
				? _content.FormatText("dungeon.duel.bonus", ("rarity", bonusRarity), ("card", ResolveCardName(bonusCard)))
				: "";

			run.EarnedDp += dpGain;
			_cardShop.GrantStorytellerReward(dpGain, repGain, bonusCard, bonusRarity, _content.FormatText("dungeon.duel.win_bill", ("floor", floorNum), ("title", node.Title)));

			bool resonance = node.Kind is DungeonNodeKind.EliteDuel or DungeonNodeKind.BossDuel;

			if (node.Kind == DungeonNodeKind.BossDuel)
			{
				run.IsActive = false;
				run.IsCompleted = true;
				_save.TotalClears++;
				_lastStatusMessage = _content.FormatText("dungeon.duel.clear", ("floor", TotalFloors), ("enemy", node.OpponentName), ("dp", dpGain), ("rep", repGain), ("bonus", bonusNote));
				AppendRunLog(run, _lastStatusMessage);
			}
			else
			{
				string healNote = postWinHeal > 0 ? _content.FormatText("dungeon.duel.heal", ("amount", postWinHeal)) : "";
				if (node.Kind == DungeonNodeKind.EliteDuel)
				{
					List<string> opts = RollRelicChoicesInternal(run, 3);
					if (opts.Count > 0)
					{
						run.PendingEventKind = "treasure";
						run.PendingEventNodeId = node.NodeId;
						run.PendingRelicOptions = opts;
					}
				}
				_lastStatusMessage = _content.FormatText("dungeon.duel.win", ("floor", floorNum), ("title", node.Title), ("dp", dpGain), ("lp", run.CurrentLp), ("heal", healNote), ("bonus", bonusNote));
				AppendRunLog(run, _lastStatusMessage);
			}

			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), TriggeredSpiritResonance: resonance);
		}
	}

	private DungeonLaunchDuelDescriptor BuildLaunchDescriptorInternal(RoguelikeDungeonRun run, DungeonNodeState node)
	{
		var inlineDeck = new YdkDeckData(
			_content.FormatText("dungeon.duel.deck", ("deck", run.SourceDeckName), ("floor", node.Floor + 1)),
			[.. run.RunMainDeck],
			[.. run.RunExtraDeck],
			[.. run.RunSideDeck],
			[]);
		int startHand = Math.Clamp(5 + run.StartHandBonus, 5, 8);
		return new DungeonLaunchDuelDescriptor(
			NodeId: node.NodeId,
			Floor: node.Floor,
			Kind: node.Kind,
			OpponentName: node.OpponentName,
			BotDeckId: node.BotDeckId,
			StartLp: Math.Clamp(run.CurrentLp, 500, 32000),
			StartHand: startHand,
			InlineDeck: inlineDeck);
	}
}
