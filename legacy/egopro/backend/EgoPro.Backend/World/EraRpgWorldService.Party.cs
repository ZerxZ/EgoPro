using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	/// <summary>按勾选顺序设置本轮同室互动成员，第一位继续作为单人行动焦点。</summary>
	public ExplorationActionOutcome SetInteractionGroup(IReadOnlyList<string> memberIds)
	{
		lock (_sync)
		{
			string[] ids = memberIds.Distinct(StringComparer.Ordinal).ToArray();
			var available = GetOrderedRoomNpcsLocked(_state.CurrentRoomId)
				.Where(static n => n.IsUnlocked).Select(static n => n.Id).ToHashSet(StringComparer.Ordinal);
			if (ids.Length < 2 || !ids.All(available.Contains))
				return FailCommand(_worldContent.UiText("world.party.select_more"));
			_state.InteractionMemberIds = ids;
			_state.IsGroupInteractionMode = true;
			_state.SelectedTargetNpcId = ids[0];
			_lastStatusMessage = _worldContent.FormatText("world.party.group_selected", ("idsLength", ids.Length));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	private string[] InteractionIdsLocked()
	{
		var room = GetOrderedRoomNpcsLocked(_state.CurrentRoomId).Where(static n => n.IsUnlocked)
			.Select(static n => n.Id);
		if (!_state.IsGroupInteractionMode || _state.InteractionMemberIds is not { Length: > 0 })
			return room.ToArray();
		var available = room.ToHashSet(StringComparer.Ordinal);
		return _state.InteractionMemberIds.Where(available.Contains).Distinct(StringComparer.Ordinal).ToArray();
	}

	private int GiftCostLocked() =>
		_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_cost", out int cost) ? cost : 60;

	public ExplorationActionOutcome ToggleGroupInteractionMode()
	{
		lock (_sync)
		{
			if (!_state.IsGroupInteractionMode)
				return SetInteractionGroup(GetOrderedRoomNpcsLocked(_state.CurrentRoomId)
					.Where(static n => n.IsUnlocked).Select(static n => n.Id).ToArray());
			_state.IsGroupInteractionMode = false;
			_state.InteractionMemberIds = [];
			string msg = _worldContent.UiText("world.party.single");
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Promotes a traveling companion to lead 2v2 Tag Duel partner (<c>CompanionOrder = 1</c>).</summary>
	public ExplorationActionOutcome SetLeadCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.party.absent"), BuildExplorationSnapshotInternal());

			int order = 2;
			foreach (RpgNpcState other in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				if (other.Id == npc.Id)
				{
					other.CompanionOrder = 1;
					other.ThoughtTag = _worldContent.UiText("world.party.lead");
				}
				else
				{
					other.CompanionOrder = order++;
				}
			}
			_state.SelectedTargetNpcId = npc.Id;
			string msg = _worldContent.FormatText("world.party.lead_status", ("npc", CharacterName(npc)));
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SelectTargetNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.party.not_here"), BuildExplorationSnapshotInternal());

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(npc.Id, 180);
			string msg = _worldContent.FormatText("world.party.selected", ("npc", CharacterName(npc)));
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.command.no_companion"), BuildExplorationSnapshotInternal());

			bool wasFollowing = npc.IsFollowingPlayer;
			var res = wasFollowing ? DismissCompanion(npc.Id) : InviteCompanion(npc.Id);
			bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
			string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Invites a character in the current room to join the player's traveling companion party (unlimited companions).</summary>
	public IReadOnlyDictionary<string, object?> InviteCompanion(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return BuildResult(false, _worldContent.UiText("world.party.missing"));
			if (npc.IsFollowingPlayer)
				return BuildResult(true, _worldContent.FormatText("world.party.already_member", ("npc", CharacterName(npc))));

			int curCount = _state.Npcs.Count(static n => n.IsFollowingPlayer);
			int nextOrder = _state.Npcs.Where(static n => n.IsFollowingPlayer).Select(static n => n.CompanionOrder).DefaultIfEmpty(0).Max() + 1;
			npc.IsFollowingPlayer = true;
			npc.CompanionOrder = nextOrder;
			npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
			npc.ThoughtTag = nextOrder == 1 ? _worldContent.UiText("world.party.lead") : _worldContent.UiText("world.party.following");
			npc.Mood = MathF.Min(100f, npc.Mood + 10f);
			npc.Favorability = Math.Clamp(npc.Favorability + 8, 0, 999);
			_state.SelectedTargetNpcId = npc.Id;
			AdvanceNpcSchedulesLocked();

			_worldScriptEngine?.TryInvokeKojoEvent([$"world_companion_join_{npc.Id}", "world_companion_join"], npc.Id,
				rt => rt.SetGlobal("party_count", curCount + 1));

			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, _worldContent.FormatText("world.party.joined", ("npc", CharacterName(npc)), ("curCount", curCount + 1)));
		}
	}

	/// <summary>Invites every unlocked character currently in the player's room to join the traveling party (unlimited).</summary>
	public ExplorationActionOutcome InviteAllPresentCompanionsTyped()
	{
		lock (_sync)
		{
			List<RpgNpcState> candidates = _state.Npcs
				.Where(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal) && !n.IsFollowingPlayer)
				.OrderByDescending(static n => n.Favorability)
				.ToList();
			if (candidates.Count == 0)
			{
				string msgNone = _worldContent.UiText("world.party.all_joined");
				_lastStatusMessage = msgNone;
				return new ExplorationActionOutcome(false, msgNone, BuildExplorationSnapshotInternal());
			}

			int nextOrder = _state.Npcs.Where(static n => n.IsFollowingPlayer).Select(static n => n.CompanionOrder).DefaultIfEmpty(0).Max() + 1;
			foreach (RpgNpcState npc in candidates)
			{
				npc.IsFollowingPlayer = true;
				npc.CompanionOrder = nextOrder++;
				npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
				npc.ThoughtTag = npc.CompanionOrder == 1 ? _worldContent.UiText("world.party.lead") : _worldContent.UiText("world.party.following");
				npc.Mood = MathF.Min(100f, npc.Mood + 6f);
			}

			AdvanceNpcSchedulesLocked();
			int totalParty = _state.Npcs.Count(static n => n.IsFollowingPlayer);
			string summary = candidates.Count <= 3
				? string.Join("、", candidates.Select(n => CharacterShortName(n)))
				: _worldContent.FormatText("world.party.party_summary", ("names", string.Join("、", candidates.Take(3).Select(n => CharacterShortName(n)))), ("candidatesCount", candidates.Count));
			string msg = _worldContent.FormatText("world.party.invite_many", ("summary", summary), ("totalParty", totalParty));
			AppendDividerEntry(_worldContent.FormatText("world.party.invite_status", ("candidatesCount", candidates.Count), ("totalParty", totalParty)));
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Politely parts ways with one traveling companion (or <c>"all"</c> to dissolve the entire party).</summary>
	public IReadOnlyDictionary<string, object?> DismissCompanion(string npcId)
	{
		lock (_sync)
		{
			if (string.Equals(npcId, "all", StringComparison.OrdinalIgnoreCase))
			{
				var allComps = _state.Npcs.Where(static n => n.IsFollowingPlayer).ToList();
				if (allComps.Count == 0)
					return BuildResult(false, _worldContent.UiText("world.party.empty"));
				foreach (var c in allComps)
				{
					c.IsFollowingPlayer = false;
					c.CompanionOrder = 0;
					c.CurrentJob = RpgNpcJobKind.WanderSocialize;
					c.ThoughtTag = _worldContent.UiText("world.party.leave_all_tag");
					AnchorNpcInCurrentRoomLocked(c.Id, 120);
				}
				AppendDividerEntry(_worldContent.FormatText("world.party.disbanded", ("allCompsCount", allComps.Count)));
				AdvanceNpcSchedulesLocked();
				_snapshotRevision++;
				SaveStateSafe();
				return BuildResult(true, _worldContent.UiText("world.party.left_all"));
			}

			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return BuildResult(false, _worldContent.UiText("world.party.absent"));

			npc.IsFollowingPlayer = false;
			npc.CompanionOrder = 0;
			npc.CurrentJob = RpgNpcJobKind.WanderSocialize;
			npc.ThoughtTag = _worldContent.UiText("world.party.left_tag");
			AnchorNpcInCurrentRoomLocked(npc.Id, 120);

			// Re-compact CompanionOrder so slot #1 stays valid lead partner
			int ord = 1;
			foreach (RpgNpcState rem in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				rem.CompanionOrder = ord++;
				if (rem.CompanionOrder == 1)
					rem.ThoughtTag = _worldContent.UiText("world.party.lead");
			}

			_worldScriptEngine?.TryInvokeKojoEvent([$"world_companion_leave_{npc.Id}", "world_companion_leave"], npc.Id);
			AdvanceNpcSchedulesLocked();
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, _worldContent.FormatText("world.party.left", ("npc", CharacterName(npc))));
		}
	}

	/// <summary>Selects a present NPC in the current room as the active <c>TARGET</c>.</summary>
	public IReadOnlyDictionary<string, object?> SelectTargetNpc(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return BuildResult(false, _worldContent.UiText("world.map.not_here"));

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(npc.Id, 180);
			_snapshotRevision++;
			return BuildResult(true, _worldContent.FormatText("world.map.target", ("npc", CharacterName(npc))));
		}
	}
}
