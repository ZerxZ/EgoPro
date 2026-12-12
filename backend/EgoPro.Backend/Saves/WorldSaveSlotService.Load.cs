using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	public WorldSaveActionResult LoadFromSlot(int slotId) =>
		LoadSlotInternal(null, slotId, forceManual: false);

	public WorldSaveActionResult LoadManualSlot(string characterId, int slotId) =>
		LoadSlotInternal(characterId, slotId, forceManual: true);

	public WorldSaveActionResult LoadAutoSlot(string characterId, int autoSlotId) =>
		LoadSlotInternal(characterId, autoSlotId, forceManual: false, forceAuto: true);

	private WorldSaveActionResult LoadSlotInternal(string? characterId, int slotId, bool forceManual, bool forceAuto = false)
	{
		lock (_sync)
		{
			if (characterId is not null && !IsCharacterId(characterId)) return InvalidCharacter();
			string charId = NormalizeCharacterId(characterId ?? _activeCharacterId);
			bool isAuto = forceAuto || (!forceManual && (slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount)));

			WorldSaveSlotBundle? bundle = ReadSlotBundleInternal(charId, slotId, isAuto);
			if (bundle is null)
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 为空或无法读取。", null, BuildCatalogInternal(charId));

			_resumeRequired = true;
			_beforeWorldReplace?.Invoke();
			_activeCharacterId = charId;
			string portraitId = !string.IsNullOrWhiteSpace(bundle.PlayerPortraitId)
				? bundle.PlayerPortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(bundle.PlayerGender);

			_setPlayerProfile(bundle.PlayerName, bundle.PlayerGender, portraitId);

			// Restore isolated Story Mode decks atomically if present in the save bundle
			if (bundle.GameMode == EraWorldGameMode.Story)
			{
				RestoreStoryDeckFilesInternal(charId, bundle.StoryDeckFiles);
				_activeStoryDeckId = !string.IsNullOrWhiteSpace(bundle.StoryActiveDeckId)
					? bundle.StoryActiveDeckId
					: bundle.SelectedPlayerDeckId;
				_onActiveCharacterChanged?.Invoke(charId, _activeStoryDeckId);
				if (_materializeStarterStoryDeck is null && !string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckId))
					_setSelectedDeckId(bundle.SelectedPlayerDeckId);
			}
			else
			{
				_activeStoryDeckId = "";
				_onActiveCharacterChanged?.Invoke(charId, null);
				if (!string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckId))
					_setSelectedDeckId(bundle.SelectedPlayerDeckId);
			}

			_selectedDeckName = string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckName) ? bundle.SelectedPlayerDeckId : bundle.SelectedPlayerDeckName;
			_safeStreamMode = bundle.SafeStreamMode;
			_periodicAutoSaveElapsedSec = 0.0;

			_cardShop.ImportSaveData(bundle.ShopState);
			_progression?.RestoreProgress(bundle.ProgressionState ??
				(bundle.SchemaVersion < 3 ? ReadLegacyProgression(charId) : null));
			_dungeon.ImportSaveData(bundle.DungeonState);
			_alterSphere?.ImportSaveData(bundle.AlterSphereState);
			_world.ImportSaveData(bundle.WorldState);

			_activeSlotId = isAuto ? Math.Max(1, bundle.WorldState.ActiveSaveSlotId) : slotId;
			var prof = ReadCharacterProfileInternal(charId) ?? new WorldCharacterProfileData
			{
				CharacterId = charId,
				CreatedAtIso = bundle.SavedAtIso,
			};
			_rollingAutoCursor = Math.Clamp(prof.RollingAutoCursor, 0, AutoRollingSlotCount - 1);
			prof.PlayerName = bundle.PlayerName;
			prof.PlayerGender = bundle.PlayerGender;
			prof.PlayerPortraitId = portraitId;
			prof.GameMode = bundle.GameMode;
			prof.ActiveManualSlotId = _activeSlotId;
			prof.ActiveStoryDeckId = _activeStoryDeckId;
			prof.ActiveStoryDeckName = _selectedDeckName;
			var now = DateTime.Now;
			prof.LastPlayedIso = now.ToString("O");
			prof.LastPlayedText = now.ToString("yyyy-MM-dd HH:mm");
			RememberResumeSlot(prof, slotId, isAuto);
			WriteCharacterProfileInternal(prof);

			string appliedDeck = bundle.GameMode == EraWorldGameMode.Story && !string.IsNullOrWhiteSpace(_activeStoryDeckId)
				? _activeStoryDeckId
				: bundle.SelectedPlayerDeckId;

			WorldSaveSlotMeta meta = BuildMetaFromBundle(bundle, charId);
			return new WorldSaveActionResult(
				Success: true,
				Message: $"▶ 已读取【{meta.PlayerName} · {meta.Label}】：第 {meta.Day} 日 ({meta.Weekday}) {meta.ClockText} · {meta.LocationLabel}",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(charId),
				AppliedDeckId: appliedDeck,
				AppliedSafeStreamMode: bundle.SafeStreamMode,
				AppliedCharacterId: charId,
				AppliedPortraitId: portraitId);
		}
	}

	/// <summary>继续当前角色上次实际读取或保存的进度。指定角色时绝不回退到其他角色。</summary>
	public WorldSaveActionResult QuickContinueLatest(string? characterId = null)
	{
		lock (_sync)
		{
			WorldSaveSlotMeta? slot;
			if (string.IsNullOrWhiteSpace(characterId))
			{
				slot = GetCurrentSlot();
				if (slot is null)
					return new WorldSaveActionResult(false, "当前尚无已保存的世界存档，请先点击「开始新游戏」创建角色与旅程。", null, BuildCatalogInternal());
			}
			else
			{
				if (!IsCharacterId(characterId)) return InvalidCharacter();
				var charCat = BuildCatalogInternal(characterId);
				slot = charCat.Characters?.FirstOrDefault(c =>
					string.Equals(c.CharacterId, charCat.ViewedCharacterId, StringComparison.OrdinalIgnoreCase))?.ResumeSlot;
				if (slot is null)
					return new WorldSaveActionResult(false, "该角色尚无已保存的世界存档。", null, charCat);
			}
			return LoadSlotInternal(slot.CharacterId, slot.SlotId, forceManual: !slot.IsAutoSlot, forceAuto: slot.IsAutoSlot);
		}
	}
}
