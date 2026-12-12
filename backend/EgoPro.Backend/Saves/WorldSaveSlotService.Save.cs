using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	/// <summary>Creates a brand-new manual save slot at the next available index (1, 2, ... ∞) for the active character.</summary>
	public WorldSaveActionResult CreateNewManualSlot(string note = "手动存档", bool alsoUpdateAuto = true)
	{
		lock (_sync)
		{
			if (_resumeRequired) return ResumeRequired();
			EnsureCharacterProfileExists(_activeCharacterId);
			int nextSlotId = FindNextManualSlotIdInternal(_activeCharacterId);
			return SaveManualSlotInternal(_activeCharacterId, nextSlotId, alsoUpdateAuto, note);
		}
	}

	/// <summary>Saves into ANY manual slot ID (&gt;= 1, unlimited!) for the active character.</summary>
	public WorldSaveActionResult SaveManualSlot(int slotId, bool alsoUpdateAuto = true, string note = "")
	{
		if (slotId < 1)
		{
			lock (_sync)
				return new WorldSaveActionResult(false, $"无效的手动存档编号：{slotId}", null, BuildCatalogInternal());
		}

		lock (_sync)
		{
			if (_resumeRequired) return ResumeRequired();
			EnsureCharacterProfileExists(_activeCharacterId);
			return SaveManualSlotInternal(_activeCharacterId, slotId, alsoUpdateAuto, note);
		}
	}

	/// <summary>Backwards-compatible slot save (supports unlimited manual slot IDs &gt;= 1, plus legacy auto IDs).</summary>
	public WorldSaveActionResult SaveToSlot(int slotId, bool alsoUpdateAuto99 = true, string note = "")
	{
		if (slotId < 1)
		{
			lock (_sync)
				return new WorldSaveActionResult(false, $"无效的存档槽位编号：{slotId}", null, BuildCatalogInternal());
		}

		lock (_sync)
		{
			if (_resumeRequired) return ResumeRequired();
			EnsureCharacterProfileExists(_activeCharacterId);
			bool isLegacyAuto = slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount);
			if (!isLegacyAuto)
				return SaveManualSlotInternal(_activeCharacterId, slotId, alsoUpdateAuto99, note);

			WorldSaveSlotMeta meta = WriteSlotInternal(_activeCharacterId, slotId, isAuto: true, string.IsNullOrWhiteSpace(note) ? "自动存档" : note);
			UpdateCharacterProfileAfterSave(_activeCharacterId, slotId, isAuto: true);
			_periodicAutoSaveElapsedSec = 0.0;
			return new WorldSaveActionResult(
				Success: true,
				Message: $"💾 已保存至【{meta.Label}】（第 {meta.Day} 日 {meta.ClockText} · {meta.LocationLabel}）。",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(_activeCharacterId),
				AppliedDeckId: meta.StarterDeckId,
				AppliedSafeStreamMode: _safeStreamMode,
				AppliedCharacterId: _activeCharacterId,
				AppliedPortraitId: meta.PlayerPortraitId);
		}
	}

	private WorldSaveActionResult SaveManualSlotInternal(string charId, int slotId, bool alsoUpdateAuto, string note)
	{
		_activeSlotId = slotId;
		_periodicAutoSaveElapsedSec = 0.0;
		string cleanNote = string.IsNullOrWhiteSpace(note) ? "手动存档" : note.Trim();
		WorldSaveSlotMeta meta = WriteSlotInternal(charId, slotId, isAuto: false, cleanNote);
		if (alsoUpdateAuto)
			WriteSlotInternal(charId, LatestAutoSlotId, isAuto: true, $"同步自存档 #{slotId:D2}");

		UpdateCharacterProfileAfterSave(charId, slotId, isAuto: false);
		return new WorldSaveActionResult(
			Success: true,
			Message: $"💾 已保存至【{meta.Label}】（第 {meta.Day} 日 {meta.ClockText} · {meta.LocationLabel}）。",
			SlotMeta: meta,
			Catalog: BuildCatalogInternal(charId),
			AppliedDeckId: meta.StarterDeckId,
			AppliedSafeStreamMode: _safeStreamMode,
			AppliedCharacterId: charId,
			AppliedPortraitId: meta.PlayerPortraitId);
	}

	public WorldSaveActionResult PerformAutoSave(string reason = "自动存档")
	{
		lock (_sync)
		{
			return PerformAutoSaveInternal(reason);
		}
	}

	private WorldSaveActionResult PerformAutoSaveInternal(string reason)
	{
		if (_resumeRequired) return ResumeRequired();
		EnsureCharacterProfileExists(_activeCharacterId);
		_periodicAutoSaveElapsedSec = 0.0;

		WorldSaveSlotMeta latest = WriteSlotInternal(_activeCharacterId, LatestAutoSlotId, isAuto: true, reason);
		int rollingSlot = AutoSlotBase + (_rollingAutoCursor % AutoRollingSlotCount);
		_rollingAutoCursor = (_rollingAutoCursor + 1) % AutoRollingSlotCount;
		WriteSlotInternal(_activeCharacterId, rollingSlot, isAuto: true, reason);

		UpdateCharacterProfileAfterSave(_activeCharacterId, LatestAutoSlotId, isAuto: true);
		return new WorldSaveActionResult(
			Success: true,
			Message: $"自动存档已更新（#AUTO & A{rollingSlot - AutoSlotBase + 1:D2}，最多保留 {MaxAutoSaveCount} 份）。",
			SlotMeta: latest,
			Catalog: BuildCatalogInternal(_activeCharacterId),
			AppliedDeckId: latest.StarterDeckId,
			AppliedSafeStreamMode: _safeStreamMode,
			AppliedCharacterId: _activeCharacterId,
			AppliedPortraitId: latest.PlayerPortraitId);
	}
}
