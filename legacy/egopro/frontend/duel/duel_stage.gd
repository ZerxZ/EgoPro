extends Node
## DuelStage — 组件化决斗舞台编排器（连接 BackendBridge ↔ DuelBoard3D 子场景 ↔ HandCardFan Control ↔ DuelHud/Vn EgoGui Control）

const ChainInput := preload("res://frontend/duel/duel_chain_input.gd")
const BoardPointer := preload("res://frontend/duel/duel_board_pointer.gd")
const HoverActions := preload("res://frontend/duel/duel_hover_actions.gd")
const BoardSelection := preload("res://frontend/duel/duel_board_selection.gd")
const DuelLabels := preload("res://frontend/duel/duel_labels.gd")
const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")
const EFFECT_OVERLAY_SCRIPT := preload("res://frontend/duel/components/duel_effect_activate_overlay.gd")
const SUMMON_OVERLAY_SCRIPT := preload("res://frontend/duel/components/duel_summon_name_overlay.gd")

@onready var _board_3d: DuelBoard3D = $DuelBoard3D
@onready var _board_2d: DuelBoard2D = $UILayer/DuelBoard2D
@onready var _hand_fan: HandCardFan = $UILayer/HandCardFan
@onready var _targets = $UILayer/Targets
@onready var _hud: Control = $UILayer/DuelHudEgoUiHost
@onready var _vn: Control = $UILayer/DuelVnEgoUiHost
@onready var _deck_editor: Control = $UILayer/DeckEditorOverlay
@onready var _spirit_panel := preload("res://frontend/duel/duel_monster_panel.gd").new()

var _audio: DuelAudioPlayer = null
var _effect_overlay: DuelEffectActivateOverlay = null
var _summon_overlay: DuelSummonNameOverlay = null
var _active_field_art_path: String = ""
var _solitaire_active: bool = false
var _practice_target: String
var _solitaire_return_to_main: bool = false
var _restoring_deck_editor := false
var _solitaire_deck_id: String = ""
var _solitaire_no_shuffle: bool = false
var _solitaire_start_hand: int
var _solitaire_go_first: bool = true
var _is_match_mode: bool = false
var _is_2d_view: bool = false
var _hover_actions := HoverActions.new()
var _flat_play_rect := Rect2()

var _latest_snapshot: Dictionary = {}
var _current_prompt: Dictionary = {}
var _session_id := ""
var _idle_actions_by_hand: Dictionary = {}
var _idle_actions_by_zone: Dictionary = {}
var _idle_zone_highlights: Dictionary = {}
var _phase_transitions: Dictionary = {}
var _pending_drop_zone_key: String = ""
var _pending_attack_target_zone: String = ""

var _selection := BoardSelection.new()
var _chain_hold := ChainInput.new()
var _pointer := BoardPointer.new()
var _board_touch := -1
var _touch_start: Vector2

var _event_queue: Array[Dictionary] = []
var _step_wait_remaining: float = 0.0
var _cinematic_lock_remaining: float = 0.0
var _pending_ack_seq_id: int = 0
var _hand_duck_tween: Tween = null
var _is_paused: bool = false
var _speed_mult: float = 1.0
var _chain_mode: String = "auto"

@onready var _self_name: String = BackendBridge.ui_text("duel.players.player")
var _player_gender: String = "male"
var _turn_timer_seconds: int = 0
var _is_tag_mode: bool = false
@onready var _partner_name: String = BackendBridge.ui_text("duel.players.partner")
var _has_external_era_script: bool = false
@onready var _opp_name: String = BackendBridge.ui_text("duel.players.opponent")
@onready var _opp2_name: String = BackendBridge.ui_text("duel.players.opponent_partner")
var _session_start_lp: int
var _self_lp: int
var _opp_lp: int
var _partner_favor: int
var _current_turn: int
var _current_phase: String
var _is_self_turn: bool
var _prev_self_hand_codes: Array[int] = []
var _prev_opp_hand_count: int = 0
var _last_hud_sync_sig: String = ""

# MDPro3 interaction state: Battle drag-to-attack, double-click quick play, RMB chain suppress
var _attack_drag_zone: String = ""
var _attack_drag_start: Vector2 = Vector2.ZERO
var _last_click_time_ms: int = 0
var _last_click_target: String = ""
var _awaiting_android_storage_permission: bool = false

# P1: YGOPro2-inspired pacing & zero-friction ergonomics
var _summon_cutin_mode: String = "ace"
var _smart_auto_select: bool = true
var _auto_place_zone: bool = false

# P2: UI font scale, confirm-hold pause, inspect history & duplicate card-flight deduplication
var _ui_font_scale: float = 0.0
var _confirm_hold_pause: bool = true
var _recent_hand_flight_self: int = 0
var _recent_hand_flight_oppo: int = 0
var _last_move_dedup_key: String = ""
var _last_move_dedup_ms: int = 0
var _suppress_inspect_history: bool = false
var _pending_test_era_event: String = ""
var _return_to_studio_on_exit: bool = false
var _return_to_world_on_exit: bool = false
var _world_duel_ticket := ""
var _world_tag_decks: Dictionary = {}
var _duel_result_recorded: bool = false
var _spectating := false


func _ready() -> void:
	_apply_mobile_content_scale()

	_audio = DUEL_AUDIO_SCRIPT.new() as DuelAudioPlayer
	_audio.name = "DuelAudioPlayer"
	add_child(_audio)

	_effect_overlay = EFFECT_OVERLAY_SCRIPT.new() as DuelEffectActivateOverlay
	_effect_overlay.name = "DuelEffectActivateOverlay"
	$UILayer.add_child(_effect_overlay)
	$UILayer.move_child(_effect_overlay, _hud.get_index())

	_summon_overlay = SUMMON_OVERLAY_SCRIPT.new() as DuelSummonNameOverlay
	_summon_overlay.name = "DuelSummonNameOverlay"
	$UILayer.add_child(_summon_overlay)
	$UILayer.move_child(_summon_overlay, _hud.get_index())

	$UILayer.add_child(_spirit_panel)
	_spirit_panel.bind(_hud)
	_wire_signals()
	_load_catalog_and_decks()
	call_deferred("_start_initial_duel_from_router")
	call_deferred("_schedule_android_startup_storage_permission")


func _start_initial_duel_from_router() -> void:
	var launch: Dictionary = SceneRouter.consume_pending_duel_launch()
	_world_duel_ticket = String(launch.get("world_duel_ticket", ""))
	if bool(launch.get("solitaire", false)):
		var s_deck: String = String(launch.get("deck_id", ""))
		if s_deck != "":
			_hud.call("select_player_deck_by_id", s_deck)
		_solitaire_active = true
		_solitaire_return_to_main = bool(launch.get("return_to_main", true))
		_return_to_world_on_exit = bool(launch.get("return_to_world", false))
		_solitaire_deck_id = s_deck
		_solitaire_no_shuffle = bool(launch.get("no_shuffle", false))
		_solitaire_start_hand = int(launch.get("start_hand", 0))
		_solitaire_go_first = bool(launch.get("go_first", true))
		_hud.call("set_solitaire_hand_test", true)
		_launch_solitaire_duel(_solitaire_no_shuffle, _solitaire_start_hand, _solitaire_go_first, _solitaire_deck_id)
		return

	var dungeon_node_id: String = String(launch.get("dungeon_node_id", "")).strip_edges()
	if dungeon_node_id != "":
		_is_tag_mode = false
		_is_match_mode = false
		_duel_result_recorded = false
		_hud.call("set_duel_mode_setting", false)
		_hud.call("set_match_mode_setting", false)
		_return_to_world_on_exit = true
		if _hud.has_method("configure_world_duel_context"):
			_hud.call("configure_world_duel_context", true, true, "friendly", false)
		var opp_n: String = String(launch.get("opponent_name", BackendBridge.ui_text("duel.players.opponent")))
		if opp_n != "":
			_opp_name = opp_n
		BackendBridge.start_dungeon_duel(dungeon_node_id, _world_duel_ticket)
		return

	var mode_key: String = String(launch.get("mode_key", ""))
	if mode_key in ["single_1v1", "match_bo3", "tag_2v2"]:
		_is_tag_mode = (mode_key == "tag_2v2")
		_is_match_mode = (mode_key == "match_bo3")
		_hud.call("set_duel_mode_setting", _is_tag_mode)
		_hud.call("set_match_mode_setting", _is_match_mode)
		if _world_duel_ticket.is_empty():
			BackendBridge.set_duel_mode(mode_key)

	var p_deck: String = String(launch.get("player_deck_id", ""))
	var b_deck: String = String(launch.get("bot_deck_id", ""))
	var pt_deck: String = String(launch.get("partner_deck_id", ""))
	var b2_deck: String = String(launch.get("opp2_deck_id", ""))
	if not _world_duel_ticket.is_empty():
		# 伙伴和对手可持有本角色的故事卡组，不一定在大厅的下拉列表中。
		_world_tag_decks = {"partner": pt_deck, "opp2": b2_deck}
	if p_deck != "":
		_hud.call("select_player_deck_by_id", p_deck)
	if b_deck != "":
		_hud.call("select_bot_deck_by_id", b_deck)
	if pt_deck != "":
		_hud.call("select_partner_deck_by_id", pt_deck)
	if b2_deck != "":
		_hud.call("select_opp2_deck_by_id", b2_deck)

	var p_final: String = p_deck if p_deck != "" else String(_hud.call("get_selected_player_deck_id"))
	var b_final: String = b_deck if b_deck != "" else String(_hud.call("get_selected_bot_deck_id"))
	var custom_opp_name: String = String(launch.get("opponent_name", "")).strip_edges()
	if custom_opp_name != "":
		_opp_name = custom_opp_name
	var custom_partner_name: String = String(launch.get("partner_name", "")).strip_edges()
	if custom_partner_name != "":
		_partner_name = custom_partner_name
	var custom_opp2_name: String = String(launch.get("opp2_name", "")).strip_edges()
	if custom_opp2_name != "":
		_opp2_name = custom_opp2_name
	var spectate: bool = bool(launch.get("spectate", false))
	var start_vn: bool = bool(launch.get("start_vn", false))
	_pending_test_era_event = String(launch.get("test_era_event", "")).strip_edges()
	_return_to_studio_on_exit = bool(launch.get("return_to_studio", false))
	_return_to_world_on_exit = bool(launch.get("return_to_world", false))
	if _hud.has_method("configure_world_duel_context"):
		_hud.call(
			"configure_world_duel_context",
			_return_to_world_on_exit,
			false,
			String(launch.get("wager_kind", "friendly")),
			bool(launch.get("has_stakes_incident_or_customer", false))
		)
	if _vn != null and _vn.has_method("invalidate_portrait_cache"):
		_vn.call("invalidate_portrait_cache")
	_start_duel(p_final, b_final, spectate, start_vn)
	if _pending_test_era_event != "":
		call_deferred("_schedule_studio_duel_test_event", _pending_test_era_event)


func _schedule_studio_duel_test_event(event_name: String) -> void:
	var tree := get_tree()
	if tree == null:
		return
	await tree.create_timer(1.15).timeout
	if not is_inside_tree():
		return
	_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.workbench", {"event": event_name}), 2.4)
	if event_name != "duel_start":
		BackendBridge.trigger_era_talk(event_name)


func _schedule_android_startup_storage_permission() -> void:
	if not bool(BackendBridge.is_android_platform()):
		return
	var tree := get_tree()
	if tree == null:
		return
	if tree.has_signal("on_request_permissions_result") and not tree.is_connected("on_request_permissions_result", Callable(self, "_on_android_permissions_result")):
		tree.connect("on_request_permissions_result", Callable(self, "_on_android_permissions_result"))
	# 等待首帧渲染就绪后立即检测权限（0.25s 既避免黑屏，又第一时间弹出权限申请弹窗 + 触发系统授权页，参考 gEmuera）
	await tree.create_timer(0.25).timeout
	if not is_inside_tree():
		return
	var has_perm: bool = bool(BackendBridge.has_android_all_files_access())
	_hud.call("set_android_storage_status", true, has_perm)
	if bool(BackendBridge.should_request_android_storage_permission_on_startup()):
		_awaiting_android_storage_permission = true
		# 无论 ROM 是否拦截冷启动自动跳系统设置页，都先展示清晰的端内权限申请弹窗，保证用户一眼看到并可一键点击跳转
		_hud.call("open_android_permission_modal", "")
		BackendBridge.request_android_storage_permission_on_startup()


func _on_android_permissions_result(_permission: String, granted: bool) -> void:
	if not bool(BackendBridge.is_android_platform()):
		return
	var has_perm: bool = granted or bool(BackendBridge.has_android_all_files_access())
	_hud.call("set_android_storage_status", true, has_perm)
	if has_perm:
		_awaiting_android_storage_permission = false
		_hud.call("close_android_permission_modal")
		if not bool(BackendBridge.has_external_data_mounted()) and not bool(BackendBridge.is_external_data_loading()):
			BackendBridge.call_deferred("reload_external_data")


func _apply_mobile_content_scale() -> void:
	var is_mobile: bool = OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"
	if not is_mobile:
		if _hud != null:
			_hud.call("set_fps_cap_ui", Engine.max_fps)
		return
	# 移动端默认锁 60 FPS（阻止 120Hz/144Hz 屏幕满载空转导致手机发烫与掉电；用户也可在设置中一键切 30 FPS 低温省电）
	Engine.max_fps = 60
	if _hud != null:
		_hud.call("set_fps_cap_ui", 60)
	var win := get_window()
	if win == null:
		return
	# 按物理短边英寸自适应提升逻辑缩放倍率：手机 1.50x（等效 ~1333×600，按钮与字体均放大 1.5 倍且保持原生矢量锐利），平板 1.25x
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


func _exit_tree() -> void:
	if not _restoring_deck_editor:
		BackendBridge.clear_deck_editor_draft()
	BackendBridge.clear_staged_solitaire_deck()
	if BackendBridge.DuelPresentationEmitted.is_connected(_on_duel_presentation_emitted):
		BackendBridge.DuelPresentationEmitted.disconnect(_on_duel_presentation_emitted)
	if BackendBridge.DuelPromptRequested.is_connected(_on_duel_prompt_requested):
		BackendBridge.DuelPromptRequested.disconnect(_on_duel_prompt_requested)
	if BackendBridge.EraViewUpdated.is_connected(_on_era_view_updated):
		BackendBridge.EraViewUpdated.disconnect(_on_era_view_updated)
	if BackendBridge.SystemEventEmitted.is_connected(_on_system_event_emitted):
		BackendBridge.SystemEventEmitted.disconnect(_on_system_event_emitted)


func _notification(what: int) -> void:
	# Android 物理返回键 / 全面屏侧滑返回手势统一映射（逐级关闭弹窗、取消选卡或呼出设置）
	if what == NOTIFICATION_WM_GO_BACK_REQUEST:
		_handle_mobile_back_request()
	elif what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		if _chain_hold.reset():
			_apply_chain_mode()
		_cancel_attack_drag()
		if is_instance_valid(_hand_fan):
			_hand_fan.cancel_active_drag()
			_hover_actions.reset(_hud, _hand_fan)
	elif what == NOTIFICATION_APPLICATION_RESUMED or what == NOTIFICATION_APPLICATION_FOCUS_IN:
		# Android 从系统「所有文件访问权限」设置页返回时（兼容仅发 RESUMED 或 FOCUS_IN 的国产 ROM）实时复检权限：
		# - 已授权：自动关闭权限弹窗并后台异步加载 /storage/emulated/0/YGOMobile；
		# - 仍未授权：保留弹窗并给出明确提示，方便用户一键重试或手动进入系统设置。
		if bool(BackendBridge.is_android_platform()):
			var has_perm: bool = bool(BackendBridge.has_android_all_files_access())
			var modal_was_open: bool = _hud != null and bool(_hud.call("is_android_permission_modal_open"))
			if _hud != null:
				_hud.call("set_android_storage_status", true, has_perm)
			if has_perm and (_awaiting_android_storage_permission or modal_was_open):
				_awaiting_android_storage_permission = false
				if _hud != null:
					_hud.call("close_android_permission_modal")
					_hud.call("flash_step_banner", BackendBridge.ui_text("duel.launch.granted"), 2.4)
				if not bool(BackendBridge.has_external_data_mounted()) and not bool(BackendBridge.is_external_data_loading()):
					BackendBridge.call_deferred("reload_external_data")
			elif not has_perm and _awaiting_android_storage_permission and _hud != null:
				_hud.call("open_android_permission_modal", BackendBridge.ui_text("duel.launch.permission_prompt"))


func _is_deck_editor_open() -> bool:
	return _deck_editor != null and _deck_editor.visible


func _return_to_main_menu() -> void:
	if _solitaire_active and (BackendBridge.has_unsaved_editor_draft() or (_deck_editor != null and _deck_editor.call("has_unsaved_changes"))):
		_return_from_solitaire_to_deck_editor()
		return
	BackendBridge.stop_duel(_session_id)
	_clear_prompt_ui()
	_event_queue.clear()
	if _return_to_world_on_exit:
		SceneRouter.goto_world()
	elif _return_to_studio_on_exit:
		SceneRouter.goto_studio_in_main()
	else:
		SceneRouter.goto_main_menu(true)


func _open_deck_editor() -> void:
	if _deck_editor == null:
		return
	_hud.call("close_context_menu")
	_hud.call("close_phase_modal")
	_hud.call("set_settings_open", false)
	_hud.visible = false
	_hand_fan.set_input_blocked(true)
	if _deck_editor.has_method("set_ui_font_scale"):
		_deck_editor.call("set_ui_font_scale", _ui_font_scale)
	var pref_id: String = String(_hud.call("get_selected_player_deck_id"))
	_deck_editor.call("open_editor", pref_id)
	if _audio != null:
		_audio.play_bgm("deck")


func _on_deck_editor_closed() -> void:
	_hud.visible = true
	_hand_fan.set_input_blocked(false)
	_load_catalog_and_decks()
	if _audio != null:
		_audio.play_bgm("duel")


func _on_deck_editor_start_duel(deck_id: String) -> void:
	_solitaire_active = false
	_solitaire_return_to_main = false
	_hud.call("set_solitaire_hand_test", false)
	_hud.visible = true
	_hand_fan.set_input_blocked(false)
	_load_catalog_and_decks()
	if deck_id != "":
		_hud.call("select_player_deck_by_id", deck_id)
	var bot_id: String = String(_hud.call("get_selected_bot_deck_id"))
	call_deferred("_start_duel", deck_id if deck_id != "" else String(_hud.call("get_selected_player_deck_id")), bot_id, false)


func _on_deck_editor_start_solitaire(no_shuffle: bool, start_hand: int, go_first: bool) -> void:
	_solitaire_active = true
	_solitaire_return_to_main = false
	_solitaire_deck_id = ""
	_solitaire_no_shuffle = no_shuffle
	_solitaire_start_hand = start_hand
	_solitaire_go_first = go_first
	_hud.visible = true
	_hand_fan.set_input_blocked(false)
	_hud.call("set_solitaire_hand_test", true)
	call_deferred("_launch_solitaire_duel", _solitaire_no_shuffle, _solitaire_start_hand, _solitaire_go_first, "")


func _return_from_solitaire_to_deck_editor() -> void:
	if not _solitaire_active: return
	_solitaire_active = false
	_hud.call("set_solitaire_hand_test", false)
	BackendBridge.stop_duel(_session_id)
	_clear_prompt_ui()
	_event_queue.clear()
	BackendBridge.clear_staged_solitaire_deck()
	if _solitaire_return_to_main:
		_restoring_deck_editor = true
		SceneRouter.goto_deck_editor(_return_to_world_on_exit)
		return
	_hud.call("hide_duel_result")
	_hud.call("clear_chain_solve")
	_hud.call("close_context_menu")
	_hud.call("close_phase_modal")
	_hud.visible = false
	_hand_fan.set_input_blocked(true)
	if _deck_editor != null:
		if _deck_editor.has_method("resume_from_solitaire"):
			_deck_editor.call("resume_from_solitaire")
		else:
			_deck_editor.visible = true
	if _audio != null:
		_audio.play_bgm("deck")


func _reset_stage_for_launch() -> void:
	if _effect_overlay != null:
		_effect_overlay.clear_effect_activation()
	if _summon_overlay != null:
		_summon_overlay.clear_summon_showcase()
	_event_queue.clear()
	_session_id = ""
	_spectating = false
	_hud.call("set_spectator_view", false)
	_hud.call("set_active_ocg_engine", "")
	_pending_ack_seq_id = 0
	_is_paused = false
	_hand_fan.rebuild_hand([])
	_board_2d.clear_transient_effects()
	_board_2d.apply_board_snapshot({})
	_board_3d.apply_board_snapshot({})
	_pending_drop_zone_key = ""
	_pending_attack_target_zone = ""
	if _chain_hold.reset():
		_apply_chain_mode()
	_step_wait_remaining = 0.0
	_cinematic_lock_remaining = 0.0
	if _hand_duck_tween != null and _hand_duck_tween.is_valid():
		_hand_duck_tween.kill()
	_hand_fan.position.y = 0.0
	_prev_self_hand_codes.clear()
	_prev_opp_hand_count = 0
	_recent_hand_flight_self = 0
	_recent_hand_flight_oppo = 0
	_last_move_dedup_key = ""
	_last_move_dedup_ms = 0
	_hud.call("clear_inspect_history")
	_hud.call("clear_log_entries")
	# 丢弃上一局的视图，等待本局会话和棋盘快照。初始 LP、手牌与轮次均由后端确定。
	_latest_snapshot = {}
	_last_hud_sync_sig = ""
	_session_start_lp = 0
	_self_lp = 0
	_opp_lp = 0
	_current_turn = 0
	_current_phase = ""
	_is_self_turn = false
	_active_field_art_path = ""
	_board_3d.apply_field_spell_texture(null)
	if _audio != null:
		_audio.play_bgm("duel")


func _launch_solitaire_duel(no_shuffle: bool, start_hand: int, go_first: bool, deck_id: String = "") -> void:
	_clear_prompt_ui()
	_hud.call("hide_duel_result")
	_hud.call("clear_chain_solve")
	_hud.call("clear_rps_result")
	_hud.call("set_flank_orbs_hidden", false)
	_hud.call("set_turn_timer_ui", 0)
	_is_tag_mode = false
	_reset_stage_for_launch()
	_practice_target = BackendBridge.ui_text("duel.players.practice_target")

	var sol_opts: Dictionary = {
		"player_name": _self_name,
		"player_gender": _player_gender,
		"no_shuffle_deck": no_shuffle,
		"chain_mode": _chain_mode,
		"solitaire_go_first": go_first,
		"ocg_engine": _hud.call("get_ocg_engine_setting"),
	}
	if start_hand > 0:
		sol_opts["start_hand"] = start_hand
	if deck_id != "":
		sol_opts["player_deck_id"] = deck_id
	BackendBridge.start_solitaire_hand_test(sol_opts)


func _on_deck_editor_sfx(sfx_key: String) -> void:
	if _audio != null:
		_audio.play_sfx(sfx_key)


func _open_change_side_editor(timeout_seconds: int) -> void:
	if _deck_editor == null:
		return
	_clear_prompt_ui()
	_hud.call("hide_duel_result")
	_hud.call("close_context_menu")
	_hud.call("close_phase_modal")
	_hud.call("set_settings_open", false)
	_hud.visible = false
	_hand_fan.set_input_blocked(true)
	if _deck_editor.has_method("set_ui_font_scale"):
		_deck_editor.call("set_ui_font_scale", _ui_font_scale)
	_deck_editor.call("open_change_side", timeout_seconds)
	if _audio != null:
		_audio.play_bgm("deck")


func _on_change_side_confirmed() -> void:
	_hud.visible = true
	_hand_fan.set_input_blocked(false)
	if _audio != null:
		_audio.play_bgm("duel")
	_hud.call("flash_step_banner", BackendBridge.ui_text("duel.launch.side_done"), 1.8)


func _handle_cancel_or_back(open_settings_if_idle: bool = false) -> bool:
	if _spirit_panel.visible:
		_spirit_panel.close_panel()
		return true
	## 统一的取消/返回层级（ESC、鼠标右键、手柄 B、安卓物理返回键共用一套优先级栈）：
	## 卡组编辑器 -> 原生输入框失焦 -> 二次确认框 -> 许可详情/设置选择器/设置 -> 卡图灯箱 -> Android权限 -> 结算 -> 翻牌确认 -> 右键菜单/阶段切换 -> 弹窗取消/退出偷看 -> 棋盘选卡取消 -> 区域查看器 -> 战报 -> 详情抽屉
	if _is_deck_editor_open():
		if _deck_editor.has_method("handle_back_action"):
			_deck_editor.call("handle_back_action")
		return true
	if _hud == null:
		return false
	if _pointer.active() or not _attack_drag_zone.is_empty():
		_cancel_attack_drag()
		return true
	if bool(_hud.call("is_android_permission_modal_open")):
		_awaiting_android_storage_permission = false
	if _hud.has_method("handle_back_action") and bool(_hud.call("handle_back_action")):
		return true
	if not _selection.selected.is_empty():
		_on_hud_action("board_undo")
		return true
	if _selection.mode != "" and _selection.cancel_idx != -999:
		_submit_single_action(int(_current_prompt.get("prompt_id", 0)), _selection.cancel_idx)
		return true
	if open_settings_if_idle:
		_hud.call("set_settings_open", true)
		return true
	return false


func _handle_mobile_back_request() -> void:
	_handle_cancel_or_back(true)


func _wire_signals() -> void:
	_hud.connect("HudActionRequested", Callable(self, "_on_hud_action"))
	_hud.connect("PromptActionSubmitted", Callable(self, "_submit_single_action"))
	_hud.connect("PromptMultiSubmitted", Callable(self, "_submit_multi_action"))
	_hud.connect("StartDuelRequested", Callable(self, "_start_duel"))
	_hud.connect("InspectCardRequested", Callable(self, "_show_card_in_inspector"))
	_hud.connect("PromptHoverZoneChanged", Callable(self, "_on_prompt_hover_zone_changed"))
	_hud.connect("AnnounceSearchChanged", Callable(self, "_on_announce_search_changed"))

	_vn.connect("FavorChanged", Callable(self, "_on_vn_favor_changed"))
	if _deck_editor != null:
		_deck_editor.connect("CloseRequested", Callable(self, "_on_deck_editor_closed"))
		_deck_editor.connect("StartDuelWithDeckRequested", Callable(self, "_on_deck_editor_start_duel"))
		_deck_editor.connect("StartSolitaireHandTestRequested", Callable(self, "_on_deck_editor_start_solitaire"))
		_deck_editor.connect("ChangeSideConfirmed", Callable(self, "_on_change_side_confirmed"))
		_deck_editor.connect("PlaySfxRequested", Callable(self, "_on_deck_editor_sfx"))

	_hand_fan.hand_card_clicked.connect(_on_hand_card_clicked)
	_hand_fan.hand_card_hovered.connect(_show_card_in_inspector)
	_hand_fan.hand_scrolled.connect(_on_hand_scrolled)
	_hand_fan.hand_drag_started.connect(_on_hand_drag_started)
	_hand_fan.hand_drag_moved.connect(_on_hand_drag_moved)
	_hand_fan.hand_drag_dropped.connect(_on_hand_drag_dropped)
	_hand_fan.hand_drag_cancelled.connect(_on_hand_drag_cancelled)

	_board_3d.zone_hovered.connect(_show_card_in_inspector)
	_board_2d.zone_hovered.connect(_show_card_in_inspector)

	BackendBridge.DuelPresentationEmitted.connect(_on_duel_presentation_emitted)
	BackendBridge.DuelPromptRequested.connect(_on_duel_prompt_requested)
	BackendBridge.EraViewUpdated.connect(_on_era_view_updated)
	BackendBridge.SystemEventEmitted.connect(_on_system_event_emitted)


func _sync_hud_view() -> void:
	var opponent: String = _practice_target if _solitaire_active else _opp_name
	var hud_sig: String = "%s|%d|%s|%d|%d|%d|%s|%s|%s|%s|%s" % [
		_self_name, _self_lp, opponent, _opp_lp, _partner_favor,
		_current_turn, _current_phase, str(_is_self_turn),
		_chain_mode, str(_is_paused), str(_speed_mult > 1.5),
	]
	if hud_sig != _last_hud_sync_sig:
		_last_hud_sync_sig = hud_sig
		_hud.call(
			"sync_hud_state",
			_self_name, _self_lp, opponent, _opp_lp, _partner_favor,
			_current_turn, _current_phase, _is_self_turn,
			_chain_mode, _is_paused, _speed_mult > 1.5
		)


func _process(delta: float) -> void:
	var deck_ed_open: bool = _is_deck_editor_open()
	var vn_active: bool = bool(_vn.call("is_vn_active"))
	var modal_active: bool = deck_ed_open or _spirit_panel.visible or bool(_hud.call("is_any_modal_open")) or bool(_hud.call("is_reveal_hold_active"))
	_hand_fan.set_input_blocked(vn_active or modal_active)
	if _is_2d_view:
		_sync_flat_layout()
		_hover_actions.tick(_hud, _hand_fan, modal_active or vn_active)
	if deck_ed_open:
		return

	if not _latest_snapshot.is_empty():
		_sync_hud_view()

	var reveal_hold: bool = bool(_hud.call("is_reveal_hold_active"))
	if not _is_paused and not vn_active and not reveal_hold:
		if _cinematic_lock_remaining > 0.0:
			_cinematic_lock_remaining = maxf(0.0, _cinematic_lock_remaining - delta)
		else:
			var q_boost: float = 2.6 if _event_queue.size() >= 12 else (1.75 if _event_queue.size() >= 6 else 1.0)
			if _step_wait_remaining > 0.0:
				_step_wait_remaining -= delta * _speed_mult * q_boost
			if _step_wait_remaining <= 0.0 and _pending_ack_seq_id > 0:
				BackendBridge.ack_duel_presentation(_pending_ack_seq_id)
				_pending_ack_seq_id = 0
			while _step_wait_remaining <= 0.0 and _cinematic_lock_remaining <= 0.0 and not _event_queue.is_empty():
				var item: Dictionary = _event_queue.pop_front()
				_step_wait_remaining = _execute_queued_item(item)
				if _step_wait_remaining <= 0.0 and _cinematic_lock_remaining <= 0.0 and _pending_ack_seq_id > 0:
					BackendBridge.ack_duel_presentation(_pending_ack_seq_id)
					_pending_ack_seq_id = 0


func _apply_chain_mode() -> void:
	BackendBridge.set_chain_mode(_chain_hold.mode(_chain_mode))
	if is_instance_valid(_hud):
		_hud.call("set_chain_hold_override", _chain_hold.hint())


func _cancel_attack_drag() -> void:
	_board_touch = -1
	if _pointer.active() or not _attack_drag_zone.is_empty():
		_pointer.reset()
		_clear_board_hover()
		_targets.show_targets(_active_board(), _selection.picked_zones if not _selection.selected.is_empty() else [])
	if _attack_drag_zone.is_empty():
		return
	_attack_drag_zone = ""
	_hand_fan.set_attack_arrow(false, Vector2.ZERO, Vector2.ZERO)
	_board_3d.call("set_attack_drag", false, "", Vector2.ZERO)
	_board_2d.call("set_attack_drag", false, "", Vector2.ZERO)


func _input(event: InputEvent) -> void:
	if _is_2d_view and is_node_ready() and not _spirit_panel.visible:
		if event is InputEventMouseMotion and event.device != -1 and event.button_mask == 0:
			if not _current_prompt.is_empty() and _selection.mode.is_empty() and not _is_deck_editor_open() and not _vn.call("is_vn_active"):
				_hover_actions.motion(event.position, _hud, _hand_fan, _board_2d,
					_idle_actions_by_hand, _idle_actions_by_zone, int(_current_prompt.get("prompt_id", 0)))
		elif event is InputEventScreenTouch and event.pressed:
			_hover_actions.reset(_hud, _hand_fan, false)
	# 即便焦点在按下后移入弹窗或输入框，也要接收到松手事件。
	if event is InputEventKey and not event.pressed and _chain_hold.set_pressed(event.keycode, false):
		_apply_chain_mode()
	elif event is InputEventMouseButton and event.device != -1 and not event.pressed:
		if event.button_index == MOUSE_BUTTON_RIGHT and _chain_hold.set_pressed(MOUSE_BUTTON_RIGHT, false):
			_apply_chain_mode()
		elif event.button_index == MOUSE_BUTTON_LEFT and _pointer.source == BoardPointer.MOUSE:
			_release_selection(event.position, event.canceled)
		elif event.button_index == MOUSE_BUTTON_LEFT and _attack_drag_zone != "" and _board_touch == -1:
			_release_attack_drag(event.position, event.canceled)
	elif event is InputEventScreenTouch and not event.pressed and event.index == _board_touch:
		_board_touch = -1
		if _pointer.source == event.index:
			_release_selection(event.position, event.canceled)
		elif _attack_drag_zone != "":
			_release_attack_drag(event.position, event.canceled)
		elif _selection.mode.is_empty() and not event.canceled and event.position.distance_to(_touch_start) <= 24.0 and not _pointer_blocked(event.position):
			_press_board(_touch_start)


func _preview_selection(point: Vector2) -> void:
	var zone := "" if _pointer_blocked(point) else _pick_board_zone(point)
	_pointer.zone = zone
	_active_board().set_hovered_zone(zone)
	_targets.show_targets(_active_board(), _selection.picked_zones if not _selection.selected.is_empty() else [], zone)


func _release_selection(point: Vector2, canceled: bool) -> void:
	var zone := "" if canceled or _pointer_blocked(point) else _pick_board_zone(point)
	_cancel_attack_drag()
	if not zone.is_empty() and _selection.actions.has(zone):
		_on_board_zone_clicked(zone, _active_board().get_zone_card_data(zone))


func _pointer_blocked(point: Vector2) -> bool:
	return (
		_is_deck_editor_open() or bool(_vn.call("is_vn_active"))
		or bool(_hud.call("is_point_over_hud", point)) or bool(_hud.call("wants_capture_mouse"))
		or bool(_hud.call("is_any_modal_open")) or _hand_fan.is_dragging()
	)


func _release_attack_drag(point: Vector2, canceled: bool) -> void:
	if canceled or _pointer_blocked(point):
		_cancel_attack_drag()
	else:
		_finish_attack_drag(point)


func _unhandled_input(event: InputEvent) -> void:
	if _spirit_panel.visible or _is_deck_editor_open() or (event is InputEventMouse and event.device == -1):
		return
	if event is InputEventScreenTouch:
		if event.pressed and _board_touch == -1 and not _pointer_blocked(event.position) and not _hand_fan.is_pointer_over_hand(event.position):
			_board_touch = event.index
			_touch_start = event.position
			var zone := _pick_board_zone(event.position)
			if not _selection.mode.is_empty():
				_pointer.begin(event.index, zone)
				if _pointer.active():
					_preview_selection(event.position)
			else:
				_begin_attack_drag(zone, event.position)
		return
	if event is InputEventScreenDrag:
		if event.index == _pointer.source:
			_preview_selection(event.position)
		elif event.index == _board_touch and _attack_drag_zone != "":
			_update_attack_arrow(event.position)
		return
	var focus_owner := get_viewport().gui_get_focus_owner()
	if event is InputEventKey and (focus_owner is LineEdit or focus_owner is TextEdit):
		return
	if bool(_vn.call("is_vn_active")) or _hand_fan.is_dragging():
		return

	if event is InputEventKey and event.pressed and not event.echo:
		var kc := (event as InputEventKey).keycode
		if kc == KEY_P and not _phase_transitions.is_empty() and not _hud.call("want_capture_keyboard") and not _hud.call("is_any_modal_open"):
			_hud.call("toggle_phase_modal")
			get_viewport().set_input_as_handled()
			return
		if bool(_hud.call("is_reveal_hold_active")) and (kc == KEY_ENTER or kc == KEY_KP_ENTER or kc == KEY_SPACE or kc == KEY_ESCAPE):
			_hud.call("dismiss_reveal_toast")
			return
		if kc == KEY_ESCAPE:
			if _handle_cancel_or_back(false):
				get_viewport().set_input_as_handled()
			return
		# 当原生搜索框（如宣言卡名）处于输入焦点时，除 ESC / Enter 外全部放行给输入法
		if bool(_hud.call("want_capture_keyboard")):
			if kc == KEY_ENTER or kc == KEY_KP_ENTER:
				if bool(_hud.call("trigger_modal_confirm")):
					return
			return
		var modal_open: bool = bool(_hud.call("is_any_modal_open"))
		var focus_ring_active: bool = _hud.has_method("is_focus_ring_visible") and bool(_hud.call("is_focus_ring_visible"))
		if modal_open:
			if (kc == KEY_ENTER or kc == KEY_KP_ENTER) and not focus_ring_active:
				if bool(_hud.call("trigger_modal_confirm")):
					return
			elif kc >= KEY_1 and kc <= KEY_6:
				if bool(_hud.call("trigger_modal_quick_pick", int(kc - KEY_1))):
					return
		else:
			if focus_ring_active and (kc == KEY_ENTER or kc == KEY_KP_ENTER or kc == KEY_SPACE):
				return
			match kc:
				KEY_BACKSPACE:
					if not _selection.selected.is_empty():
						_on_hud_action("board_undo")
						get_viewport().set_input_as_handled()
					return
				KEY_A, KEY_S:
					if _chain_hold.set_pressed(kc, true):
						_apply_chain_mode()
					return
				KEY_ENTER, KEY_KP_ENTER:
					if _can_confirm_board_select():
						_on_hud_action("board_confirm")
						get_viewport().set_input_as_handled()
					return
				KEY_T:
					_on_hud_action("gal_talk")
					get_viewport().set_input_as_handled()
					return
				KEY_V:
					_set_view_mode_2d(not _is_2d_view)
					return
				KEY_H:
					var next_rel := not _board_3d.is_monster_relief_enabled()
					_board_3d.set_monster_relief_enabled(next_rel)
					_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.relief", {"state": DuelLabels.enabled(next_rel)}), 1.4)
					return
				KEY_TAB:
					_hud.call("set_inspector_visible", not bool(_hud.call("is_inspector_visible")))
					return
				KEY_O:
					_hud.call("toggle_inspector_overview")
					return
				KEY_L, KEY_I:
					_hud.call("close_pile_viewer")
					_hud.call("toggle_log_drawer")
					return
				KEY_G:
					_populate_pile("self:GY", true)
					return
				KEY_E:
					_populate_pile("self:EX", true)
					return
				KEY_B:
					_populate_pile("self:BAN", true)
					return
				KEY_D:
					_populate_pile("self:DECK", true)
					return
				KEY_C:
					_on_hud_action("cycle_chain")
					return
				KEY_F:
					_on_hud_action("toggle_speed")
					return
				KEY_F5:
					var reload_res: Dictionary = BackendBridge.reload_external_project()
					if bool(reload_res.get("success", false)):
						_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.manual_reload", {
							"scripts": int(reload_res.get("scripts_count", 0)),
							"data": int(reload_res.get("data_count", 0)),
							"translations": int(reload_res.get("localization_count", 0)),
							"zips": int(reload_res.get("localization_zip_count", 0)),
							"mods": int(reload_res.get("mods_count", 0)),
						}), 2.0)
					else:
						_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.reload_failed", {"error": String(reload_res.get("error", ""))}), 2.8)
					return
				KEY_SPACE:
					_on_hud_action("toggle_pause")
					return

	if event is InputEventMouseMotion and _pointer.source == BoardPointer.MOUSE:
		_preview_selection(event.position)
		return
	if event is InputEventMouseMotion and _attack_drag_zone != "":
		if _board_touch == -1:
			_update_attack_arrow(event.position)
		return

	# P1 YGOPro2 快捷右键全局逻辑（优先级高于 HUD 鼠标捕获）：
	# 1. 多选/排序/凑和/棋盘选卡已满足提交条件时，右键直接确认提交；
	# 2. 否则逐级取消/关闭弹窗/菜单；
	# 3. 空闲时按住右键临时抑制时点 (OFF 按住)
	if event is InputEventMouseButton and event.pressed and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_RIGHT:
		if _pointer.active() or not _attack_drag_zone.is_empty():
			_cancel_attack_drag()
			return
		if not bool(_hud.call("is_any_modal_open")) and not bool(_hud.call("is_reveal_hold_active")) and _can_confirm_board_select():
			_on_hud_action("board_confirm")
			return
		if bool(_hud.call("is_reveal_hold_active")):
			_hud.call("dismiss_reveal_toast")
			return
		if bool(_hud.call("can_confirm_current_modal")):
			if bool(_hud.call("trigger_modal_confirm")):
				return
		if _handle_cancel_or_back(false):
			return
		if bool(_hud.call("is_any_modal_open")) or _selection.mode != "":
			return
		if _chain_hold.set_pressed(MOUSE_BUTTON_RIGHT, true):
			_apply_chain_mode()
		return

	var ev_pos := Vector2(-9999.0, -9999.0)
	var has_ev_pos := false
	if event is InputEventMouseButton:
		ev_pos = (event as InputEventMouseButton).position
		has_ev_pos = true
	elif event is InputEventMouseMotion:
		ev_pos = (event as InputEventMouseMotion).position
		has_ev_pos = true

	if has_ev_pos and (_pointer_blocked(ev_pos) or _hand_fan.is_pointer_over_hand(ev_pos)):
		_clear_board_hover()
		return

	if event is InputEventMouseButton and event.pressed:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and _board_touch < 0:
			if not _selection.mode.is_empty():
				_pointer.begin(BoardPointer.MOUSE, _pick_board_zone(mb.position))
				if _pointer.active():
					_preview_selection(mb.position)
			else:
				_press_board(mb.position)

	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		var zk := _pick_board_zone(mm.position)
		_active_board().call("set_hovered_zone", zk)
		_update_pile_hover_tooltip(zk, mm.position)


func _clear_board_hover() -> void:
	_active_board().call("set_hovered_zone", "")
	_hud.call("set_hover_tooltip", false, "", Vector2.ZERO)


func _pick_board_zone(point: Vector2) -> String:
	var filter: Array[String] = []
	if _selection.mode != "":
		for key in _selection.actions:
			filter.append(String(key))
	return _active_board().call("pick_zone_at_screen_pos", point, filter)


func _begin_attack_drag(zone: String, point: Vector2) -> bool:
	if _selection.mode != "" or _current_prompt.get("prompt_type") != "select_battle_cmd":
		return false
	if not _has_attack_action(zone) or _hud.call("is_reveal_hold_active") or _summon_overlay.is_showcase_active():
		return false
	_hover_actions.reset(_hud, _hand_fan, false)
	_hud.call("close_context_menu")
	_attack_drag_zone = zone
	_attack_drag_start = point
	_update_attack_arrow(point)
	return true


func _update_attack_arrow(point: Vector2) -> void:
	var from_pt: Vector2 = _active_board().call("get_zone_screen_pos", _attack_drag_zone)
	var zone := "" if _pointer_blocked(point) else _pick_board_zone(point)
	var aim := zone if BoardPointer.opponent_at(zone, _latest_snapshot) else ""
	_active_board().set_hovered_zone(aim)
	_targets.show_targets(_active_board(), [], aim)
	_hand_fan.set_attack_arrow(true, from_pt, point if aim.is_empty() else _active_board().get_zone_screen_pos(aim))


func _press_board(point: Vector2) -> void:
	if _hud.call("is_reveal_hold_active"):
		_hud.call("dismiss_reveal_toast")
		return
	if _summon_overlay != null and _summon_overlay.is_showcase_active():
		_summon_overlay.skip_active_showcase()
		_cinematic_lock_remaining = minf(_cinematic_lock_remaining, 0.72)
		return
	if _hand_fan.is_pointer_over_hand(point):
		return
	var zone := _pick_board_zone(point)
	if zone == "":
		_hud.call("close_context_menu")
	elif not _begin_attack_drag(zone, point):
		_on_board_zone_clicked(zone, _active_board().call("get_zone_card_data", zone))


func _can_confirm_board_select() -> bool:
	return _selection.can_confirm(_current_prompt)


func _has_attack_action(zone_key: String) -> bool:
	if not _idle_actions_by_zone.has(zone_key):
		return false
	for item in _idle_actions_by_zone[zone_key]:
		if item is Dictionary and String(item.get("kind", "")) == "attack":
			return true
	return false


func _finish_attack_drag(release_pos: Vector2) -> void:
	var attacker := _attack_drag_zone
	var drag_dist := release_pos.distance_to(_attack_drag_start)
	_cancel_attack_drag()

	if attacker == "":
		return
	var target_zk: String = _active_board().call("pick_zone_at_screen_pos", release_pos)
	var precise := BoardPointer.opponent_at(target_zk, _latest_snapshot)
	var forward := BoardPointer.attacks_forward(release_pos, _attack_drag_start, get_viewport().get_visible_rect(), target_zk)
	if drag_dist >= 28.0 and (precise or forward):
		_pending_attack_target_zone = target_zk if precise else ""
		for item in _idle_actions_by_zone.get(attacker, []):
			if item is Dictionary and String(item.get("kind", "")) == "attack":
				_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(item.get("action_index", 0)))
				return
	elif drag_dist < 28.0:
		_pending_attack_target_zone = ""
		_on_board_zone_clicked(attacker, _active_board().call("get_zone_card_data", attacker))


func _update_pile_hover_tooltip(zk: String, screen_pos: Vector2) -> void:
	if zk == "" or not (zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX") or zk.ends_with(":DECK")):
		_hud.call("set_hover_tooltip", false, "", Vector2.ZERO)
		return
	var is_self := zk.begins_with("self:")
	var side_dict: Dictionary = _latest_snapshot.get("self" if is_self else "opponent", {})
	var prefix: String = BackendBridge.ui_text("duel.players.self") if is_self else BackendBridge.ui_text("duel.players.opponent")
	var tip := ""
	if zk.ends_with(":GY"):
		tip = BackendBridge.format_ui_text("duel.piles.hint_grave", {"side": prefix, "count": int(side_dict.get("grave_count", 0))})
	elif zk.ends_with(":BAN"):
		tip = BackendBridge.format_ui_text("duel.piles.hint_removed", {"side": prefix, "count": int(side_dict.get("banished_count", 0))})
	elif zk.ends_with(":EX"):
		tip = BackendBridge.format_ui_text("duel.piles.hint_extra", {"side": prefix, "count": int(side_dict.get("extra_count", 0))})
	elif zk == "self:DECK":
		tip = BackendBridge.format_ui_text("duel.piles.hint_deck", {"count": int(side_dict.get("deck_count", 0))})
	else:
		tip = BackendBridge.format_ui_text("duel.piles.hint_enemy_deck", {"count": int(side_dict.get("deck_count", 0))})
	_hud.call("set_hover_tooltip", true, tip, screen_pos)


func _active_board() -> Node:
	return _board_2d if _is_2d_view else _board_3d


func _sync_flat_layout() -> void:
	var play_rect: Rect2 = _hud.call("get_flat_play_rect")
	if not play_rect.has_area() or play_rect == _flat_play_rect:
		return
	_hover_actions.reset(_hud, _hand_fan)
	_hud.call("close_context_menu")
	_flat_play_rect = play_rect
	_board_2d.set_play_rect(play_rect)
	_hand_fan.set_flat_layout(true, play_rect)


func _set_view_mode_2d(enable_2d: bool) -> void:
	_hover_actions.reset(_hud, _hand_fan)
	_hand_fan.cancel_active_drag()
	_flat_play_rect = Rect2()
	_cancel_attack_drag()
	_clear_board_hover()
	_is_2d_view = enable_2d
	_targets.show_targets(_active_board(), _selection.picked_zones if not _selection.selected.is_empty() else [])
	_board_2d.visible = enable_2d
	_board_3d.visible = not enable_2d
	_hud.call("set_view_mode_2d", enable_2d)
	if enable_2d:
		_sync_flat_layout()
		_board_2d.call("clear_transient_effects")
		if not _latest_snapshot.is_empty():
			_board_2d.apply_board_snapshot(_latest_snapshot)
			var hand: Array = _latest_snapshot.get("self", {}).get("hand", [])
			if not hand.is_empty() and _selection.mode.is_empty():
				_show_card_in_inspector(hand[0])
	else:
		_hand_fan.set_flat_layout(false, Rect2())
	_sync_all_board_highlights(_selection.highlights() if _selection.mode != "" else _idle_zone_highlights)


func _sync_all_board_highlights(hl: Dictionary) -> void:
	_board_3d.set_zone_highlights(hl)
	_board_2d.set_zone_highlights(hl)


# ---------------- 1. 目录与对局控制 ----------------

func _load_catalog_and_decks() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var total_cards: int = int(cat.get("total_card_count", 0))
	var mounted_root: String = String(cat.get("mounted_root", ""))
	var has_ext: bool = bool(cat.get("has_external_data", false))
	var client_kind: String = String(cat.get("external_client_kind", BackendBridge.ui_text("duel.launch.builtin")))
	var db_cnt: int = int(cat.get("external_db_count", 0))
	var arc_cnt: int = int(cat.get("external_archive_count", 0))
	var sdir_cnt: int = int(cat.get("external_script_dir_count", 0))
	var art_dirs: int = int(cat.get("external_art_dir_count", 0))
	var field_dirs: int = int(cat.get("external_field_art_dir_count", 0))
	var arc_arts: int = int(cat.get("external_archive_art_count", 0))
	var sfx_cnt: int = int(cat.get("external_audio_sfx_count", 0))
	var bgm_cnt: int = int(cat.get("external_audio_bgm_count", 0))
	var card_back_path: String = String(cat.get("card_back_path", ""))
	var opp_card_back_path: String = String(cat.get("opp_card_back_path", ""))
	var skin_mat_path: String = String(cat.get("skin_mat_path", ""))

	CardTextureCache.set_custom_sleeve_path(card_back_path)
	CardTextureCache.set_opponent_sleeve_path(opp_card_back_path)
	_board_3d.refresh_sleeve_textures()
	var mat_tex: Texture2D = CardTextureCache.load_external_texture(skin_mat_path) if skin_mat_path != "" else null
	_board_3d.apply_skin_mat_texture(mat_tex)
	_board_2d.apply_skin_mat_texture(mat_tex)
	if _audio != null:
		var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
		var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
		_audio.configure_catalog(sfx_dict, bgm_dict)

	var mount_txt: String = (
		BackendBridge.format_ui_text("duel.launch.mounted_root", {"path": mounted_root, "count": total_cards})
		if has_ext else BackendBridge.format_ui_text("duel.launch.internal_deck", {"count": total_cards})
	)
	var script_part := DuelLabels.catalog_scripts(sdir_cnt, arc_cnt)
	var art_part := DuelLabels.catalog_art(art_dirs, field_dirs, arc_arts)
	var audio_part: String = (BackendBridge.format_ui_text("duel.launch.audio", {"effects": sfx_cnt, "music": bgm_cnt})) if (sfx_cnt > 0 or bgm_cnt > 0) else ""
	var stats_txt: String = (BackendBridge.format_ui_text("duel.launch.stats", {
		"databases": db_cnt,
		"scripts": script_part,
		"art": art_part,
		"audio": audio_part,
	})) if has_ext else ""

	var p_decks: Array = cat.get("player_decks", [])
	var b_decks: Array = cat.get("bot_decks", [])
	_self_name = String(cat.get("player_name", BackendBridge.ui_text("duel.players.player")))
	_player_gender = String(cat.get("player_gender", _player_gender))
	_partner_favor = int(cat.get("aria_favor", _partner_favor))
	_turn_timer_seconds = int(cat.get("turn_timer_seconds", 0))
	_is_tag_mode = bool(cat.get("is_tag", false))
	var dev_mode: bool = bool(cat.get("developer_mode", false))
	_hud.call("set_developer_mode_ui", dev_mode)
	_summon_cutin_mode = String(cat.get("summon_cutin_mode", "ace"))
	_smart_auto_select = bool(cat.get("smart_auto_select", true))
	_auto_place_zone = bool(cat.get("auto_place_zone", false))
	_ui_font_scale = float(cat.get("ui_font_scale", 0.0))
	_confirm_hold_pause = bool(cat.get("confirm_hold_pause", true))
	_has_external_era_script = bool(cat.get("has_external_era_script", false))
	_hud.call("set_player_gender_ui", _player_gender, String(cat.get("player_gender_label", BackendBridge.ui_text("duel.players.male"))))
	_hud.call("set_turn_timer_ui", _turn_timer_seconds)
	_is_match_mode = bool(cat.get("is_match", false))
	_hud.call("set_duel_mode_setting", _is_tag_mode)
	_hud.call("set_match_mode_setting", _is_match_mode)
	_hud.call("set_ocg_engine_setting", String(cat.get("ocg_engine", "native")))
	_hud.call("set_external_sources_ui", cat.get("external_sources", []), String(cat.get("byod_guide_path", "")))
	_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
	_hud.call("set_p2_ux_settings", _ui_font_scale, _confirm_hold_pause)
	if _vn != null and _vn.has_method("set_ui_font_scale"):
		_vn.call("set_ui_font_scale", _ui_font_scale)
	if _deck_editor != null and _deck_editor.has_method("set_ui_font_scale"):
		_deck_editor.call("set_ui_font_scale", _ui_font_scale)
	var avatars_dict: Dictionary = cat.get("avatars", {}) if cat.get("avatars", {}) is Dictionary else {}
	_hud.call("set_avatar_paths", avatars_dict)
	var load_warn: String = String(cat.get("external_load_warning", ""))
	_hud.call("set_launcher_meta", _has_external_era_script, String(cat.get("launcher_notice", "")))
	_hud.call("set_android_storage_status", bool(cat.get("is_android", false)), bool(cat.get("android_has_storage_permission", true)))
	_hud.call("set_external_mount_meta", has_ext, client_kind, stats_txt, load_warn)
	_hud.call("set_locale_ui", String(cat.get("locale", "zh-CN")), cat.get("available_locales", []))
	_hud.call("set_catalog_decks", mount_txt, p_decks, b_decks)
	var saved_pdeck: String = String(cat.get("selected_player_deck_id", ""))
	if saved_pdeck != "":
		_hud.call("select_player_deck_by_id", saved_pdeck)


func _start_duel(player_deck_id: String, bot_deck_id: String, spectate: bool, enable_interactive_vn: bool = false) -> void:
	_solitaire_active = false
	_solitaire_return_to_main = false
	_duel_result_recorded = false
	_hud.visible = true
	_hud.call("set_solitaire_hand_test", false)
	_clear_prompt_ui()
	_hud.call("hide_duel_result")
	_hud.call("clear_chain_solve")
	_hud.call("clear_rps_result")
	_hud.call("set_flank_orbs_hidden", false)
	_hud.call("set_turn_timer_ui", _turn_timer_seconds)
	var use_tag: bool = bool(_hud.call("get_duel_mode_is_tag"))
	var use_match: bool = (not use_tag) and bool(_hud.call("get_duel_mode_is_match"))
	_is_tag_mode = use_tag
	_is_match_mode = use_match
	_hud.call("set_active_match_duel", use_match)
	_reset_stage_for_launch()

	var partner_deck_id: String = String(_hud.call("get_selected_partner_deck_id"))
	var opp2_deck_id: String = String(_hud.call("get_selected_opp2_deck_id"))
	BackendBridge.start_duel({
		"player_name": _self_name,
		"player_gender": _player_gender,
		"player_deck_id": player_deck_id,
		"bot_deck_id": bot_deck_id,
		"opponent_name": _opp_name,
		"is_tag": use_tag,
		"is_match": use_match,
		"partner_deck_id": _world_tag_decks.get("partner", partner_deck_id),
		"partner_name": _partner_name,
		"opponent2_deck_id": _world_tag_decks.get("opp2", opp2_deck_id),
		"opponent2_name": _opp2_name,
		"ocg_engine": _hud.call("get_ocg_engine_setting"),
		"chain_mode": _chain_mode,
		"turn_timer_seconds": _turn_timer_seconds,
		"spectate": spectate,
		"ai_vs_ai_spectate": spectate,
		"enable_interactive_vn": enable_interactive_vn,
		"world_duel_ticket": _world_duel_ticket,
	})


func _duck_hand_for_cinematic(duration: float) -> void:
	## Smoothly lowers the bottom hand cards out of the lower-third nameplate frame during a 3D summon close-up, then springs back!
	if _hand_fan == null:
		return
	if _hand_duck_tween != null and _hand_duck_tween.is_valid():
		_hand_duck_tween.kill()
	var hold_s := maxf(0.35, duration - 0.36)
	var tw := create_tween()
	_hand_duck_tween = tw
	tw.tween_property(_hand_fan, "position:y", 132.0, 0.16).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_interval(hold_s)
	tw.tween_property(_hand_fan, "position:y", 0.0, 0.24).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)


func _on_hud_action(action: String) -> void:
	if _spirit_panel.visible: return
	if _spectating and action in ["gal_talk", "cycle_chain", "chain:auto", "chain:on", "chain:off", "auto_step", "surrender"]:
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
		var gk := action.substr(18)
		_player_gender = gk
		BackendBridge.set_player_gender(gk)
		return
	if action.begins_with("set_turn_timer:"):
		var tsec := clampi(int(action.substr(15)), 0, 3600)
		_turn_timer_seconds = tsec
		_hud.call("set_turn_timer_ui", tsec)
		BackendBridge.set_turn_timer_seconds(tsec)
		var duration: String = (
			BackendBridge.ui_text("duel.settings.unlimited_time")
			if tsec <= 0 else BackendBridge.format_ui_text("duel.settings.seconds", {"seconds": tsec})
		)
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.timer", {"duration": duration}), 1.8)
		return
	if action.begins_with("set_max_fps:"):
		var fps := clampi(int(action.substr(12)), 0, 120)
		Engine.max_fps = fps
		_hud.call("set_fps_cap_ui", fps)
		var fps_label: String = BackendBridge.ui_text("duel.settings.uncapped") if fps <= 0 else (BackendBridge.format_ui_text("duel.settings.fps", {
			"fps": fps,
			"mode": BackendBridge.ui_text("duel.settings.eco") if fps <= 30 else BackendBridge.ui_text("duel.settings.smooth"),
		}))
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.frame_cap", {"label": fps_label}), 1.8)
		return
	if action.begins_with("set_summon_cutin_mode:"):
		var cmode := action.substr(22).strip_edges().to_lower()
		if cmode not in ["ace", "all", "off"]:
			cmode = "ace"
		_summon_cutin_mode = cmode
		BackendBridge.set_summon_cutin_mode(cmode)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		var cm_lbl: String = BackendBridge.ui_text("duel.settings.cut_in_ace") if cmode == "ace" else (BackendBridge.ui_text("duel.settings.cut_in_all") if cmode == "all" else BackendBridge.ui_text("duel.settings.cut_in_off"))
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.cut_in", {"mode": cm_lbl}), 1.8)
		return
	if action.begins_with("set_smart_auto_select:"):
		_smart_auto_select = (action.substr(22).strip_edges() == "1")
		BackendBridge.set_smart_auto_select(_smart_auto_select)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.smart_auto", {"state": DuelLabels.enabled(_smart_auto_select)}), 1.8)
		return
	if action.begins_with("set_auto_place_zone:"):
		_auto_place_zone = (action.substr(20).strip_edges() == "1")
		BackendBridge.set_auto_place_zone(_auto_place_zone)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.auto_zone", {"state": DuelLabels.enabled(_auto_place_zone)}), 1.8)
		return
	if action.begins_with("set_ui_font_scale:"):
		var fsc := float(action.substr(18).strip_edges())
		_ui_font_scale = 0.0 if fsc <= 0.05 else clampf(fsc, 0.85, 1.80)
		BackendBridge.set_ui_font_scale(_ui_font_scale)
		_hud.call("set_ui_font_scale", _ui_font_scale)
		if _vn != null and _vn.has_method("set_ui_font_scale"):
			_vn.call("set_ui_font_scale", _ui_font_scale)
		if _deck_editor != null and _deck_editor.has_method("set_ui_font_scale"):
			_deck_editor.call("set_ui_font_scale", _ui_font_scale)
		var f_lbl: String = BackendBridge.ui_text("duel.settings.adaptive") if _ui_font_scale <= 0.05 else (BackendBridge.format_ui_text("duel.settings.font_scale", {
			"percent": int(roundf(_ui_font_scale * 100.0)),
		}))
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.font_size", {"size": f_lbl}), 1.8)
		return
	if action.begins_with("set_ui_theme:"):
		var tid := action.substr(13).strip_edges()
		BackendBridge.set_ui_theme(tid)
		_targets.refresh_colors()
		return
	if action.begins_with("set_confirm_hold_pause:"):
		_confirm_hold_pause = (action.substr(23).strip_edges() == "1")
		BackendBridge.set_confirm_hold_pause(_confirm_hold_pause)
		_hud.call("set_p2_ux_settings", _ui_font_scale, _confirm_hold_pause)
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.reveal_hold", {
			"state": (BackendBridge.ui_text("duel.settings.hold_enabled") if _confirm_hold_pause else BackendBridge.ui_text("duel.settings.hold_disabled")),
		}), 1.8)
		return
	if action.begins_with("set_reduced_motion:"):
		var rm_on: bool = (action.substr(19).strip_edges() == "1")
		BackendBridge.set_reduced_motion(rm_on)
		return
	if action.begins_with("set_duel_mode:"):
		var mstr := action.substr(14)
		_is_tag_mode = (mstr == "tag_2v2")
		_is_match_mode = (mstr == "match_bo3")
		_hud.call("set_duel_mode_setting", _is_tag_mode)
		_hud.call("set_match_mode_setting", _is_match_mode)
		BackendBridge.set_duel_mode(mstr)
		return
	if action.begins_with("set_developer_mode:"):
		var dev_on: bool = (action.substr(19).strip_edges() == "1")
		BackendBridge.set_developer_mode(dev_on)
		_hud.call("set_developer_mode_ui", dev_on)
		_hud.call("set_ocg_engine_setting", BackendBridge.get_ocg_engine())
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.dev_mode", {
			"state": (BackendBridge.ui_text("duel.settings.dev_enabled") if dev_on else BackendBridge.ui_text("duel.settings.dev_disabled")),
		}), 1.8)
		return
	if action.begins_with("set_ocg_engine:"):
		BackendBridge.set_ocg_engine(action.trim_prefix("set_ocg_engine:"))
		var next_engine: String = BackendBridge.get_ocg_engine()
		_hud.call("set_ocg_engine_setting", next_engine)
		_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.settings.core", {
			"engine": BackendBridge.get_ocg_engine_label(next_engine),
		}), 1.8)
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
		var slot := action.substr(12)
		BackendBridge.pick_avatar_file_async(slot)
		return
	if action.begins_with("clear_avatar:"):
		var cslot := action.substr(13)
		BackendBridge.clear_avatar_path(cslot)
		return
	if action.begins_with("set_locale:"):
		var loc := action.substr(11)
		BackendBridge.set_locale(loc)
		return
	if action.begins_with("open_pile:"):
		var zk := action.substr(10)
		_hud.call("close_context_menu")
		_populate_pile(zk, true)
		return
	match action:
		"request_android_storage_permission":
			_awaiting_android_storage_permission = true
			var perm_res: Dictionary = BackendBridge.request_android_storage_permission_now()
			if bool(perm_res.get("already_granted", false)):
				_awaiting_android_storage_permission = false
				_hud.call("set_android_storage_status", bool(BackendBridge.is_android_platform()), true)
				_hud.call("close_android_permission_modal")
			else:
				_hud.call("open_android_permission_modal", BackendBridge.ui_text("duel.launch.permission_settings"))
		"recheck_android_storage_permission":
			var has_now: bool = bool(BackendBridge.has_android_all_files_access())
			_hud.call("set_android_storage_status", bool(BackendBridge.is_android_platform()), has_now)
			if has_now:
				_awaiting_android_storage_permission = false
				_hud.call("close_android_permission_modal")
				BackendBridge.reload_external_data()
			else:
				_hud.call("open_android_permission_modal", BackendBridge.ui_text("duel.launch.permission_missing"))
		"dismiss_android_permission_modal":
			_awaiting_android_storage_permission = false
			_hud.call("close_android_permission_modal")
		"scan_mobile_ygomobile":
			if bool(BackendBridge.needs_android_storage_permission()):
				_awaiting_android_storage_permission = true
				_hud.call("open_android_permission_modal", "")
			BackendBridge.scan_or_authorize_mobile_external_data()
		"pick_external_data_folder":
			BackendBridge.pick_external_data_folder_async()
		"pick_external_source_file":
			BackendBridge.pick_external_source_file_async()
		"pick_external_archive":
			BackendBridge.pick_external_archive_file_async()
		"open_external_data_dir":
			var open_res: Dictionary = BackendBridge.open_external_data_directory()
			_hud.call("set_external_mount_feedback", String(open_res.get("message", "")))
		"reload_external_data":
			BackendBridge.reload_external_data()
		"clear_external_data":
			BackendBridge.clear_external_data_root()
		"hot_reload_project":
			BackendBridge.reload_external_project()
		"toggle_view_2d":
			_set_view_mode_2d(not _is_2d_view)
		"open_main_lobby":
			_return_to_main_menu()
		"open_deck_editor":
			if _solitaire_active:
				_return_from_solitaire_to_deck_editor()
			else:
				_open_deck_editor()
		"return_to_deck_editor":
			_return_from_solitaire_to_deck_editor()
		"restart_solitaire":
			if _solitaire_active:
				call_deferred("_launch_solitaire_duel", _solitaire_no_shuffle, _solitaire_start_hand, _solitaire_go_first, _solitaire_deck_id)
		"toggle_pause":
			_is_paused = not _is_paused
		"toggle_speed":
			_speed_mult = 2.0 if _speed_mult < 1.5 else 1.0
		"gal_talk":
			_hud.call("close_context_menu")
			if _current_prompt.get("prompt_type", "") in ["select_idle_cmd", "select_battle_cmd"]:
				_cancel_attack_drag()
				_board_touch = -1
				_hover_actions.reset(_hud, _hand_fan)
				if _spirit_panel.open_panel(_session_id, _current_prompt.prompt_id): return
			if not _has_external_era_script:
				_hud.call("flash_step_banner", BackendBridge.ui_text("duel.launch.no_project"), 2.2)
				return
			BackendBridge.trigger_era_talk("duel_talk")
		"chain:auto", "chain:on", "chain:off":
			_chain_mode = action.get_slice(":", 1)
			_apply_chain_mode()
		"cycle_chain":
			if _chain_mode == "auto": _chain_mode = "on"
			elif _chain_mode == "on": _chain_mode = "off"
			else: _chain_mode = "auto"
			_apply_chain_mode()
		"auto_step":
			var pid := int(_current_prompt.get("prompt_id", 0))
			if pid > 0:
				_clear_prompt_ui()
				BackendBridge.auto_step_duel(pid, _session_id)
		"surrender":
			BackendBridge.surrender_duel()
		"announce_search_clear":
			_hud.call("clear_announce_search")
		"dismiss_reveal_hold":
			_hud.call("dismiss_reveal_toast")
		"inspect_history_prev":
			var prev_cd: Dictionary = _hud.call("navigate_inspect_history", -1)
			if not prev_cd.is_empty():
				_suppress_inspect_history = true
				_show_card_in_inspector(prev_cd)
				_suppress_inspect_history = false
		"inspect_history_next":
			var next_cd: Dictionary = _hud.call("navigate_inspect_history", 1)
			if not next_cd.is_empty():
				_suppress_inspect_history = true
				_show_card_in_inspector(next_cd)
				_suppress_inspect_history = false
		"board_undo":
			if _selection.undo():
				_refresh_board_selection()
		"board_confirm":
			if not _can_confirm_board_select(): return
			var pid_bc := int(_current_prompt.get("prompt_id", 0))
			if _selection.finish_idx != -999:
				_submit_single_action(pid_bc, _selection.finish_idx)
			else:
				_submit_multi_action(pid_bc, _selection.selected.duplicate())
		"switch_select_to_modal":
			if _selection.can_show_list():
				var chosen := _selection.selected.duplicate()
				_cancel_attack_drag()
				_selection.reset()
				_targets.show_targets(_active_board(), [])
				_hand_fan.set_targeting(false)
				_hud.call("hide_board_prompt_bar")
				_sync_all_board_highlights({})
				_present_modal_prompt(String(_current_prompt.get("prompt_type", "")), _current_prompt)
				if not chosen.is_empty():
					_hud.call("seed_modal_selection", chosen)
		"rematch":
			_hud.call("hide_duel_result")
			_start_duel(_hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), false)
		"rematch_spectate":
			_hud.call("hide_duel_result")
			_start_duel(_hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), true)


func _on_vn_favor_changed(total_f: int, _delta_f: int) -> void:
	_partner_favor = total_f


# ---------------- 2. 后端事件队列消费 ----------------

func _on_duel_presentation_emitted(seq_id: int, event_type: String, payload: Dictionary) -> void:
	if payload.get("session_id", _session_id) != _session_id and not _session_id.is_empty():
		return
	_event_queue.append({"kind": "presentation", "seq_id": seq_id, "event_type": event_type, "payload": payload})


func _on_duel_prompt_requested(prompt_id: int, prompt_type: String, payload: Dictionary) -> void:
	if payload.get("session_id", _session_id) != _session_id:
		return
	payload = payload.duplicate()
	payload["prompt_id"] = prompt_id
	payload["prompt_type"] = prompt_type
	_event_queue.append({"kind": "prompt", "prompt_id": prompt_id, "prompt_type": prompt_type, "payload": payload})


func _on_era_view_updated(event_type: String, payload: Dictionary) -> void:
	if event_type == "era_spirit_callout":
		if _hud != null and _hud.has_method("show_spirit_callout"):
			_hud.call("show_spirit_callout", payload)
		return
	_vn.call("handle_era_view_event", event_type, payload)


func _on_system_event_emitted(event_type: String, payload: Dictionary) -> void:
	if event_type in ["duel_session_created", "duel_start_failed"] and payload.get("world_duel_ticket", "") != _world_duel_ticket:
		return
	if event_type in ["prompt_dismissed", "duel_action_rejected", "side_decking_started", "duel_runtime_error"] and payload.get("session_id", _session_id) != _session_id:
		return
	if event_type in ["duel_start_failed", "duel_runtime_error"] and not _world_duel_ticket.is_empty():
		_clear_prompt_ui()
		_event_queue.clear()
		_hud.call("show_world_duel_interruption", String(payload.get("message", "")))
		return
	if event_type == "project_hot_reloaded":
		_targets.refresh_colors()
	if _solitaire_active and event_type in ["locale_changed", "project_hot_reloaded"]:
		_practice_target = BackendBridge.ui_text("duel.players.practice_target")
	match event_type:
		"duel_session_created":
			_session_id = String(payload.get("session_id", ""))
			# 建立会话前可能已收到新局的先行演出，保留其顺序，丢弃上一局的尾包。
			for i in range(_event_queue.size() - 1, -1, -1):
				if _event_queue[i].payload.get("session_id", _session_id) != _session_id:
					_event_queue.remove_at(i)
			var eng_key: String = String(payload.get("ocg_engine", BackendBridge.get_ocg_engine()))
			_spectating = bool(payload.get("spectate", false))
			_hud.call("set_spectator_view", _spectating)
			_hud.call("set_active_ocg_engine", eng_key)
			var is_match_sess: bool = bool(payload.get("is_match", false))
			_hud.call("set_active_match_duel", is_match_sess)
			_session_start_lp = int(payload.get("start_lp", 0))
			var title := DuelLabels.session_title(payload, _self_name, _solitaire_go_first, eng_key)
			var duration := 2.2 if _solitaire_active else (1.5 if _is_tag_mode or is_match_sess else 1.2)
			_hud.call("flash_step_banner", title, duration)
		"side_decking_started":
			var side_timeout: int = int(payload.get("timeout_seconds", 120))
			_open_change_side_editor(side_timeout)
		"side_decking_submitted":
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.side_ready", {"game": int(payload.get("duel_number", 2))}), 1.8)
		"developer_mode_changed":
			var dev_on: bool = bool(payload.get("developer_mode", false))
			_hud.call("set_developer_mode_ui", dev_on)
			_hud.call("set_ocg_engine_setting", BackendBridge.get_ocg_engine())
		"ocg_engine_changed":
			_hud.call("set_ocg_engine_setting", BackendBridge.get_ocg_engine())
		"prompt_dismissed":
			var dpid: int = int(payload.get("prompt_id", 0))
			# 连锁被后端自动跳过时，尚在等待演出结束的询问也必须撤下。
			for i in range(_event_queue.size() - 1, -1, -1):
				var queued := _event_queue[i]
				if queued.get("kind") == "prompt" and queued.get("prompt_id") == dpid:
					_event_queue.remove_at(i)
			if dpid > 0 and dpid == int(_current_prompt.get("prompt_id", -1)):
				_clear_prompt_ui()
		"duel_mode_changed":
			_is_tag_mode = bool(payload.get("is_tag", _is_tag_mode))
			_is_match_mode = bool(payload.get("is_match", _is_match_mode))
			_hud.call("set_duel_mode_setting", _is_tag_mode)
			_hud.call("set_match_mode_setting", _is_match_mode)
		"avatar_changed":
			var av_map: Dictionary = payload.get("avatars", {}) if payload.get("avatars", {}) is Dictionary else {}
			_hud.call("set_avatar_paths", av_map)
			var av_path: String = String(payload.get("path", ""))
			_hud.call("flash_step_banner", BackendBridge.ui_text("duel.launch.avatar_changed") if av_path != "" else BackendBridge.ui_text("duel.launch.avatar_reset"), 1.5)
		"duel_action_rejected":
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.notice", {"message": String(payload.get("message", ""))}), 1.6)
		"duel_runtime_error":
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.error", {"message": String(payload.get("message", ""))}), 2.5)
		"duel_start_failed":
			var fail_msg: String = String(payload.get("message", BackendBridge.ui_text("duel.launch.unknown_error")))
			_hud.call("set_action_hint", BackendBridge.format_ui_text("duel.launch.start_help", {"error": fail_msg}))
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.start_failed", {"error": fail_msg}), 6.0)
		"project_hot_reloaded":
			_has_external_era_script = bool(payload.get("has_external_era_script", _has_external_era_script))
			_hud.call("set_launcher_meta", _has_external_era_script, "")
			if bool(payload.get("success", false)):
				CardTextureCache.clear_art_cache()
				_hud.call("clear_card_texture_bindings")
				_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.hot_reload", {
					"revision": int(payload.get("reload_count", 0)),
					"scripts": int(payload.get("scripts_count", 0)),
					"data": int(payload.get("data_count", 0)),
					"translations": int(payload.get("localization_count", 0)),
					"zips": int(payload.get("localization_zip_count", 0)),
					"mods": int(payload.get("mods_count", 0)),
				}), 2.1)
			else:
				_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.hot_reload_failed", {"error": String(payload.get("error", ""))}), 3.0)
		"locale_changed":
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.locale_changed", {"locale": String(payload.get("locale", "zh-CN"))}), 1.6)
		"external_data_loading":
			var load_msg: String = String(payload.get("message", BackendBridge.ui_text("duel.launch.loading")))
			_hud.call("set_external_mount_feedback", "⏳ " + load_msg)
			_hud.call("flash_step_banner", "✦ " + load_msg, 2.2)
		"deck_catalog_updated":
			_load_catalog_and_decks()
		"external_data_changed":
			_awaiting_android_storage_permission = false
			_hud.call("close_android_permission_modal")
			CardTextureCache.clear_art_cache()
			_hud.call("clear_card_texture_bindings")
			_load_catalog_and_decks()
			if _deck_editor != null:
				_deck_editor.call("refresh_after_external_data_change")
			var ext_msg: String = String(payload.get("message", BackendBridge.ui_text("duel.launch.mounted")))
			_hud.call("set_external_mount_feedback", "✓ " + ext_msg)
			_hud.call("flash_step_banner", "✦ " + ext_msg, 2.4)
			if bool(payload.get("restart_duel", false)):
				call_deferred("_start_duel", _hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), false)
		"external_data_error":
			var err_msg: String = String(payload.get("message", BackendBridge.ui_text("duel.launch.invalid")))
			if bool(payload.get("needs_permission", false)):
				_awaiting_android_storage_permission = true
				_hud.call("set_android_storage_status", bool(BackendBridge.is_android_platform()), false)
				_hud.call("open_android_permission_modal", err_msg)
			_hud.call("set_external_mount_feedback", "✖ " + err_msg)
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.launch.import_notice", {"message": err_msg}), 2.6)


func _execute_queued_item(item: Dictionary) -> float:
	var kind: String = String(item.get("kind", ""))
	if kind == "prompt":
		if item.payload.get("session_id", _session_id) != _session_id:
			return 0.0
		_present_prompt(String(item.get("prompt_type", "")), item.get("payload", {}))
		return 0.0

	var seq_id: int = int(item.get("seq_id", 0))
	var ev_type: String = String(item.get("event_type", ""))
	var payload: Dictionary = item.get("payload", {})
	if payload.get("session_id", _session_id) != _session_id:
		return 0.0
	if seq_id > _pending_ack_seq_id:
		_pending_ack_seq_id = seq_id

	match ev_type:
		"board_updated":
			return _apply_board_state(payload)
		"duel_step":
			return _play_duel_step(payload)
		"era_duel_cutin":
			_vn.call("show_side_cutin", payload)
			return 0.0
		"duel_ended":
			if _duel_result_recorded:
				return 0.0
			_clear_prompt_ui()
			var res: String = String(payload.get("result", BackendBridge.ui_text("duel.log.ended")))
			var won: bool = bool(payload.get("won", false))
			var is_draw: bool = bool(payload.get("is_draw", false))
			var turns: int = int(payload.get("turn_count", _current_turn))
			var slp: int = maxi(0, int(payload.get("self_lp", _self_lp)))
			var olp: int = maxi(0, int(payload.get("oppo_lp", _opp_lp)))
			_self_lp = slp
			_opp_lp = olp
			var sums: int = int(payload.get("total_summons", 0))
			var chs: int = int(payload.get("total_chains", 0))
			var atks: int = int(payload.get("total_attacks", 0))
			var fav: int = int(payload.get("aria_favor", _partner_favor))
			_duel_result_recorded = true
			_hud.call("show_duel_result", won, is_draw, res, turns, slp, olp, sums, chs, atks, fav)
			if _audio != null and not _spectating:
				_audio.play_bgm("win" if won else "lose")
			_append_log("self", {}, BackendBridge.format_ui_text("duel.log.result", {"result": res, "turns": turns}), "")
			return 0.5
	return 0.0


func _play_duel_step(step: Dictionary) -> float:
	var skind: String = String(step.get("step_kind", ""))
	var side: String = String(step.get("side", "self"))
	var dur: float = clampf(float(step.get("duration_ms", 420)) / 1000.0, 0.14, 1.1)

	match skind:
		"rps_result":
			var r_round: int = maxi(1, int(step.get("round", 1)))
			var s_hand: int = int(step.get("self_hand", 1))
			var o_hand: int = int(step.get("oppo_hand", 1))
			var s_lbl: String = String(step.get("self_label", BackendBridge.ui_text("duel.log.scissors")))
			var o_lbl: String = String(step.get("oppo_label", BackendBridge.ui_text("duel.log.scissors")))
			var outcome: String = String(step.get("outcome", "draw"))
			var verdict: String = String(step.get("verdict", BackendBridge.ui_text("duel.log.rps_result")))
			var reason: String = String(step.get("reason", ""))
			var next_hint: String = String(step.get("next_hint", ""))
			var rps_dur: float = clampf(float(step.get("duration_ms", 1450)) / 1000.0, 0.9, 2.0)
			_hud.call("show_rps_result", r_round, s_hand, o_hand, s_lbl, o_lbl, outcome, verdict, reason, next_hint, rps_dur)
			if _audio != null:
				_audio.play_sfx("gainlp" if outcome == "win" else ("damage" if outcome == "lose" else "phase"))
			_append_log("self" if outcome != "lose" else "oppo", {}, BackendBridge.format_ui_text("duel.log.rps_round", {"round": r_round, "reason": reason}), "")
			return rps_dur
		"turn_start":
			# 倍速下上一回合的连锁残影可能晚于事件确认结束。
			if _effect_overlay != null:
				_effect_overlay.clear_effect_activation()
			_current_phase = "—"
			_current_turn = int(step.get("turn_count", _current_turn))
			_is_self_turn = (side == "self")
			var is_teammate_turn: bool = bool(step.get("is_teammate", false))
			var actor_name: String = String(step.get("actor_name", ""))
			var turn_note: String = String(step.get("turn_order_note", ""))
			if _audio != null: _audio.play_sfx("nextturn")
			var turn_label := DuelLabels.turn_label(actor_name, is_teammate_turn, _is_self_turn, _is_tag_mode)
			if _spectating:
				var team: String = BackendBridge.ui_text("duel.watch.side_a" if _is_self_turn else "duel.watch.side_b")
				turn_label = BackendBridge.format_ui_text("duel.watch.turn", {"team": team})
				turn_note = ""
			var turn_hdr: String = BackendBridge.format_ui_text("duel.log.turn", {"number": _current_turn, "label": turn_label})
			_hud.call("show_turn_banner", _current_turn, _is_self_turn, 1.15 if turn_note != "" else 0.92, turn_note, is_teammate_turn, actor_name)
			_hud.call("append_log_header", turn_hdr)
			if turn_note != "":
				_append_log(side, {}, turn_note, "")
			_hud.call("set_action_hint", turn_label if _spectating else DuelLabels.turn_hint(actor_name, is_teammate_turn, _is_self_turn))
			var gmode := "self" if _is_self_turn else "oppo"
			_board_3d.call("set_playable_guide_mode", gmode)
			_board_2d.call("set_playable_guide_mode", gmode)
			return dur
		"phase_change":
			_current_phase = String(step.get("phase", _current_phase))
			var is_sub_ph: bool = bool(step.get("is_sub_phase", false))
			if not is_sub_ph and _audio != null:
				_audio.play_sfx("phase")
			var phase_label: String = DuelLabels.phase_label(_current_phase)
			var ph_hdr: String = BackendBridge.format_ui_text("duel.log.turn", {"number": _current_turn, "label": phase_label})
			_hud.call("flash_step_banner", ph_hdr, 0.36 if is_sub_ph else 0.48)
			if is_sub_ph:
				return 0.0
			if _current_phase == "Battle" or _current_phase == "BattleStart":
				_hud.call("append_log_header", BackendBridge.format_ui_text("duel.log.battle_phase", {"turn": _current_turn}))
				return 0.24
			return 0.08
		"card_move":
			var mv_card: Dictionary = step.get("card", {})
			var mv_code := int(mv_card.get("code", 0))
			var from_zk := String(step.get("from_zone", ""))
			var to_zk := String(step.get("to_zone", ""))
			var from_side := String(step.get("from_side", side))
			var to_side := String(step.get("to_side", side))
			var to_loc := int(step.get("to_loc", 0))
			var is_fd := bool(step.get("is_face_down", false))
			var is_def := bool(step.get("is_defense", false))
			var is_to_center := bool(step.get("is_to_center", false))

			# 防重复飞行 1：过滤 160ms 内相同 (起止格 + 卡号) 的重复移动包
			var dedup_key := "%s->%s#%d" % [from_zk, to_zk, mv_code]
			var now_ms := Time.get_ticks_msec()
			if dedup_key == _last_move_dedup_key and (now_ms - _last_move_dedup_ms) <= 160:
				return 0.0
			_last_move_dedup_key = dedup_key
			_last_move_dedup_ms = now_ms

			# 防重复飞行 2：若紧随其后 4 帧内即为同一格位的 summon 演出，跳过重复飞入（由 summon 拍桌演出统一承接，避免“飞一次 + 拍桌再掉一次”）
			var has_upcoming_summon := false
			if is_to_center and to_zk != "":
				for qi in range(mini(_event_queue.size(), 4)):
					var qit: Dictionary = _event_queue[qi]
					if String(qit.get("kind", "")) == "presentation" and String(qit.get("event_type", "")) == "duel_step":
						var qp: Dictionary = qit.get("payload", {})
						if String(qp.get("step_kind", "")) == "summon" and String(qp.get("zone_key", "")) == to_zk:
							has_upcoming_summon = true
							break

			if has_upcoming_summon:
				_board_3d.call("mark_zone_flight_arriving", to_zk, 1.1)
				_board_2d.call("mark_zone_flight_arriving", to_zk, 1.1)
				return 0.0

			_active_board().call("play_card_move", from_zk, to_zk, mv_card, is_fd, is_def, is_to_center, from_side, to_side)
			if is_to_center and to_zk != "":
				_board_3d.call("mark_zone_flight_arriving", to_zk, 0.95)
				_board_2d.call("mark_zone_flight_arriving", to_zk, 0.95)
			# 防重复飞行 3：入手机制登记，避免随后的 board_updated -> _record_draw_logs 再播一次抽卡飞行
			if to_loc == 0x02:
				if to_side == "self":
					_recent_hand_flight_self += 1
				else:
					_recent_hand_flight_oppo += 1
			if _audio != null:
				if is_fd and is_to_center:
					_audio.play_sfx("set")
				elif to_zk.ends_with(":GY") or to_zk.ends_with(":BAN"):
					if from_zk.contains(":M"):
						_audio.play_sfx("destroyed")
			# YGOPro2 半时长重叠节拍：视觉飞 140-280ms，队列只停 ~110-135ms 形成丝滑波浪连飞
			return clampf(float(step.get("duration_ms", 120)) / 1000.0, 0.07, 0.16)
		"pos_change":
			var pzk := String(step.get("zone_key", ""))
			var flipped := bool(step.get("flipped", false))
			var is_def_p := bool(step.get("is_defense", false))
			_active_board().call("play_pos_change", pzk, flipped, is_def_p, side == "oppo")
			if _audio != null:
				_audio.play_sfx("flip" if flipped else "set")
			return 0.14
		"target_select":
			var src_zk := String(step.get("source_zone", ""))
			var t_zones: Array = step.get("target_zones", [])
			var lkind := String(step.get("link_kind", ""))
			_active_board().call("play_target_select", src_zk, t_zones, side, lkind)
			if _audio != null and lkind == "equip":
				_audio.play_sfx("equip")
			return 0.24
		"toss_rng":
			var rng_kind := String(step.get("rng_kind", "coin"))
			var res_arr: Array = step.get("results", [])
			var parts := PackedStringArray()
			for rv in res_arr:
				var iv := int(rv)
				if rng_kind == "coin":
					parts.append(BackendBridge.ui_text("duel.log.heads") if iv != 0 else BackendBridge.ui_text("duel.log.tails"))
				else:
					parts.append(BackendBridge.format_ui_text("duel.log.die", {"value": iv}))
			var title_rng: String = (
				BackendBridge.format_ui_text("duel.log.coin", {"results": " / ".join(parts)})
				if rng_kind == "coin"
				else BackendBridge.format_ui_text("duel.log.dice", {"results": " / ".join(parts)})
			)
			_hud.call("flash_step_banner", title_rng, 1.35)
			if _audio != null:
				_audio.play_sfx("coin" if rng_kind == "coin" else "dice")
			_append_log(side, {}, title_rng, "")
			return 0.72
		"summon":
			var card: Dictionary = step.get("card", {})
			var zk: String = String(step.get("zone_key", ""))
			var stype: String = String(step.get("summon_type", "normal"))
			var sum_cat: String = String(step.get("summon_category", "special" if stype == "special" else ("flip" if stype == "flip" else "normal")))
			var is_ace: bool = bool(step.get("is_ace_summon", false))
			var is_heavy: bool = is_ace or sum_cat in ["fusion", "synchro", "xyz", "link", "ritual", "pendulum", "tribute_high", "special_high"]
			var is_opp_summon: bool = side == "oppo"

			# P1 YGOPro2 节奏分级：默认仅王牌/高级/额外怪兽触发全屏召唤名牌特写，普通低星直接秒落场不打断连招
			var card_lvl: int = int(card.get("level", 0))
			var card_atk: int = int(card.get("attack", card.get("base_attack", 0)))
			var meets_ace_threshold: bool = is_ace or is_heavy or card_lvl >= 5 or card_atk >= 1800
			var play_full_cutin: bool = (_summon_overlay != null and not card.is_empty()) and (
				_summon_cutin_mode == "all" or (_summon_cutin_mode == "ace" and meets_ace_threshold)
			)

			# Authentic MDPro3 2-Stage Summon Choreography (CutinViewer.Play -> GameCard.SequenceStrongSummon/NormalSummon -> ShowLabel + ResizeCloseup!):
			var cutin_dur: float = (1.48 if is_heavy else 1.02) / maxf(1.0, _speed_mult)
			var drop_dur: float = 0.76 if is_heavy else 0.48

			# Defer an immediate queued board_updated until Stage 2 landing so the card drops cleanly AFTER the Cut-In!
			var deferred_board_payload: Dictionary = {}
			if play_full_cutin and zk != "" and _board_3d.is_zone_empty(zk) and not _event_queue.is_empty():
				var next := _event_queue.front() as Dictionary
				if next.get("kind") == "presentation" and next.get("event_type") == "board_updated" and next.payload.get("session_id", _session_id) == _session_id:
					_event_queue.pop_front()
					_pending_ack_seq_id = maxi(_pending_ack_seq_id, int(next.get("seq_id", 0)))
					deferred_board_payload = next.payload

			var landing_session := _session_id
			var start_stage2_landing := func() -> void:
				if landing_session != _session_id:
					return
				if not deferred_board_payload.is_empty():
					_apply_board_state(deferred_board_payload)
				if not _is_2d_view and zk != "" and not card.is_empty():
					_board_3d.play_mdpro_summon_landing(zk, card, is_opp_summon, sum_cat, is_heavy, is_ace)
				else:
					_active_board().call("play_summon_vfx", zk, sum_cat, is_ace)
				if _audio != null:
					_audio.play_sfx("summon" if sum_cat == "normal" else ("flip" if sum_cat == "flip" else "specialsummon"))

			if play_full_cutin:
				# Stage 1: Full-screen MDPro3 Monster Cut-In Showcase (hides both flank orbs & ducks hand; Left-Click skips to Stage 2!)
				_hud.call("hide_flank_orbs_for", cutin_dur + drop_dur + 0.08)
				_duck_hand_for_cinematic(cutin_dur)
				_summon_overlay.show_summon_nameplate(card, side, sum_cat, is_heavy, cutin_dur, start_stage2_landing)
			else:
				start_stage2_landing.call()

			if not card.is_empty():
				_show_card_in_inspector(card)
			var log_verb: String = DuelLabels.summon_log_label(sum_cat)
			_append_log(side, card, log_verb, zk)
			# Real-time lock: full Cut-In waits for Stage 1+2; fast summon only briefly cushions landing so combos fly!
			if play_full_cutin:
				_cinematic_lock_remaining = maxf(_cinematic_lock_remaining, cutin_dur + drop_dur + 0.14)
			else:
				_cinematic_lock_remaining = maxf(_cinematic_lock_remaining, (drop_dur * 0.45 + 0.06) / maxf(1.0, _speed_mult))
			return 0.0
		"counter_change":
			var czk := String(step.get("zone_key", ""))
			var is_add_cnt := bool(step.get("is_add", true))
			var c_delta := int(step.get("delta", 1))
			var c_total := int(step.get("total", 0))
			if _audio != null:
				_audio.play_sfx("addcounter" if is_add_cnt else "removecounter")
			var cnt_msg : String = BackendBridge.format_ui_text("duel.log.counter", {
				"zone": DuelLabels.log_zone_tag(czk),
				"action": BackendBridge.ui_text("duel.log.counter_add") if is_add_cnt else BackendBridge.ui_text("duel.log.counter_remove"),
				"count": c_delta,
				"total": c_total,
			})
			_hud.call("flash_step_banner", cnt_msg, 0.72)
			_append_log(side, {}, cnt_msg, czk)
			return 0.08
		"chain_activate":
			var card: Dictionary = step.get("card", {})
			var hint: String = String(step.get("effect_hint", ""))
			var chain_zk: String = String(step.get("zone_key", ""))
			var chain_idx: int = maxi(1, int(step.get("chain_index", 1)))
			_active_board().call("play_chain_vfx", chain_zk, side, chain_idx)
			if _effect_overlay != null and not card.is_empty():
				_effect_overlay.show_effect_activation(card, side, chain_idx, hint, "activate", maxf(dur, 0.96))
			if _audio != null:
				# P2 超越 YGOPro2：Master Duel 风格连锁逐级升调音效 (CL1 -> CL2 -> CL3...)
				var chain_pitch := clampf(1.0 + float(mini(chain_idx - 1, 8)) * 0.065, 1.0, 1.52)
				_audio.play_sfx("activate", chain_pitch)
			_board_3d.call("set_playable_guide_mode", "chain")
			_board_2d.call("set_playable_guide_mode", "chain")
			if not card.is_empty():
				_show_card_in_inspector(card)
			_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.log.chain", {
				"index": chain_idx,
				"name": String(card.get("name", BackendBridge.ui_text("duel.card.card"))),
			}), 0.78)
			_append_log(side, card, BackendBridge.ui_text("duel.verb.activate") if hint == "" else BackendBridge.format_ui_text("duel.log.activation", {"hint": hint}), chain_zk)
			return dur
		"chain_solve":
			var card: Dictionary = step.get("card", {})
			var cidx: int = maxi(1, int(step.get("chain_index", 1)))
			var cname: String = String(card.get("name", BackendBridge.ui_text("duel.log.effect")))
			var negated: bool = bool(step.get("negated", false))
			_hud.call("show_chain_solve", cidx, cname, negated, 0.62)
			_active_board().call("play_chain_solve_vfx", String(step.get("zone_key", "")), side, negated)
			if _audio != null:
				if negated:
					_audio.play_sfx("activate", 0.78)
				else:
					_audio.play_sfx("activate", clampf(1.0 + float(mini(cidx - 1, 8)) * 0.05, 1.0, 1.42))
			if _effect_overlay != null and not card.is_empty():
				_effect_overlay.show_effect_activation(card, side, cidx, "", "negated" if negated else "resolve", maxf(dur, 0.78))
			if not card.is_empty():
				_show_card_in_inspector(card)
			return dur
		"chain_end":
			_hud.call("clear_chain_solve")
			var gmode_end := "self" if _is_self_turn else "oppo"
			_board_3d.call("set_playable_guide_mode", gmode_end)
			_board_2d.call("set_playable_guide_mode", gmode_end)
			return dur
		"confirm_cards":
			var rcards: Array = step.get("cards", [])
			var rtitle: String = String(step.get("title", BackendBridge.ui_text("duel.log.reveal")))
			if not rcards.is_empty():
				_hud.call("show_reveal_cards", rtitle, rcards, 2.8, _confirm_hold_pause)
				if rcards[0] is Dictionary:
					_show_card_in_inspector(rcards[0])
					_append_log(side, rcards[0], rtitle, "")
				if _confirm_hold_pause:
					return 0.0
			return dur
		"attack":
			var atk_zone: String = String(step.get("attacker_zone", ""))
			var target_zone: String = String(step.get("target_zone", ""))
			var is_direct: bool = bool(step.get("is_direct", false))
			var is_final_blow: bool = bool(step.get("is_final_blow", false))
			var atk_val: int = int(step.get("attacker_atk", 0))
			var atk_card: Dictionary = step.get("card", {})
			_active_board().call("play_attack_vfx", atk_zone, side, is_direct, target_zone, is_final_blow)
			if atk_val >= 1500:
				_active_board().call("add_camera_trauma", clampf(float(atk_val) / 4500.0, 0.16, 0.68))
			if _audio != null:
				_audio.play_sfx("directattack" if is_direct else "attack")
			if is_final_blow:
				var fb_sub: String = BackendBridge.format_ui_text("duel.log.hit_power", {
					"name": String(atk_card.get("name", BackendBridge.ui_text("duel.log.final_hit"))),
					"attack": atk_val,
				}) if atk_val > 0 else BackendBridge.ui_text("duel.log.fatal")
				_hud.call("show_battle_callout", BackendBridge.ui_text("duel.log.final_callout"), fb_sub, true, 0.95)
			elif is_direct:
				var da_sub: String = BackendBridge.format_ui_text("duel.log.hit_power", {
					"name": String(atk_card.get("name", BackendBridge.ui_text("duel.log.direct"))),
					"attack": atk_val,
				}) if atk_val > 0 else ""
				_hud.call("show_battle_callout", BackendBridge.ui_text("duel.log.direct_callout"), da_sub, false, 0.72)
			else:
				_hud.call("flash_step_banner", BackendBridge.format_ui_text("duel.log.declaration", {"name": String(atk_card.get("name", atk_zone))}), 0.65)
			_append_log(side, atk_card, BackendBridge.ui_text("duel.log.final") if is_final_blow else (BackendBridge.ui_text("duel.log.direct") if is_direct else BackendBridge.ui_text("duel.log.attack")), atk_zone)
			return dur
		"lp_change":
			var lp_kind: String = String(step.get("lp_kind", "damage"))
			var amt: int = int(step.get("amount", 0))
			_self_lp = maxi(0, int(step.get("self_lp", _self_lp)))
			_opp_lp = maxi(0, int(step.get("oppo_lp", _opp_lp)))
			_hud.call("show_lp_delta", side == "self", amt, lp_kind == "recover")
			if _audio != null:
				_audio.play_sfx("gainlp" if lp_kind == "recover" else "damage")
			if lp_kind != "recover" and amt >= 500:
				_active_board().call("add_camera_trauma", clampf(float(amt) / 3000.0, 0.25, 0.85))
			_append_log(side, {}, BackendBridge.format_ui_text("duel.log.lp_delta", {
				"kind": BackendBridge.ui_text("duel.log.recover") if lp_kind == "recover" else BackendBridge.ui_text("duel.log.life"),
				"sign": "+" if lp_kind == "recover" else "-",
				"amount": amt,
			}), "")
			return dur
	return 0.16


func _apply_board_state(snap: Dictionary) -> float:
	_latest_snapshot = snap
	_board_3d.apply_board_snapshot(snap)
	_board_2d.apply_board_snapshot(snap)
	_sync_field_spell_mat(snap)
	_hud.call("sync_chain_stack", snap.get("chain", []))

	var self_side: Dictionary = snap.get("self", {})
	var opp_side: Dictionary = snap.get("opponent", {})
	var snap_is_tag: bool = bool(snap.get("is_tag", _is_tag_mode))
	var snap_start_lp: int = int(snap.get("start_lp", _session_start_lp))
	var snap_partner: String = String(snap.get("partner_name", _partner_name))
	var snap_opp1: String = String(snap.get("opponent_name", _opp_name))
	var snap_opp2: String = String(snap.get("opponent2_name", _opp2_name))
	if not _solitaire_active and snap_opp1 != "":
		_opp_name = snap_opp1
	if snap_is_tag and snap_partner != "": _partner_name = snap_partner
	if snap_is_tag and snap_opp2 != "": _opp2_name = snap_opp2
	_hud.call(
		"sync_tag_state",
		snap_is_tag,
		snap_start_lp,
		_partner_name,
		_practice_target if _solitaire_active else _opp_name,
		_opp2_name,
		bool(snap.get("active_tag_deck_is_mine", true)),
		String(snap.get("current_turn_relation", "self")),
		int(snap.get("current_active_seat", 0)),
		String(snap.get("active_actor_name", "")),
		String(snap.get("next_turn_hint", ""))
	)
	_self_lp = maxi(0, int(self_side.get("lp", snap_start_lp)))
	_opp_lp = maxi(0, int(opp_side.get("lp", snap_start_lp)))
	var tc: int = int(snap.get("turn_count", 0))
	if tc > 0: _current_turn = tc
	var ph: String = String(snap.get("phase", ""))
	if ph != "": _current_phase = ph
	var turn_owner_str: String = String(snap.get("turn_owner", ""))
	if turn_owner_str != "": _is_self_turn = (turn_owner_str == "self")
	_partner_favor = int(snap.get("aria_favor", _partner_favor))
	_hud.call("sync_turn_runtime", int(snap.get("remaining_time_seconds", -1)), bool(snap.get("has_pending_action", false)))
	var chains_arr: Array = snap.get("chain", [])
	var gmode_snap := "chain" if not chains_arr.is_empty() else ("self" if _is_self_turn else "oppo")
	_board_3d.call("set_playable_guide_mode", gmode_snap)
	_board_2d.call("set_playable_guide_mode", gmode_snap)

	var hand_cards: Array = self_side.get("hand", [])
	_record_draw_logs(hand_cards, int(opp_side.get("hand_count", 0)))
	_hand_fan.rebuild_hand(hand_cards)

	_hud.call(
		"sync_pile_counts",
		int(self_side.get("deck_count", 0)),
		int(self_side.get("extra_count", 0)),
		int(self_side.get("grave_count", 0)),
		int(self_side.get("banished_count", 0)),
		int(opp_side.get("deck_count", 0)),
		int(opp_side.get("extra_count", 0)),
		int(opp_side.get("grave_count", 0)),
		int(opp_side.get("banished_count", 0))
	)
	var self_mons: Array = self_side.get("monsters", []) if self_side.get("monsters", []) is Array else []
	var self_spls: Array = self_side.get("spells", []) if self_side.get("spells", []) is Array else []
	var opp_mons: Array = opp_side.get("monsters", []) if opp_side.get("monsters", []) is Array else []
	var opp_spls: Array = opp_side.get("spells", []) if opp_side.get("spells", []) is Array else []
	_hud.call(
		"sync_p2_tactical_overview",
		hand_cards.size(),
		self_mons.size(),
		self_spls.size(),
		int(opp_side.get("hand_count", 0)),
		opp_mons.size(),
		opp_spls.size(),
		self_side.get("graveyard", []),
		self_side.get("banished", []),
		self_side.get("known_extra", []),
		opp_side.get("graveyard", []),
		opp_side.get("banished", []),
		opp_side.get("known_extra", []),
		opp_side.get("known_exposed", [])
	)
	if bool(_hud.call("is_pile_modal_open")):
		_populate_pile(String(_hud.call("get_active_pile_key")), false)

	var ptype: String = String(_current_prompt.get("prompt_type", ""))
	if (ptype == "select_idle_cmd" or ptype == "select_battle_cmd") and not _hand_fan.is_dragging():
		_present_idle_or_battle(_current_prompt)
	return 0.03 if not _event_queue.is_empty() else 0.07


func _record_draw_logs(self_hand: Array, opp_cnt: int) -> void:
	var new_codes: Array[int] = []
	for item in self_hand:
		if item is Dictionary:
			new_codes.append(int(item.get("code", 0)))
	if new_codes.size() > _prev_self_hand_codes.size():
		var drawn_self: int = new_codes.size() - _prev_self_hand_codes.size()
		var pure_draw_self: int = maxi(0, drawn_self - _recent_hand_flight_self)
		if _audio != null and not _prev_self_hand_codes.is_empty() and pure_draw_self > 0:
			_audio.play_sfx("draw")
		if pure_draw_self > 0:
			_active_board().call("play_draw_flight", "self", mini(pure_draw_self, 5))
		for idx in range(_prev_self_hand_codes.size(), new_codes.size()):
			var cdict: Dictionary = self_hand[idx] if idx < self_hand.size() and self_hand[idx] is Dictionary else {}
			_append_log("self", cdict, BackendBridge.ui_text("duel.log.draw"), "")
	_recent_hand_flight_self = 0
	_prev_self_hand_codes = new_codes
	if opp_cnt > _prev_opp_hand_count:
		var drawn: int = opp_cnt - _prev_opp_hand_count
		var pure_draw_opp: int = maxi(0, drawn - _recent_hand_flight_oppo)
		if pure_draw_opp > 0:
			_active_board().call("play_draw_flight", "oppo", mini(pure_draw_opp, 5))
		_append_log("oppo", {"code": 0, "is_hidden": true}, (BackendBridge.format_ui_text("duel.log.draw_cards", {
			"count": drawn,
		})) if drawn > 1 else BackendBridge.ui_text("duel.log.draw"), "")
	_recent_hand_flight_oppo = 0
	_prev_opp_hand_count = opp_cnt


# ---------------- 3. 手牌拖拽与棋盘直点交互 ----------------

func _on_hand_drag_started(hand_seq: int, card_data: Dictionary) -> void:
	_hover_actions.reset(_hud, _hand_fan)
	_clear_board_hover()
	_hud.call("close_context_menu")
	_show_card_in_inspector(card_data)
	_refresh_drag_highlights(hand_seq, card_data, get_viewport().get_mouse_position(), false)


func _on_hand_drag_moved(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool) -> void:
	_refresh_drag_highlights(hand_seq, card_data, screen_pos, is_set_mode)


func _on_hand_drag_cancelled(_hand_seq: int) -> void:
	_board_3d.set_drag_hover_zone("", false, false, {})
	_board_2d.set_drag_hover_zone("", false, false, {})
	_sync_all_board_highlights(_idle_zone_highlights)


func _on_hand_drag_dropped(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool) -> void:
	_board_3d.set_drag_hover_zone("", false, false, {})
	_board_2d.set_drag_hover_zone("", false, false, {})
	_sync_all_board_highlights(_idle_zone_highlights)
	var valid_zones: Array[String] = _get_valid_drop_zones(hand_seq, card_data, is_set_mode)
	if valid_zones.is_empty() or _pointer_blocked(screen_pos):
		return
	var dropped_zone: String = _active_board().call("pick_zone_at_screen_pos", screen_pos, valid_zones)
	if dropped_zone == "" or not valid_zones.has(dropped_zone):
		return

	var acts: Array = _idle_actions_by_hand.get(hand_seq, [])
	var chosen: Dictionary = _pick_drag_action(acts, dropped_zone, is_set_mode)
	if chosen.is_empty():
		_on_hand_card_clicked(hand_seq, card_data, screen_pos)
		return

	_pending_drop_zone_key = dropped_zone
	_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(chosen.get("action_index", 0)))


func _refresh_drag_highlights(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool) -> void:
	var valid_zones: Array[String] = _get_valid_drop_zones(hand_seq, card_data, is_set_mode)
	var hl: Dictionary = {}
	var tag: String = "select" if is_set_mode else "action"
	for zk in valid_zones:
		hl[zk] = tag
	var hovered: String = "" if valid_zones.is_empty() else _active_board().call("pick_zone_at_screen_pos", screen_pos, valid_zones)
	_sync_all_board_highlights(hl)
	_active_board().call("set_drag_hover_zone", hovered, is_set_mode, hovered.begins_with("self:M"), card_data)


func _get_valid_drop_zones(hand_seq: int, card_data: Dictionary, is_set_mode: bool) -> Array[String]:
	var res: Array[String] = []
	var acts: Array = _idle_actions_by_hand.get(hand_seq, [])
	if acts.is_empty():
		return res

	var ctype: int = int(card_data.get("type", 0))
	var is_field: bool = (ctype & 0x80000) != 0
	var is_monster: bool = (ctype & 0x1) != 0
	var want_m: bool = false
	var want_s: bool = false
	var want_f: bool = false

	for item in acts:
		var k: String = String((item as Dictionary).get("kind", ""))
		if is_set_mode:
			if k == "set_monster": want_m = true
			elif k == "set_spell":
				if is_field: want_f = true
				else: want_s = true
		else:
			if k == "summon" or k == "spsummon": want_m = true
			elif k == "activate":
				if is_field: want_f = true
				elif is_monster: want_m = true
				else: want_s = true

	if want_m:
		var empties: Array = _active_board().call("get_empty_self_monster_zones")
		if empties.is_empty():
			for i in range(1, 6): res.append("self:M%d" % i)
		else:
			for z in empties: res.append(String(z))
	if want_s:
		for z in _active_board().call("get_empty_self_spell_zones"): res.append(String(z))
	if want_f:
		res.append("self:F")
	return res


func _pick_drag_action(acts: Array, dropped_zone: String, is_set_mode: bool) -> Dictionary:
	var is_m: bool = dropped_zone.begins_with("self:M")
	var desired: PackedStringArray
	if is_m:
		desired = PackedStringArray(["set_monster"]) if is_set_mode else PackedStringArray(["summon", "spsummon", "activate"])
	else:
		desired = PackedStringArray(["set_spell"]) if is_set_mode else PackedStringArray(["activate", "set_spell"])
	return _unique_quick_action(acts, desired)


func _unique_quick_action(acts: Array, priorities: PackedStringArray) -> Dictionary:
	for want in priorities:
		var result: Dictionary = {}
		for item in acts:
			if item is Dictionary and item.get("kind") == want:
				# 同一卡可能有多个发动效果，交给玩家选择。
				if not result.is_empty(): return {}
				result = item
		if not result.is_empty(): return result
	return {}


func _is_double_click(target_id: String) -> bool:
	var now: int = Time.get_ticks_msec()
	var dbl: bool = (_last_click_target == target_id and (now - _last_click_time_ms) <= 320)
	_last_click_target = "" if dbl else target_id
	_last_click_time_ms = 0 if dbl else now
	return dbl


func _pick_primary_quick_action(acts: Array) -> Dictionary:
	return _unique_quick_action(acts, PackedStringArray(["attack", "summon", "spsummon", "activate", "repos", "set_spell", "set_monster"]))


func _on_hand_scrolled() -> void:
	# 原菜单仍指向滚动前的牌。触控点开的菜单也必须同时失效。
	_hover_actions.reset(_hud, _hand_fan, false)
	_hud.call("close_context_menu")
	_last_click_target = ""


func _on_hand_card_clicked(hand_seq: int, card_data: Dictionary, anchor: Vector2) -> void:
	_hover_actions.reset(_hud, _hand_fan, false)
	_show_card_in_inspector(card_data)
	if not _idle_actions_by_hand.has(hand_seq):
		_hud.call("close_context_menu")
		_hud.call("set_inspector_visible", true)
		return
	var acts: Array = _idle_actions_by_hand[hand_seq]
	if _is_double_click("hand:%d" % hand_seq):
		var primary: Dictionary = _pick_primary_quick_action(acts)
		if not primary.is_empty():
			_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(primary.get("action_index", 0)))
			return
	if _is_2d_view:
		anchor = _hand_fan.get_card_action_anchor(hand_seq)
	_hud.call("open_context_menu", int(_current_prompt.get("prompt_id", 0)), String(card_data.get("name", BackendBridge.ui_text("duel.zone.hand"))), acts, anchor)


func _refresh_board_selection(full := false) -> void:
	var pid := int(_current_prompt.get("prompt_id", 0))
	_hud.call("show_board_prompt_bar", pid, _selection.progress(_current_prompt, full), true,
		_can_confirm_board_select(), _selection.cancel_idx, _selection.can_show_list(), BackendBridge.ui_text("duel.prompt.confirm"))
	_hud.call("set_board_undo_available", not _selection.selected.is_empty())
	_targets.show_targets(_active_board(), _selection.picked_zones)
	_sync_all_board_highlights(_selection.highlights())


func _on_board_zone_clicked(zone_key: String, card_data: Dictionary) -> void:
	_hover_actions.reset(_hud, _hand_fan, false)
	if _selection.mode != "":
		if _selection.actions.has(zone_key):
			var act_idx: int = int(_selection.actions[zone_key])
			var pid: int = int(_current_prompt.get("prompt_id", 0))
			var multi: bool = bool(_current_prompt.get("supports_multi_select", false))
			if not multi:
				_submit_single_action(pid, act_idx)
			else:
				var changed := _selection.toggle(zone_key, int(_current_prompt.get("max_select", 1)))
				_refresh_board_selection(not changed)
		return

	if not card_data.is_empty():
		_show_card_in_inspector(card_data)

	if zone_key.ends_with(":GY") or zone_key.ends_with(":BAN") or zone_key.ends_with(":EX") or zone_key == "self:DECK":
		_hud.call("close_context_menu")
		_populate_pile(zone_key, true)
		return

	if _idle_actions_by_zone.has(zone_key):
		var acts: Array = _idle_actions_by_zone[zone_key]
		if acts.size() == 1 and String((acts[0] as Dictionary).get("kind", "")) == "attack":
			_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int((acts[0] as Dictionary).get("action_index", 0)))
			return
		if _is_double_click("zone:%s" % zone_key):
			var primary: Dictionary = _pick_primary_quick_action(acts)
			if not primary.is_empty():
				_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(primary.get("action_index", 0)))
				return
		var anchor: Vector2 = _active_board().call("get_zone_screen_pos", zone_key)
		if anchor == Vector2.ZERO:
			anchor = get_viewport().get_mouse_position()
		else:
			anchor += Vector2(0.0, -28.0)
		_hud.call("open_context_menu", int(_current_prompt.get("prompt_id", 0)), String(card_data.get("name", zone_key)), acts, anchor)
	else:
		_hud.call("close_context_menu")
		if not card_data.is_empty():
			_hud.call("set_inspector_visible", true)


# ---------------- 4. 询问路由（全部交由纯 C# EgoUI 呈现） ----------------

func _present_prompt(prompt_type: String, payload: Dictionary) -> void:
	_clear_prompt_ui()
	_current_prompt = payload

	# 拖放只对紧邻的目标询问生效。不能把上一次攻击目标带进祭品或其他效果。
	var manual := bool(payload.get("manual_retry", false))
	if manual or prompt_type != "select_card" or bool(payload.get("supports_multi_select", false)):
		_pending_attack_target_zone = ""
	if manual or prompt_type not in ["select_place", "select_position"]:
		_pending_drop_zone_key = ""

	if prompt_type == "select_idle_cmd" or prompt_type == "select_battle_cmd":
		_present_idle_or_battle(payload)
		return

	# 特殊祭品的权重不能用已选张数判断，交给支持权重的选择列表。
	if prompt_type == "select_tribute":
		for choice in payload.get("choices", []):
			if choice is Dictionary and int(choice.get("tribute_weight", 1)) > 1:
				_present_modal_prompt(prompt_type, payload)
				return

	if not manual and _pending_attack_target_zone.is_empty() and _smart_auto_select and _try_smart_auto_select(prompt_type, payload):
		_pending_attack_target_zone = ""
		return

	if prompt_type == "select_place" or prompt_type == "select_disfield":
		_present_board_place_prompt(payload)
		return

	if (prompt_type == "select_card" or prompt_type == "select_tribute" or prompt_type == "select_unselect") and _try_present_board_card_prompt(payload):
		return

	_pending_attack_target_zone = ""
	_present_modal_prompt(prompt_type, payload)


func _try_smart_auto_select(prompt_type: String, payload: Dictionary) -> bool:
	## P1 YGOPro2 智能免点：面对无分支必选询问（唯一表示形式 / 唯一效果选项 / 不可取消的精确必选卡与解放祭品）自动秒提交
	var pid: int = int(payload.get("prompt_id", 0))
	if pid <= 0:
		return false
	var choices: Array = payload.get("choices", [])
	if choices.is_empty():
		return false

	var real_indices: Array = []
	var can_cancel := bool(payload.get("can_cancel", false))
	for item in choices:
		if not (item is Dictionary):
			continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		if kind == "cancel" or kind == "finish" or kind == "pass_chain" or kind == "no":
			can_cancel = true
			continue
		real_indices.append(int(c.get("action_index", 0)))

	if real_indices.is_empty():
		return false

	if prompt_type == "select_position" or prompt_type == "select_option":
		if not can_cancel and real_indices.size() == 1:
			_submit_single_action(pid, int(real_indices[0]))
			return true
		return false

	if prompt_type == "select_card" or prompt_type == "select_tribute":
		if can_cancel:
			return false
		var min_sel: int = int(payload.get("min_select", 1))
		var max_sel: int = int(payload.get("max_select", 1))
		if min_sel > 0 and min_sel == max_sel and real_indices.size() == min_sel:
			if bool(payload.get("supports_multi_select", false)):
				_submit_multi_action(pid, real_indices)
				return true
			elif real_indices.size() == 1:
				_submit_single_action(pid, int(real_indices[0]))
				return true

	return false


func _present_idle_or_battle(payload: Dictionary) -> void:
	_idle_actions_by_hand.clear()
	_idle_actions_by_zone.clear()
	_idle_zone_highlights.clear()
	_phase_transitions.clear()

	var hand_seq_hl: Dictionary = {}
	var hand_caps: Dictionary = {}
	var pile_actions_list: Array = []
	var choices: Array = payload.get("choices", [])

	for item in choices:
		if not (item is Dictionary):
			continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		var act_idx: int = int(c.get("action_index", 0))
		var zone_raw: String = String(c.get("zone", ""))

		if kind == "to_battle_phase":
			_phase_transitions["Battle"] = act_idx
			continue
		if kind == "to_m2":
			_phase_transitions["Main2"] = act_idx
			continue
		if kind == "to_end_phase":
			_phase_transitions["End"] = act_idx
			continue

		var enriched: Dictionary = c.duplicate()
		enriched["verb"] = DuelLabels.short_verb(kind, String(c.get("label", "")))

		if zone_raw.contains("Hand["):
			var seq: int = _extract_bracket_index(zone_raw)
			if not _idle_actions_by_hand.has(seq):
				_idle_actions_by_hand[seq] = []
			(_idle_actions_by_hand[seq] as Array).append(enriched)
			var hl_tag: String = "activate" if kind == "activate" else ("set" if (kind == "set_monster" or kind == "set_spell") else "summon")
			if not hand_seq_hl.has(seq) or hl_tag == "activate":
				hand_seq_hl[seq] = hl_tag
			if not hand_caps.has(seq):
				hand_caps[seq] = {"can_faceup": false, "can_set": false, "is_monster": (kind == "summon" or kind == "spsummon" or kind == "set_monster")}
			var cap: Dictionary = hand_caps[seq]
			if kind == "set_monster" or kind == "set_spell": cap["can_set"] = true
			else: cap["can_faceup"] = true
		else:
			var zk: String = _parse_zone_key(c)
			if zk != "":
				if not _idle_actions_by_zone.has(zk):
					_idle_actions_by_zone[zk] = []
				(_idle_actions_by_zone[zk] as Array).append(enriched)
				_idle_zone_highlights[zk] = "attack" if kind == "attack" else "action"
				if zk == "self:EX" or zk == "self:GY" or zk == "self:BAN":
					var pcode: int = int(c.get("card_code", 0))
					if pcode > 0:
						var pitem: Dictionary = enriched.duplicate()
						pitem["zone_key"] = zk
						pitem["sequence"] = _extract_bracket_index(zone_raw) if zone_raw.contains("[") else -1
						pile_actions_list.append(pitem)

	var pid: int = int(payload.get("prompt_id", 0))
	_hand_fan.set_actionable_hand_sequences(hand_seq_hl, hand_caps)
	_sync_all_board_highlights(_idle_zone_highlights)
	_hud.call(
		"sync_pile_actionable",
		_idle_actions_by_zone.has("self:EX"),
		_idle_actions_by_zone.has("self:GY"),
		_idle_actions_by_zone.has("self:BAN")
	)
	_hud.call("set_pile_card_actions", pid, pile_actions_list)
	_hud.call("set_phase_transitions", pid, _phase_transitions)
	var ptype_h := String(payload.get("prompt_type", ""))
	if ptype_h == "select_battle_cmd":
		_hud.call("set_action_hint", BackendBridge.ui_text("duel.prompt.battle_controls"))
	else:
		_hud.call("set_action_hint", BackendBridge.ui_text("duel.prompt.main_controls"))


func _present_board_place_prompt(payload: Dictionary) -> void:
	var pid: int = int(payload.get("prompt_id", 0))
	var choices: Array = payload.get("choices", [])
	var hl: Dictionary = {}
	_selection.actions.clear()
	_selection.cancel_idx = -999
	_selection.finish_idx = -999

	for item in choices:
		if not (item is Dictionary): continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		var act_idx: int = int(c.get("action_index", 0))
		if kind == "cancel":
			_selection.cancel_idx = act_idx
			continue
		var zk: String = _parse_zone_key(c)
		if zk.is_empty() or _selection.actions.has(zk):
			# 无法一一映射到棋盘的候选位置仍可通过列表选择。
			_pending_drop_zone_key = ""
			_selection.reset()
			_present_modal_prompt(String(payload.get("prompt_type", "")), payload)
			return
		_selection.actions[zk] = act_idx
		hl[zk] = "select"

	# 1. 拖牌精确落格自动提交，零弹窗！
	var multi_place := bool(payload.get("supports_multi_select", false))
	var can_place: bool = not multi_place and payload.get("prompt_type") == "select_place" and not payload.get("manual_retry", false)
	var missed_drop := can_place and not _pending_drop_zone_key.is_empty() and not _selection.actions.has(_pending_drop_zone_key)
	if missed_drop:
		can_place = false
	if can_place and _selection.actions.has(_pending_drop_zone_key):
		var picked: int = int(_selection.actions[_pending_drop_zone_key])
		_pending_drop_zone_key = ""
		_submit_single_action(pid, picked)
		return

	# 2. P1 智能免点：仅剩唯一合法格子且不可取消时自动落格
	if _smart_auto_select and can_place and _selection.cancel_idx == -999 and not payload.get("can_cancel", false) and _selection.actions.size() == 1:
		for only_zk in _selection.actions.keys():
			_pending_drop_zone_key = ""
			_submit_single_action(pid, int(_selection.actions[only_zk]))
			return

	# 3. P1 居中自动选格（YGOPro2 优先级：M3→M2→M4→M1→M5→EMZ→S3→S2→S4→S1→S5→F；不对 select_disfield 自动封格）
	if _auto_place_zone and can_place and _selection.cancel_idx == -999 and not payload.get("can_cancel", false):
		var center_order := PackedStringArray([
			"self:M3", "self:M2", "self:M4", "self:M1", "self:M5",
			"shared:EMZ_L", "shared:EMZ_R",
			"self:S3", "self:S2", "self:S4", "self:S1", "self:S5", "self:F",
		])
		for pref_zk in center_order:
			if _selection.actions.has(pref_zk):
				_pending_drop_zone_key = ""
				_submit_single_action(pid, int(_selection.actions[pref_zk]))
				return

	_pending_drop_zone_key = ""
	_selection.mode = "place"
	_hand_fan.set_targeting(true)
	_selection.selected.clear()
	_selection.picked_zones.clear()
	_sync_all_board_highlights(hl)
	var min_sel: int = int(payload.get("min_select", 1))
	var max_sel: int = int(payload.get("max_select", 1))
	var place_hint: String = (
		BackendBridge.format_ui_text("duel.prompt.place_many", {"min": min_sel, "max": max_sel})
		if multi_place
		else BackendBridge.ui_text("duel.prompt.place")
	)
	if missed_drop:
		place_hint = BackendBridge.ui_text("duel.prompt.place_adjust")
	elif not multi_place and payload.get("prompt_type") == "select_disfield":
		place_hint = BackendBridge.ui_text("duel.prompt.disable_zone")
	_hud.call("show_board_prompt_bar", pid, place_hint, multi_place, false, _selection.cancel_idx, false, BackendBridge.ui_text("duel.prompt.confirm"))


func _try_present_board_card_prompt(payload: Dictionary) -> bool:
	var choices: Array = payload.get("choices", [])
	var zone_map: Dictionary = {}
	var preselected_zones: Dictionary = {}
	var cancel_idx: int = -999
	var finish_idx: int = -999
	for item in choices:
		if not (item is Dictionary): continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		var act_idx: int = int(c.get("action_index", 0))
		if kind == "cancel":
			cancel_idx = act_idx
			continue
		if kind == "finish":
			if bool(c.get("finish", false)):
				finish_idx = act_idx
			else:
				cancel_idx = act_idx
			continue
		var zk: String = _parse_zone_key(c)
		if zk == "" or zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX") or zk.ends_with(":DECK") or zone_map.has(zk):
			return false
		zone_map[zk] = act_idx
		if kind == "unselect_card":
			preselected_zones[zk] = true

	if zone_map.is_empty():
		return false

	# 战阶拖拽直攻：若玩家拖到敌方某只怪兽格，直接零弹窗命中该攻击目标！
	var pid_pre: int = int(payload.get("prompt_id", 0))
	var multi_pre: bool = bool(payload.get("supports_multi_select", false))
	if not multi_pre and _pending_attack_target_zone != "" and zone_map.has(_pending_attack_target_zone):
		var picked_atk_idx: int = int(zone_map[_pending_attack_target_zone])
		_pending_attack_target_zone = ""
		_submit_single_action(pid_pre, picked_atk_idx)
		return true
	_pending_attack_target_zone = ""

	_selection.mode = "card"
	_hand_fan.set_targeting(true)
	_selection.actions = zone_map
	_selection.cancel_idx = cancel_idx
	_selection.finish_idx = finish_idx
	_selection.selected.clear()
	_selection.picked_zones.clear()

	var hl: Dictionary = {}
	for zk in zone_map.keys():
		var zstr := String(zk)
		if preselected_zones.has(zstr): _selection.picked_zones.append(zstr)
		hl[zstr] = "attack" if preselected_zones.has(zstr) else "select"
	_sync_all_board_highlights(hl)

	var pid: int = int(payload.get("prompt_id", 0))
	var multi: bool = bool(payload.get("supports_multi_select", false))
	var show_confirm := multi or finish_idx != -999
	var confirm_enabled := _can_confirm_board_select()
	var confirm_label: String = BackendBridge.ui_text("duel.prompt.finish") if finish_idx != -999 else BackendBridge.ui_text("duel.prompt.confirm")
	var hint: String = DuelLabels.sanitize_player_hint(String(payload.get("hint_text", BackendBridge.ui_text("duel.prompt.target"))))
	_hud.call("show_board_prompt_bar", pid, hint, show_confirm, confirm_enabled, cancel_idx, true, confirm_label)
	return true


func _present_modal_prompt(ptype: String, payload: Dictionary) -> void:
	var pid: int = int(payload.get("prompt_id", 0))
	var hint: String = DuelLabels.sanitize_player_hint(String(payload.get("hint_text", BackendBridge.ui_text("duel.prompt.action"))))
	var multi: bool = bool(payload.get("supports_multi_select", false))
	var min_sel: int = int(payload.get("min_select", 1))
	var max_sel: int = int(payload.get("max_select", 1))
	var choices: Array = payload.get("choices", [])

	# 1. MDPro3 SelectEffectYn: ONE featured card + explicit [发动效果] / [不发动] buttons!
	if ptype == "select_effect_yn" or ptype == "select_effectyn":
		var yes_item: Dictionary = {}
		var no_idx: int = -999
		for item in choices:
			if not (item is Dictionary): continue
			var c: Dictionary = item
			var k := String(c.get("kind", ""))
			if k == "no" or k == "cancel":
				no_idx = int(c.get("action_index", 1))
			elif yes_item.is_empty():
				yes_item = c
		if not yes_item.is_empty():
			var built := _build_modal_choice_item(yes_item, ptype)
			var zk := String(built.get("zone_key", ""))
			if zk != "":
				_sync_all_board_highlights({zk: "action"})
			var eff_txt := String(yes_item.get("effect_text", "")).strip_edges()
			var card_desc := String((built.get("detail", {}) as Dictionary).get("desc", "")).strip_edges()
			var ctx_body := ""
			if eff_txt != "" and card_desc != "" and not card_desc.begins_with(eff_txt):
				ctx_body = BackendBridge.format_ui_text("duel.prompt.effect_body", {"effect": eff_txt, "description": card_desc})
			elif eff_txt != "":
				ctx_body = eff_txt
			elif card_desc != "":
				ctx_body = card_desc
			else:
				ctx_body = hint
			var clean_title: String = BackendBridge.format_ui_text("duel.prompt.effect_question", {"card": String(built.get("label", BackendBridge.ui_text("duel.card.card")))})
			_hud.call("open_decision_modal_v2", pid, "effect_yn", ptype, clean_title, "", ctx_body, true, false, 1, 1, no_idx, BackendBridge.ui_text("duel.prompt.skip_effect"), -999, "", [built])
			return

	# 2. MDPro3 PopupDuelYesOrNo / YGOPro2 RMSshow_yesOrNo
	if ptype == "select_yes_no" or ptype == "select_yesno":
		var yes_c: Dictionary = {}
		var no_idx2: int = -999
		for item in choices:
			if not (item is Dictionary): continue
			var c: Dictionary = item
			var k := String(c.get("kind", ""))
			if k == "no" or k == "cancel":
				no_idx2 = int(c.get("action_index", 1))
			elif yes_c.is_empty():
				yes_c = c
		var yn_items: Array = []
		if not yes_c.is_empty():
			yn_items.append({"action_index": int(yes_c.get("action_index", 0)), "kind": "yes", "label": BackendBridge.ui_text("duel.prompt.yes"), "badge": "", "card_code": 0, "art_path": "", "hover_desc": "", "detail": {}})
		_hud.call("open_decision_modal_v2", pid, "yes_no", ptype, BackendBridge.ui_text("duel.prompt.effect_dialog"), "", hint, false, false, 1, 1, no_idx2, BackendBridge.ui_text("duel.prompt.no"), -999, "", yn_items)
		return

	# 3. MDPro3 PopupDuelPosition / YGOPro2 RMSshow_position (visual Attack / Defense / Set tiles!)
	if ptype == "select_position":
		var pos_items: Array = []
		for item in choices:
			if not (item is Dictionary): continue
			var c: Dictionary = item
			var position_tag := String(c.get("position", ""))
			var code := int(c.get("card_code", 0))
			var detail: Dictionary = BackendBridge.get_card_detail(code) if code > 0 else {}
			var pos_badge: String = BackendBridge.ui_text("duel.prompt.up_attack")
			var use_sleeve := false
			var rotate_90 := false
			if position_tag == "FaceDownDefence":
				pos_badge = BackendBridge.ui_text("duel.prompt.down_defense")
				use_sleeve = true
				rotate_90 = true
			elif position_tag == "FaceUpDefence":
				pos_badge = BackendBridge.ui_text("duel.prompt.up_defense")
				rotate_90 = true
			elif position_tag == "FaceDownAttack":
				pos_badge = BackendBridge.ui_text("duel.prompt.down_attack")
				use_sleeve = true
			pos_items.append({
				"action_index": int(c.get("action_index", 0)),
				"kind": "position",
				"position": position_tag,
				"label": String(detail.get("name", c.get("card_name", BackendBridge.ui_text("duel.card.monster")))),
				"badge": pos_badge,
				"card_code": code,
				"type": int(detail.get("type", c.get("type", 0))),
				"attribute": int(detail.get("attribute", c.get("attribute", 0))),
				"art_path": String(c.get("art_path", "")),
				"use_sleeve": use_sleeve,
				"rotate_90": rotate_90,
				"hover_desc": String(detail.get("desc", "")),
				"detail": detail,
			})
		_hud.call("open_decision_modal_v2", pid, "position", ptype, hint, "", "", true, false, 1, 1, -999, "", -999, "", pos_items)
		return

	# 4. General CardStrip vs OptionList routing (with P0 SelectSum / SortCard / SelectCounter / AnnounceCard Search!)
	var cancel_idx: int = -999
	var cancel_label: String = BackendBridge.ui_text("duel.prompt.cancel")
	var finish_idx: int = -999
	var finish_label: String = BackendBridge.ui_text("duel.prompt.finish")
	var sort_keep_default_idx: int = -999
	var modal_items: Array = []
	var has_card_art: bool = ptype in ["select_tribute", "select_unselect", "select_card", "select_chain"] or payload.has("sum_meta") or payload.has("counter_meta")

	for item in choices:
		if not (item is Dictionary): continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		var act_idx: int = int(c.get("action_index", 0))
		if kind == "sort_keep_default":
			sort_keep_default_idx = act_idx
			continue
		if kind == "pass_chain":
			cancel_idx = act_idx
			cancel_label = BackendBridge.ui_text("duel.prompt.skip_chain")
			continue
		if kind == "cancel":
			cancel_idx = act_idx
			cancel_label = BackendBridge.ui_text("duel.prompt.cancel")
			continue
		if kind == "finish":
			if bool(c.get("finish", false)):
				finish_idx = act_idx
				finish_label = BackendBridge.ui_text("duel.prompt.finish")
			else:
				cancel_idx = act_idx
				cancel_label = BackendBridge.ui_text("duel.prompt.cancel")
			continue

		var built := _build_modal_choice_item(c, ptype)
		if int(built.get("card_code", 0)) > 0:
			has_card_art = true
		modal_items.append(built)

	var supports_search: bool = bool(payload.get("supports_card_search", false))
	var has_sort_meta: bool = payload.has("sort_meta") and (payload.get("sort_meta") is Dictionary) and not modal_items.is_empty()
	var force_option_list := ptype in ["select_option", "announce_attrib", "announce_race", "announce_number"] or (ptype in ["sort_card", "sort_chain"] and not has_sort_meta)
	var modal_mode := "rps" if ptype == "rock_paper_scissors" else (
		"turn_order" if ptype == "select_turn_order" else (
			"card_strip" if (supports_search or has_sort_meta) else (
				"option_list" if (force_option_list or not has_card_art) else "card_strip"
			)
		)
	)
	var rps_recap := String(payload.get("rps_recap", ""))
	var short_title := DuelLabels.short_modal_title(ptype, hint)
	var sub_txt := ""
	if ptype == "select_chain":
		sub_txt = hint
	elif ptype == "select_unselect":
		sub_txt = BackendBridge.ui_text("duel.prompt.unselect_help")
	elif ptype == "select_sum":
		sub_txt = BackendBridge.ui_text("duel.prompt.sum_help")
	elif ptype == "select_tribute":
		sub_txt = BackendBridge.format_ui_text("duel.prompt.tribute_range", {"required": min_sel, "maximum": max_sel})
	elif multi:
		sub_txt = BackendBridge.format_ui_text("duel.prompt.card_range", {"min": min_sel, "max": max_sel})
	elif modal_mode == "card_strip":
		sub_txt = BackendBridge.ui_text("duel.prompt.card_help")
	else:
		sub_txt = BackendBridge.ui_text("duel.prompt.option_help")

	_hud.call("open_decision_modal_v2", pid, modal_mode, ptype, short_title, sub_txt, rps_recap, modal_mode == "card_strip", multi, min_sel, max_sel, cancel_idx, cancel_label, finish_idx, finish_label, modal_items)

	var extras: Dictionary = {}
	if payload.has("sum_meta") and payload.get("sum_meta") is Dictionary:
		extras["sum_meta"] = payload.get("sum_meta")
	if has_sort_meta:
		extras["sort_meta"] = payload.get("sort_meta")
		extras["sort_keep_default_idx"] = sort_keep_default_idx
	if payload.has("counter_meta") and payload.get("counter_meta") is Dictionary:
		extras["counter_meta"] = payload.get("counter_meta")
	if supports_search:
		extras["supports_card_search"] = true
	if not extras.is_empty():
		_hud.call("configure_modal_extras", extras)


func _on_announce_search_changed(query: String) -> void:
	if _current_prompt.is_empty() or not bool(_current_prompt.get("supports_card_search", false)):
		return
	var raw_results: Array = BackendBridge.search_announce_cards(query, 48)
	var built_items: Array = []
	for item in raw_results:
		if item is Dictionary:
			built_items.append(_build_modal_choice_item(item as Dictionary, "announce_card"))
	_hud.call("update_modal_choices", built_items)


func _build_modal_choice_item(c: Dictionary, ptype: String) -> Dictionary:
	var kind: String = String(c.get("kind", ""))
	var act_idx: int = int(c.get("action_index", 0))
	var code: int = int(c.get("card_code", 0))
	var zone_raw: String = String(c.get("zone", ""))
	var is_opponent: bool = bool(c.get("is_opponent", zone_raw.begins_with("1:")))
	var detail: Dictionary = BackendBridge.get_card_detail(code).duplicate() if code > 0 else {}
	if not detail.is_empty() and zone_raw != "":
		if not detail.has("location") or String(detail.get("location", "")) == "":
			detail["location"] = zone_raw.to_lower()
		if not detail.has("side") or String(detail.get("side", "")) == "":
			detail["side"] = "opponent" if is_opponent else "self"
	var ctype: int = int(detail.get("type", c.get("type", 0)))
	var attr: int = int(detail.get("attribute", c.get("attribute", 0)))
	var lvl: int = int(detail.get("level", c.get("level", 0)))
	var sum_v1: int = int(c.get("sum_val1", 0))
	var sum_v2: int = int(c.get("sum_val2", 0))
	var max_cnt: int = int(c.get("max_counters", 0))

	var card_name: String = String(detail.get("name", ""))
	if card_name == "" or card_name.begins_with("Card #"):
		var fallback_n := String(c.get("card_name", ""))
		if fallback_n != "":
			card_name = fallback_n
	if card_name == "":
		card_name = String(c.get("label", ""))
	var clean_label: String = card_name if (code > 0 and ptype != "select_option") else String(c.get("label", "")).strip_edges()

	var eff_text := String(c.get("effect_text", "")).strip_edges()
	var desc_clean := String(detail.get("desc", "")).strip_edges()
	var hover_txt: String = (BackendBridge.format_ui_text("duel.prompt.hover", {
		"name": card_name,
		"effect": (" — " + eff_text) if eff_text != "" else "",
		"description": desc_clean,
	})) if desc_clean != "" else clean_label

	var stat_line := ""
	if ptype == "select_sum" and (sum_v1 > 0 or sum_v2 > 0):
		stat_line = (BackendBridge.format_ui_text("duel.prompt.dual_sum", {"first": sum_v1, "second": sum_v2})) if (sum_v2 > 0 and sum_v2 != sum_v1) else (BackendBridge.format_ui_text("duel.prompt.sum", {
			"value": sum_v1,
		}))
	elif ptype == "select_tribute" and int(c.get("tribute_weight", 1)) > 1:
		stat_line = BackendBridge.format_ui_text("duel.prompt.tribute_value", {"weight": c.tribute_weight})
	elif ptype == "select_counter" and max_cnt > 0:
		stat_line = BackendBridge.format_ui_text("duel.prompt.available_counters", {"count": max_cnt})
	elif code > 0:
		if (ctype & 0x1) != 0:
			var atk := int(c.get("attack", detail.get("attack", 0)))
			var def_v := int(c.get("defense", detail.get("defense", 0)))
			var atk_s := "?" if atk < 0 else str(atk)
			var def_s := "?" if def_v < 0 else str(def_v)
			if (ctype & 0x4000000) != 0:
				stat_line = BackendBridge.format_ui_text("duel.prompt.link_stats", {"link": lvl, "attack": atk_s})
			else:
				var star := "☆" if (ctype & 0x800000) != 0 else "★"
				stat_line = BackendBridge.format_ui_text("duel.prompt.monster_stats", {"star": star, "level": lvl, "attack": atk_s, "defense": def_s})
		elif (ctype & 0x2) != 0:
			stat_line = BackendBridge.ui_text("duel.card.spell")
		elif (ctype & 0x4) != 0:
			stat_line = BackendBridge.ui_text("duel.card.trap")

	var short_eff := String(c.get("short_effect", "")).strip_edges()
	if ptype == "select_chain" and short_eff == "" and int(c.get("effect_description", 0)) > 0 and eff_text != "":
		short_eff = eff_text.substr(0, 26) + ("…" if eff_text.length() > 26 else "")

	var zk := _parse_zone_key(c)
	return {
		"action_index": act_idx,
		"kind": kind,
		"label": clean_label,
		"badge": DuelLabels.zone_badge(kind, zone_raw, is_opponent),
		"card_code": code,
		"type": ctype,
		"attribute": attr,
		"art_path": String(c.get("art_path", "")),
		"hover_desc": hover_txt,
		"detail": detail,
		"is_opponent": is_opponent,
		"pre_selected": kind == "unselect_card",
		"zone_key": zk,
		"stat_line": stat_line,
		"sum_val1": sum_v1,
		"sum_val2": sum_v2,
		"max_counters": max_cnt,
		"tribute_weight": int(c.get("tribute_weight", 1)),
		"short_effect": short_eff,
	}


func _on_prompt_hover_zone_changed(zone_key: String) -> void:
	if zone_key == "":
		_sync_all_board_highlights({})
	else:
		_sync_all_board_highlights({zone_key: "attack"})


func _submit_single_action(prompt_id: int, action_index: int) -> void:
	if prompt_id <= 0 or prompt_id != _current_prompt.get("prompt_id") or action_index == -999:
		return
	_clear_prompt_ui()
	BackendBridge.submit_duel_action(prompt_id, action_index, _session_id)


func _submit_multi_action(prompt_id: int, indices: Array) -> void:
	if prompt_id <= 0 or prompt_id != _current_prompt.get("prompt_id"):
		return
	_clear_prompt_ui()
	BackendBridge.submit_duel_multi_action(prompt_id, indices, _session_id)


func _clear_prompt_ui() -> void:
	_spirit_panel.close_panel()
	_hover_actions.reset(_hud, _hand_fan)
	_current_prompt = {}
	_idle_actions_by_hand.clear()
	_idle_actions_by_zone.clear()
	_idle_zone_highlights.clear()
	_phase_transitions.clear()
	_pointer.reset()
	_selection.reset()
	_targets.show_targets(_active_board(), [])
	_hand_fan.set_targeting(false)
	_last_click_target = ""
	_last_click_time_ms = 0
	_board_touch = -1
	_hud.call("clear_all_prompts")
	_hud.call("sync_pile_actionable", false, false, false)
	_hand_fan.cancel_active_drag()
	_hand_fan.set_actionable_hand_sequences({})
	_attack_drag_zone = ""
	_hand_fan.set_attack_arrow(false, Vector2.ZERO, Vector2.ZERO)
	_board_3d.call("set_attack_drag", false, "", Vector2.ZERO)
	_board_2d.call("set_attack_drag", false, "", Vector2.ZERO)
	_board_3d.set_drag_hover_zone("", false, false, {})
	_board_2d.set_drag_hover_zone("", false, false, {})
	_sync_all_board_highlights({})


# ---------------- 5. 检视器、墓地与日志工具 ----------------

func _show_card_in_inspector(card_data: Dictionary) -> void:
	if card_data.is_empty():
		return
	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) and code <= 0
	if is_hidden:
		_hud.call("update_inspected_card", BackendBridge.ui_text("duel.card.hidden"), BackendBridge.ui_text("duel.card.unrevealed"), BackendBridge.ui_text("duel.card.hidden_help"), CardTextureCache.get_sleeve_texture())
		return

	var full: Dictionary = card_data
	if not full.has("desc") or String(full.get("desc", "")) == "":
		full = BackendBridge.get_card_detail(code)

	var ctype: int = int(card_data.get("type", 0))
	if ctype == 0:
		ctype = int(full.get("type", 0))
	var attr: int = int(card_data.get("attribute", 0))
	if attr == 0:
		attr = int(full.get("attribute", 0))
	var race: int = int(card_data.get("race", 0))
	if race == 0:
		race = int(full.get("race", 0))
	var art_path: String = String(card_data.get("art_path", full.get("art_path", "")))
	var tex: Texture2D = CardTextureCache.get_card_art(code, art_path, ctype, attr)
	var pos_str: String = String(card_data.get("position", "")).to_lower()
	var loc_str: String = String(card_data.get("location", "")).to_lower()
	var is_on_field: bool = loc_str.contains("monster") or loc_str.contains("spell") or loc_str.contains("field")
	var is_facedown_field: bool = is_on_field and pos_str.contains("down")
	var title_str: String = String(full.get("name", card_data.get("name", "")))

	var meta_str: String = BackendBridge.card_metadata(ctype, attr, race, card_data, full)
	var stat_badge: String = ""
	var stat_trend: int = 0
	var atk_text: String = ""
	var atk_trend: int = 0
	var def_text: String = ""
	var def_trend: int = 0
	var ov: int = int(card_data.get("overlay_count", 0))
	if (ctype & 0x1) != 0:
		var atk: int = int(card_data.get("attack", full.get("attack", 0)))
		var def_v: int = int(card_data.get("defense", full.get("defense", 0)))
		var base_atk: int = int(card_data.get("base_attack", full.get("attack", atk)))
		var base_def: int = int(card_data.get("base_defense", full.get("defense", def_v)))
		var is_link: bool = (ctype & 0x4000000) != 0
		var atk_val_s := "?" if atk < 0 else str(atk)
		var def_val_s := "?" if def_v < 0 else str(def_v)
		stat_badge = (BackendBridge.format_ui_text("duel.card.attack", {"attack": atk_val_s})) if is_link else (BackendBridge.format_ui_text("duel.card.stats", {
			"attack": atk_val_s,
			"defense": def_val_s,
		}))
		if ov > 0:
			stat_badge += BackendBridge.format_ui_text("duel.card.materials", {"count": ov})
		if atk < 0:
			atk_trend = 0
			atk_text = "ATK ?"
		elif base_atk < 0:
			atk_trend = 0
			atk_text = BackendBridge.format_ui_text("duel.card.attack_unknown", {"attack": atk})
		else:
			var atk_delta: int = atk - base_atk
			if atk_delta > 0:
				atk_trend = 1
				atk_text = BackendBridge.format_ui_text("duel.card.attack_up", {"attack": atk, "amount": atk_delta})
			elif atk_delta < 0:
				atk_trend = -1
				atk_text = BackendBridge.format_ui_text("duel.card.attack_down", {"attack": atk, "amount": -atk_delta})
			else:
				atk_text = BackendBridge.format_ui_text("duel.card.attack", {"attack": atk})

		if not is_link:
			if def_v < 0:
				def_trend = 0
				def_text = "DEF ?"
			elif base_def < 0:
				def_trend = 0
				def_text = BackendBridge.format_ui_text("duel.card.defense_unknown", {"defense": def_v})
			else:
				var def_delta: int = def_v - base_def
				if def_delta > 0:
					def_trend = 1
					def_text = BackendBridge.format_ui_text("duel.card.defense_up", {"defense": def_v, "amount": def_delta})
				elif def_delta < 0:
					def_trend = -1
					def_text = BackendBridge.format_ui_text("duel.card.defense_down", {"defense": def_v, "amount": -def_delta})
				else:
					def_text = BackendBridge.format_ui_text("duel.card.defense", {"defense": def_v})

		if atk_trend > 0 or (not is_link and def_trend > 0):
			stat_trend = 1
		elif atk_trend < 0 or (not is_link and def_trend < 0):
			stat_trend = -1

	_hud.call("update_inspected_card_rich", title_str, meta_str, stat_badge, stat_trend, String(full.get("desc", "")), tex, ctype)

	var lvl_val: int = int(card_data.get("level", full.get("level", 0)))
	var base_lvl_val: int = int(card_data.get("base_level", full.get("level", lvl_val)))
	var link_mk: int = int(card_data.get("link_marker", full.get("link_marker", 0)))
	var l_sc: int = int(card_data.get("l_scale", full.get("l_scale", 0)))
	var r_sc: int = int(card_data.get("r_scale", full.get("r_scale", 0)))
	var g_lbl: String = String(full.get("gender_label", BackendBridge.ui_text("duel.players.genderless"))) if (ctype & 0x1) != 0 else ""
	if (ctype & 0x1) != 0 and g_lbl == "":
		g_lbl = BackendBridge.ui_text("duel.players.genderless")
	var loc_badge: String = DuelLabels.inspector_location_badge(card_data, loc_str)
	_hud.call(
		"update_inspected_card_structured",
		code, attr, race, lvl_val, base_lvl_val, link_mk, l_sc, r_sc, ov, g_lbl, loc_badge, is_facedown_field
	)

	# P1 检视器战术强化：独立 ATK/DEF 升降色、效果无效红条、指示物汇总、可点击超量素材芯片
	var is_disabled: bool = bool(card_data.get("is_disabled", false))
	var counter_parts := PackedStringArray()
	var raw_counters: Variant = card_data.get("counters", [])
	if raw_counters is Array:
		for cv_item in (raw_counters as Array):
			if cv_item is Dictionary:
				var clbl: String = String((cv_item as Dictionary).get("label", ""))
				if clbl != "":
					counter_parts.append(clbl)
	var counters_summary: String = " · ".join(counter_parts)
	if counters_summary == "":
		var c_tot: int = int(card_data.get("counter_total", 0))
		if c_tot > 0:
			counters_summary = BackendBridge.format_ui_text("duel.card.counters", {"count": c_tot})
	var raw_overlays: Variant = card_data.get("overlay_cards", [])
	var overlay_cards: Array = raw_overlays as Array if raw_overlays is Array else []
	var treated_as_name: String = String(card_data.get("treated_as_name", ""))
	_hud.call("update_inspected_card_tactical", atk_text, atk_trend, def_text, def_trend, is_disabled, counters_summary, overlay_cards, treated_as_name)
	if not _suppress_inspect_history and code > 0:
		_hud.call("push_inspect_history", card_data)


func _populate_pile(zone_key: String, open_modal: bool = true) -> void:
	var is_self: bool = zone_key.begins_with("self:")
	var side_dict: Dictionary = _latest_snapshot.get("self" if is_self else "opponent", {})
	var prefix: String = BackendBridge.ui_text("duel.players.self") if is_self else BackendBridge.ui_text("duel.players.opponent")
	if zone_key.ends_with(":GY"):
		var cnt: int = int(side_dict.get("grave_count", 0))
		_hud.call("open_pile_viewer", zone_key, BackendBridge.format_ui_text("duel.piles.grave", {
			"side": prefix,
			"count": cnt,
		}), BackendBridge.ui_text("duel.piles.grave_hint"), side_dict.get("graveyard", []), open_modal)
	elif zone_key.ends_with(":BAN"):
		var cnt: int = int(side_dict.get("banished_count", 0))
		_hud.call("open_pile_viewer", zone_key, BackendBridge.format_ui_text("duel.piles.removed", {
			"side": prefix,
			"count": cnt,
		}), BackendBridge.ui_text("duel.piles.removed_hint"), side_dict.get("banished", []), open_modal)
	elif zone_key == "self:DECK":
		var cnt: int = int(side_dict.get("deck_count", 0))
		_hud.call("open_pile_viewer", zone_key, BackendBridge.format_ui_text("duel.piles.deck", {
			"count": cnt,
		}), BackendBridge.ui_text("duel.piles.deck_hint"), side_dict.get("deck", []), open_modal)
	else:
		var cnt: int = int(side_dict.get("extra_count", 0))
		var sub: String = BackendBridge.ui_text("duel.piles.extra_hint") if is_self else BackendBridge.ui_text("duel.piles.opponent_extra_hint")
		_hud.call("open_pile_viewer", zone_key, BackendBridge.format_ui_text("duel.piles.extra", {"side": prefix, "count": cnt}), sub, side_dict.get("known_extra", []), open_modal)


func _append_log(side: String, card_data: Dictionary, summary: String, zone_tag: String) -> void:
	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) or code <= 0
	var cname: String = "" if is_hidden else String(card_data.get("name", ""))
	var tex: Texture2D = null if is_hidden else CardTextureCache.get_card_art(code, String(card_data.get("art_path", "")), int(card_data.get("type", 0)), int(card_data.get("attribute", 0)))
	_hud.call("append_log_entry", side, cname, summary, DuelLabels.log_zone_tag(zone_tag), tex, card_data)


func _parse_zone_key(choice: Dictionary) -> String:
	var zone_raw := String(choice.get("zone", ""))
	if zone_raw == "": return ""
	var opponent := bool(choice.get("is_opponent", zone_raw.begins_with("1:")))
	var side_prefix: String = "oppo" if opponent else "self"
	# 敌我由后端提供，前端只把区域标识映射到棋盘格。
	var body: String = zone_raw
	if zone_raw.contains("."):
		body = zone_raw.get_slice(".", 1)
	elif zone_raw.begins_with("0:") or zone_raw.begins_with("1:"):
		body = zone_raw.substr(2)

	var seq: int = _extract_bracket_index(body)
	if body.begins_with("MonsterZone["):
		if seq < 0 or seq > 6: return ""
		if seq >= 0 and seq <= 4: return "%s:M%d" % [side_prefix, seq + 1]
		if side_prefix == "self": return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
		return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"
	if body.begins_with("SpellZone["):
		if seq < 0 or seq > 5: return ""
		return ("%s:F" % side_prefix) if seq == 5 else ("%s:S%d" % [side_prefix, seq + 1])
	if body.begins_with("Grave"): return "%s:GY" % side_prefix
	if body.begins_with("Removed"): return "%s:BAN" % side_prefix
	if body.begins_with("Extra"): return "%s:EX" % side_prefix
	if body.begins_with("Deck"): return "%s:DECK" % side_prefix
	return ""


func _extract_bracket_index(s: String) -> int:
	var lb: int = s.find("[")
	var rb: int = s.find("]")
	if lb >= 0 and rb > lb + 1:
		return int(s.substr(lb + 1, rb - lb - 1))
	return 0


func _sync_field_spell_mat(snap: Dictionary) -> void:
	var best_path := ""
	for side_key in ["self", "opponent"]:
		var side_dict: Dictionary = snap.get(side_key, {}) if snap.get(side_key, {}) is Dictionary else {}
		for s in side_dict.get("spells", []):
			if not (s is Dictionary):
				continue
			var sd: Dictionary = s
			if int(sd.get("sequence", -1)) != 5:
				continue
			if bool(sd.get("is_hidden", false)) or String(sd.get("position", "")).to_lower().contains("down"):
				continue
			var fpath := String(sd.get("field_art_path", ""))
			if fpath != "":
				best_path = fpath
				break
		if best_path != "":
			break
	if best_path == _active_field_art_path:
		return
	_active_field_art_path = best_path
	var tex: Texture2D = CardTextureCache.load_external_texture(best_path) if best_path != "" else null
	_board_3d.apply_field_spell_texture(tex)
