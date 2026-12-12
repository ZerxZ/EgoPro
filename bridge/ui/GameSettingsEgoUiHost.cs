using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 独立「游戏设置 / BYOD 外部素材」全屏宿主控件（用于独立主场景 <c>main.tscn</c>，零耦合 <c>DuelStage</c> / <c>DuelHud</c>）：
/// 直接复用统一的 <see cref="DuelSettingsModal"/> 与 3D 卡盒选择墙组件。
/// </summary>
[Tool]
[GlobalClass]
public partial class GameSettingsEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void ClosedRequestedEventHandler();
	[Signal] public delegate void StartDuelRequestedEventHandler(string playerDeckId, string botDeckId, bool spectate);
	[Signal] public delegate void OpenDeckEditorRequestedEventHandler();
	[Signal] public delegate void OpenCharacterEditorRequestedEventHandler();
	[Signal] public delegate void SettingsActionRequestedEventHandler(string action);

	private readonly DuelHudState _state = new() { SettingsIsLobbyMode = true };
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;
	private bool _wasOpen;

	public override void _Ready()
	{
		_state.SettingsIsLobbyMode = true;
		var callbacks = new DuelHudViews.Callbacks(
			EmitHudAction: act =>
			{
				if (Engine.IsEditorHint()) return;
				if (act == "open_deck_editor")
				{
					CloseInternal(emitClosed: false);
					EmitSignal(SignalName.OpenDeckEditorRequested);
					return;
				}
				if (act == "open_character_editor")
				{
					CloseInternal(emitClosed: false);
					EmitSignal(SignalName.OpenCharacterEditorRequested);
					return;
				}
				EmitSignal(SignalName.SettingsActionRequested, act);
			},
			SubmitSingle: (_, _) => { },
			SubmitMulti: (_, _) => { },
			StartDuel: (p, b, spec) =>
			{
				if (Engine.IsEditorHint()) return;
				CloseInternal(emitClosed: false);
				EmitSignal(SignalName.StartDuelRequested, p, b, spec);
			},
			InspectCard: _ => { },
			HoverPromptZone: _ => { },
			ResolveDeckCoverArt: ResolveDeckCoverArt,
			GetDeckCosmetics: () => _bridge?.Service?.Cosmetics);

		RenderCallback = ui =>
		{
			if (_state.SettingsOpen || Engine.IsEditorHint())
				DuelSettingsModal.Render(ui, this, _state, in callbacks);
		};
		ZIndex = 60;

		if (Engine.IsEditorHint())
		{
			_state.SettingsOpen = true;
			_state.MountStatus = ViewText.Get("ui.hosts.game_settings_ego_ui.ready");
			RequestEditorPreviewRefresh();
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_artLoader?.Dispose();
		_artLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint() && IsVisibleInTree() && DuelSettingsModal.IsDeckPickerKey(_state.SettingsActivePicker))
		{
			if (_artLoader?.PumpGpuUploads(this, IsMobilePlatform ? 2 : 4) == true)
				QueueRedraw();
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			if (ConsumeCancelAction(allowWhenLineEditFocused: true))
				handle_back_action();

			int pageStep = ConsumePageStep();
			if (pageStep != 0 && string.IsNullOrEmpty(_state.SettingsActivePicker) && !_state.CreditsPanel.HasModalOpen && !_state.HasPendingConfirm)
			{
				_state.SettingsActiveTab = (_state.SettingsActiveTab + pageStep + 5) % 5;
				_state.SettingsRightScroll.ResetScroll();
				MarkDirty(2);
			}

			if (_wasOpen && !_state.SettingsOpen)
			{
				_wasOpen = false;
				CloseInternal(emitClosed: true);
				return;
			}

			SyncSearchLineEdit();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_settings(int initialTab = -1)
	{
		if (Engine.IsEditorHint()) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			UiFontScale = _bridge.UserSettings.UiFontScale;
			if (_artLoader is null)
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
			else
				_artLoader.UpdateMount(svc.Mount);
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
		}

		if (initialTab >= 0 && initialTab <= 4)
			_state.SettingsActiveTab = initialTab;
		_state.SettingsActivePicker = "";
		_state.CreditsPanel.CloseOverlayIfOpen();
		_state.SettingsOpen = true;
		_wasOpen = true;
		Visible = true;
		QueueRedraw();
	}

	public void open_engine_picker()
	{
		if (!is_settings_open()) return;
		_state.SettingsRightScroll.ResetScroll();
		DuelSettingsModal.OpenRadioPicker(_state, "engine");
		MarkDirty(2);
	}

	public void close_settings()
	{
		CloseInternal(emitClosed: false);
	}

	public bool is_settings_open() => Visible && _state.SettingsOpen;

	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		if (_state.HasPendingConfirm)
		{
			_state.ClearConfirm();
			MarkDirty(2);
			return true;
		}
		if (_state.CreditsPanel.CloseOverlayIfOpen())
			return true;
		if (!string.IsNullOrEmpty(_state.SettingsActivePicker))
		{
			_state.SettingsActivePicker = "";
			return true;
		}
		if (_state.SettingsOpen)
		{
			CloseInternal(emitClosed: true);
			return true;
		}
		return false;
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		_state.UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, MaxAccessibleFontScale);
		UiFontScale = _state.UiFontScale;
		QueueRedraw();
	}

	public void set_fps_cap_ui(int maxFps) => _state.TargetMaxFps = Math.Max(0, maxFps);

	public void set_world_overlay_mode(bool enabled)
	{
		_state.SettingsIsLobbyMode = true;
		_state.SettingsIsWorldOverlayMode = enabled;
		QueueRedraw();
	}

	public void set_external_mount_feedback(string feedback)
	{
		_state.ExternalMountFeedback = feedback ?? "";
		QueueRedraw();
	}

	public string get_selected_partner_deck_id() =>
		_state.PlayerDecks.Count > 0
			? _state.PlayerDecks[Math.Clamp(_state.SelectedPartnerDeckIdx, 0, _state.PlayerDecks.Count - 1)].Id
			: "";

	public string get_selected_opp2_deck_id() =>
		_state.BotDecks.Count > 0
			? _state.BotDecks[Math.Clamp(_state.SelectedOpp2DeckIdx, 0, _state.BotDecks.Count - 1)].Id
			: "";

	public string get_selected_duel_mode() =>
		_state.SettingsTagMode ? "tag_2v2" : (_state.SettingsMatchMode ? "match_bo3" : "single_1v1");

	public void sync_catalog_snapshot(Godot.Collections.Dictionary cat)
	{
		if (cat.Count == 0) return;

		int totalCards = ReadInt(cat, "total_card_count", 0);
		string mountedRoot = ReadStr(cat, "mounted_root", "");
		bool hasExt = ReadBool(cat, "has_external_data", false);
		string clientKind = ReadStr(cat, "external_client_kind", ViewText.Get("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.external_client_kind"));
		int dbCnt = ReadInt(cat, "external_db_count", 0);
		int arcCnt = ReadInt(cat, "external_archive_count", 0);
		int sdirCnt = ReadInt(cat, "external_script_dir_count", 0);
		int artDirs = ReadInt(cat, "external_art_dir_count", 0);
		int fieldDirs = ReadInt(cat, "external_field_art_dir_count", 0);
		int arcArts = ReadInt(cat, "external_archive_art_count", 0);
		int sfxCnt = ReadInt(cat, "external_audio_sfx_count", 0);
		int bgmCnt = ReadInt(cat, "external_audio_bgm_count", 0);

		_state.MountStatus = hasExt
			? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot", ("mounted_root", mountedRoot), ("total_cards", totalCards))
			: ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.2", ("total_cards", totalCards));
		string scriptPart = (sdirCnt > 0 && arcCnt > 0)
			? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.script_part", ("sdir_cnt", sdirCnt), ("arc_cnt", arcCnt))
			: (sdirCnt > 0 ? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.script_part.2", ("sdir_cnt", sdirCnt)) : ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.script_part.3", ("arc_cnt", arcCnt)));
		string artPart = ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.art_part", ("art_dirs", artDirs)) + (fieldDirs > 0 ? ViewText.Get("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.art_part.2") : (arcArts > 0 ? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.art_part.3", ("arc_arts", arcArts)) : ""));
		string audioPart = (sfxCnt > 0 || bgmCnt > 0) ? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.audio_part", ("sfx_cnt", sfxCnt), ("bgm_cnt", bgmCnt)) : "";
		_state.ExternalMountStats = hasExt ? ViewText.Format("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.3", ("db_cnt", dbCnt), ("script_part", scriptPart), ("art_part", artPart), ("audio_part", audioPart)) : "";

		_state.HasExternalData = hasExt;
		_state.ExternalClientKind = clientKind;
		_state.ByodGuidePath = ReadStr(cat, "byod_guide_path", "");
		_state.ExternalSources.Clear();
		if (cat.ContainsKey("external_sources") && cat["external_sources"].VariantType == Variant.Type.Array)
		{
			foreach (Variant v in cat["external_sources"].AsGodotArray())
			{
				if (v.VariantType != Variant.Type.Dictionary) continue;
				var sd = v.AsGodotDictionary();
				_state.ExternalSources.Add(new DuelHudState.ExternalSourceUiItem(
					ReadStr(sd, "id", ""),
					ReadStr(sd, "path", ""),
					ReadStr(sd, "kind", "folder"),
					ReadStr(sd, "label", ""),
					ReadStr(sd, "detected_kind", ""),
					ReadBool(sd, "enabled", true),
					ReadBool(sd, "available", true),
					ReadStr(sd, "status_note", "")));
			}
		}
		string warn = ReadStr(cat, "external_load_warning", "");
		if (!string.IsNullOrEmpty(warn)) _state.ExternalMountFeedback = warn;

		_state.PlayerGender = ReadStr(cat, "player_gender", "male");
		_state.PlayerGenderLabel = ReadStr(cat, "player_gender_label", ViewText.Get("ui.hosts.game_settings_ego_ui.sync_catalog_snapshot.player_gender_label"));
		_state.TurnTimerSeconds = ReadInt(cat, "turn_timer_seconds", 0);
		_state.SettingsTagMode = ReadBool(cat, "is_tag", false);
		_state.SettingsMatchMode = !_state.SettingsTagMode && ReadBool(cat, "is_match", false);
		_state.DeveloperMode = ReadBool(cat, "developer_mode", false);
		_state.SettingsOcgEngine = DuelBackendService.ResolveOcgEngine(ReadStr(cat, "ocg_engine", "native"), _state.DeveloperMode);
		_state.SummonCutinMode = ReadStr(cat, "summon_cutin_mode", "ace");
		_state.SmartAutoSelect = ReadBool(cat, "smart_auto_select", true);
		_state.AutoPlaceZone = ReadBool(cat, "auto_place_zone", false);
		_state.ConfirmHoldPause = ReadBool(cat, "confirm_hold_pause", true);
		_state.ReducedMotion = ReadBool(cat, "reduced_motion", EgoProThemes.GlobalReducedMotion);
		_state.UiFontScale = ReadFloat(cat, "ui_font_scale", 0f);
		UiFontScale = _state.UiFontScale;
		_state.HasExternalEraScript = ReadBool(cat, "has_external_era_script", false);
		_state.IsAndroidPlatform = ReadBool(cat, "is_android", false);
		_state.AndroidHasStoragePermission = ReadBool(cat, "android_has_storage_permission", true);
		string notice = ReadStr(cat, "launcher_notice", "");
		if (!string.IsNullOrWhiteSpace(notice)) _state.LauncherNotice = notice;

		string activeLoc = ReadStr(cat, "locale", "zh-CN");
		if (!string.IsNullOrWhiteSpace(activeLoc)) _state.ActiveLocale = activeLoc;
		if (cat.ContainsKey("available_locales") && cat["available_locales"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = cat["available_locales"].AsGodotArray();
			if (arr.Count > 0)
			{
				_state.AvailableLocales.Clear();
				foreach (Variant v in arr)
				{
					string loc = v.AsString();
					if (!string.IsNullOrWhiteSpace(loc)) _state.AvailableLocales.Add(loc);
				}
			}
		}

		if (cat.ContainsKey("avatars") && cat["avatars"].VariantType == Variant.Type.Dictionary)
		{
			var av = cat["avatars"].AsGodotDictionary();
			_state.PlayerAvatarPath = ReadStr(av, "player", "");
			_state.PartnerAvatarPath = ReadStr(av, "partner", "");
			_state.Opp1AvatarPath = ReadStr(av, "opp1", "");
			_state.Opp2AvatarPath = ReadStr(av, "opp2", "");
		}
		RefreshAllAvatars();

		_state.PlayerDecks.Clear();
		if (cat.ContainsKey("player_decks") && cat["player_decks"].VariantType == Variant.Type.Array)
			foreach (Variant v in cat["player_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.PlayerDecks.Add(ParseDeckItem(v.AsGodotDictionary()));

		_state.BotDecks.Clear();
		if (cat.ContainsKey("bot_decks") && cat["bot_decks"].VariantType == Variant.Type.Array)
			foreach (Variant v in cat["bot_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.BotDecks.Add(ParseDeckItem(v.AsGodotDictionary()));

		_state.SelectedPlayerDeckIdx = FindDeckIndex(_state.PlayerDecks, ReadStr(cat, "selected_player_deck_id", ""), _state.SelectedPlayerDeckIdx);
		_state.SelectedBotDeckIdx = FindDeckIndex(_state.BotDecks, ReadStr(cat, "selected_bot_deck_id", ""), _state.SelectedBotDeckIdx);
		_state.SelectedPartnerDeckIdx = FindDeckIndex(_state.PlayerDecks, ReadStr(cat, "selected_partner_deck_id", ""), _state.SelectedPartnerDeckIdx);
		_state.SelectedOpp2DeckIdx = FindDeckIndex(_state.BotDecks, ReadStr(cat, "selected_opp2_deck_id", ""), _state.BotDecks.Count > 1 ? 1 : 0);

		if (_bridge?.Service is { } svc && _artLoader is not null)
			_artLoader.UpdateMount(svc.Mount);
		QueueRedraw();
	}

	public void refresh_after_external_data_change()
	{
		if (Engine.IsEditorHint()) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			_artLoader?.ClearPendingQueue();
			_artLoader?.UpdateMount(svc.Mount);
			ClearDynamicLruTextures();
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
		}
	}

	// =========================================================================
	// Helpers
	// =========================================================================

	private void CloseInternal(bool emitClosed)
	{
		_state.SettingsActivePicker = "";
		_state.SettingsOpen = false;
		_wasOpen = false;
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
		if (emitClosed)
			EmitSignal(SignalName.ClosedRequested);
	}

	private void SyncSearchLineEdit()
	{
		BeginNativeLineEditSync();
		bool show = _state.SettingsOpen
			&& DuelSettingsModal.IsDeckPickerKey(_state.SettingsActivePicker)
			&& _state.SettingsDeckSearchRect.Width > 20f;
		if (show)
		{
			SyncNativeLineEdit(
				"settings_deck_search",
				_state.SettingsDeckSearchRect,
				_state.SettingsDeckSearch,
				ViewText.Get("ui.hosts.game_settings_ego_ui.sync_search_line_edit.settings_deck_search"),
				onChanged: txt =>
				{
					_state.SettingsDeckSearch = txt;
					_state.SettingsDeckGridScroll.ResetScroll();
				},
				visible: true,
				fontSize: 13.5f);
		}
		EndNativeLineEditSync();
	}

	private CyberDeckBoxCard.CardVisual ResolveDeckCoverArt(int code)
	{
		if (code <= 0 || Engine.IsEditorHint()) return default;
		int cardType = 0, attr = 0, alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) && nc is not null)
		{
			cardType = nc.Type;
			attr = nc.Attribute;
			alias = nc.Alias;
		}
		if (_artLoader is null && _bridge?.Service is { } svc)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
		ulong texId = _artLoader is not null
			? _artLoader.RequestOrGetTextureId(this, code, alias, cardType, attr, highRes: false)
			: 0UL;
		return new CyberDeckBoxCard.CardVisual(texId, cardType);
	}

	private void RefreshAllAvatars()
	{
		_state.PlayerAvatarTexId = RegisterTexture("set_av:player", DuelAvatarRegistry.ResolveAvatarTexture("player", _state.PlayerAvatarPath, _state.PlayerGender));
		_state.PartnerAvatarTexId = RegisterTexture("set_av:partner", DuelAvatarRegistry.ResolveAvatarTexture("partner", _state.PartnerAvatarPath));
		_state.Opp1AvatarTexId = RegisterTexture("set_av:opp1", DuelAvatarRegistry.ResolveAvatarTexture("opp1", _state.Opp1AvatarPath));
		_state.Opp2AvatarTexId = RegisterTexture("set_av:opp2", DuelAvatarRegistry.ResolveAvatarTexture("opp2", _state.Opp2AvatarPath));
	}

	private static DuelHudState.DeckItem ParseDeckItem(Godot.Collections.Dictionary d)
	{
		int[]? pickups = null;
		if (d.ContainsKey("pickup_codes") && d["pickup_codes"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = d["pickup_codes"].AsGodotArray();
			if (arr.Count > 0)
			{
				pickups = new int[arr.Count];
				for (int i = 0; i < arr.Count; i++)
					pickups[i] = arr[i].AsInt32();
			}
		}
		return new DuelHudState.DeckItem(
			ReadStr(d, "id", ""),
			ReadStr(d, "name", ""),
			ReadStr(d, "source", ""),
			ReadInt(d, "main_count", 0),
			ReadInt(d, "extra_count", 0),
			ReadInt(d, "side_count", 0),
			pickups);
	}

	private static int FindDeckIndex(List<DuelHudState.DeckItem> list, string targetId, int fallback)
	{
		if (list.Count == 0) return 0;
		if (!string.IsNullOrWhiteSpace(targetId))
			for (int i = 0; i < list.Count; i++)
				if (string.Equals(list[i].Id, targetId, StringComparison.OrdinalIgnoreCase))
					return i;
		return Math.Clamp(fallback, 0, list.Count - 1);
	}

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;

	private static float ReadFloat(Godot.Collections.Dictionary d, string key, float fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsSingle() : fallback;

	private static bool ReadBool(Godot.Collections.Dictionary d, string key, bool fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsBool() : fallback;
}
