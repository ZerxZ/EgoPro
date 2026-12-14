extends Node
## Main — 独立主入口场景（仅包含赛博大厅、独立游戏设置与卡组编辑器，完全不挂载 3D/2D 决斗盘与手牌，彻底解耦 DuelStage）

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")
const STORY_VN_SCENE := preload("res://frontend/duel/scenes/duel_vn.tscn")

@onready var _lobby: Control = $UILayer/MainLobbyOverlay
@onready var _settings: Control = $UILayer/GameSettingsOverlay
@onready var _deck_editor: Control = $UILayer/DeckEditorOverlay
@onready var _chara_editor: Control = $UILayer/CharacterEditorOverlay

var _audio: DuelAudioPlayer = null
var _story_backdrop: ColorRect = null
var _story_vn: Control = null
var _story_playtest_active: bool = false
var _story_playtest_event: String = ""
var _ui_font_scale: float = 0.0
var _awaiting_android_storage_permission: bool = false


var _story_challenges := false


func _ready() -> void:
	_apply_mobile_content_scale()
	var picker := preload("res://frontend/rpg/portrait_picker.gd").new()
	picker.name = "PortraitPicker"
	$UILayer.add_child(picker)
	picker.bind(_lobby)

	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "DuelAudioPlayer"
	add_child(_audio)

	_setup_story_playtest_stage()
	_wire_signals()
	_refresh_catalog_all()

	var skip_title: bool = SceneRouter.consume_skip_title()
	var reopen_studio: bool = SceneRouter.consume_reopen_studio()
	_settings.visible = false
	_deck_editor.visible = false
	_chara_editor.visible = false
	_story_challenges = SceneRouter.consume_story_challenges()
	if reopen_studio:
		_lobby.visible = false
		_chara_editor.call("set_ui_font_scale", _ui_font_scale)
		_chara_editor.call("open_studio", "script", "")
	elif _story_challenges:
		_lobby.call("open_story_challenges")
	else:
		_lobby.call("open_lobby", not skip_title)
	if _audio != null:
		_audio.play_bgm("menu")

	call_deferred("_schedule_android_startup_storage_permission")


func _setup_story_playtest_stage() -> void:
	_story_backdrop = ColorRect.new()
	_story_backdrop.name = "StoryPlaytestBackdrop"
	_story_backdrop.color = Color(0.05, 0.07, 0.13, 1.0)
	_story_backdrop.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_story_backdrop.visible = false
	$UILayer.add_child(_story_backdrop)

	_story_vn = STORY_VN_SCENE.instantiate() as Control
	_story_vn.name = "StoryPlaytestVnHost"
	_story_vn.visible = false
	$UILayer.add_child(_story_vn)


func _exit_tree() -> void:
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)
	if BackendBridge.EraViewUpdated.is_connected(_on_era_view_updated):
		BackendBridge.EraViewUpdated.disconnect(_on_era_view_updated)


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_GO_BACK_REQUEST:
		_handle_back_request()
	elif what == NOTIFICATION_APPLICATION_RESUMED or what == NOTIFICATION_APPLICATION_FOCUS_IN:
		if bool(BackendBridge.is_android_platform()):
			var has_perm: bool = bool(BackendBridge.has_android_all_files_access())
			if has_perm and _awaiting_android_storage_permission:
				_awaiting_android_storage_permission = false
				if not bool(BackendBridge.has_external_data_mounted()) and not bool(BackendBridge.is_external_data_loading()):
					BackendBridge.call_deferred("reload_external_data")


func _apply_mobile_content_scale() -> void:
	var is_mobile: bool = OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"
	if not is_mobile:
		if _settings != null:
			_settings.call("set_fps_cap_ui", Engine.max_fps)
		return
	Engine.max_fps = 60
	if _settings != null:
		_settings.call("set_fps_cap_ui", 60)
	var win := get_window()
	if win == null:
		return
	var screen_px: Vector2i = DisplayServer.screen_get_size()
	var dpi: int = DisplayServer.screen_get_dpi()
	var target_scale: float = 1.50
	if dpi > 0 and screen_px.x > 0 and screen_px.y > 0:
		var short_inches: float = float(mini(screen_px.x, screen_px.y)) / float(dpi)
		if short_inches >= 6.2:
			target_scale = 1.05
		elif short_inches >= 4.5:
			target_scale = 1.25
		else:
			target_scale = 1.50
	win.content_scale_factor = target_scale


func _schedule_android_startup_storage_permission() -> void:
	if not bool(BackendBridge.is_android_platform()):
		return
	var tree := get_tree()
	if tree == null:
		return
	await tree.create_timer(0.25).timeout
	if not is_inside_tree():
		return
	if bool(BackendBridge.should_request_android_storage_permission_on_startup()):
		_awaiting_android_storage_permission = true
		BackendBridge.request_android_storage_permission_on_startup()


func _wire_signals() -> void:
	_lobby.connect("StartDuelFromLobbyRequested", Callable(self, "_on_lobby_start_duel"))
	_lobby.connect("OpenDeckEditorRequested", Callable(self, "_on_open_deck_editor"))
	_lobby.connect("OpenCharacterEditorRequested", Callable(self, "_on_open_character_editor"))
	_lobby.connect("OpenSettingsRequested", Callable(self, "_on_open_settings"))
	_lobby.connect("StartSolitairePracticeRequested", Callable(self, "_on_lobby_start_solitaire"))
	_lobby.connect("LobbyActionRequested", Callable(self, "_on_lobby_action"))
	_lobby.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))

	_settings.connect("ClosedRequested", Callable(self, "_on_settings_closed"))
	_settings.connect("StartDuelRequested", Callable(self, "_on_settings_start_duel"))
	_settings.connect("OpenDeckEditorRequested", Callable(self, "_on_open_deck_editor"))
	_settings.connect("OpenCharacterEditorRequested", Callable(self, "_on_open_character_editor"))
	_settings.connect("SettingsActionRequested", Callable(self, "_on_settings_action"))

	_deck_editor.connect("CloseRequested", Callable(self, "_on_deck_editor_closed"))
	_deck_editor.connect("StartDuelWithDeckRequested", Callable(self, "_on_deck_editor_start_duel"))
	_deck_editor.connect("StartSolitaireHandTestRequested", Callable(self, "_on_deck_editor_start_solitaire"))
	_deck_editor.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))

	_chara_editor.connect("CloseRequested", Callable(self, "_on_character_editor_closed"))
	_chara_editor.connect("PlaySfxRequested", Callable(self, "_on_play_sfx"))
	_chara_editor.connect("LaunchManifestRequested", Callable(self, "_on_studio_launch_manifest"))
	_chara_editor.connect("PlaytestStoryEventRequested", Callable(self, "_on_studio_playtest_story"))
	_chara_editor.connect("PlaytestInDuelRequested", Callable(self, "_on_studio_playtest_in_duel"))

	if _story_vn != null:
		_story_vn.connect("VnActivityChanged", Callable(self, "_on_story_vn_activity_changed"))

	BackendBridge.EraViewUpdated.connect(_on_era_view_updated)
	BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)


func _refresh_catalog_all() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	_ui_font_scale = float(cat.get("ui_font_scale", 0.0))

	if _audio != null:
		var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
		var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
		_audio.configure_catalog(sfx_dict, bgm_dict)

	if _lobby != null:
		_lobby.call("set_ui_font_scale", _ui_font_scale)
		_lobby.call("sync_catalog_snapshot", cat)
	if _settings != null:
		_settings.call("set_ui_font_scale", _ui_font_scale)
		_settings.call("sync_catalog_snapshot", cat)
	if _deck_editor != null and _deck_editor.has_method("set_ui_font_scale"):
		_deck_editor.call("set_ui_font_scale", _ui_font_scale)
	if _chara_editor != null and _chara_editor.has_method("set_ui_font_scale"):
		_chara_editor.call("set_ui_font_scale", _ui_font_scale)


func _handle_back_request() -> void:
	var picker := get_node_or_null("UILayer/PortraitPicker") as Control
	if picker != null and picker.visible:
		picker.call("close_panel")
		return
	if _story_playtest_active:
		BackendBridge.skip_era_vn()
		return
	if _chara_editor != null and _chara_editor.visible:
		_chara_editor.call("handle_back_action")
		return
	if _deck_editor != null and _deck_editor.visible:
		_deck_editor.call("handle_back_action")
		return
	if _settings != null and _settings.visible:
		_settings.call("handle_back_action")
		return
	if _lobby != null and _lobby.visible:
		_lobby.call("handle_back_action")


# =============================================================================
# Lobby <-> Settings <-> DeckEditor (In-Scene Overlays) & DuelStage (SceneRouter)
# =============================================================================

func _on_play_sfx(sfx_key: String) -> void:
	if _audio != null:
		_audio.play_sfx(sfx_key)


func _on_lobby_start_duel(mode_key: String, player_deck_id: String, bot_deck_id: String, partner_deck_id: String, opp2_deck_id: String, spectate: bool, start_vn: bool) -> void:
	if not _story_challenges and player_deck_id != "":
		BackendBridge.set_selected_player_deck_id(player_deck_id)
	SceneRouter.goto_duel({
		"mode_key": mode_key,
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"partner_deck_id": partner_deck_id,
		"opp2_deck_id": opp2_deck_id,
		"spectate": spectate,
		"start_vn": start_vn,
		"return_to_world": _story_challenges,
	})


func _on_lobby_start_solitaire(deck_id: String) -> void:
	BackendBridge.clear_staged_solitaire_deck()
	if not _story_challenges and deck_id != "":
		BackendBridge.set_selected_player_deck_id(deck_id)
	SceneRouter.goto_solitaire(deck_id, false, 0, true, true, _story_challenges)


func _on_open_deck_editor() -> void:
	_lobby.call("close_lobby")
	_settings.call("close_settings")
	_chara_editor.call("close_editor_immediate")
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var pref_id: String = String(cat.get("selected_player_deck_id", ""))
	_deck_editor.call("set_ui_font_scale", _ui_font_scale)
	_deck_editor.call("open_editor", pref_id)
	if _audio != null:
		_audio.play_bgm("deck")


func _on_open_character_editor() -> void:
	_lobby.call("close_lobby")
	_settings.call("close_settings")
	_deck_editor.call("close_editor_immediate")
	_chara_editor.call("set_ui_font_scale", _ui_font_scale)
	_chara_editor.call("open_editor", "")


func _on_character_editor_closed() -> void:
	_refresh_catalog_all()
	_lobby.visible = true
	if _audio != null:
		_audio.play_bgm("menu")


func _on_studio_launch_manifest(_project_root: String, player_deck_id: String, bot_deck_id: String) -> void:
	_refresh_catalog_all()
	if player_deck_id != "":
		BackendBridge.set_selected_player_deck_id(player_deck_id)
	SceneRouter.goto_duel({
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"spectate": false,
		"start_vn": true,
	})


func _on_studio_playtest_story(event_name: String, sim_lp: int, sim_turn: int) -> void:
	if _story_vn == null:
		return
	_story_playtest_active = true
	_story_playtest_event = event_name
	_story_backdrop.visible = true
	_story_vn.visible = true
	_story_vn.call("invalidate_portrait_cache")
	_story_vn.call("set_ui_font_scale", _ui_font_scale)
	_story_vn.call("set_playtest_banner", BackendBridge.format_ui_text("main.shell.preview", {"event": event_name, "lp": sim_lp, "turn": sim_turn}))
	BackendBridge.trigger_era_story_preview(event_name, sim_lp, sim_turn)


func _on_studio_playtest_in_duel(event_name: String, player_deck_id: String, bot_deck_id: String) -> void:
	_refresh_catalog_all()
	if player_deck_id != "":
		BackendBridge.set_selected_player_deck_id(player_deck_id)
	SceneRouter.goto_duel({
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"spectate": false,
		"start_vn": true,
		"test_era_event": event_name,
		"return_to_studio": true,
	})


func _on_era_view_updated(event_type: String, payload: Dictionary) -> void:
	if _story_playtest_active and _story_vn != null:
		_story_vn.call("handle_era_view_event", event_type, payload)


func _on_story_vn_activity_changed(active: bool) -> void:
	if not active and _story_playtest_active:
		_end_story_playtest(BackendBridge.format_ui_text("main.shell.complete", {"event": _story_playtest_event}), false)


func _end_story_playtest(msg: String, is_err: bool) -> void:
	_story_playtest_active = false
	if _story_backdrop != null:
		_story_backdrop.visible = false
	if _story_vn != null:
		_story_vn.call("set_playtest_banner", "")
		_story_vn.visible = false
	if _chara_editor != null:
		_chara_editor.call("resume_after_story_playtest", msg, is_err)


func _on_deck_editor_closed() -> void:
	_refresh_catalog_all()
	_lobby.visible = true
	if _audio != null:
		_audio.play_bgm("menu")


func _on_deck_editor_start_duel(deck_id: String) -> void:
	if deck_id != "":
		BackendBridge.set_selected_player_deck_id(deck_id)
	SceneRouter.goto_duel({
		"player_deck_id": deck_id,
		"spectate": false,
		"start_vn": false,
	})


func _on_deck_editor_start_solitaire(no_shuffle: bool, start_hand: int, go_first: bool) -> void:
	_deck_editor.call("park_for_solitaire", false)
	SceneRouter.goto_solitaire("", no_shuffle, start_hand, go_first, true)


func _on_open_settings(initial_tab: int = -1) -> void:
	_lobby.visible = false
	_deck_editor.call("close_editor_immediate")
	_chara_editor.call("close_editor_immediate")
	_settings.call("open_settings", initial_tab)


func _on_settings_closed() -> void:
	_refresh_catalog_all()
	_lobby.visible = true


func _on_settings_start_duel(player_deck_id: String, bot_deck_id: String, spectate: bool) -> void:
	if player_deck_id != "":
		BackendBridge.set_selected_player_deck_id(player_deck_id)
	SceneRouter.goto_duel({
		"mode_key": String(_settings.call("get_selected_duel_mode")),
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"partner_deck_id": String(_settings.call("get_selected_partner_deck_id")),
		"opp2_deck_id": String(_settings.call("get_selected_opp2_deck_id")),
		"spectate": spectate,
		"start_vn": false,
	})


func _on_lobby_action(action: String) -> void:
	if action == "open_engine_picker":
		_on_open_settings(1)
		_settings.call("open_engine_picker")
		return
	if action == "open_external_settings":
		_on_open_settings(3)
		return
	if action == "open_rpg_world" or action == "open_voxel_world":
		SceneRouter.goto_world()
		return
	if action.begins_with("select_player_deck:"):
		var did := action.substr("select_player_deck:".length()).strip_edges()
		if did != "":
			BackendBridge.set_selected_player_deck_id(did)
		return
	_on_settings_action(action)


func _on_settings_action(action: String) -> void:
	if action.begins_with("set_bgm_volume:"):
		var bv := clampf(float(action.substr(15).strip_edges()), 0.0, 1.0)
		if _audio != null and _audio.has_method("set_bgm_volume"):
			_audio.call("set_bgm_volume", bv)
		return
	if action.begins_with("set_sfx_volume:"):
		var sv := clampf(float(action.substr(15).strip_edges()), 0.0, 1.0)
		if _audio != null and _audio.has_method("set_sfx_volume"):
			_audio.call("set_sfx_volume", sv)
		return
	if action.begins_with("set_voice_volume:"):
		var vv := clampf(float(action.substr(17).strip_edges()), 0.0, 1.0)
		if _audio != null and _audio.has_method("set_voice_volume"):
			_audio.call("set_voice_volume", vv)
		return
	if action.begins_with("set_player_gender:"):
		BackendBridge.set_player_gender(action.substr(18))
		_refresh_catalog_all()
		return
	if action.begins_with("set_turn_timer:"):
		BackendBridge.set_turn_timer_seconds(clampi(int(action.substr(15)), 0, 3600))
		_refresh_catalog_all()
		return
	if action.begins_with("set_max_fps:"):
		var fps := clampi(int(action.substr(12)), 0, 120)
		Engine.max_fps = fps
		_settings.call("set_fps_cap_ui", fps)
		return
	if action.begins_with("set_summon_cutin_mode:"):
		BackendBridge.set_summon_cutin_mode(action.substr(22).strip_edges().to_lower())
		_refresh_catalog_all()
		return
	if action.begins_with("set_smart_auto_select:"):
		BackendBridge.set_smart_auto_select(action.substr(22).strip_edges() == "1")
		_refresh_catalog_all()
		return
	if action.begins_with("set_auto_place_zone:"):
		BackendBridge.set_auto_place_zone(action.substr(20).strip_edges() == "1")
		_refresh_catalog_all()
		return
	if action.begins_with("set_ui_font_scale:"):
		var fsc := float(action.substr(18).strip_edges())
		_ui_font_scale = 0.0 if fsc <= 0.05 else clampf(fsc, 0.85, 1.80)
		BackendBridge.set_ui_font_scale(_ui_font_scale)
		_lobby.call("set_ui_font_scale", _ui_font_scale)
		_settings.call("set_ui_font_scale", _ui_font_scale)
		_deck_editor.call("set_ui_font_scale", _ui_font_scale)
		_chara_editor.call("set_ui_font_scale", _ui_font_scale)
		return
	if action.begins_with("set_ui_theme:"):
		var tid := action.substr(13).strip_edges()
		BackendBridge.set_ui_theme(tid)
		return
	if action.begins_with("set_confirm_hold_pause:"):
		BackendBridge.set_confirm_hold_pause(action.substr(23).strip_edges() == "1")
		_refresh_catalog_all()
		return
	if action.begins_with("set_reduced_motion:"):
		BackendBridge.set_reduced_motion(action.substr(19).strip_edges() == "1")
		_refresh_catalog_all()
		return
	if action.begins_with("set_duel_mode:"):
		BackendBridge.set_duel_mode(action.substr(14))
		_refresh_catalog_all()
		return
	if action.begins_with("set_developer_mode:"):
		var dev_on: bool = (action.substr(19).strip_edges() == "1")
		BackendBridge.set_developer_mode(dev_on)
		_refresh_catalog_all()
		return
	if action.begins_with("set_ocg_engine:"):
		BackendBridge.set_ocg_engine(action.trim_prefix("set_ocg_engine:"))
		_refresh_catalog_all()
		return
	if action.begins_with("toggle_external_source:"):
		BackendBridge.toggle_external_data_source(action.substr(23))
		return
	if action.begins_with("remove_external_source:"):
		BackendBridge.remove_external_data_source(action.substr(23))
		return
	if action.begins_with("move_external_source_up:"):
		BackendBridge.move_external_data_source(action.substr(24), -1)
		return
	if action.begins_with("move_external_source_down:"):
		BackendBridge.move_external_data_source(action.substr(26), 1)
		return
	if action.begins_with("pick_avatar:"):
		BackendBridge.pick_avatar_file_async(action.substr(12))
		return
	if action.begins_with("clear_avatar:"):
		BackendBridge.clear_avatar_path(action.substr(13))
		_refresh_catalog_all()
		return
	if action.begins_with("set_locale:"):
		BackendBridge.set_locale(action.substr(11))
		_refresh_catalog_all()
		return

	match action:
		"scan_mobile_ygomobile":
			if bool(BackendBridge.needs_android_storage_permission()):
				_awaiting_android_storage_permission = true
			BackendBridge.scan_or_authorize_mobile_external_data()
		"pick_external_data_folder":
			BackendBridge.pick_external_data_folder_async()
		"pick_external_source_file":
			BackendBridge.pick_external_source_file_async()
		"pick_external_archive":
			BackendBridge.pick_external_archive_file_async()
		"open_external_data_dir":
			var open_res: Dictionary = BackendBridge.open_external_data_directory()
			_settings.call("set_external_mount_feedback", String(open_res.get("message", "")))
		"reload_external_data":
			BackendBridge.reload_external_data()
		"clear_external_data":
			BackendBridge.clear_external_data_root()
		"hot_reload_project":
			BackendBridge.reload_external_project()
			_refresh_catalog_all()


func _on_system_event_emitted(event_type: String, payload: Dictionary) -> void:
	match event_type:
		"external_data_loading":
			var msg: String = String(payload.get("message", BackendBridge.ui_text("main.shell.loading")))
			_settings.call("set_external_mount_feedback", "⏳ " + msg)
		"external_data_changed":
			_awaiting_android_storage_permission = false
			CardTextureCache.clear_art_cache()
			_refresh_catalog_all()
			_lobby.call("refresh_after_external_data_change")
			_settings.call("refresh_after_external_data_change")
			if _deck_editor != null:
				_deck_editor.call("refresh_after_external_data_change")
			if _chara_editor != null:
				_chara_editor.call("refresh_after_external_data_change")
			_settings.call("set_external_mount_feedback", "✓ " + String(payload.get("message", BackendBridge.ui_text("main.shell.mounted"))))
		"external_data_error":
			_settings.call("set_external_mount_feedback", "✖ " + String(payload.get("message", BackendBridge.ui_text("main.shell.invalid"))))
		"story_playtest_empty":
			if _story_playtest_active:
				_end_story_playtest(String(payload.get("message", BackendBridge.ui_text("main.shell.no_story"))), true)
		"project_hot_reloaded", "deck_catalog_updated", "avatar_changed", "player_profile_changed", "duel_mode_changed", "ocg_engine_changed", "developer_mode_changed", "locale_changed":
			_refresh_catalog_all()
