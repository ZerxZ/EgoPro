using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	/// <summary>Summons an unlocked Card Spirit directly into the player's current room.</summary>
	public ExplorationActionOutcome SummonSpiritToCurrentRoomTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.spirit.missing"), BuildExplorationSnapshotInternal());
			if (!spirit.IsUnlocked)
				return new ExplorationActionOutcome(false, _worldContent.FormatText("world.spirit.locked", ("spirit", CharacterName(spirit))), BuildExplorationSnapshotInternal());

			RpgRoomDef room = GetCurrentRoomInternal();
			spirit.CurrentRoomId = room.Id;
			spirit.ThoughtTag = _worldContent.UiText("world.spirit.active");
			spirit.Mood = MathF.Min(100f, spirit.Mood + 8f);
			_state.SelectedTargetNpcId = spirit.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(spirit.Id, 240);

			bool kojoPlayed = _worldScriptEngine is not null &&
				_worldScriptEngine.TryInvokeKojoEvent([$"world_spirit_summon_{spirit.Id}", "world_spirit_summon_default"], spirit.Id);
			if (!kojoPlayed)
				AppendSystemEntry(_worldContent.FormatText("world.spirit.appeared", ("spirit", CharacterName(spirit)), ("room", room.Name)));

			_lastStatusMessage = _worldContent.FormatText("world.spirit.summon", ("spirit", CharacterName(spirit)), ("room", room.Name));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Returns a summoned Card Spirit back into card form (removes from room &amp; party cleanly).</summary>
	public ExplorationActionOutcome DismissSpiritToCardTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.spirit.not_found"), BuildExplorationSnapshotInternal());

			spirit.CurrentRoomId = "";
			spirit.IsFollowingPlayer = false;
			spirit.CompanionOrder = 0;
			spirit.ThoughtTag = _worldContent.UiText("world.spirit.waiting");
			EnsureValidTargetInCurrentRoom();

			AppendSystemEntry(_worldContent.FormatText("world.spirit.returned", ("spirit", CharacterName(spirit))));
			_lastStatusMessage = _worldContent.FormatText("world.spirit.dismiss", ("spirit", CharacterName(spirit)));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Batch-summons all favorited unlocked Card Spirits (or all unlocked Card Spirits if none favorited) into the current room.</summary>
	public ExplorationActionOutcome BatchSummonFavoritesTyped()
	{
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			var targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked && n.IsFavorite).ToList();
			if (targets.Count == 0)
				targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked).ToList();

			if (targets.Count == 0)
				return new ExplorationActionOutcome(false, _worldContent.UiText("world.spirit.no_favorites"), BuildExplorationSnapshotInternal());

			foreach (RpgNpcState s in targets)
			{
				s.CurrentRoomId = room.Id;
				s.ThoughtTag = _worldContent.UiText("world.spirit.summoned");
				s.Mood = MathF.Min(100f, s.Mood + 6f);
				AnchorNpcInCurrentRoomLocked(s.Id, 240);
			}
			_state.SelectedTargetNpcId = targets[0].Id;
			string names = string.Join("、", targets.Select(s => CharacterShortName(s)));
			AppendNarrationEntry(_worldContent.FormatText("world.spirit.group_title", ("names", names), ("room", room.Name)), _worldContent.FormatText("world.spirit.group_highlight", ("targetsCount", targets.Count)));
			_lastStatusMessage = _worldContent.FormatText("world.spirit.group_status", ("targetsCount", targets.Count), ("room", room.Name), ("names", names));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Attempts to awaken a locked Card Spirit matching a pulled card code (or next locked spirit on SR/UR/SER resonance).
	/// Returns the awakened spirit's display name if newly unlocked, else null.
	/// </summary>
	public string? HandleCardPulledResonance(int cardCode, CardShopRarity rarity)
	{
		lock (_sync)
		{
			// 1. Direct linked card code match always awakens that Card Spirit!
			RpgNpcState? direct = _state.Npcs.FirstOrDefault(n =>
				n.IsCardSpirit && !n.IsUnlocked && n.LinkedCardCode == cardCode);
			if (direct is not null)
				return UnlockSpiritInternal(direct, _worldContent.UiText("world.spirit.link"));

			// 2. High-rarity pulls (UR/SER, or 35% on SR) awaken the next locked Card Spirit!
			bool rollResonance = rarity >= CardShopRarity.UR || (rarity == CardShopRarity.SR && _rng.Next(100) < 35);
			if (!rollResonance)
				return null;

			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;

			return UnlockSpiritInternal(nextLocked, _worldContent.FormatText("world.spirit.rarity", ("rarity", rarity)));
		}
	}

	/// <summary>Awakens the next locked Card Spirit from a major milestone (Dungeon Elite/Boss or Spirit Resonance Wager).</summary>
	public string? UnlockNextSpiritForMilestone(string reason)
	{
		lock (_sync)
		{
			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;
			return UnlockSpiritInternal(nextLocked, reason);
		}
	}

	private string UnlockSpiritInternal(RpgNpcState spirit, string reason)
	{
		spirit.IsUnlocked = true;
		spirit.ThoughtTag = _worldContent.UiText("world.spirit.wake");
		AppendIncidentEntry(
			_worldContent.FormatText("world.spirit.wake_title", ("spirit", CharacterName(spirit))),
			_worldContent.FormatText("world.spirit.wake_log", ("reason", reason), ("spirit", CharacterName(spirit))),
			spirit.AccentHex);
		_snapshotRevision++;
		SaveStateSafe();
		return CharacterName(spirit);
	}
}
