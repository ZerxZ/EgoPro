using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	private void EnsureCharacterDirectories(string charId)
	{
		string root = GetCharacterDir(charId);
		Directory.CreateDirectory(Path.Combine(root, "manual"));
		Directory.CreateDirectory(Path.Combine(root, "auto"));
		Directory.CreateDirectory(Path.Combine(root, "decks"));
	}

	private void EnsureCharacterProfileExists(string charId)
	{
		EnsureCharacterDirectories(charId);
		if (ReadCharacterProfileInternal(charId) is not null)
			return;

		EraPlayerProfile p = _getPlayerProfile();
		DateTime now = DateTime.Now;
		WriteCharacterProfileInternal(new WorldCharacterProfileData
		{
			CharacterId = charId,
			PlayerName = p.Name,
			PlayerGender = p.Gender,
			PlayerPortraitId = !string.IsNullOrWhiteSpace(p.PortraitId)
				? p.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(p.Gender),
			GameMode = _world.CurrentGameMode,
			CreatedAtIso = now.ToString("O"),
			LastPlayedIso = now.ToString("O"),
			LastPlayedText = now.ToString("yyyy-MM-dd HH:mm"),
			ActiveManualSlotId = _activeSlotId,
			RollingAutoCursor = _rollingAutoCursor,
			ActiveStoryDeckId = _activeStoryDeckId,
			ActiveStoryDeckName = _selectedDeckName,
		});
	}

	private void UpdateCharacterProfileAfterSave(string charId, int slotId, bool isAuto)
	{
		EraPlayerProfile p = _getPlayerProfile();
		DateTime now = DateTime.Now;
		WorldCharacterProfileData prof = ReadCharacterProfileInternal(charId) ?? new WorldCharacterProfileData
		{
			CharacterId = charId,
			CreatedAtIso = now.ToString("O"),
		};
		prof.PlayerName = p.Name;
		prof.PlayerGender = p.Gender;
		prof.PlayerPortraitId = !string.IsNullOrWhiteSpace(p.PortraitId)
			? p.PortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(p.Gender);
		prof.GameMode = _world.CurrentGameMode;
		prof.LastPlayedIso = now.ToString("O");
		prof.LastPlayedText = now.ToString("yyyy-MM-dd HH:mm");
		prof.ActiveManualSlotId = _activeSlotId;
		RememberResumeSlot(prof, slotId, isAuto);
		prof.RollingAutoCursor = _rollingAutoCursor;
		prof.ActiveStoryDeckId = _activeStoryDeckId;
		prof.ActiveStoryDeckName = _selectedDeckName;
		WriteCharacterProfileInternal(prof);
	}

	private WorldCharacterProfileData? ReadCharacterProfileInternal(string charId)
	{
		string path = Path.Combine(GetCharacterDir(charId), "profile.json");
		if (!File.Exists(path))
			return null;
		try
		{
			var profile = JsonSerializer.Deserialize<WorldCharacterProfileData>(File.ReadAllText(path), s_jsonOptions);
			return string.Equals(profile?.CharacterId, charId, StringComparison.OrdinalIgnoreCase) ? profile : null;
		}
		catch
		{
			return null;
		}
	}

	private void WriteCharacterProfileInternal(WorldCharacterProfileData prof)
	{
		try
		{
			string dir = GetCharacterDir(prof.CharacterId);
			Directory.CreateDirectory(dir);
			File.WriteAllText(Path.Combine(dir, "profile.json"), JsonSerializer.Serialize(prof, s_jsonOptions));
		}
		catch
		{
		}
	}

	private WorldSaveSlotBundle? ReadSlotBundleInternal(string charId, int slotId, bool isAuto)
	{
		if (!IsCharacterId(charId) || !IsSlotId(slotId, isAuto)) return null;
		var bundle = ReadBundleFromPath(GetSlotPath(charId, slotId, isAuto));
		return bundle is { WorldState: not null, ShopState: not null, DungeonState: not null }
		       && bundle.SlotId == slotId && bundle.IsAutoSlot == isAuto
		       && string.Equals(bundle.CharacterId, charId, StringComparison.OrdinalIgnoreCase)
			? bundle : null;
	}

	private static WorldSaveSlotBundle? ReadBundleFromPath(string path)
	{
		if (!File.Exists(path))
			return null;
		try
		{
			return JsonSerializer.Deserialize<WorldSaveSlotBundle>(File.ReadAllText(path), s_jsonOptions);
		}
		catch
		{
			return null;
		}
	}

	private WorldSaveSlotMeta BuildMetaFromBundle(WorldSaveSlotBundle b, string charId)
	{
		int day = Math.Max(1, b.WorldState.Day);
		string[] weekdays = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];
		string weekday = weekdays[(day - 1) % weekdays.Length];
		int hh = (b.WorldState.MinuteOfDay / 60) % 24;
		int mm = b.WorldState.MinuteOfDay % 60;
		string clock = $"{hh:D2}:{mm:D2}";

		RpgRoomDef? room = _world.Rooms.FirstOrDefault(r => string.Equals(r.Id, b.WorldState.CurrentRoomId, StringComparison.Ordinal));
		RpgDistrictDef? dist = room is not null
			? _world.Districts.FirstOrDefault(d => string.Equals(d.Id, room.DistrictId, StringComparison.Ordinal))
			: null;
		string loc = dist is not null && room is not null ? $"{dist.Name} · {room.Name}" : "星辉城区 · 星辉决斗大厅";

		int totalSpirits = b.WorldState.Npcs?.Count(static n => n is { IsCardSpirit: true }) ?? 0;
		int unlockedSpirits = b.WorldState.Npcs?.Count(static n => n is { IsCardSpirit: true, IsUnlocked: true }) ?? 0;
		string portraitId = !string.IsNullOrWhiteSpace(b.PlayerPortraitId)
			? b.PlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(b.PlayerGender);
		string deckId = b.GameMode == EraWorldGameMode.Story && !string.IsNullOrWhiteSpace(b.StoryActiveDeckId)
			? b.StoryActiveDeckId : b.SelectedPlayerDeckId;

		return new WorldSaveSlotMeta(
			SlotId: b.SlotId,
			IsAutoSlot: b.IsAutoSlot,
			Exists: true,
			Label: FormatSlotLabel(b.SlotId, b.IsAutoSlot),
			SavedAtText: b.SavedAtText,
			PlayerName: string.IsNullOrWhiteSpace(b.PlayerName) ? EraGenderRules.DefaultPlayerName : b.PlayerName,
			PlayerGenderLabel: b.PlayerGender.ToDisplayName(),
			GameMode: b.GameMode,
			GameModeLabel: b.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
			Day: day,
			Weekday: weekday,
			ClockText: clock,
			LocationLabel: loc,
			DpCoins: b.ShopState.Coins,
			Reputation: b.ShopState.Reputation,
			DuelsWon: b.WorldState.TotalDuelsWon,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: Math.Max(totalSpirits, unlockedSpirits),
			StarterDeckId: deckId,
			StarterDeckName: string.IsNullOrWhiteSpace(b.SelectedPlayerDeckName) ? deckId : b.SelectedPlayerDeckName,
			TowerBestFloor: b.DungeonState.BestFloorReached,
			IsActiveSlot: !b.IsAutoSlot && string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase) && b.SlotId == _activeSlotId,
			Note: b.Note,
			CharacterId: charId,
			PlayerPortraitId: portraitId)
		{
			PlayerGender = b.PlayerGender,
			ShopLevel = Math.Max(1, b.ShopState.ShopLevel),
			Stamina = b.WorldState.Stamina,
			MaxStamina = b.WorldState.MaxStamina,
			Spirit = b.WorldState.Spirit,
			MaxSpirit = b.WorldState.MaxSpirit,
			SavedAtIso = b.SavedAtIso,
		};
	}

	private WorldSaveSlotMeta BuildEmptyMeta(int slotId, bool isAuto, string charId) => new(
		SlotId: slotId,
		IsAutoSlot: isAuto,
		Exists: false,
		Label: FormatSlotLabel(slotId, isAuto),
		SavedAtText: "----",
		PlayerName: "",
		PlayerGenderLabel: "",
		GameMode: EraWorldGameMode.Story,
		GameModeLabel: "",
		Day: 0,
		Weekday: "",
		ClockText: "",
		LocationLabel: "空存档位",
		DpCoins: 0,
		Reputation: 0,
		DuelsWon: 0,
		UnlockedSpiritCount: 0,
		TotalSpiritCount: 0,
		StarterDeckId: "",
		StarterDeckName: "",
		TowerBestFloor: 0,
		IsActiveSlot: !isAuto && string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase) && slotId == _activeSlotId,
		Note: "",
		CharacterId: charId,
		PlayerPortraitId: "");

	private static string FormatSlotLabel(int slotId, bool isAuto) => isAuto
		? (slotId == LatestAutoSlotId ? "最新自动存档 #AUTO" : $"自动轮转 A{slotId - AutoSlotBase + 1:D2}")
		: $"手动存档 #{slotId:D2}";

	private string AllocateNewCharacterId()
	{
		string id;
		do
		{
			id = $"char_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
		}
		while (Directory.Exists(GetCharacterDir(id)));
		return id;
	}

	private static string NormalizeCharacterId(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return DefaultCharacterId;
		string trimmed = raw.Trim();
		foreach (char ch in trimmed)
		{
			if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '-')
				return DefaultCharacterId;
		}
		return trimmed;
	}

	private static bool IsCharacterId(string id) =>
		!string.IsNullOrWhiteSpace(id) && string.Equals(id.Trim(), NormalizeCharacterId(id), StringComparison.Ordinal);

	private static bool IsSlotId(int slotId, bool isAuto) =>
		isAuto ? slotId == LatestAutoSlotId || slotId is >= AutoSlotBase and < AutoSlotBase + AutoRollingSlotCount : slotId > 0;

	private string GetCharacterDir(string charId) =>
		Path.Combine(_charactersRootDir, NormalizeCharacterId(charId));

	private string GetSlotPath(string charId, int slotId, bool isAuto)
	{
		string dir = GetCharacterDir(charId);
		if (isAuto)
		{
			string autoFile = slotId == LatestAutoSlotId
				? "auto_latest.json"
				: $"auto_{Math.Clamp(slotId - AutoSlotBase + 1, 1, AutoRollingSlotCount):D2}.json";
			return Path.Combine(dir, "auto", autoFile);
		}
		return Path.Combine(dir, "manual", $"slot_{slotId:D4}.json");
	}
}
