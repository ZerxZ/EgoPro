extends Control
## EraRpgStage — 星辉城探索与日常交互舞台轻量协调脚本（纯 View 编排 + 输入/音频/设置/切场路由）：
## - GDScript 负责路线图、输入与切场，EgoGui 承载探索信息和剧情控件。
## - 挂载统一 `GameSettingsOverlay` 与全屏 `CardShopEgoUiHost`，实现故事模式内一键调音、字号缩放、主题工坊与 BYOD 卡库挂载；

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")
const CARD_SHOP_HOST_SCRIPT := preload("res://frontend/rpg/shop_market.gd")
const GAME_SETTINGS_SCENE := preload("res://frontend/main/game_settings_overlay.tscn")

@onready var _ui_host: Control = $ExplorationEgoUiHost

var _audio: DuelAudioPlayer = null
var _stage_music: String = ""
var _bgm_catalog: Dictionary = {}
var _shop_ui: Control = null
var _settings_ui: Control = null
var _ui_font_scale: float = 0.0
var _awaiting_android_storage_permission: bool = false


func _ready() -> void:
	_apply_mobile_content_scale()

	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	_ui_font_scale = float(cat.get("ui_font_scale", 0.0))
	_setup_audio(cat)
	var browser := preload("res://frontend/rpg/portrait_browser.gd").new()
	browser.host = _ui_host
	add_child(browser)
	var world_map := preload("res://frontend/rpg/world_map.gd").new()
	add_child(world_map)
	world_map.bind(_ui_host)
	var residence := preload("res://frontend/rpg/residence_panel.gd").new()
	residence.name = "Residence"
	add_child(residence)
	residence.bind(_ui_host, world_map)
	world_map.residences = residence
	var picker := preload("res://frontend/rpg/portrait_picker.gd").new()
	picker.name = "PortraitPicker"
	add_child(picker)
	picker.theme = world_map.theme
	picker.bind(_ui_host)
	var actions := preload("res://frontend/rpg/action_drawer.gd").new()
	add_child(actions)
	actions.theme = world_map.theme
	actions.bind(_ui_host)
	var invitation := preload("res://frontend/rpg/duel_invitation.gd").new()
	add_child(invitation)
	invitation.theme = world_map.theme
	invitation.bind(_ui_host)
	var board := preload("res://frontend/rpg/commission_board.gd").new()
	add_child(board)
	board.bind(_ui_host, world_map)
	var missions := preload("res://frontend/rpg/story_missions.gd").new()
	add_child(missions)
	missions.bind(_ui_host, world_map)
	var circuit := preload("res://frontend/rpg/circuit/circuit_hub.tscn").instantiate()
	add_child(circuit)
	circuit.bind(_ui_host, world_map)
	_ui_host.connect("OpenStorySoloRequested", SceneRouter.goto_story_challenges, CONNECT_DEFERRED)
	var activity := preload("res://frontend/rpg/partner_activity.gd").new()
	add_child(activity)
	activity.bind(_ui_host, world_map)
	_ui_host.connect("ActivityPanelRequested", func(key: String, code: int):
		if key == "commissions":
			board.open_panel.call_deferred()
		elif key == "partner_activity":
			activity.open_panel.call_deferred(code)
	)
	_setup_card_shop_overlay()
	_setup_game_settings_overlay(cat)
	_connect_ui_host_signals()
	_sync_all_hosts_with_catalog(cat)

	if not BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)

	# 处理从 1v1 / 2v2 / 天穹塔决斗舞台返回时的胜负、赌约与搭档好感结算
	var duel_ctx: Dictionary = SceneRouter.consume_world_duel_return()
	if duel_ctx.get("circuit", false):
		circuit.open_panel.call_deferred("cup", duel_ctx.message)
	elif not duel_ctx.is_empty() and _ui_host != null and _ui_host.has_method("apply_duel_return"):
		# 未收到结算快照时 LP 为 -1，由后端处理；0 是有效的牌局结果。
		_ui_host.call(
			"apply_duel_return",
			duel_ctx.won, duel_ctx.is_draw, duel_ctx.turns,
			duel_ctx.npc_id, duel_ctx.partner_npc_id, duel_ctx.is_tag_duel,
			duel_ctx.incident_id, duel_ctx.shop_customer_id, duel_ctx.wager_kind, duel_ctx.dungeon_node_id,
			duel_ctx.remaining_lp
		)


func _exit_tree() -> void:
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)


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
		return
	Engine.max_fps = 60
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


func _handle_back_request() -> void:
	for key in ["CircuitHub", "StoryMissions", "CommissionBoard", "PartnerActivity"]:
		var active_panel := get_node_or_null(key) as Control
		if active_panel and active_panel.visible:
			active_panel.call("handle_back_action")
			return
	var picker := get_node_or_null("PortraitPicker") as Control
	if picker != null and picker.visible:
		picker.call("close_panel")
		return
	var residence := get_node_or_null("Residence") as Control
	if residence and residence.visible:
		residence.call("handle_back_action")
		return
	if _settings_ui != null and _settings_ui.visible:
		_settings_ui.call("handle_back_action")
		return
	if _shop_ui != null and _shop_ui.visible:
		_shop_ui.call("handle_back_action")
		return
	if _ui_host != null and _ui_host.has_method("handle_back_action"):
		_ui_host.call("handle_back_action")


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_ESCAPE:
		if _settings_ui != null and _settings_ui.visible:
			_settings_ui.call("handle_back_action")
			get_viewport().set_input_as_handled()
			return
		if _shop_ui != null and _shop_ui.visible:
			_shop_ui.call("handle_back_action")
			get_viewport().set_input_as_handled()


func _setup_audio(cat: Dictionary) -> void:
	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "EraRpgAudio"
	add_child(_audio)
	var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
	var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
	_audio.configure_catalog(sfx_dict, bgm_dict)
	_audio.play_bgm("menu")


func _setup_card_shop_overlay() -> void:
	_shop_ui = CARD_SHOP_HOST_SCRIPT.new() as Control
	_shop_ui.name = "EraRpgCardShopEgoUiHost"
	_shop_ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_shop_ui.connect("Closed", _on_card_shop_closed)
	_shop_ui.connect("LaunchCustomerDuel", _on_shop_customer_duel_requested)
	_shop_ui.connect("EquipShopBlueprint", func(dist_id: String) -> void:
		if dist_id != "":
			BackendBridge.rpg_travel_to_district(dist_id)
	)
	add_child(_shop_ui)
	_shop_ui.theme = get_node("WorldMap").theme
	_shop_ui.call("bind", _ui_host)


func _setup_game_settings_overlay(cat: Dictionary) -> void:
	_settings_ui = GAME_SETTINGS_SCENE.instantiate() as Control
	_settings_ui.name = "EraRpgGameSettingsOverlay"
	_settings_ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_settings_ui.z_index = 60
	_settings_ui.visible = false
	add_child(_settings_ui)
	if _settings_ui.has_method("set_world_overlay_mode"):
		_settings_ui.call("set_world_overlay_mode", true)
	if _settings_ui.has_method("set_fps_cap_ui"):
		_settings_ui.call("set_fps_cap_ui", Engine.max_fps)
	_settings_ui.call("set_ui_font_scale", _ui_font_scale)
	_settings_ui.call("sync_catalog_snapshot", cat)
	_settings_ui.connect("ClosedRequested", _on_game_settings_closed)
	_settings_ui.connect("OpenDeckEditorRequested", _on_open_deck_editor_requested)
	_settings_ui.connect("SettingsActionRequested", _on_settings_action)


func _sync_all_hosts_with_catalog(cat: Dictionary, rescan_assets: bool = false) -> void:
	_ui_font_scale = float(cat.get("ui_font_scale", 0.0))
	if _audio != null:
		var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
		var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
		_audio.configure_catalog(sfx_dict, bgm_dict)
		_bgm_catalog = bgm_dict
		_on_stage_bgm_requested(_stage_music)
	if _ui_host != null:
		if _ui_host.has_method("set_ui_font_scale"):
			_ui_host.call("set_ui_font_scale", _ui_font_scale)
		if _ui_host.has_method("refresh_settings_from_bridge"):
			_ui_host.call("refresh_settings_from_bridge", rescan_assets)
	if _shop_ui != null:
		if _shop_ui.has_method("set_ui_font_scale"):
			_shop_ui.call("set_ui_font_scale", _ui_font_scale)
		if _shop_ui.has_method("refresh_settings_from_bridge"):
			_shop_ui.call("refresh_settings_from_bridge")
	if _settings_ui != null:
		_settings_ui.call("set_ui_font_scale", _ui_font_scale)
		_settings_ui.call("sync_catalog_snapshot", cat)


func _connect_ui_host_signals() -> void:
	if _ui_host == null:
		return
	if _ui_host.has_signal("PlayStageBgmRequested"):
		_ui_host.connect("PlayStageBgmRequested", _on_stage_bgm_requested)
	if _ui_host.has_signal("PlaySfxRequested"):
		_ui_host.connect("PlaySfxRequested", _on_play_sfx_requested)
	if _ui_host.has_signal("OpenCardShopRequested"):
		_ui_host.connect("OpenCardShopRequested", _on_open_card_shop_requested)
	if _ui_host.has_signal("OpenDeckEditorRequested"):
		_ui_host.connect("OpenDeckEditorRequested", _on_open_deck_editor_requested)
	if _ui_host.has_signal("OpenSettingsRequested"):
		_ui_host.connect("OpenSettingsRequested", _on_open_game_settings_requested)
	if _ui_host.has_signal("ReturnToLobbyRequested"):
		_ui_host.connect("ReturnToLobbyRequested", _on_return_to_lobby_requested)
	if _ui_host.has_signal("LaunchExplorationDuelRequested"):
		_ui_host.connect("LaunchExplorationDuelRequested", _on_launch_exploration_duel_requested)


func _on_stage_bgm_requested(key: String) -> void:
	_stage_music = key
	if _audio == null:
		return
	if key == "none" or key == "stop":
		_audio.stop_bgm()
		return
	# 剧本只能指定已挂载目录中的音乐分类，缺失时使用普通探索音乐。
	var tracks: Variant = _bgm_catalog.get(key, [])
	var known := tracks is Array and not (tracks as Array).is_empty()
	_audio.play_bgm(key if known else "menu")


func _on_play_sfx_requested(sfx_key: String) -> void:
	if _audio != null and sfx_key != "":
		_audio.play_sfx(sfx_key)


func _on_open_card_shop_requested() -> void:
	if _shop_ui == null:
		return
	if _settings_ui != null and _settings_ui.visible:
		_settings_ui.call("close_settings")
	_shop_ui.call("open_shop", -1)
	if _shop_ui.visible and _ui_host != null:
		# 卡店打开期间由当前可见的经营界面推进顾客计时。
		if _ui_host.has_method("set_input_suspended"):
			_ui_host.call("set_input_suspended", true, true)
		_ui_host.visible = false


func _on_card_shop_closed() -> void:
	if _ui_host != null:
		_ui_host.visible = true
		if _ui_host.has_method("set_input_suspended"):
			_ui_host.call("set_input_suspended", false, false)
		_ui_host.call("refresh_snapshot_from_bridge")


func _on_open_game_settings_requested() -> void:
	if _settings_ui == null:
		return
	if _shop_ui != null and _shop_ui.visible:
		_shop_ui.call("close_panel")
	if _ui_host != null:
		if _ui_host.has_method("set_input_suspended"):
			_ui_host.call("set_input_suspended", true, true)
		_ui_host.visible = false
	_settings_ui.call("open_settings", -1)


func _on_game_settings_closed() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	_sync_all_hosts_with_catalog(cat)
	if _ui_host != null:
		_ui_host.visible = true
		if _ui_host.has_method("set_input_suspended"):
			_ui_host.call("set_input_suspended", false, false)
		_ui_host.call("refresh_snapshot_from_bridge")


func _on_shop_customer_duel_requested(customer_id: String, customer_name: String) -> void:
	var customer_bot_deck := ""
	if _shop_ui != null:
		if _shop_ui.has_method("get_last_customer_bot_deck_id"):
			var resolved_deck: String = String(_shop_ui.call("get_last_customer_bot_deck_id")).strip_edges()
			if resolved_deck != "":
				customer_bot_deck = resolved_deck
		_shop_ui.call("close_panel")
	if _audio != null:
		_audio.play_sfx("button")
	var active_world_deck: String = String(BackendBridge.get_active_world_duel_deck_id())
	SceneRouter.save_world_duel_context("", "", customer_id, "", false)
	SceneRouter.goto_duel({
		"mode_key": "single_1v1",
		"player_deck_id": active_world_deck,
		"bot_deck_id": customer_bot_deck,
		"opponent_name": customer_name if customer_name != "" else BackendBridge.ui_text("rpg.stage.customer"),
		"has_stakes_incident_or_customer": true,
		"start_vn": false,
		"return_to_world": true,
	})


func _on_launch_exploration_duel_requested(
	mode_key: String,
	opponent_name: String,
	bot_deck_id: String,
	partner_deck_id: String,
	opp2_deck_id: String,
	npc_id: String,
	partner_npc_id: String,
	incident_id: String,
	wager_kind: String = "friendly",
	dungeon_node_id: String = ""
) -> void:
	var active_world_deck: String = String(BackendBridge.get_active_world_duel_deck_id())
	var is_tag: bool = mode_key == "tag_2v2"
	SceneRouter.save_world_duel_context(npc_id, incident_id, "", partner_npc_id, is_tag, wager_kind, dungeon_node_id)
	var launch_args: Dictionary = {
		"mode_key": mode_key if mode_key != "" else "single_1v1",
		"player_deck_id": active_world_deck,
		"bot_deck_id": bot_deck_id,
		"opponent_name": opponent_name if opponent_name != "" else BackendBridge.ui_text("rpg.stage.opponent"),
		"wager_kind": wager_kind if wager_kind != "" else "friendly",
		"has_stakes_incident_or_customer": incident_id != "",
		"dungeon_node_id": dungeon_node_id,
		"start_vn": false,
		"return_to_world": true,
	}
	if is_tag:
		launch_args["partner_deck_id"] = partner_deck_id
		launch_args["opp2_deck_id"] = opp2_deck_id if opp2_deck_id != "" else launch_args["bot_deck_id"]
		if partner_npc_id != "" and BackendBridge.has_method("get_rpg_npc_display_name"):
			var p_disp: String = String(BackendBridge.call("get_rpg_npc_display_name", partner_npc_id)).strip_edges()
			if p_disp != "":
				launch_args["partner_name"] = p_disp
	SceneRouter.goto_duel(launch_args)


func _on_open_deck_editor_requested() -> void:
	if _settings_ui != null and _settings_ui.visible:
		_settings_ui.call("close_settings")
	BackendBridge.rpg_save_now()
	SceneRouter.goto_deck_editor(true)


func _on_return_to_lobby_requested() -> void:
	BackendBridge.rpg_save_now()
	SceneRouter.goto_main_menu(true)


func _on_settings_action(action: String) -> void:
	if action.begins_with("select_player_deck:"):
		var did := action.substr("select_player_deck:".length()).strip_edges()
		if did != "":
			BackendBridge.set_selected_player_deck_id(did)
			_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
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
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_turn_timer:"):
		BackendBridge.set_turn_timer_seconds(clampi(int(action.substr(15)), 0, 3600))
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_max_fps:"):
		var fps := clampi(int(action.substr(12)), 0, 120)
		Engine.max_fps = fps
		if _settings_ui != null:
			_settings_ui.call("set_fps_cap_ui", fps)
		return
	if action.begins_with("set_summon_cutin_mode:"):
		BackendBridge.set_summon_cutin_mode(action.substr(22).strip_edges().to_lower())
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_smart_auto_select:"):
		BackendBridge.set_smart_auto_select(action.substr(22).strip_edges() == "1")
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_auto_place_zone:"):
		BackendBridge.set_auto_place_zone(action.substr(20).strip_edges() == "1")
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_ui_font_scale:"):
		var fsc := float(action.substr(18).strip_edges())
		_ui_font_scale = 0.0 if fsc <= 0.05 else clampf(fsc, 0.85, 1.80)
		BackendBridge.set_ui_font_scale(_ui_font_scale)
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_ui_theme:"):
		BackendBridge.set_ui_theme(action.substr(13).strip_edges())
		return
	if action.begins_with("set_confirm_hold_pause:"):
		BackendBridge.set_confirm_hold_pause(action.substr(23).strip_edges() == "1")
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_reduced_motion:"):
		BackendBridge.set_reduced_motion(action.substr(19).strip_edges() == "1")
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_duel_mode:"):
		BackendBridge.set_duel_mode(action.substr(14))
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_developer_mode:"):
		BackendBridge.set_developer_mode(action.substr(19).strip_edges() == "1")
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_ocg_engine:"):
		BackendBridge.set_ocg_engine(action.trim_prefix("set_ocg_engine:"))
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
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
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
		return
	if action.begins_with("set_locale:"):
		BackendBridge.set_locale(action.substr(11))
		_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())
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
			if _settings_ui != null:
				_settings_ui.call("set_external_mount_feedback", String(open_res.get("message", "")))
		"reload_external_data":
			BackendBridge.reload_external_data()
		"clear_external_data":
			BackendBridge.clear_external_data_root()
		"hot_reload_project":
			BackendBridge.reload_external_project()
			_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot())


func _on_system_event_emitted(ev_type: String, payload: Dictionary) -> void:
	match ev_type:
		"card_shop_updated":
			if _shop_ui != null and _shop_ui.visible:
				_shop_ui.call("refresh_from_bridge", payload)
		"external_data_loading":
			if _settings_ui != null:
				_settings_ui.call("set_external_mount_feedback", "⏳ " + String(payload.get("message", BackendBridge.ui_text("rpg.stage.mount_loading"))))
		"external_data_changed":
			_awaiting_android_storage_permission = false
			CardTextureCache.clear_art_cache()
			_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot(), true)
			if _settings_ui != null:
				_settings_ui.call("refresh_after_external_data_change")
				_settings_ui.call("set_external_mount_feedback", "✓ " + String(payload.get("message", BackendBridge.ui_text("rpg.stage.mount_done"))))
		"external_data_error":
			if _settings_ui != null:
				_settings_ui.call("set_external_mount_feedback", "✖ " + String(payload.get("message", BackendBridge.ui_text("rpg.stage.mount_error"))))
		"project_hot_reloaded":
			_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot(), true)
		"deck_catalog_updated", "avatar_changed", "player_profile_changed", "duel_mode_changed", "ocg_engine_changed", "developer_mode_changed", "locale_changed":
			_sync_all_hosts_with_catalog(BackendBridge.get_catalog_snapshot(), false)
