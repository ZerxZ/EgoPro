namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// 卡组编辑器切场景时暂存一次邀约。读档、建档会替换 NPC 实例，即使同名也不应接续旧邀约。
	private sealed record SuspendedNpcDuel(RpgNpcState Opponent, string RoomId, string OpponentRoomId, string DeckOverride);
	private SuspendedNpcDuel? _suspendedNpcDuel;

	public void SuspendNpcDuelInvitation(PendingExplorationDuelLaunch invitation)
	{
		lock (_sync)
		{
			_suspendedNpcDuel = null;
			if (invitation.ModeKey != "single_1v1" || string.IsNullOrEmpty(invitation.NpcId)
			    || invitation.IncidentId.Length != 0 || invitation.ShopCustomerId.Length != 0
			    || invitation.DungeonNodeId.Length != 0 || invitation.PartnerNpcId.Length != 0) return;

			var opponent = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id == invitation.NpcId);
			if (opponent is null) return;
			// 普通邀约返回时读取对手最新的卡组。剧本单独指定的挑战卡组应保持不变。
			string deckOverride = string.Equals(invitation.BotDeckId, opponent.PreferredDeckId, StringComparison.OrdinalIgnoreCase)
				? "" : invitation.BotDeckId;
			_suspendedNpcDuel = new(opponent, _state.CurrentRoomId, opponent.CurrentRoomId, deckOverride);
		}
	}

	public PendingExplorationDuelLaunch? ResumeNpcDuelInvitation(string npcId, string wagerKind)
	{
		lock (_sync)
		{
			var saved = _suspendedNpcDuel;
			_suspendedNpcDuel = null;
			if (saved is null || saved.Opponent.Id != npcId || !saved.Opponent.IsUnlocked
			    || saved.RoomId != _state.CurrentRoomId || saved.OpponentRoomId != saved.Opponent.CurrentRoomId
			    || !_state.Npcs.Any(n => ReferenceEquals(n, saved.Opponent))) return null;

			// 剧本可以点名非当前焦点的角色，不应通过指令 101 重新选择同室第一人。
			return PrepareStoryDuel(npcId, saved.DeckOverride, wagerKind);
		}
	}
}
