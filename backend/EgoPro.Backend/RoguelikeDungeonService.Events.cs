using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	public DungeonActionOutcome EnterNode(string nodeId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is null || !run.IsActive || run.IsCompleted || run.IsFailed)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.run.required"), BuildSnapshotInternal());

			if (!string.IsNullOrEmpty(run.PendingEventKind))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.event.pending"), BuildSnapshotInternal());

			DungeonNodeState? target = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, nodeId, StringComparison.Ordinal));
			if (target is null)
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.node.missing", ("id", nodeId)), BuildSnapshotInternal());

			if (!IsNodeReachableInternal(run, target))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.node.blocked"), BuildSnapshotInternal());

			switch (target.Kind)
			{
				case DungeonNodeKind.NormalDuel:
				case DungeonNodeKind.EliteDuel:
				case DungeonNodeKind.BossDuel:
				{
					if (run.ActiveDuelNodeId == target.NodeId)
						return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), BuildLaunchDescriptorInternal(run, target));
					run.ActiveDuelNodeId = target.NodeId;
					DungeonLaunchDuelDescriptor launch = BuildLaunchDescriptorInternal(run, target);
					_lastStatusMessage = _content.FormatText("dungeon.duel.enter", ("floor", target.Floor + 1), ("title", target.Title), ("enemy", target.OpponentName), ("lp", run.CurrentLp));
					AppendRunLog(run, _content.FormatText("dungeon.duel.start_log", ("floor", target.Floor + 1), ("enemy", target.OpponentName)));
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal(), DuelLaunch: launch);
				}

				case DungeonNodeKind.RestSite:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "rest";
					run.PendingEventNodeId = target.NodeId;
					_lastStatusMessage = _content.FormatText("dungeon.rest.enter", ("floor", target.Floor + 1), ("heal", ComputeRestHeal(run)));
					AppendRunLog(run, _content.FormatText("dungeon.rest.log", ("floor", target.Floor + 1)));
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.Treasure:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "treasure";
					run.PendingEventNodeId = target.NodeId;
					run.PendingRelicOptions = RollRelicChoicesInternal(run, 3);
					if (run.PendingRelicOptions.Count == 0)
					{
						CompletePendingNodeInternal(run);
						int bonus = DungeonValue("dungeon_reward", 240, 0, 1_000_000, "treasure_dp");
						run.EarnedDp += bonus;
						_cardShop.GrantStorytellerReward(bonus, DungeonValue("dungeon_reward", 6, 0, 1000, "treasure_rep"), 0, CardShopRarity.SR, _content.UiText("dungeon.treasure.source"));
						_lastStatusMessage = _content.FormatText("dungeon.treasure.convert", ("dp", bonus));
						AppendRunLog(run, _content.FormatText("dungeon.treasure.convert_log", ("dp", bonus)));
					}
					else
					{
						_lastStatusMessage = _content.FormatText("dungeon.treasure.enter", ("floor", target.Floor + 1), ("count", run.PendingRelicOptions.Count));
						AppendRunLog(run, _content.FormatText("dungeon.treasure.log", ("floor", target.Floor + 1)));
					}
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.Merchant:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "merchant";
					run.PendingEventNodeId = target.NodeId;
					run.MerchantPurgeUsed = false;
					RollMerchantInventoryInternal(run, target);
					_lastStatusMessage = _content.FormatText("dungeon.merchant.enter", ("floor", target.Floor + 1));
					AppendRunLog(run, _content.FormatText("dungeon.merchant.log", ("floor", target.Floor + 1)));
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}

				case DungeonNodeKind.MysteryEvent:
				default:
				{
					run.CurrentNodeId = target.NodeId;
					run.CurrentFloor = target.Floor;
					run.PendingEventKind = "mystery";
					run.PendingEventNodeId = target.NodeId;
					if (_mysteries.Count == 0)
					{
						SkipMissingEvent(run);
						SaveStateSafe();
						return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
					}
					var rng = new Random(run.Seed ^ (target.Floor * 7919 + target.Column * 104729));
					DungeonMysteryDef mys = _mysteries[rng.Next(_mysteries.Count)];
					run.PendingMysteryId = mys.Id;
					_lastStatusMessage = _content.FormatText("dungeon.mystery.enter", ("floor", target.Floor + 1), ("title", mys.Title));
					AppendRunLog(run, _content.FormatText("dungeon.mystery.log", ("title", mys.Title)));
					SaveStateSafe();
					return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
				}
			}
		}
	}

	public DungeonActionOutcome ResolveRestHeal()
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "rest", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.rest.absent"), BuildSnapshotInternal());

			int before = run.CurrentLp;
			run.CurrentLp += ComputeRestHeal(run);
			int gained = run.CurrentLp - before;
			CompletePendingNodeInternal(run);
			_lastStatusMessage = _content.FormatText("dungeon.rest.heal", ("gained", gained), ("lp", run.CurrentLp), ("max", run.MaxLp));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveRestPurgeCard(int cardCode)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "rest", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.rest.absent"), BuildSnapshotInternal());

			if (run.RunMainDeck.Count <= MinRunMainDeckSize)
				return new DungeonActionOutcome(false, _content.FormatText("dungeon.deck.min", ("size", MinRunMainDeckSize)), BuildSnapshotInternal());

			int idx = run.RunMainDeck.IndexOf(cardCode);
			if (idx < 0)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.deck.missing"), BuildSnapshotInternal());

			run.RunMainDeck.RemoveAt(idx);
			run.PurgesUsed++;
			string cname = ResolveCardName(cardCode);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = _content.FormatText("dungeon.rest.purged", ("card", cname), ("count", run.RunMainDeck.Count));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveTreasurePickRelic(string relicId)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "treasure", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.treasure.absent"), BuildSnapshotInternal());

			DungeonRelicDef? relic = FindRelicById(relicId);
			if (relic is null || run.RelicIds.Contains(relic.Id) || !run.PendingRelicOptions.Contains(relic.Id, StringComparer.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.treasure.invalid"), BuildSnapshotInternal());

			ApplyRelicInternal(run, relic);
			CompletePendingNodeInternal(run);
			_lastStatusMessage = _content.FormatText("dungeon.treasure.acquired", ("relic", relic.Name), ("detail", relic.Description));
			AppendRunLog(run, _lastStatusMessage);
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome ResolveMysteryChoice(string choiceKey)
	{
		lock (_sync)
		{
			RoguelikeDungeonRun? run = _save.ActiveRun;
			if (run is not { IsActive: true, IsFailed: false, IsCompleted: false } || !string.Equals(run.PendingEventKind, "mystery", StringComparison.Ordinal))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.mystery.absent"), BuildSnapshotInternal());

			DungeonMysteryDef? mys = _mysteries.FirstOrDefault(m => m.Id == run.PendingMysteryId);
			string normalized = (choiceKey ?? "").Trim().ToLowerInvariant();
			if (mys is null || !IsMysteryChoiceAvailable(mys, normalized))
				return new DungeonActionOutcome(false, _content.UiText("dungeon.mystery.invalid"), BuildSnapshotInternal());

			_scriptOutcomeMessage = "";
			_scriptOutcomeKey = "";
			_scriptOutcomeItem = "";
			int beforeLp = run.CurrentLp;
			int beforeDp = run.EarnedDp;
			bool handled = _rulesEngine.TryInvokeBoolRule("on_dungeon_mystery_choice", mys.Id, mys.Title, normalized);
			string msg;
			if (handled && !string.IsNullOrWhiteSpace(_scriptOutcomeKey))
			{
				msg = _content.FormatText(_scriptOutcomeKey, ("title", mys.Title), ("item", _scriptOutcomeItem),
					("dp", run.EarnedDp - beforeDp), ("lp", run.CurrentLp), ("max", run.MaxLp),
					("gain", Math.Max(0, run.CurrentLp - beforeLp)), ("loss", Math.Max(0, beforeLp - run.CurrentLp)));
			}
			else if (handled)
			{
				msg = string.IsNullOrWhiteSpace(_scriptOutcomeMessage)
					? _content.FormatText("dungeon.mystery.done", ("title", mys.Title))
					: _scriptOutcomeMessage;
			}
			else
			{
				int dp = ((IEraDungeonScriptHost)this).GrantDp(
					DungeonValue("dungeon_reward", 120, 0, 1_000_000, "mystery_dp"),
					DungeonValue("dungeon_reward", 3, 0, 1000, "mystery_rep"), "R", mys.Title);
				msg = _content.FormatText("dungeon.mystery.reward", ("title", mys.Title), ("dp", dp));
			}

			CompletePendingNodeInternal(run);
			_lastStatusMessage = msg;
			AppendRunLog(run, msg);
			SaveStateSafe();
			return new DungeonActionOutcome(true, msg, BuildSnapshotInternal());
		}
	}

	private void CompletePendingNodeInternal(RoguelikeDungeonRun run)
	{
		DungeonNodeState? node = run.Nodes.FirstOrDefault(n => string.Equals(n.NodeId, run.PendingEventNodeId, StringComparison.Ordinal));
		if (node is not null)
		{
			node.Cleared = true;
			int floorNum = node.Floor + 1;
			if (floorNum > _save.BestFloorReached)
				_save.BestFloorReached = floorNum;
		}
		ClearPendingEvent(run);
	}

	private static void ClearPendingEvent(RoguelikeDungeonRun run)
	{
		run.PendingEventKind = "";
		run.PendingEventNodeId = "";
		run.PendingRelicOptions.Clear();
		run.PendingMysteryId = "";
		run.PendingMerchantCards.Clear();
		run.PendingMerchantRelics.Clear();
		run.MerchantPurgeUsed = false;
	}

	private List<string> RollRelicChoicesInternal(RoguelikeDungeonRun run, int count)
	{
		var unowned = _relics
			.Where(r => !run.RelicIds.Contains(r.Id, StringComparer.Ordinal))
			.Select(static r => r.Id)
			.ToList();
		if (unowned.Count <= count)
			return unowned;

		var rng = new Random(run.Seed ^ (Math.Max(0, run.CurrentFloor) * 31337 + run.RelicIds.Count * 97));
		var picks = new List<string>(count);
		while (picks.Count < count && unowned.Count > 0)
		{
			int idx = rng.Next(unowned.Count);
			picks.Add(unowned[idx]);
			unowned.RemoveAt(idx);
		}
		return picks;
	}
}
