using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	public WorldSaveActionResult DeleteSlot(int slotId) =>
		DeleteSlotInternal(null, slotId, forceManual: false);

	public WorldSaveActionResult DeleteManualSlot(string characterId, int slotId) =>
		DeleteSlotInternal(characterId, slotId, forceManual: true);

	public WorldSaveActionResult DeleteAutoSlot(string characterId, int autoSlotId) =>
		DeleteSlotInternal(characterId, autoSlotId, forceManual: false, forceAuto: true);

	private WorldSaveActionResult DeleteSlotInternal(string? characterId, int slotId, bool forceManual, bool forceAuto = false)
	{
		lock (_sync)
		{
			if (characterId is not null && !IsCharacterId(characterId)) return InvalidCharacter();
			string charId = NormalizeCharacterId(characterId ?? _activeCharacterId);
			bool isAuto = forceAuto || (!forceManual && (slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount)));
			if (!IsSlotId(slotId, isAuto))
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 本身为空。", null, BuildCatalogInternal(charId));
			string path = GetSlotPath(charId, slotId, isAuto);
			if (!File.Exists(path))
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 本身为空。", null, BuildCatalogInternal(charId));

			try
			{
				File.Delete(path);
			}
			catch (Exception ex)
			{
				return new WorldSaveActionResult(false, $"删除存档位 #{slotId:D2} 失败：{ex.Message}", null, BuildCatalogInternal(charId));
			}

			return new WorldSaveActionResult(
				Success: true,
				Message: $"🗑 已清空存档位 #{slotId:D2}。",
				SlotMeta: null,
				Catalog: BuildCatalogInternal(charId));
		}
	}

	/// <summary>Deletes an entire Character Profile (including its manual saves, auto saves, and isolated story decks).</summary>
	public WorldSaveActionResult DeleteCharacterProfile(string characterId)
	{
		lock (_sync)
		{
			if (!IsCharacterId(characterId)) return InvalidCharacter();
			string charId = NormalizeCharacterId(characterId);
			string dir = GetCharacterDir(charId);
			if (!Directory.Exists(dir))
				return new WorldSaveActionResult(false, "未找到该角色存档目录。", null, BuildCatalogInternal());

			string dispName = ReadCharacterProfileInternal(charId)?.PlayerName ?? charId;
			try
			{
				Directory.Delete(dir, recursive: true);
			}
			catch (Exception ex)
			{
				return new WorldSaveActionResult(false, $"删除角色存档「{dispName}」失败：{ex.Message}", null, BuildCatalogInternal());
			}

			if (string.Equals(_activeCharacterId, charId, StringComparison.OrdinalIgnoreCase))
			{
				_progression?.ClearActiveSave();
				_resumeRequired = true;
				_activeCharacterId = DefaultCharacterId;
				_activeSlotId = 1;
				_rollingAutoCursor = 0;
				_periodicAutoSaveElapsedSec = 0;
				_activeStoryDeckId = "";
				_selectedDeckName = "";
				LoadMostRecentCharacterStateOnStartup();
				_onActiveCharacterChanged?.Invoke(_activeCharacterId, null);
			}

			return new WorldSaveActionResult(
				Success: true,
				Message: $"🗑 已删除角色存档「{dispName}」及其全部手动/自动存档。",
				SlotMeta: null,
				Catalog: BuildCatalogInternal());
		}
	}
}
