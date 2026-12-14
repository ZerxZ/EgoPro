namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// 只在首次选卡成功后调用。读档及热重载保留人物当前持有的卡组。
	private void AssignOpeningRivalsLocked(string selectedDeck)
	{
		var script = _worldScriptEngine;
		if (script is null || !script.TryInvokeString("world_intro_rival", out string room, "meeting")
		    || !_roomsById.ContainsKey(room)) return;

		(RpgNpcState Npc, string Deck)? Resolve(string seat)
		{
			if (!script.TryInvokeString("world_intro_rival", out string id, seat)
			    || _openWorld.FindCharacter(id) is not { IsCardSpirit: false, ScriptOnly: false }
			    || !script.TryInvokeString("world_intro_rival_deck", out string deckId, selectedDeck, seat)
			    || string.Equals(deckId, selectedDeck, StringComparison.OrdinalIgnoreCase)) return null;

			var deck = _worldContent.StarterDecks.FirstOrDefault(d =>
				d.Id.Equals(deckId, StringComparison.OrdinalIgnoreCase) && d.MainCardCodes.Count is >= 40 and <= 60);
			var npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && !n.IsCardSpirit
			    && n.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
			if (deck is null || npc is null || !string.IsNullOrEmpty(npc.CustomDeckLabel)) return null;
			return (npc, deck.Id);
		}

		// 两份分配一起校验再变更，避免 Mod 只提供了部分角色或牌组时留下半套状态。
		if (Resolve("first") is not { } first || Resolve("second") is not { } second
		    || ReferenceEquals(first.Npc, second.Npc)
		    || first.Deck.Equals(second.Deck, StringComparison.OrdinalIgnoreCase)) return;

		int stay = script.TryInvokeInt("world_intro_rival_stay", out int minutes) ? Math.Clamp(minutes, 0, 1440) : 0;
		foreach (var (npc, deckId) in new[] { first, second })
		{
			npc.PreferredDeckId = deckId;
			npc.CurrentRoomId = room;
			AnchorNpcInCurrentRoomLocked(npc.Id, stay);
		}
	}
}
