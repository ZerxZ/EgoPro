using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	public static IReadOnlyList<WorldStarterDeckPreset> StarterDeckPresets =>
		BuildStarterPresets(EraGameContentRegistry.GetOrLoadDefault());

	public static IReadOnlyList<WorldStarterDeckPreset> BuildStarterPresets(EraGameContentSnapshot content)
	{
		var presets = content.StarterDecks.Select(d => new WorldStarterDeckPreset(d.Id,
			content.UiText($"deck.{d.Id}.title", d.Title), content.UiText($"deck.{d.Id}.tag", d.ShortTag),
			content.UiText($"deck.{d.Id}.description", d.Description), d.BonusStartDp, d.AccentHex)).ToList();
		presets.Add(new WorldStarterDeckPreset("custom", content.UiText("deck.custom.title"),
			content.UiText("deck.custom.tag"), content.UiText("deck.custom.description"), 0, "#4ADEB8"));
		return presets;
	}

	/// <summary>Returns the isolated Story Mode decks directory for the specified (or active) character.</summary>
	public string GetCharacterDecksDir(string? characterId = null)
	{
		lock (_sync)
		{
			string cid = NormalizeCharacterId(characterId ?? _activeCharacterId);
			return Path.Combine(GetCharacterDir(cid), "decks");
		}
	}

	public void SetActiveStoryDeck(string storyDeckId, string? displayName = null)
	{
		lock (_sync)
		{
			if (_resumeRequired) return;
			if (!string.IsNullOrWhiteSpace(storyDeckId))
				_activeStoryDeckId = storyDeckId.Trim();
			if (!string.IsNullOrWhiteSpace(displayName))
				_selectedDeckName = displayName.Trim();

			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(_activeCharacterId);
			if (prof is not null)
			{
				prof.ActiveStoryDeckId = _activeStoryDeckId;
				if (!string.IsNullOrWhiteSpace(_selectedDeckName))
					prof.ActiveStoryDeckName = _selectedDeckName;
				WriteCharacterProfileInternal(prof);
			}
		}
	}

	/// <summary>Updates the active character profile's saved metadata when player changes portrait/name/gender mid-game.</summary>
	public void SyncActiveCharacterProfileFromPlayer()
	{
		lock (_sync)
		{
			if (_resumeRequired) return;
			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(_activeCharacterId);
			if (prof is null)
				return;
			EraPlayerProfile cur = _getPlayerProfile();
			prof.PlayerName = cur.Name;
			prof.PlayerGender = cur.Gender;
			if (!string.IsNullOrWhiteSpace(cur.PortraitId))
				prof.PlayerPortraitId = cur.PortraitId;
			WriteCharacterProfileInternal(prof);
		}
	}

	/// <summary>
	/// Advances the 10-minute periodic auto-save timer while in World Exploration.
	/// Returns the auto-save result when the 10-minute threshold fires (max 10 rolling auto-saves per character), otherwise null.
	/// </summary>
	public WorldSaveActionResult? TickPeriodicAutoSave(double deltaSeconds)
	{
		if (deltaSeconds <= 0.0)
			return null;
		lock (_sync)
		{
			if (_resumeRequired) return null;
			_periodicAutoSaveElapsedSec += deltaSeconds;
			if (_periodicAutoSaveElapsedSec < PeriodicAutoSaveIntervalSeconds)
				return null;
			_periodicAutoSaveElapsedSec = 0.0;
			return PerformAutoSaveInternal("定时自动存档（每10分钟）");
		}
	}

	public void ResetPeriodicAutoSaveTimer()
	{
		lock (_sync) _periodicAutoSaveElapsedSec = 0.0;
	}

	public WorldSaveSlotCatalog ListAllSlots(string? viewedCharacterId = null)
	{
		lock (_sync)
		{
			return BuildCatalogInternal(viewedCharacterId);
		}
	}

	public IReadOnlyList<WorldCharacterProfileSummary> ListCharacters()
	{
		lock (_sync)
		{
			return BuildCharacterSummariesInternal();
		}
	}
}
