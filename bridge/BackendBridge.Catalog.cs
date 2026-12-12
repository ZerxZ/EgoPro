using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// ---------------- GDScript 面向接口（统一 snake_case 契约） ----------------

	public Godot.Collections.Dictionary get_catalog_snapshot()
	{
		EnsureBackendInitialized();
		Godot.Collections.Dictionary dict = ToGodotDict(_service!.GetCatalogSnapshot());
		dict["is_android"] = IsAndroidPlatform();
		dict["android_has_storage_permission"] = HasAndroidAllFilesAccess();
		dict["summon_cutin_mode"] = NormalizeSummonCutinMode(_userSettings.SummonCutinMode);
		dict["spine_catalog_count"] = SpineService?.Catalog.Count ?? 0;
		dict["smart_auto_select"] = _userSettings.SmartAutoSelect;
		dict["auto_place_zone"] = _userSettings.AutoPlaceZone;
		dict["ui_font_scale"] = _userSettings.UiFontScale;
		dict["ui_theme"] = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(_userSettings.UiTheme);
		dict["reduced_motion"] = _userSettings.ReducedMotion;
		dict["onboarding_completed"] = _userSettings.OnboardingCompleted;
		dict["confirm_hold_pause"] = _userSettings.ConfirmHoldPause;
		dict["selected_player_deck_id"] = string.IsNullOrWhiteSpace(_userSettings.SelectedPlayerDeckId) ? _service!.EraContent.PlayerDeckId : _userSettings.SelectedPlayerDeckId;
		dict["active_world_duel_deck_id"] = _service!.IsStoryModeOwnedCardPoolActive ? _service.ActiveStoryDeckId : _service.SelectedPlayerDeckId;
		dict["player_portrait_id"] = _service?.PlayerProfile.PortraitId ?? _userSettings.PlayerPortraitId ?? PlayerPortraitCatalog.DefaultMalePortraitId;
		dict["selected_bot_deck_id"] = string.IsNullOrWhiteSpace(_userSettings.SelectedBotDeckId) ? _service!.EraContent.BotDeckId : _userSettings.SelectedBotDeckId;
		dict["selected_partner_deck_id"] = _userSettings.SelectedPartnerDeckId ?? "";
		dict["selected_opp2_deck_id"] = _userSettings.SelectedOpp2DeckId ?? "";
		dict["active_banlist_id"] = _userSettings.ActiveBanlistId ?? "";
		dict["developer_mode"] = _userSettings.DeveloperMode;
		dict["ocg_engine"] = _userSettings.DeveloperMode ? _service!.OcgEngine : "native";
		dict["ocg_engine_label"] = DuelBackendService.FormatOcgEngineLabel(_userSettings.DeveloperMode ? _service!.OcgEngine : "native");
		dict["is_match"] = _service!.IsMatchMode;
		dict["duel_mode"] = _service.IsTagMode ? "tag_2v2" : (_service.IsMatchMode ? "match_bo3" : "single_1v1");
		dict["byod_guide_path"] = _workspace is not null
			? System.IO.Path.Combine(_workspace.ExternalDataRoot, "README_BYOD外挂使用指南.md")
			: "";
		return dict;
	}

	public void set_active_banlist_id(string banlistId)
	{
		EnsureBackendInitialized();
		_userSettings.ActiveBanlistId = (banlistId ?? "").Trim();
		SaveUserSettingsSafe();
	}

	public void set_selected_player_deck_id(string deckId)
	{
		EnsureBackendInitialized();
		string clean = (deckId ?? "").Trim();
		if (clean.StartsWith(DeckWorkspaceService.StoryIdPrefix, StringComparison.OrdinalIgnoreCase))
		{
			_service?.SetActiveStoryDeck(clean);
			return;
		}
		_userSettings.SelectedPlayerDeckId = clean;
		_service?.SetSelectedPlayerDeckId(clean);
		SaveUserSettingsSafe();
	}

	/// <summary>
	/// Returns the active deck ID for World/Exploration duels:
	/// in Story Mode returns the active character's isolated <c>story:...</c> deck (never mixed with Lobby decks);
	/// in Free Mode falls back to the player's global selected deck.
	/// </summary>
	public string get_active_world_duel_deck_id()
	{
		EnsureBackendInitialized();
		if (_service!.IsStoryModeOwnedCardPoolActive)
			return _service.EnsureStoryStarterDeckMaterialized();
		return _service.SelectedPlayerDeckId;
	}
}
