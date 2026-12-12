using System.Globalization;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	// Browsing a character at startup does not bind the in-memory simulation to it.
	// Until a real load/new game completes, it must never accept writes from that simulation.
	private bool _resumeRequired;

	// 旧版断点没有项目 ID。仅信任本工作区已经实际载入的角色和槽位，不扫描或回退其他进度。
	internal bool IsActiveStoryCheckpoint(EraVnCheckpoint saved)
	{
		lock (_sync)
		{
			if (_resumeRequired || ReadCharacterProfileInternal(_activeCharacterId) is not { ResumeSlotId: > 0 } profile)
				return false;
			var slot = ReadSlotBundleInternal(_activeCharacterId, profile.ResumeSlotId, profile.ResumeIsAuto);
			return slot is { GameMode: EraWorldGameMode.Story, WorldState.VnCheckpoint: { } stored }
			       && stored.ProjectId == saved.ProjectId && stored.ScriptKey == saved.ScriptKey
			       && stored.EventName == saved.EventName && stored.ScriptDigest == saved.ScriptDigest
			       && stored.Seed == saved.Seed && stored.Seq == saved.Seq;
		}
	}

	/// <summary>大厅只读摘要。不会导入世界、切换角色、更新最近游玩时间或写入存档。</summary>
	public WorldSaveSlotMeta? GetCurrentSlot()
	{
		lock (_sync)
		{
			var profile = ReadCharacterProfileInternal(_activeCharacterId);
			if (profile is { ResumeSlotId: > 0 }
			    && ReadSlotBundleInternal(_activeCharacterId, profile.ResumeSlotId, profile.ResumeIsAuto) is { } bundle)
				return BuildMetaFromBundle(bundle, _activeCharacterId);
			return ResolveCurrentSlot(BuildCharacterSummariesInternal());
		}
	}

	private static WorldSaveSlotMeta? ResolveCurrentSlot(IReadOnlyList<WorldCharacterProfileSummary> characters) =>
		characters.FirstOrDefault(static c => c.IsActiveCharacter)?.ResumeSlot
		?? characters.FirstOrDefault(static c => c.ResumeSlot is not null)?.ResumeSlot;

	private void RememberResumeSlot(WorldCharacterProfileData profile, int slotId, bool isAuto)
	{
		profile.ResumeSlotId = slotId;
		profile.ResumeIsAuto = isAuto;
		_resumeRequired = false;
	}

	private static DateTimeOffset SavedTime(string? iso) =>
		DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
			? value : DateTimeOffset.MinValue;

	private WorldSaveActionResult ResumeRequired() =>
		new(false, _getContent().UiText("world.save.resume_required"), null, BuildCatalogInternal());

	private WorldSaveActionResult InvalidCharacter() =>
		new(false, _getContent().UiText("world.save.character_missing"), null, BuildCatalogInternal());
}
