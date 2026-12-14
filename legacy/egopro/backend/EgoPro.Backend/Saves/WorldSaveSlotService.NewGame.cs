using System.Globalization;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class WorldSaveSlotService
{
	/// <summary>
	/// Executes the full New Game flow: optionally creates a brand-new unlimited Character Profile folder,
	/// binds player identity + portrait + isolated Story Mode starter deck, seeds owned inventory,
	/// and writes both the initial manual save and #AUTO.
	/// </summary>
	public WorldSaveActionResult StartNewGame(WorldNewGameOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			string cleanName = string.IsNullOrWhiteSpace(options.PlayerName)
				? EraGenderRules.DefaultPlayerName
				: options.PlayerName.Trim();
			if (cleanName.Length > 16)
			{
				int[] boundaries = StringInfo.ParseCombiningCharacters(cleanName);
				if (boundaries.Length > 16) cleanName = cleanName[..boundaries[16]];
			}

			string resolvedPortrait = !string.IsNullOrWhiteSpace(options.PlayerPortraitId)
				? options.PlayerPortraitId.Trim()
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(options.PlayerGender);

			// Determine Character ID: UI New Game Wizard sets CreateNewCharacter=true -> unlimited separate character profiles!
			string charId;
			if (options.CreateNewCharacter)
			{
				charId = AllocateNewCharacterId();
			}
			else if (!string.IsNullOrWhiteSpace(options.TargetCharacterId))
			{
				if (!IsCharacterId(options.TargetCharacterId))
					return InvalidCharacter();
				charId = NormalizeCharacterId(options.TargetCharacterId);
			}
			else
			{
				charId = NormalizeCharacterId(_activeCharacterId);
			}

			int targetSlot = Math.Max(1, options.TargetSaveSlot);

			// Resolve starter deck vs current custom deck
			var content = _getContent();
			bool useCustom = string.Equals(options.StarterDeckId?.Trim(), "custom", StringComparison.OrdinalIgnoreCase);
			string? desiredDeckId = useCustom ? _getSelectedDeckId() : options.StarterDeckId;
			string resolvedDeckId = string.IsNullOrWhiteSpace(desiredDeckId)
				? (options.GameMode == EraWorldGameMode.Story ? content.StoryStarterDeckId : content.PlayerDeckId)
				: desiredDeckId.Trim();

			WorldStarterDeckPreset? preset = BuildStarterPresets(content).FirstOrDefault(p =>
				string.Equals(p.Id, useCustom ? "custom" : resolvedDeckId, StringComparison.OrdinalIgnoreCase));
			string resolvedDeckName = !string.IsNullOrWhiteSpace(options.StarterDeckDisplayName)
				? options.StarterDeckDisplayName.Trim()
				: (preset?.Title ?? resolvedDeckId);

			var shopStart = _cardShop.StartingShop(options.GameMode == EraWorldGameMode.Free, cleanName);
			int startCoins = (int)Math.Clamp((long)shopStart.Coins + (preset?.BonusStartDp ?? 0), 0, int.MaxValue);

			// Initialize / update Character Profile directory
			_resumeRequired = true;
			_activeCharacterId = charId;
			EnsureCharacterDirectories(charId);
			_rollingAutoCursor = 0;
			_periodicAutoSaveElapsedSec = 0.0;

			// Apply profile, deck, and fresh world/shop/dungeon state atomically
			_setPlayerProfile(cleanName, options.PlayerGender, resolvedPortrait);

			_safeStreamMode = options.SafeStreamMode;
			_activeSlotId = targetSlot;

			// Story Mode: materialize an isolated editable copy of the starter deck inside saves/characters/<charId>/decks/
			string storyDeckId = resolvedDeckId;
			string? materializedSource = null;
			if (options.GameMode == EraWorldGameMode.Story && _materializeStarterStoryDeck is not null)
			{
				(string matId, string matName) = _materializeStarterStoryDeck(charId, resolvedDeckId);
				if (!string.IsNullOrWhiteSpace(matId))
				{
					storyDeckId = matId;
					materializedSource = resolvedDeckId;
					if (!string.IsNullOrWhiteSpace(matName))
						resolvedDeckName = matName;
				}
			}
			_activeStoryDeckId = options.GameMode == EraWorldGameMode.Story ? storyDeckId : "";
			_selectedDeckName = resolvedDeckName;

			// Notify host/backend that active character changed (switches StoryDeckWorkspace root!)
			_onActiveCharacterChanged?.Invoke(charId, _activeStoryDeckId);

			// Free mode keeps global selected deck; Story mode uses isolated story deck!
			string appliedDeckId = options.GameMode == EraWorldGameMode.Story ? storyDeckId : resolvedDeckId;
			if (options.GameMode == EraWorldGameMode.Free || _materializeStarterStoryDeck is null)
				_setSelectedDeckId(resolvedDeckId);

			_cardShop.ResetForNewGame(startCoins, shopStart.Reputation, shopStart.Name);
			_progression?.RestoreProgress(null);
			IReadOnlyList<int>? starterCards = ResolveStarterDeckCardCodes(resolvedDeckId);
			if (starterCards is { Count: > 0 })
				_cardShop.SeedDeckCardsIntoInventory(starterCards);

			_dungeon.ResetForNewGame();
			_alterSphere?.ResetForNewGame();
			_beforeWorldReplace?.Invoke();
			_world.ResetForNewGame(options with
			{
				PlayerName = cleanName,
				PlayerPortraitId = resolvedPortrait,
				StarterDeckId = appliedDeckId,
				StarterDeckDisplayName = resolvedDeckName,
				TargetSaveSlot = targetSlot,
			}, materializedSource);

			DateTime now = DateTime.Now;
			var prof = ReadCharacterProfileInternal(charId) ?? new WorldCharacterProfileData
			{
				CharacterId = charId,
				CreatedAtIso = now.ToString("O"),
			};
			prof.PlayerName = cleanName;
			prof.PlayerGender = options.PlayerGender;
			prof.PlayerPortraitId = resolvedPortrait;
			prof.GameMode = options.GameMode;
			prof.LastPlayedIso = now.ToString("O");
			prof.LastPlayedText = now.ToString("yyyy-MM-dd HH:mm");
			prof.ActiveManualSlotId = targetSlot;
			RememberResumeSlot(prof, targetSlot, isAuto: false);
			prof.RollingAutoCursor = 0;
			prof.ActiveStoryDeckId = _activeStoryDeckId;
			prof.ActiveStoryDeckName = resolvedDeckName;
			WriteCharacterProfileInternal(prof);

			string modeText = content.UiText(options.GameMode == EraWorldGameMode.Free ? "world.session.free" : "world.session.story");
			WorldSaveSlotMeta savedMeta = WriteSlotInternal(charId, targetSlot, isAuto: false, note:
				content.FormatText("world.intro.initial_slot", ("mode", modeText)));
			WriteSlotInternal(charId, LatestAutoSlotId, isAuto: true, note: content.UiText("world.intro.auto_slot"));

			return new WorldSaveActionResult(
				Success: true,
				Message: content.FormatText("world.intro.profile_created", ("playerName", cleanName), ("mode", modeText),
					("slot", targetSlot.ToString("D2", CultureInfo.InvariantCulture)), ("dp", startCoins)),
				SlotMeta: savedMeta,
				Catalog: BuildCatalogInternal(charId),
				AppliedDeckId: appliedDeckId,
				AppliedSafeStreamMode: _safeStreamMode,
				AppliedCharacterId: charId,
				AppliedPortraitId: resolvedPortrait);
		}
	}
}
