using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	private WorldSaveSlotCatalog BuildCatalogInternal(string? viewedCharacterId = null)
	{
		IReadOnlyList<WorldCharacterProfileSummary> characters = BuildCharacterSummariesInternal();
		string resolvedViewChar = !string.IsNullOrWhiteSpace(viewedCharacterId)
			? (IsCharacterId(viewedCharacterId) ? NormalizeCharacterId(viewedCharacterId) : "")
			: (characters.Any(c => string.Equals(c.CharacterId, _activeCharacterId, StringComparison.OrdinalIgnoreCase))
				? _activeCharacterId
				: (characters.FirstOrDefault()?.CharacterId ?? _activeCharacterId));

		(List<WorldSaveSlotMeta> existingManual, List<WorldSaveSlotMeta> auto, WorldSaveSlotMeta? charLatest, int highestManualId) =
			ScanCharacterSlotsInternal(resolvedViewChar);

		// Dynamic unlimited manual slots: always exposes at least ManualSlotCount (100) for legacy paged compatibility,
		// and seamlessly expands to highestManualId whenever players save beyond slot 100!
		int paddedCount = Math.Max(ManualSlotCount, highestManualId);
		var manualById = new Dictionary<int, WorldSaveSlotMeta>(existingManual.Count);
		foreach (WorldSaveSlotMeta m in existingManual)
			manualById[m.SlotId] = m;

		var paddedManual = new List<WorldSaveSlotMeta>(paddedCount);
		for (int id = 1; id <= paddedCount; id++)
		{
			paddedManual.Add(manualById.TryGetValue(id, out WorldSaveSlotMeta? found)
				? found
				: BuildEmptyMeta(id, isAuto: false, resolvedViewChar));
		}

		// Latest slot across ALL characters if viewedCharacterId wasn't explicitly pinned and current char has none
		WorldSaveSlotMeta? effectiveLatest = charLatest;
		if (effectiveLatest is null && string.IsNullOrWhiteSpace(viewedCharacterId))
			effectiveLatest = characters.FirstOrDefault(static c => c.LatestSlot is { Exists: true })?.LatestSlot;

		bool hasAny = effectiveLatest is not null || characters.Any(static c => c.LatestSlot is { Exists: true });
		int nextSlotId = highestManualId + 1;
		int secsLeft = Math.Max(0, (int)Math.Ceiling(PeriodicAutoSaveIntervalSeconds - _periodicAutoSaveElapsedSec));

		return new WorldSaveSlotCatalog(
			ManualSlots: paddedManual,
			AutoSlots: auto,
			LatestSlot: effectiveLatest,
			ActiveSlotId: _activeSlotId,
			HasAnySave: hasAny,
			Characters: characters,
			ActiveCharacterId: _activeCharacterId,
			ViewedCharacterId: resolvedViewChar,
			ExistingManualSlots: existingManual,
			NextManualSlotId: nextSlotId,
			SecondsUntilNextAutoSave: secsLeft)
		{
			CurrentSlot = ResolveCurrentSlot(characters),
		};
	}

	private IReadOnlyList<WorldCharacterProfileSummary> BuildCharacterSummariesInternal()
	{
		var list = new List<WorldCharacterProfileSummary>();
		if (!Directory.Exists(_charactersRootDir))
			return list;

		foreach (string dir in Directory.EnumerateDirectories(_charactersRootDir))
		{
			string charId = Path.GetFileName(dir);
			if (!IsCharacterId(charId))
				continue;

			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(charId);
			(List<WorldSaveSlotMeta> existingManual, List<WorldSaveSlotMeta> auto, WorldSaveSlotMeta? latest, _) = ScanCharacterSlotsInternal(charId);
			int autoCount = auto.Count(static a => a.Exists);
			if (prof is null && existingManual.Count == 0 && autoCount == 0)
				continue;

			// A player can deliberately load an older save. Keep that selection separate
			// from the newest file, and never reconstruct an enum from translated text.
			WorldSaveSlotMeta? resume = prof is { ResumeSlotId: > 0 }
				? (prof.ResumeIsAuto ? auto : existingManual).FirstOrDefault(s => s.Exists && s.SlotId == prof.ResumeSlotId) ?? latest
				: latest;
			string name = resume?.PlayerName ?? prof?.PlayerName ?? EraGenderRules.DefaultPlayerName;
			EraGender gender = resume?.PlayerGender ?? prof?.PlayerGender ?? EraGenderRules.DefaultPlayerGender;
			string portraitId = !string.IsNullOrWhiteSpace(resume?.PlayerPortraitId)
				? resume.PlayerPortraitId
				: (!string.IsNullOrWhiteSpace(prof?.PlayerPortraitId)
					? prof.PlayerPortraitId
					: PlayerPortraitCatalog.ResolveDefaultPortraitId(gender));

			EraWorldGameMode mode = resume?.GameMode ?? prof?.GameMode ?? EraWorldGameMode.Story;
			string lastIso = prof?.LastPlayedIso ?? "";
			string lastTxt = prof?.LastPlayedText ?? "----";
			if (latest is not null && SavedTime(latest.SavedAtIso) > SavedTime(lastIso))
			{
				lastIso = latest.SavedAtIso;
				lastTxt = latest.SavedAtText;
			}

			list.Add(new WorldCharacterProfileSummary(
				CharacterId: charId,
				PlayerName: name,
				PlayerGender: gender,
				PlayerGenderLabel: gender.ToDisplayName(),
				PlayerPortraitId: portraitId,
				GameMode: mode,
				GameModeLabel: mode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
				Day: resume?.Day ?? 1,
				Weekday: resume?.Weekday ?? "周一",
				ClockText: resume?.ClockText ?? "08:00",
				LocationLabel: resume?.LocationLabel ?? "星辉主城",
				DpCoins: resume?.DpCoins ?? 0,
				Reputation: resume?.Reputation ?? 0,
				UnlockedSpiritCount: resume?.UnlockedSpiritCount ?? 0,
				TotalSpiritCount: resume?.TotalSpiritCount ?? 4,
				TowerBestFloor: resume?.TowerBestFloor ?? 0,
				ActiveDeckName: resume?.StarterDeckName ?? prof?.ActiveStoryDeckName ?? "Ego · 自我共鸣",
				ManualSaveCount: existingManual.Count,
				AutoSaveCount: autoCount,
				LastPlayedText: lastTxt,
				LastPlayedIso: lastIso,
				IsActiveCharacter: string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase),
				LatestSlot: latest) { ResumeSlot = resume });
		}

		list.Sort(static (a, b) =>
		{
			int cmp = SavedTime(b.LastPlayedIso).CompareTo(SavedTime(a.LastPlayedIso));
			return cmp != 0 ? cmp : string.Compare(a.CharacterId, b.CharacterId, StringComparison.OrdinalIgnoreCase);
		});

		return list;
	}

	private (List<WorldSaveSlotMeta> ExistingManual, List<WorldSaveSlotMeta> AutoSlots, WorldSaveSlotMeta? Latest, int HighestManualId)
		ScanCharacterSlotsInternal(string charId)
	{
		var existingManual = new List<WorldSaveSlotMeta>();
		var auto = new List<WorldSaveSlotMeta>(MaxAutoSaveCount);
		WorldSaveSlotMeta? latest = null;
		DateTimeOffset latestTime = DateTimeOffset.MinValue;
		int highestManualId = 0;
		if (!IsCharacterId(charId)) return (existingManual, auto, null, 0);

		void TrackLatest(WorldSaveSlotBundle? b, WorldSaveSlotMeta m)
		{
			if (!m.Exists || b is null)
				return;
			DateTimeOffset dt = SavedTime(b.SavedAtIso);
			if (latest is null || dt > latestTime || (dt == latestTime && m.IsAutoSlot && m.SlotId == LatestAutoSlotId))
			{
				latest = m;
				latestTime = dt;
			}
		}

		// 1. Scan ALL manual save files dynamically (unlimited!)
		string manualDir = Path.Combine(GetCharacterDir(charId), "manual");
		if (Directory.Exists(manualDir))
		{
			try
			{
				foreach (string file in Directory.EnumerateFiles(manualDir, "slot_*.json"))
				{
					if (!int.TryParse(Path.GetFileNameWithoutExtension(file).AsSpan(5), out int id)
					    || !string.Equals(Path.GetFileName(file), $"slot_{id:D4}.json", StringComparison.OrdinalIgnoreCase)
					    || ReadSlotBundleInternal(charId, id, isAuto: false) is not { } b)
						continue;
					WorldSaveSlotMeta m = BuildMetaFromBundle(b, charId);
					existingManual.Add(m);
					if (b.SlotId > highestManualId)
						highestManualId = b.SlotId;
					TrackLatest(b, m);
				}
			}
			catch
			{
			}
		}
		existingManual.Sort(static (a, b) => a.SlotId.CompareTo(b.SlotId));

		// 2. Strictly max 10 auto-saves (#AUTO + A01..A09)
		WorldSaveSlotBundle? autoLatest = ReadSlotBundleInternal(charId, LatestAutoSlotId, isAuto: true);
		WorldSaveSlotMeta autoLatestMeta = autoLatest is not null
			? BuildMetaFromBundle(autoLatest, charId)
			: BuildEmptyMeta(LatestAutoSlotId, isAuto: true, charId);
		auto.Add(autoLatestMeta);
		TrackLatest(autoLatest, autoLatestMeta);

		for (int i = 0; i < AutoRollingSlotCount; i++)
		{
			int id = AutoSlotBase + i;
			WorldSaveSlotBundle? b = ReadSlotBundleInternal(charId, id, isAuto: true);
			WorldSaveSlotMeta m = b is not null
				? BuildMetaFromBundle(b, charId)
				: BuildEmptyMeta(id, isAuto: true, charId);
			auto.Add(m);
			TrackLatest(b, m);
		}

		return (existingManual, auto, latest, highestManualId);
	}

	private int FindNextManualSlotIdInternal(string charId)
	{
		int highest = 0;
		string manualDir = Path.Combine(GetCharacterDir(charId), "manual");
		if (Directory.Exists(manualDir))
		{
			try
			{
				foreach (string file in Directory.EnumerateFiles(manualDir, "slot_*.json"))
				{
					string stem = Path.GetFileNameWithoutExtension(file);
					if (stem.StartsWith("slot_", StringComparison.OrdinalIgnoreCase) &&
						int.TryParse(stem[5..], out int parsed) && parsed > highest)
					{
						highest = parsed;
					}
				}
			}
			catch
			{
			}
		}
		return highest + 1;
	}
}
