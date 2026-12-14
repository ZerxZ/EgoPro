using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	private IReadOnlyList<int>? ResolveStarterDeckCardCodes(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;

		IReadOnlyList<int>? customResolved = _resolveDeckCardCodes?.Invoke(deckId);
		if (customResolved is { Count: > 0 })
			return customResolved;

		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
		EraStarterDeckDef? ercDeck = snap.StarterDecks.FirstOrDefault(d =>
			string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase));
		if (ercDeck is null)
			return null;

		var all = new List<int>(ercDeck.MainCardCodes.Count + ercDeck.ExtraCardCodes.Count + ercDeck.SideCardCodes.Count);
		all.AddRange(ercDeck.MainCardCodes);
		all.AddRange(ercDeck.ExtraCardCodes);
		all.AddRange(ercDeck.SideCardCodes);
		return all;
	}

	private WorldSaveSlotMeta WriteSlotInternal(string charId, int slotId, bool isAuto, string note)
	{
		EnsureCharacterDirectories(charId);
		EraPlayerProfile profile = _getPlayerProfile();
		string portraitId = !string.IsNullOrWhiteSpace(profile.PortraitId)
			? profile.PortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(profile.Gender);

		EraRpgSaveData worldData = _world.ExportSaveDataCopy();
		worldData.ActiveSaveSlotId = isAuto ? _activeSlotId : slotId;
		PlayerCardShopSaveData shopData = _cardShop.ExportSaveDataCopy();
		LobbyProgressionSaveData? progression = _progression?.ExportProgress();
		RoguelikeDungeonSaveData dungeonData = _dungeon.ExportSaveDataCopy();

		string deckId = worldData.GameMode == EraWorldGameMode.Story && !string.IsNullOrWhiteSpace(_activeStoryDeckId)
			? _activeStoryDeckId
			: _getSelectedDeckId();
		if (string.IsNullOrWhiteSpace(deckId))
			deckId = _getContent().PlayerDeckId;

		Dictionary<string, string>? storyDeckFiles = worldData.GameMode == EraWorldGameMode.Story
			? SnapshotStoryDeckFilesInternal(charId)
			: null;

		DateTime now = DateTime.Now;
		var bundle = new WorldSaveSlotBundle
		{
			SchemaVersion = progression is null ? 2 : 3,
			CharacterId = charId,
			SlotId = slotId,
			IsAutoSlot = isAuto,
			SavedAtIso = now.ToString("O"),
			SavedAtText = now.ToString("yyyy-MM-dd HH:mm"),
			Note = note,
			PlayerName = profile.Name,
			PlayerGender = profile.Gender,
			PlayerPortraitId = portraitId,
			SelectedPlayerDeckId = deckId,
			SelectedPlayerDeckName = string.IsNullOrWhiteSpace(_selectedDeckName) ? deckId : _selectedDeckName,
			StoryActiveDeckId = _activeStoryDeckId,
			StoryDeckFiles = storyDeckFiles,
			GameMode = worldData.GameMode,
			AutoGenericKojo = worldData.AutoGenericKojo,
			SafeStreamMode = _safeStreamMode,
			WorldState = worldData,
			ShopState = shopData,
			ProgressionState = progression,
			DungeonState = dungeonData,
			AlterSphereState = _alterSphere?.ExportSaveData(),
		};

		try
		{
			string path = GetSlotPath(charId, slotId, isAuto);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, JsonSerializer.Serialize(bundle, s_jsonOptions));
		}
		catch
		{
		}

		return BuildMetaFromBundle(bundle, charId);
	}

	// 旧版全局文件没有角色 ID，仅首次主动读取旧档的角色继承，保留原文件且不补发奖品。
	private LobbyProgressionSaveData? ReadLegacyProgression(string charId)
	{
		var state = LobbyProgressionService.ReadProgressionFile(Path.Combine(_savesRootDir, "lobby_progression.json"));
		if (state is null) return null;
		string ownerPath = Path.Combine(_savesRootDir, "lobby_progression.owner");
		try
		{
			if (!File.Exists(ownerPath))
			{
				using var writer = new StreamWriter(new FileStream(ownerPath, FileMode.CreateNew, FileAccess.Write));
				writer.Write(charId);
			}
			return string.Equals(File.ReadAllText(ownerPath).Trim(), charId, StringComparison.OrdinalIgnoreCase)
				? state : null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	private Dictionary<string, string> SnapshotStoryDeckFilesInternal(string charId)
	{
		var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string decksDir = Path.Combine(GetCharacterDir(charId), "decks");
		if (!Directory.Exists(decksDir))
			return map;
		try
		{
			foreach (string file in Directory.EnumerateFiles(decksDir, "*.ydk", SearchOption.AllDirectories))
			{
				string rel = Path.GetRelativePath(decksDir, file).Replace('\\', '/');
				map[rel] = File.ReadAllText(file);
			}
		}
		catch
		{
		}
		return map;
	}

	private void RestoreStoryDeckFilesInternal(string charId, Dictionary<string, string>? deckFiles)
	{
		if (deckFiles is null)
			return;
		string decksDir = Path.Combine(GetCharacterDir(charId), "decks");
		try
		{
			if (Directory.Exists(decksDir))
			{
				foreach (string existing in Directory.EnumerateFiles(decksDir, "*.ydk", SearchOption.AllDirectories))
					File.Delete(existing);
			}
			Directory.CreateDirectory(decksDir);
			foreach ((string rel, string content) in deckFiles)
			{
				if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..", StringComparison.Ordinal))
					continue;
				string dest = Path.Combine(decksDir, rel.Replace('/', Path.DirectorySeparatorChar));
				Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
				File.WriteAllText(dest, content);
			}
		}
		catch
		{
		}
	}
}
