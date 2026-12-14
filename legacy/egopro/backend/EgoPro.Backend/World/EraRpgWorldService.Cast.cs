using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private static readonly IReadOnlyDictionary<string, string> s_legacyNpcIdMigrations =
		new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			["longgong_aori"] = "ryugu_aori",
			["longgong_aone"] = "ryugu_aone",
			["longgong_aoya"] = "ryugu_aoya",
		};

	private bool MigrateLegacyRenamedNpcIdsLocked()
	{
		if (_state.Npcs.Count == 0)
			return false;

		bool changed = false;
		foreach ((string oldId, string newId) in s_legacyNpcIdMigrations)
		{
			RpgNpcState? legacy = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, oldId, StringComparison.OrdinalIgnoreCase));
			if (legacy is null)
				continue;

			RpgNpcState? modern = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, newId, StringComparison.OrdinalIgnoreCase));
			if (modern is null)
			{
				legacy.Id = newId;
				if (string.Equals(legacy.AvatarKey, oldId, StringComparison.OrdinalIgnoreCase))
					legacy.AvatarKey = newId;
			}
			else
			{
				modern.Favorability = Math.Max(modern.Favorability, legacy.Favorability);
				modern.TalkStage = Math.Max(modern.TalkStage, legacy.TalkStage);
				modern.DuelsFought = Math.Max(modern.DuelsFought, legacy.DuelsFought);
				modern.IsFavorite |= legacy.IsFavorite;
				if (modern.FavoriteSlot == 0 && legacy.FavoriteSlot > 0)
					modern.FavoriteSlot = legacy.FavoriteSlot;
				_state.Npcs.Remove(legacy);
			}

			if (string.Equals(_state.SelectedTargetNpcId, oldId, StringComparison.OrdinalIgnoreCase))
				_state.SelectedTargetNpcId = newId;
			changed = true;
		}
		return changed;
	}

	private bool MergeMissingCharactersFromCatalogLocked()
	{
		IReadOnlyList<EraCharaDef> eraChars = _openWorld.GetCharacters();
		if (eraChars.Count == 0)
			return false;

		bool changed = false;
		var existingById = new Dictionary<string, RpgNpcState>(StringComparer.OrdinalIgnoreCase);
		foreach (RpgNpcState n in _state.Npcs)
		{
			if (!string.IsNullOrWhiteSpace(n.Id))
				existingById.TryAdd(n.Id, n);
		}

		foreach (EraCharaDef ch in eraChars.OrderBy(static ch => ch.SpawnOrder))
		{
			if (ch.ScriptOnly || EraCharaDef.IsReservedId(ch.Id)) continue;
			string homeRoom = ch.HomeRoomId;
			if (!_roomsById.ContainsKey(homeRoom) && !string.IsNullOrWhiteSpace(ch.HomeCityId))
				homeRoom = _openWorld.ResolveEntryRoomForCity(ch.HomeCityId);
			if (!_roomsById.ContainsKey(homeRoom)) homeRoom = StartRoomId();

			string homeDistrict = !string.IsNullOrWhiteSpace(ch.HomeDistrictId) && _districtsById.ContainsKey(ch.HomeDistrictId)
				? ch.HomeDistrictId
				: _roomsById[homeRoom].DistrictId;

			if (existingById.TryGetValue(ch.Id, out RpgNpcState? existing))
			{
				if (!existing.IsCardSpirit && (string.IsNullOrWhiteSpace(existing.CurrentRoomId) || !_roomsById.ContainsKey(existing.CurrentRoomId)))
				{
					existing.CurrentRoomId = homeRoom;
					changed = true;
				}
				if (!_districtsById.ContainsKey(existing.HomeDistrictId))
				{
					existing.HomeDistrictId = homeDistrict;
					changed = true;
				}
				if (string.IsNullOrWhiteSpace(existing.AvatarKey) && !string.IsNullOrWhiteSpace(ch.AvatarKey))
				{
					existing.AvatarKey = ch.AvatarKey;
					changed = true;
				}
				if (string.IsNullOrWhiteSpace(existing.Name) && !string.IsNullOrWhiteSpace(ch.Name))
				{
					existing.Name = ch.Name;
					changed = true;
				}
				if (_state.GameMode == EraWorldGameMode.Free && existing.IsCardSpirit && !existing.IsUnlocked)
				{
					existing.IsUnlocked = true;
					changed = true;
				}
				continue;
			}

			bool unlocked = !ch.IsCardSpirit || ch.InitiallyUnlocked || _state.GameMode == EraWorldGameMode.Free;
			string spawnRoom = _roomsById.ContainsKey(ch.SpawnRoom) ? ch.SpawnRoom : homeRoom;
			_state.Npcs.Add(new RpgNpcState
			{
				Id = ch.Id,
				Name = ch.Name,
				Title = ch.Title,
				Gender = ch.Gender,
				AvatarKey = ch.AvatarKey,
				AccentHex = ch.AccentHex,
				PreferredDeckId = string.IsNullOrWhiteSpace(ch.PreferredDeckId) ? DefaultWorldDeck : ch.PreferredDeckId,
				HomeDistrictId = homeDistrict,
				CurrentRoomId = ch.IsCardSpirit ? "" : spawnRoom,
				Favorability = Math.Clamp(ch.StartFavor * 5, 0, 600),
				DuelDrive = ch.DuelDrive,
				ShopCuriosity = ch.ShopCuriosity,
				Rest = 88f,
				Mood = ch.StartMood,
				ThoughtTag = ch.IsCardSpirit ? ch.UnlockHint : string.IsNullOrEmpty(ch.StartThought) && !string.IsNullOrEmpty(ch.Personality) ? $"✦ {ch.Personality}" : ch.StartThought,
				IsCardSpirit = ch.IsCardSpirit,
				IsUnlocked = unlocked,
				IsFavorite = ch.InitiallyFavorite,
				LinkedCardCode = ch.LinkedCardCode,
				PersonalityArchetype = string.IsNullOrEmpty(ch.Archetype) ? ch.Personality : ch.Archetype,
			});
			AnchorNpcInCurrentRoomLocked(ch.Id, 180);
			existingById[ch.Id] = _state.Npcs[^1];
			changed = true;
		}
		return changed;
	}
}
