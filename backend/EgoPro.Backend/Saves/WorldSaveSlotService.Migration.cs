using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	// =========================================================================
	// Migration & Disk Internals
	// =========================================================================

	/// <returns>仅当将运行中的旧单文件世界转存为默认角色时返回 true。</returns>
	private bool EnsureLegacyWorldMigrated()
	{
		try
		{
			// A previously created but now empty hierarchy can mean the player deleted
			// the last profile. Never resurrect it from the temporary world working file.
			if (Directory.Exists(_charactersRootDir)) return false;
			Directory.CreateDirectory(_charactersRootDir);

			// 1. Migrate legacy world_slots/*.json into saves/characters/char_default/
			if (Directory.Exists(_legacySlotsDir))
			{
				string[] legacyFiles = Directory.GetFiles(_legacySlotsDir, "slot_*.json");
				if (legacyFiles.Length > 0)
				{
					EnsureCharacterDirectories(DefaultCharacterId);
					WorldSaveSlotBundle? latestBundle = null;
					DateTime latestDt = DateTime.MinValue;

					foreach (string file in legacyFiles)
					{
						try
						{
							string json = File.ReadAllText(file);
							WorldSaveSlotBundle? b = JsonSerializer.Deserialize<WorldSaveSlotBundle>(json, s_jsonOptions);
							if (b is null) continue;

							b.CharacterId = DefaultCharacterId;
							if (string.IsNullOrWhiteSpace(b.PlayerPortraitId))
								b.PlayerPortraitId = PlayerPortraitCatalog.ResolveDefaultPortraitId(b.PlayerGender);

							bool isAuto = b.IsAutoSlot;
							int slotId = b.SlotId;
							if (isAuto && slotId == 99) slotId = LatestAutoSlotId;
							else if (isAuto && slotId is >= 51 and <= 59) slotId = AutoSlotBase + (slotId - 51);
							b.SlotId = slotId;

							string dest = GetSlotPath(DefaultCharacterId, slotId, isAuto);
							File.WriteAllText(dest, JsonSerializer.Serialize(b, s_jsonOptions));

							DateTime dt = DateTime.TryParse(b.SavedAtIso, out DateTime parsed) ? parsed : DateTime.MinValue;
							if (latestBundle is null || dt > latestDt)
							{
								latestBundle = b;
								latestDt = dt;
							}
						}
						catch
						{
						}
					}

					if (latestBundle is not null)
					{
						var prof = new WorldCharacterProfileData
						{
							CharacterId = DefaultCharacterId,
							PlayerName = latestBundle.PlayerName,
							PlayerGender = latestBundle.PlayerGender,
							PlayerPortraitId = latestBundle.PlayerPortraitId,
							GameMode = latestBundle.GameMode,
							CreatedAtIso = latestBundle.SavedAtIso,
							LastPlayedIso = latestBundle.SavedAtIso,
							LastPlayedText = latestBundle.SavedAtText,
							ActiveManualSlotId = Math.Max(1, latestBundle.WorldState.ActiveSaveSlotId),
						};
						WriteCharacterProfileInternal(prof);
						return false;
					}
				}
			}

			// 2. Migrate single-file legacy era_rpg_world.json into char_default/#AUTO
			if (_world.HasExistingWorldSaveFile())
			{
				EnsureCharacterProfileExists(DefaultCharacterId);
				WriteSlotInternal(DefaultCharacterId, LatestAutoSlotId, isAuto: true, note: "自动迁移既有星辉城进度");
				UpdateCharacterProfileAfterSave(DefaultCharacterId, LatestAutoSlotId, isAuto: true);
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private void LoadMostRecentCharacterStateOnStartup()
	{
		// 只有单文件迁移流程可以直接沿用旧工作区。其他情况下，即使最后一个角色
		// 已删除，遗留的世界缓存也不能被定时存档重新写成一个角色。
		_resumeRequired |= _world.HasExistingWorldSaveFile();
		try
		{
			IReadOnlyList<WorldCharacterProfileSummary> chars = BuildCharacterSummariesInternal();
			if (chars.Count > 0) _resumeRequired = true;
			var top = chars.FirstOrDefault(static c => c.ResumeSlot is { Exists: true });
			if (top?.ResumeSlot is not { } slot) return;
			_activeCharacterId = top.CharacterId;
			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(top.CharacterId);
			_activeSlotId = slot.IsAutoSlot ? Math.Max(1, prof?.ActiveManualSlotId ?? 1) : slot.SlotId;
			_rollingAutoCursor = Math.Clamp(prof?.RollingAutoCursor ?? 0, 0, AutoRollingSlotCount - 1);
			_activeStoryDeckId = slot.GameMode == EraWorldGameMode.Story ? slot.StarterDeckId : "";
			_selectedDeckName = slot.StarterDeckName;
		}
		catch
		{
		}
	}
}
