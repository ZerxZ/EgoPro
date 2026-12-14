using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	public ExplorationActionOutcome ToggleFavoriteNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.unknown"), BuildExplorationSnapshotInternal());

			npc.IsFavorite = !npc.IsFavorite;
			if (!npc.IsFavorite)
				npc.FavoriteSlot = 0;
			else if (npc.FavoriteSlot <= 0)
				npc.FavoriteSlot = FindFirstFreeFavoriteSlotLocked();
			_lastStatusMessage = npc.IsFavorite
				? _worldContent.FormatText("world.roster.favorite", ("npc", CharacterName(npc)), ("favoriteSlot", npc.FavoriteSlot > 0 ? _worldContent.FormatText("world.roster.slot", ("favoriteSlot", npc.FavoriteSlot)) : _worldContent.UiText("world.roster.list")))
				: _worldContent.FormatText("world.roster.unfavorite", ("npc", CharacterName(npc)));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	private int FindFirstFreeFavoriteSlotLocked()
	{
		for (int slot = 1; slot <= 5; slot++)
		{
			if (!_state.Npcs.Any(n => n.FavoriteSlot == slot))
				return slot;
		}
		return 0;
	}

	public ExplorationActionOutcome SetNpcFavoriteSlotTyped(string npcId, int slot)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.unknown"), BuildExplorationSnapshotInternal());

			int clamped = Math.Clamp(slot, 0, 5);
			if (clamped == 0 || npc.FavoriteSlot == clamped)
			{
				npc.FavoriteSlot = 0;
				npc.IsFavorite = false;
				_lastStatusMessage = _worldContent.FormatText("world.roster.cancel_slot", ("npc", CharacterName(npc)));
			}
			else
			{
				foreach (RpgNpcState other in _state.Npcs)
				{
					if (!ReferenceEquals(other, npc) && other.FavoriteSlot == clamped)
						other.FavoriteSlot = 0;
				}
				npc.FavoriteSlot = clamped;
				npc.IsFavorite = true;
				_lastStatusMessage = _worldContent.FormatText("world.roster.assign_slot", ("npc", CharacterName(npc)), ("clamped", clamped));
			}
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcSpeechProfileTyped(string npcId, string speechStyleKey, string customColorHex)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.unknown"), BuildExplorationSnapshotInternal());

			npc.SpeechStyleKey = (speechStyleKey ?? "").Trim();
			string cleanHex = (customColorHex ?? "").Trim();
			if (!string.IsNullOrEmpty(cleanHex) && !cleanHex.StartsWith('#'))
				cleanHex = "#" + cleanHex;
			npc.CustomDialogColorHex = cleanHex.Length is 7 or 9 ? cleanHex : "";
			if (!string.IsNullOrEmpty(npc.CustomDialogColorHex))
				npc.AccentHex = npc.CustomDialogColorHex;

			string styleLabel = string.IsNullOrEmpty(npc.SpeechStyleKey) ? _worldContent.UiText("world.roster.default_voice") : npc.SpeechStyleKey;
			_lastStatusMessage = _worldContent.FormatText("world.roster.voice", ("npc", CharacterName(npc)), ("styleLabel", styleLabel));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome GiveShopItem(string npcId, string productId)
	{
		lock (_sync)
		{
			var npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id == npcId);
			if (npc is null) return new(false, _worldContent.UiText("world.roster.gift_missing"), BuildExplorationSnapshotInternal());
			var (name, amount) = _cardShop.ConsumeGift(productId);
			if (amount == 0) return new(false, _worldContent.UiText("world.roster.inventory_missing"), BuildExplorationSnapshotInternal());
			npc.ReceivedGoods ??= [];
			npc.ReceivedGoods[productId] = npc.ReceivedGoods.GetValueOrDefault(productId) + 1;
			int delta = Math.Min(999 - npc.Favorability, amount);
			npc.Favorability += delta;
			return RecordMarketInteraction(_worldContent.FormatText("world.roster.gift", ("npc", CharacterName(npc)), ("name", name), ("delta", delta)));
		}
	}

	internal ExplorationActionOutcome SetNpcDeck(string npcId, DeckOptionInfo? option)
	{
		lock (_sync)
		{
			var npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id == npcId);
			if (npc is null || option is null)
				return new(false, _worldContent.UiText("world.roster.deck_missing"), BuildExplorationSnapshotInternal());
			npc.PreferredDeckId = option.Id;
			npc.CustomDeckLabel = option.DisplayName;
			return RecordMarketInteraction(_worldContent.FormatText("world.roster.deck", ("npc", CharacterName(npc)), ("displayName", option.DisplayName)));
		}
	}

	private ExplorationActionOutcome RecordMarketInteraction(string message)
	{
		AppendSystemEntry(message);
		_lastStatusMessage = message;
		_snapshotRevision++;
		SaveStateSafe();
		return new(true, message, BuildExplorationSnapshotInternal());
	}

	public ExplorationActionOutcome ToggleShopStaffTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.unknown"), BuildExplorationSnapshotInternal());
			if (!npc.IsUnlocked)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.staff_locked"), BuildExplorationSnapshotInternal());

			(bool assigned, string msg) = _cardShop.ToggleShopStaff(npc.Id, CharacterName(npc), npc.AccentHex, npc.Favorability);
			if (!assigned && !npc.AssignedToShop)
				return new(false, msg, BuildExplorationSnapshotInternal());
			npc.AssignedToShop = assigned;
			if (assigned && !npc.IsFollowingPlayer)
			{
				npc.CurrentRoomId = StaffRoom(npc.CurrentRoomId);
				npc.ThoughtTag = _worldContent.UiText("world.roster.assigned");
			}
			else if (!assigned)
			{
				if (!npc.IsFollowingPlayer && Lease(npc.Id).Building is { } home)
				{
					npc.CurrentRoomId = home.Id;
					AnchorNpcInCurrentRoomLocked(npc.Id, HousingRule("housing_stay_minutes", 0, 0, 1440, true));
				}
				npc.ThoughtTag = npc.IsCardSpirit ? _worldContent.UiText("world.roster.standby") : _worldContent.UiText("world.roster.idle");
			}
			AdvanceNpcSchedulesLocked();
			EnsureValidTargetInCurrentRoom();
			AppendSystemEntry(msg);
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcOutfitTagTyped(string npcId, string outfitTag)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.roster.unknown"), BuildExplorationSnapshotInternal());

			npc.OutfitTag = string.IsNullOrWhiteSpace(outfitTag) ? "BODY" : outfitTag.Trim().ToUpperInvariant();
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _worldContent.FormatText("world.roster.outfit", ("npc", CharacterName(npc))), BuildExplorationSnapshotInternal());
		}
	}
}
