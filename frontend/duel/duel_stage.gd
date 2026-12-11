extends Node
## DuelStage — 组件化决斗舞台编排器（连接 BackendBridge ↔ DuelBoard3D 子场景 ↔ HandCardFan Control ↔ DuelHud/Vn EgoGui Control）

const DUEL_AUDIO_SCRIPT := preload("res://frontend/duel/components/duel_audio_player.gd")
const EFFECT_OVERLAY_SCRIPT := preload("res://frontend/duel/components/duel_effect_activate_overlay.gd")
const SUMMON_OVERLAY_SCRIPT := preload("res://frontend/duel/components/duel_summon_name_overlay.gd")

@onready var _board_3d: DuelBoard3D = $DuelBoard3D
@onready var _board_2d: DuelBoard2D = $UILayer/DuelBoard2D
@onready var _hand_fan: HandCardFan = $UILayer/HandCardFan
@onready var _hud: Control = $UILayer/DuelHudEgoUiHost
@onready var _vn: Control = $UILayer/DuelVnEgoUiHost
@onready var _deck_editor: Control = $UILayer/DeckEditorOverlay

var _audio: DuelAudioPlayer = null
var _effect_overlay: DuelEffectActivateOverlay = null
var _summon_overlay: DuelSummonNameOverlay = null
var _active_field_art_path: String = ""
var _solitaire_active: bool = false
var _solitaire_return_to_main: bool = false
var _solitaire_deck_id: String = ""
var _solitaire_no_shuffle: bool = false
var _solitaire_start_hand: int = 5
var _solitaire_go_first: bool = true
var _is_match_mode: bool = false
var _is_2d_view: bool = false

var _latest_snapshot: Dictionary = {}
var _current_prompt: Dictionary = {}
var _idle_actions_by_hand: Dictionary = {}
var _idle_actions_by_zone: Dictionary = {}
var _idle_zone_highlights: Dictionary = {}
var _phase_transitions: Dictionary = {}
var _pending_drop_zone_key: String = ""
var _pending_attack_target_zone: String = ""

var _board_select_mode: String = ""
var _board_select_actions_by_zone: Dictionary = {}
var _board_select_cancel_idx: int = -999
var _board_select_finish_idx: int = -999
var _board_select_picked_zones: Array[String] = []
var _multi_selected_indices: Array[int] = []

var _event_queue: Array[Dictionary] = []
var _step_wait_remaining: float = 0.0
var _cinematic_lock_remaining: float = 0.0
var _pending_ack_seq_id: int = 0
var _hand_duck_tween: Tween = null
var _is_paused: bool = false
var _speed_mult: float = 1.0
var _chain_mode: String = "auto"

var _self_name: String = "决斗者"
var _player_gender: String = "male"
var _turn_timer_seconds: int = 0
var _is_tag_mode: bool = false
var _ocg_engine: String = "native"
var _partner_name: String = "搭档 · 艾莉娅"
var _has_external_era_script: bool = false
var _opp_name: String = "试作型决斗机 · 雷欧"
var _opp2_name: String = "凯尔 (WindBot)"
var _self_lp: int = 8000
var _opp_lp: int = 8000
var _aria_favor: int = 50
var _current_turn: int = 1
var _current_phase: String = "Main1"
var _is_self_turn: bool = true
var _prev_self_hand_codes: Array[int] = []
var _prev_opp_hand_count: int = 0
var _last_hud_sync_sig: String = ""

# MDPro3 interaction state: Battle drag-to-attack, double-click quick play, RMB chain suppress
var _attack_drag_zone: String = ""
var _attack_drag_start: Vector2 = Vector2.ZERO
var _rmb_chain_holding: bool = false
var _saved_chain_mode: String = "auto"
var _last_click_time_ms: int = 0
var _last_click_target: String = ""
var _awaiting_android_storage_permission: bool = false

# P1: YGOPro2-inspired pacing & zero-friction ergonomics
var _summon_cutin_mode: String = "ace"
var _smart_auto_select: bool = true
var _auto_place_zone: bool = false
var _key_chain_holding: int = 0  # 0 = none, KEY_A = force ON, KEY_S = force OFF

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
var _duel_result_recorded: bool = false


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

	_wire_signals()
	_load_catalog_and_decks()
	call_deferred("_start_initial_duel_from_router")
	call_deferred("_schedule_android_startup_storage_permission")


func _start_initial_duel_from_router() -> void:
	var launch: Dictionary = SceneRouter.consume_pending_duel_launch()
	if bool(launch.get("solitaire", false)):
		var s_deck: String = String(launch.get("deck_id", ""))
		if s_deck != "":
			_hud.call("select_player_deck_by_id", s_deck)
		_solitaire_active = true
		_solitaire_return_to_main = bool(launch.get("return_to_main", true))
		_return_to_world_on_exit = bool(launch.get("return_to_world", false))
		_solitaire_deck_id = s_deck
		_solitaire_no_shuffle = bool(launch.get("no_shuffle", false))
		_solitaire_start_hand = clampi(int(launch.get("start_hand", 5)), 1, 15)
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
		var opp_n: String = String(launch.get("opponent_name", "星轨天穹塔守卫"))
		if opp_n != "":
			_opp_name = opp_n
		BackendBridge.start_dungeon_duel(dungeon_node_id)
		return

	var mode_key: String = String(launch.get("mode_key", ""))
	if mode_key in ["single_1v1", "match_bo3", "tag_2v2"]:
		_is_tag_mode = (mode_key == "tag_2v2")
		_is_match_mode = (mode_key == "match_bo3")
		_hud.call("set_duel_mode_setting", _is_tag_mode)
		_hud.call("set_match_mode_setting", _is_match_mode)
		BackendBridge.set_duel_mode(mode_key)

	var p_deck: String = String(launch.get("player_deck_id", ""))
	var b_deck: String = String(launch.get("bot_deck_id", ""))
	var pt_deck: String = String(launch.get("partner_deck_id", ""))
	var b2_deck: String = String(launch.get("opp2_deck_id", ""))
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
	_hud.call("flash_step_banner", "✦ 工作台 3D 决斗实测 · 触发 @EVENT(\"%s\")" % event_name, 2.4)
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
		# 防止 Alt-Tab 切出窗口时按住 A/S/右键 导致时点覆盖卡死
		if _rmb_chain_holding or _key_chain_holding != 0:
			_rmb_chain_holding = false
			_key_chain_holding = 0
			_chain_mode = _saved_chain_mode
			BackendBridge.set_chain_mode(_chain_mode)
			if _hud != null:
				_hud.call("set_chain_hold_override", "")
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
					_hud.call("flash_step_banner", "✦ 已获得所有文件访问权限，正在后台加载 YGOMobile 卡库与卡图...", 2.4)
				if not bool(BackendBridge.has_external_data_mounted()) and not bool(BackendBridge.is_external_data_loading()):
					BackendBridge.call_deferred("reload_external_data")
			elif not has_perm and _awaiting_android_storage_permission and _hud != null:
				_hud.call("open_android_permission_modal", "尚未检测到权限开启：请点击下方【立即授予文件权限】打开系统开关，开启后返回即可自动读取 YGOMobile。")


func _is_deck_editor_open() -> bool:
	return _deck_editor != null and _deck_editor.visible


func _return_to_main_menu() -> void:
	BackendBridge.stop_duel()
	_clear_prompt_ui()
	_event_queue.clear()
	if _return_to_world_on_exit:
		if not _duel_result_recorded:
			SceneRouter.cancel_pending_friendly_world_duel()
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
	_solitaire_start_hand = clampi(start_hand, 1, 15)
	_solitaire_go_first = go_first
	_hud.visible = true
	_hand_fan.set_input_blocked(false)
	_hud.call("set_solitaire_hand_test", true)
	call_deferred("_launch_solitaire_duel", _solitaire_no_shuffle, _solitaire_start_hand, _solitaire_go_first, "")


func _return_from_solitaire_to_deck_editor() -> void:
	if _solitaire_return_to_main:
		_return_to_main_menu()
		return
	_solitaire_active = false
	_hud.call("set_solitaire_hand_test", false)
	BackendBridge.stop_duel()
	_clear_prompt_ui()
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


func _launch_solitaire_duel(no_shuffle: bool, start_hand: int, go_first: bool, deck_id: String = "") -> void:
	_clear_prompt_ui()
	_hud.call("hide_duel_result")
	_hud.call("clear_chain_solve")
	_hud.call("clear_rps_result")
	_hud.call("set_flank_orbs_hidden", false)
	_hud.call("set_turn_timer_ui", 0)
	_is_tag_mode = false
	_ocg_engine = String(_hud.call("get_ocg_engine_setting"))
	_hud.call("set_active_ocg_engine", _ocg_engine)
	if _effect_overlay != null:
		_effect_overlay.clear_effect_activation()
	if _summon_overlay != null:
		_summon_overlay.clear_summon_showcase()
	_event_queue.clear()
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
	_self_lp = 8000
	_opp_lp = 8000
	_current_turn = 1
	_current_phase = "Main1"
	_active_field_art_path = ""
	_board_3d.apply_field_spell_texture(null)
	_hud.call("sync_tag_state", false, 8000, _partner_name, "木桩标靶 (单人试手)", _opp2_name, true, "self", 0, _self_name, "")
	if _audio != null:
		_audio.play_bgm("duel")
	var mode_tag := "不洗牌" if no_shuffle else "随机洗牌"
	var order_tag := "先攻" if go_first else "后攻"
	_hud.call("flash_step_banner", "✦ 单人展开试手（%s · %s · 起手%d张）" % [mode_tag, order_tag, start_hand], 2.2)

	var sol_opts: Dictionary = {
		"player_name": _self_name,
		"player_gender": _player_gender,
		"no_shuffle_deck": no_shuffle,
		"start_hand": start_hand,
		"start_lp": 8000,
		"solitaire_go_first": go_first,
		"ocg_engine": _ocg_engine,
	}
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
	_hud.call("flash_step_banner", "✦ 换备已完成，正在进入 Match 下一局...", 1.8)


func _handle_cancel_or_back(open_settings_if_idle: bool = false) -> bool:
	## 统一的取消/返回层级（ESC、鼠标右键、手柄 B、安卓物理返回键共用一套优先级栈）：
	## 卡组编辑器 -> 原生输入框失焦 -> 二次确认框 -> 许可详情/设置选择器/设置 -> 卡图灯箱 -> Android权限 -> 结算 -> 翻牌确认 -> 右键菜单/阶段切换 -> 弹窗取消/退出偷看 -> 棋盘选卡取消 -> 区域查看器 -> 战报 -> 详情抽屉
	if _is_deck_editor_open():
		if _deck_editor.has_method("handle_back_action"):
			_deck_editor.call("handle_back_action")
		return true
	if _hud == null:
		return false
	if bool(_hud.call("is_android_permission_modal_open")):
		_awaiting_android_storage_permission = false
	if _hud.has_method("handle_back_action") and bool(_hud.call("handle_back_action")):
		return true
	if _board_select_mode != "" and _board_select_cancel_idx != -999:
		_submit_single_action(int(_current_prompt.get("prompt_id", 0)), _board_select_cancel_idx)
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


func _process(delta: float) -> void:
	var deck_ed_open: bool = _is_deck_editor_open()
	var vn_active: bool = bool(_vn.call("is_vn_active"))
	var modal_active: bool = deck_ed_open or bool(_hud.call("is_any_modal_open")) or bool(_hud.call("is_context_or_phase_open"))
	_hand_fan.set_input_blocked(vn_active or modal_active)
	if deck_ed_open:
		return

	var hud_sig: String = "%s|%d|%s|%d|%d|%d|%s|%s|%s|%s|%s" % [
		_self_name, _self_lp, _opp_name, _opp_lp, _aria_favor,
		_current_turn, _current_phase, str(_is_self_turn),
		_chain_mode, str(_is_paused), str(_speed_mult > 1.5),
	]
	if hud_sig != _last_hud_sync_sig:
		_last_hud_sync_sig = hud_sig
		_hud.call(
			"sync_hud_state",
			_self_name, _self_lp, _opp_name, _opp_lp, _aria_favor,
			_current_turn, _current_phase, _is_self_turn,
			_chain_mode, _is_paused, _speed_mult > 1.5
		)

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


func _unhandled_input(event: InputEvent) -> void:
	if _is_deck_editor_open():
		return
	# Always honor RMB / A / S hold release & attack-drag release even if cursor moved over HUD
	if event is InputEventMouseButton and not event.pressed:
		var mb_up := event as InputEventMouseButton
		if mb_up.button_index == MOUSE_BUTTON_RIGHT and _rmb_chain_holding:
			_rmb_chain_holding = false
			if _key_chain_holding == 0:
				_chain_mode = _saved_chain_mode
				BackendBridge.set_chain_mode(_chain_mode)
				_hud.call("set_chain_hold_override", "")
		elif mb_up.button_index == MOUSE_BUTTON_LEFT and _attack_drag_zone != "":
			_finish_attack_drag(mb_up.position)
			return
	elif event is InputEventKey and not event.pressed and _key_chain_holding != 0:
		var kc_up := (event as InputEventKey).keycode
		if kc_up == _key_chain_holding:
			_key_chain_holding = 0
			if _rmb_chain_holding:
				BackendBridge.set_chain_mode("off")
				_hud.call("set_chain_hold_override", "OFF(按住)")
			else:
				_chain_mode = _saved_chain_mode
				BackendBridge.set_chain_mode(_chain_mode)
				_hud.call("set_chain_hold_override", "")

	if bool(_vn.call("is_vn_active")) or _hand_fan.is_dragging():
		return

	if event is InputEventKey and event.pressed and not event.echo:
		var kc := (event as InputEventKey).keycode
		if bool(_hud.call("is_reveal_hold_active")) and (kc == KEY_ENTER or kc == KEY_KP_ENTER or kc == KEY_SPACE or kc == KEY_ESCAPE):
			_hud.call("dismiss_reveal_toast")
			return
		if kc == KEY_ESCAPE:
			_handle_cancel_or_back(false)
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
				KEY_A:
					if _key_chain_holding != KEY_A:
						if not _rmb_chain_holding and _key_chain_holding == 0:
							_saved_chain_mode = _chain_mode
						_key_chain_holding = KEY_A
						BackendBridge.set_chain_mode("on")
						_hud.call("set_chain_hold_override", "ON(按住A)")
					return
				KEY_S:
					if _key_chain_holding != KEY_S:
						if not _rmb_chain_holding and _key_chain_holding == 0:
							_saved_chain_mode = _chain_mode
						_key_chain_holding = KEY_S
						BackendBridge.set_chain_mode("off")
						_hud.call("set_chain_hold_override", "OFF(按住S)")
					return
				KEY_V:
					_set_view_mode_2d(not _is_2d_view)
					return
				KEY_H:
					var next_rel := not _board_3d.is_monster_relief_enabled()
					_board_3d.set_monster_relief_enabled(next_rel)
					_hud.call("flash_step_banner", "✦ 怪兽立体浮雕投影：%s [H]" % ("已开启" if next_rel else "已关闭"), 1.4)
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
				KEY_P:
					_trigger_quick_next_phase()
					return
				KEY_F5:
					var reload_res: Dictionary = BackendBridge.reload_external_project()
					if bool(reload_res.get("success", false)):
						_hud.call("flash_step_banner", "✦ 手动热载完成：脚本 %d · 数据 %d · 本地化 %d(%d zip) · 模组 %d" % [
							int(reload_res.get("scripts_count", 0)),
							int(reload_res.get("data_count", 0)),
							int(reload_res.get("localization_count", 0)),
							int(reload_res.get("localization_zip_count", 0)),
							int(reload_res.get("mods_count", 0)),
						], 2.0)
					else:
						_hud.call("flash_step_banner", "热载失败（已回滚旧脚本）：%s" % String(reload_res.get("error", "")), 2.8)
					return
				KEY_SPACE:
					_on_hud_action("toggle_pause")
					return

	if event is InputEventMouseMotion and _attack_drag_zone != "":
		var mm_atk := event as InputEventMouseMotion
		var from_pt: Vector2 = _active_board().call("get_zone_screen_pos", _attack_drag_zone)
		_hand_fan.set_attack_arrow(true, from_pt, mm_atk.position)
		return

	# P1 YGOPro2 快捷右键全局逻辑（优先级高于 HUD 鼠标捕获）：
	# 1. 多选/排序/凑和/棋盘选卡已满足提交条件时，右键直接确认提交；
	# 2. 否则逐级取消/关闭弹窗/菜单；
	# 3. 空闲时按住右键临时抑制时点 (OFF 按住)
	if event is InputEventMouseButton and event.pressed and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_RIGHT:
		if _board_select_mode == "card" and _can_confirm_board_select():
			_on_hud_action("board_confirm")
			return
		if bool(_hud.call("can_confirm_current_modal")):
			if bool(_hud.call("trigger_modal_confirm")):
				return
		if _handle_cancel_or_back(false):
			return
		if not _rmb_chain_holding and _chain_mode != "off":
			if _key_chain_holding == 0:
				_saved_chain_mode = _chain_mode
			_rmb_chain_holding = true
			BackendBridge.set_chain_mode("off")
			_hud.call("set_chain_hold_override", "OFF(按住)")
		return

	var ev_pos := Vector2(-9999.0, -9999.0)
	var has_ev_pos := false
	if event is InputEventMouseButton:
		ev_pos = (event as InputEventMouseButton).position
		has_ev_pos = true
	elif event is InputEventMouseMotion:
		ev_pos = (event as InputEventMouseMotion).position
		has_ev_pos = true

	if (has_ev_pos and bool(_hud.call("is_point_over_hud", ev_pos))) or bool(_hud.call("wants_capture_mouse")):
		_hud.call("set_hover_tooltip", false, "", Vector2.ZERO)
		return

	if event is InputEventMouseButton and event.pressed:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and bool(_hud.call("is_reveal_hold_active")):
			_hud.call("dismiss_reveal_toast")
			return
		if mb.button_index == MOUSE_BUTTON_LEFT and _summon_overlay != null and _summon_overlay.is_showcase_active():
			# Authentic MDPro3 Cut-In skip on Left-Click -> jumps directly to Stage 2 3D card slam!
			_summon_overlay.skip_active_showcase()
			_cinematic_lock_remaining = minf(_cinematic_lock_remaining, 0.72)
			return
		elif mb.button_index == MOUSE_BUTTON_LEFT:
			if _hand_fan.is_pointer_over_hand(mb.position):
				return
			var filter: Array[String] = []
			if _board_select_mode != "":
				for k in _board_select_actions_by_zone.keys():
					filter.append(String(k))
			var zk: String = _active_board().call("pick_zone_at_screen_pos", mb.position, filter)
			if zk != "":
				# MDPro3 Battle Phase drag-to-attack targeting arrow
				if _board_select_mode == "" and String(_current_prompt.get("prompt_type", "")) == "select_battle_cmd" and _has_attack_action(zk):
					_attack_drag_zone = zk
					_attack_drag_start = mb.position
					var from_pt: Vector2 = _active_board().call("get_zone_screen_pos", zk)
					_hand_fan.set_attack_arrow(true, from_pt, mb.position)
					return
				_on_board_zone_clicked(zk, _active_board().call("get_zone_card_data", zk))
			else:
				_hud.call("close_context_menu")

	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		var zk: String = _active_board().call("pick_zone_at_screen_pos", mm.position)
		_active_board().call("set_hovered_zone", zk)
		_update_pile_hover_tooltip(zk, mm.position)
		if zk != "" and bool(_hud.call("is_inspector_visible")):
			var cdata: Dictionary = _active_board().call("get_zone_card_data", zk)
			if not cdata.is_empty():
				_show_card_in_inspector(cdata)


func _can_confirm_board_select() -> bool:
	if _board_select_mode != "card" or _current_prompt.is_empty():
		return false
	if _board_select_finish_idx != -999:
		return true
	if bool(_current_prompt.get("supports_multi_select", false)):
		var min_sel: int = int(_current_prompt.get("min_select", 1))
		var max_sel: int = int(_current_prompt.get("max_select", 1))
		return not _multi_selected_indices.is_empty() and _multi_selected_indices.size() >= min_sel and _multi_selected_indices.size() <= max_sel
	return false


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
	_attack_drag_zone = ""
	_hand_fan.set_attack_arrow(false, Vector2.ZERO, Vector2.ZERO)
	_board_3d.call("set_attack_drag", false, "", Vector2.ZERO)
	_board_2d.call("set_attack_drag", false, "", Vector2.ZERO)

	if attacker == "":
		return
	var target_zk: String = _active_board().call("pick_zone_at_screen_pos", release_pos)
	var vp_h: float = get_viewport().get_visible_rect().size.y
	var dragged_to_opp: bool = drag_dist >= 28.0 and (target_zk.begins_with("oppo:") or target_zk.begins_with("shared:EMZ") or release_pos.y < vp_h * 0.56)
	if dragged_to_opp:
		# 记住玩家精确拖向的敌方怪兽格：若随后弹出攻击目标选择，直接零弹窗命中该目标！
		if target_zk.begins_with("oppo:M") or target_zk.begins_with("shared:EMZ"):
			_pending_attack_target_zone = target_zk
		else:
			_pending_attack_target_zone = ""
		for item in _idle_actions_by_zone.get(attacker, []):
			if item is Dictionary and String(item.get("kind", "")) == "attack":
				_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(item.get("action_index", 0)))
				return
	elif drag_dist < 28.0:
		_pending_attack_target_zone = ""
		_on_board_zone_clicked(attacker, _active_board().call("get_zone_card_data", attacker))


func _trigger_quick_next_phase() -> void:
	var pid: int = int(_current_prompt.get("prompt_id", 0))
	if pid <= 0 or _phase_transitions.is_empty():
		return
	for ph in PackedStringArray(["Battle", "Main2", "End"]):
		if _phase_transitions.has(ph):
			_submit_single_action(pid, int(_phase_transitions[ph]))
			return


func _update_pile_hover_tooltip(zk: String, screen_pos: Vector2) -> void:
	if zk == "" or not (zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX") or zk.ends_with(":DECK")):
		_hud.call("set_hover_tooltip", false, "", Vector2.ZERO)
		return
	var is_self := zk.begins_with("self:")
	var side_dict: Dictionary = _latest_snapshot.get("self" if is_self else "opponent", {})
	var prefix := "我方" if is_self else "对手"
	var tip := ""
	if zk.ends_with(":GY"):
		tip = "%s墓地：%d 张（点击查看）" % [prefix, int(side_dict.get("grave_count", 0))]
	elif zk.ends_with(":BAN"):
		tip = "%s除外区：%d 张（点击查看）" % [prefix, int(side_dict.get("banished_count", 0))]
	elif zk.ends_with(":EX"):
		tip = "%s额外卡组：%d 张（点击查看）" % [prefix, int(side_dict.get("extra_count", 0))]
	elif zk == "self:DECK":
		tip = "我方主卡组：%d 张（点击查看剩余构成）" % int(side_dict.get("deck_count", 0))
	else:
		tip = "对手主卡组：%d 张" % int(side_dict.get("deck_count", 0))
	_hud.call("set_hover_tooltip", true, tip, screen_pos)


func _active_board() -> Node:
	return _board_2d if _is_2d_view else _board_3d


func _set_view_mode_2d(enable_2d: bool) -> void:
	_is_2d_view = enable_2d
	_board_2d.visible = enable_2d
	_board_3d.visible = not enable_2d
	_hud.call("set_view_mode_2d", enable_2d)
	if enable_2d:
		_board_2d.call("clear_transient_effects")
		if not _latest_snapshot.is_empty():
			_board_2d.apply_board_snapshot(_latest_snapshot)
	_sync_all_board_highlights(_idle_zone_highlights)


func _sync_all_board_highlights(hl: Dictionary) -> void:
	_board_3d.set_zone_highlights(hl)
	_board_2d.set_zone_highlights(hl)


# ---------------- 1. 目录与对局控制 ----------------

func _load_catalog_and_decks() -> void:
	var cat: Dictionary = BackendBridge.get_catalog_snapshot()
	var total_cards: int = int(cat.get("total_card_count", 0))
	var mounted_root: String = String(cat.get("mounted_root", ""))
	var has_ext: bool = bool(cat.get("has_external_data", false))
	var client_kind: String = String(cat.get("external_client_kind", "内置原创星光卡包"))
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
	if _audio != null:
		var sfx_dict: Dictionary = cat.get("audio_sfx", {}) if cat.get("audio_sfx", {}) is Dictionary else {}
		var bgm_dict: Dictionary = cat.get("audio_bgm", {}) if cat.get("audio_bgm", {}) is Dictionary else {}
		_audio.configure_catalog(sfx_dict, bgm_dict)

	var mount_txt: String = ("目录：%s（共 %d 张卡）" % [mounted_root, total_cards]) if has_ext else ("内置 100%% 原创星光卡组（%d 张卡）· 打包本体零版权素材，可点下方导入本机 MDPro3 / YGOPro" % total_cards)
	var script_part: String = ("脚本目录 %d + 扩展包 %d" % [sdir_cnt, arc_cnt]) if (sdir_cnt > 0 and arc_cnt > 0) else (("散装脚本目录 %d" % sdir_cnt) if sdir_cnt > 0 else ("扩展/脚本包 %d" % arc_cnt))
	var art_part: String = ("卡图目录 %d%s" % [art_dirs, " (含场地背景)" if field_dirs > 0 else (" (包内卡图 %d)" % arc_arts if arc_arts > 0 else "")])
	var audio_part: String = (" · 音效 %d / BGM %d" % [sfx_cnt, bgm_cnt]) if (sfx_cnt > 0 or bgm_cnt > 0) else ""
	var stats_txt: String = ("卡库 %d · %s · %s%s" % [db_cnt, script_part, art_part, audio_part]) if has_ext else ""

	var p_decks: Array = cat.get("player_decks", [])
	var b_decks: Array = cat.get("bot_decks", [])
	_self_name = String(cat.get("player_name", "决斗者"))
	_player_gender = String(cat.get("player_gender", "male"))
	_turn_timer_seconds = int(cat.get("turn_timer_seconds", 0))
	_is_tag_mode = bool(cat.get("is_tag", false))
	var dev_mode: bool = bool(cat.get("developer_mode", false))
	_hud.call("set_developer_mode_ui", dev_mode)
	_ocg_engine = String(cat.get("ocg_engine", "native")) if dev_mode else "native"
	_summon_cutin_mode = String(cat.get("summon_cutin_mode", "ace"))
	_smart_auto_select = bool(cat.get("smart_auto_select", true))
	_auto_place_zone = bool(cat.get("auto_place_zone", false))
	_ui_font_scale = float(cat.get("ui_font_scale", 0.0))
	_confirm_hold_pause = bool(cat.get("confirm_hold_pause", true))
	_has_external_era_script = bool(cat.get("has_external_era_script", false))
	_hud.call("set_player_gender_ui", _player_gender, String(cat.get("player_gender_label", "男性")))
	_hud.call("set_turn_timer_ui", _turn_timer_seconds)
	_is_match_mode = bool(cat.get("is_match", false))
	_hud.call("set_duel_mode_setting", _is_tag_mode)
	_hud.call("set_match_mode_setting", _is_match_mode)
	_hud.call("set_ocg_engine_setting", _ocg_engine)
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
	_ocg_engine = String(_hud.call("get_ocg_engine_setting"))
	_hud.call("set_active_ocg_engine", _ocg_engine)
	var init_lp: int = 16000 if use_tag else 8000
	if _effect_overlay != null:
		_effect_overlay.clear_effect_activation()
	if _summon_overlay != null:
		_summon_overlay.clear_summon_showcase()
	_event_queue.clear()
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
	_self_lp = init_lp
	_opp_lp = init_lp
	_current_turn = 1
	_current_phase = "Main1"
	_active_field_art_path = ""
	_board_3d.apply_field_spell_texture(null)
	_hud.call("sync_tag_state", use_tag, init_lp, _partner_name, _opp_name, _opp2_name, true, "self", 0, _self_name, "")
	if _audio != null:
		_audio.play_bgm("duel")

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
		"partner_deck_id": partner_deck_id,
		"partner_name": _partner_name,
		"opponent2_deck_id": opp2_deck_id,
		"opponent2_name": _opp2_name,
		"ocg_engine": _ocg_engine,
		"chain_mode": _chain_mode,
		"turn_timer_seconds": _turn_timer_seconds,
		"spectate": spectate,
		"ai_vs_ai_spectate": spectate,
		"enable_interactive_vn": enable_interactive_vn,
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
		_hud.call("flash_step_banner", "✦ 思考计时器已设为：%s（下局生效）" % ("无限时间" if tsec <= 0 else ("%d 秒" % tsec)), 1.8)
		return
	if action.begins_with("set_max_fps:"):
		var fps := clampi(int(action.substr(12)), 0, 120)
		Engine.max_fps = fps
		_hud.call("set_fps_cap_ui", fps)
		var fps_label := "不限帧率" if fps <= 0 else ("%d FPS%s" % [fps, "（低温省电）" if fps <= 30 else "（流畅）"])
		_hud.call("flash_step_banner", "✦ 帧率上限已切换为：%s" % fps_label, 1.8)
		return
	if action.begins_with("set_summon_cutin_mode:"):
		var cmode := action.substr(22).strip_edges().to_lower()
		if cmode not in ["ace", "all", "off"]:
			cmode = "ace"
		_summon_cutin_mode = cmode
		BackendBridge.set_summon_cutin_mode(cmode)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		var cm_lbl := "仅王牌怪兽（★5+/ATK1800+/额外）" if cmode == "ace" else ("全部怪兽" if cmode == "all" else "关闭（极速出牌）")
		_hud.call("flash_step_banner", "✦ 召唤名牌特写：%s" % cm_lbl, 1.8)
		return
	if action.begins_with("set_smart_auto_select:"):
		_smart_auto_select = (action.substr(22).strip_edges() == "1")
		BackendBridge.set_smart_auto_select(_smart_auto_select)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		_hud.call("flash_step_banner", "✦ 智能免点（唯一选项自动提交）：%s" % ("已开启" if _smart_auto_select else "已关闭"), 1.8)
		return
	if action.begins_with("set_auto_place_zone:"):
		_auto_place_zone = (action.substr(20).strip_edges() == "1")
		BackendBridge.set_auto_place_zone(_auto_place_zone)
		_hud.call("set_p1_ux_settings", _summon_cutin_mode, _smart_auto_select, _auto_place_zone)
		_hud.call("flash_step_banner", "✦ 居中自动选格（M3→M2→M4→M1→M5）：%s" % ("已开启" if _auto_place_zone else "已关闭"), 1.8)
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
		var f_lbl := "舒适自适应(推荐)" if _ui_font_scale <= 0.05 else ("%d%%" % int(roundf(_ui_font_scale * 100.0)))
		_hud.call("flash_step_banner", "✦ 界面字体大小已切换：%s" % f_lbl, 1.8)
		return
	if action.begins_with("set_ui_theme:"):
		var tid := action.substr(13).strip_edges()
		BackendBridge.set_ui_theme(tid)
		return
	if action.begins_with("set_confirm_hold_pause:"):
		_confirm_hold_pause = (action.substr(23).strip_edges() == "1")
		BackendBridge.set_confirm_hold_pause(_confirm_hold_pause)
		_hud.call("set_p2_ux_settings", _ui_font_scale, _confirm_hold_pause)
		_hud.call("flash_step_banner", "✦ 翻牌/检索停留确认：%s" % ("已开启（点确认/右键放行）" if _confirm_hold_pause else "已关闭（2.8秒自动消失）"), 1.8)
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
		if not dev_on:
			_ocg_engine = "native"
			_hud.call("set_ocg_engine_setting", _ocg_engine)
		_hud.call("flash_step_banner", "✦ 开发者模式：%s" % ("已开启（解锁实验性 EgoOCG 选项）" if dev_on else "已关闭（实验性功能已隐藏）"), 1.8)
		return
	if action.begins_with("set_ocg_engine:"):
		var estr := action.substr(15)
		BackendBridge.set_ocg_engine("ego_ocg" if estr == "ego_ocg" else "native")
		_ocg_engine = String(BackendBridge.get_ocg_engine())
		_hud.call("set_ocg_engine_setting", _ocg_engine)
		_hud.call("flash_step_banner", "✦ 规则核心已切换为：%s（下局生效）" % ("EgoOCG [实验性] 纯 C# 引擎" if _ocg_engine == "ego_ocg" else "OCGCore 原生 C++"), 1.8)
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
				_hud.call("open_android_permission_modal", "已发起系统权限跳转；若系统未自动打开设置页，请手动前往：设置 → 应用 → EgoPro → 权限 → 所有文件访问。")
		"recheck_android_storage_permission":
			var has_now: bool = bool(BackendBridge.has_android_all_files_access())
			_hud.call("set_android_storage_status", bool(BackendBridge.is_android_platform()), has_now)
			if has_now:
				_awaiting_android_storage_permission = false
				_hud.call("close_android_permission_modal")
				BackendBridge.reload_external_data()
			else:
				_hud.call("open_android_permission_modal", "检测结果：尚未获得「所有文件访问权限」，请点左侧【立即授予文件权限】前往开启。")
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
			if not _has_external_era_script:
				_hud.call("flash_step_banner", "纯净启动器模式：请通过 --project 挂载外部 EraScript 项目以启用剧情", 2.2)
				return
			BackendBridge.trigger_era_talk("duel_talk")
		"cycle_chain":
			if _chain_mode == "auto": _chain_mode = "on"
			elif _chain_mode == "on": _chain_mode = "off"
			else: _chain_mode = "auto"
			BackendBridge.set_chain_mode(_chain_mode)
		"auto_step":
			BackendBridge.auto_step_duel()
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
		"board_confirm":
			var pid_bc := int(_current_prompt.get("prompt_id", 0))
			if _board_select_finish_idx != -999:
				_submit_single_action(pid_bc, _board_select_finish_idx)
			else:
				var arr: Array = []
				for i in _multi_selected_indices:
					arr.append(i)
				_submit_multi_action(pid_bc, arr)
		"switch_select_to_modal":
			if not _current_prompt.is_empty():
				_board_select_mode = ""
				_board_select_actions_by_zone.clear()
				_hud.call("hide_board_prompt_bar")
				_sync_all_board_highlights({})
				_present_modal_prompt(String(_current_prompt.get("prompt_type", "")), _current_prompt)
		"rematch":
			_hud.call("hide_duel_result")
			_start_duel(_hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), false)
		"rematch_spectate":
			_hud.call("hide_duel_result")
			_start_duel(_hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), true)


func _on_vn_favor_changed(total_f: int, _delta_f: int) -> void:
	_aria_favor = total_f


# ---------------- 2. 后端事件队列消费 ----------------

func _on_duel_presentation_emitted(seq_id: int, event_type: String, payload: Dictionary) -> void:
	_event_queue.append({"kind": "presentation", "seq_id": seq_id, "event_type": event_type, "payload": payload})


func _on_duel_prompt_requested(prompt_id: int, prompt_type: String, payload: Dictionary) -> void:
	_event_queue.append({"kind": "prompt", "prompt_id": prompt_id, "prompt_type": prompt_type, "payload": payload})


func _on_era_view_updated(event_type: String, payload: Dictionary) -> void:
	if event_type == "era_spirit_callout":
		if _hud != null and _hud.has_method("show_spirit_callout"):
			_hud.call("show_spirit_callout", payload)
		return
	_vn.call("handle_era_view_event", event_type, payload)


func _on_system_event_emitted(event_type: String, payload: Dictionary) -> void:
	match event_type:
		"duel_session_created":
			var eng_key: String = String(payload.get("ocg_engine", _ocg_engine))
			_ocg_engine = eng_key
			_hud.call("set_active_ocg_engine", eng_key)
			var is_match_sess: bool = bool(payload.get("is_match", false))
			_hud.call("set_active_match_duel", is_match_sess)
			var eng_tag: String = " [EgoOCG · 实验性]" if eng_key == "ego_ocg" else ""
			if bool(payload.get("is_tag", false)):
				_hud.call("flash_step_banner", "✦ 2v2 双打%s (16000 LP) · %s & %s VS %s & %s" % [
					eng_tag, _self_name, _partner_name, _opp_name, _opp2_name
				], 1.5)
			elif is_match_sess:
				_hud.call("flash_step_banner", "⚔ Match Bo3 · %s  VS  %s%s" % [String(payload.get("player_deck", "")), String(payload.get("bot_deck", "")), eng_tag], 1.5)
			else:
				_hud.call("flash_step_banner", "%s  VS  %s%s" % [String(payload.get("player_deck", "")), String(payload.get("bot_deck", "")), eng_tag], 1.2)
		"side_decking_started":
			var side_timeout: int = int(payload.get("timeout_seconds", 120))
			_open_change_side_editor(side_timeout)
		"side_decking_submitted":
			_hud.call("flash_step_banner", "✦ 已提交第 %d 局换备卡组，准备开局..." % int(payload.get("duel_number", 2)), 1.8)
		"developer_mode_changed":
			var dev_on: bool = bool(payload.get("developer_mode", false))
			_hud.call("set_developer_mode_ui", dev_on)
			_ocg_engine = String(payload.get("ocg_engine", "native")) if dev_on else "native"
			_hud.call("set_ocg_engine_setting", _ocg_engine)
		"ocg_engine_changed":
			_ocg_engine = String(payload.get("ocg_engine", _ocg_engine))
			_hud.call("set_ocg_engine_setting", _ocg_engine)
		"prompt_dismissed":
			var dpid: int = int(payload.get("prompt_id", 0))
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
			_hud.call("flash_step_banner", "✦ 决斗者头像已更新" if av_path != "" else "✦ 已恢复默认原创头像", 1.5)
		"duel_action_rejected":
			_hud.call("flash_step_banner", "提示：%s" % String(payload.get("message", "")), 1.6)
		"duel_runtime_error":
			_hud.call("flash_step_banner", "异常：%s" % String(payload.get("message", "")), 2.5)
		"duel_start_failed":
			var fail_msg: String = String(payload.get("message", "未知错误"))
			_hud.call("set_action_hint", "决斗启动失败：%s（可点右上角设置切换规则核心或重试）" % fail_msg)
			_hud.call("flash_step_banner", "决斗启动失败：%s" % fail_msg, 6.0)
		"project_hot_reloaded":
			_has_external_era_script = bool(payload.get("has_external_era_script", _has_external_era_script))
			_hud.call("set_launcher_meta", _has_external_era_script, "")
			if bool(payload.get("success", false)):
				_hud.call("flash_step_banner", "✦ 热重载 #%d：脚本 %d · 数据 %d · 本地化 %d(%d zip) · Mod %d" % [
					int(payload.get("reload_count", 0)),
					int(payload.get("scripts_count", 0)),
					int(payload.get("data_count", 0)),
					int(payload.get("localization_count", 0)),
					int(payload.get("localization_zip_count", 0)),
					int(payload.get("mods_count", 0)),
				], 2.1)
			else:
				_hud.call("flash_step_banner", "热重载失败（旧脚本继续运行）：%s" % String(payload.get("error", "")), 3.0)
		"locale_changed":
			_hud.call("flash_step_banner", "✦ 语言已切换为：%s" % String(payload.get("locale", "zh-CN")), 1.6)
		"external_data_loading":
			var load_msg: String = String(payload.get("message", "正在后台加载外部素材..."))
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
			var ext_msg: String = String(payload.get("message", "外部素材挂载已更新"))
			_hud.call("set_external_mount_feedback", "✓ " + ext_msg)
			_hud.call("flash_step_banner", "✦ " + ext_msg, 2.4)
			if bool(payload.get("restart_duel", false)):
				call_deferred("_start_duel", _hud.call("get_selected_player_deck_id"), _hud.call("get_selected_bot_deck_id"), false)
		"external_data_error":
			var err_msg: String = String(payload.get("message", "外部目录无效"))
			if bool(payload.get("needs_permission", false)):
				_awaiting_android_storage_permission = true
				_hud.call("set_android_storage_status", bool(BackendBridge.is_android_platform()), false)
				_hud.call("open_android_permission_modal", err_msg)
			_hud.call("set_external_mount_feedback", "✖ " + err_msg)
			_hud.call("flash_step_banner", "导入提示：" + err_msg, 2.6)


func _execute_queued_item(item: Dictionary) -> float:
	var kind: String = String(item.get("kind", ""))
	if kind == "prompt":
		_present_prompt(String(item.get("prompt_type", "")), item.get("payload", {}))
		return 0.0

	var seq_id: int = int(item.get("seq_id", 0))
	var ev_type: String = String(item.get("event_type", ""))
	var payload: Dictionary = item.get("payload", {})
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
			_clear_prompt_ui()
			var res: String = String(payload.get("result", "对局结束"))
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
			var fav: int = int(payload.get("aria_favor", _aria_favor))
			_duel_result_recorded = true
			_hud.call("show_duel_result", won, is_draw, res, turns, slp, olp, sums, chs, atks, fav)
			SceneRouter.record_last_duel_outcome(won, is_draw, turns, slp)
			SceneRouter.record_duel_completed()
			if _audio != null:
				_audio.play_bgm("win" if won else "lose")
			_append_log("self", {}, "=== %s（共 %d 回合）===" % [res, turns], "")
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
			var s_lbl: String = String(step.get("self_label", "剪刀"))
			var o_lbl: String = String(step.get("oppo_label", "剪刀"))
			var outcome: String = String(step.get("outcome", "draw"))
			var verdict: String = String(step.get("verdict", "猜拳结果"))
			var reason: String = String(step.get("reason", ""))
			var next_hint: String = String(step.get("next_hint", ""))
			var rps_dur: float = clampf(float(step.get("duration_ms", 1450)) / 1000.0, 0.9, 2.0)
			_hud.call("show_rps_result", r_round, s_hand, o_hand, s_lbl, o_lbl, outcome, verdict, reason, next_hint, rps_dur)
			if _audio != null:
				_audio.play_sfx("gainlp" if outcome == "win" else ("damage" if outcome == "lose" else "phase"))
			_append_log("self" if outcome != "lose" else "oppo", {}, "第%d轮猜拳：%s" % [r_round, reason], "")
			return rps_dur
		"turn_start":
			_current_turn = int(step.get("turn_count", _current_turn))
			_is_self_turn = (side == "self")
			var is_teammate_turn: bool = bool(step.get("is_teammate", false))
			var actor_name: String = String(step.get("actor_name", ""))
			var turn_note: String = String(step.get("turn_order_note", ""))
			if _audio != null: _audio.play_sfx("nextturn")
			var turn_label := "搭档回合 (%s)" % actor_name if is_teammate_turn else ("我方回合" if _is_self_turn else ("对手回合 (%s)" % actor_name if (_is_tag_mode and actor_name != "") else "对手回合"))
			var turn_hdr := "TURN %d · %s" % [_current_turn, turn_label]
			_hud.call("show_turn_banner", _current_turn, _is_self_turn, 1.15 if turn_note != "" else 0.92, turn_note, is_teammate_turn, actor_name)
			_hud.call("append_log_header", turn_hdr)
			if turn_note != "":
				_append_log(side, {}, turn_note, "")
			_hud.call("set_action_hint", "搭档 %s 行动中..." % actor_name if is_teammate_turn else ("对手思考中..." if not _is_self_turn else "我方回合 · 准备操作"))
			var gmode := "self" if _is_self_turn else "oppo"
			_board_3d.call("set_playable_guide_mode", gmode)
			_board_2d.call("set_playable_guide_mode", gmode)
			return dur
		"phase_change":
			_current_phase = String(step.get("phase", _current_phase))
			var is_sub_ph: bool = bool(step.get("is_sub_phase", false))
			if not is_sub_ph and _audio != null:
				_audio.play_sfx("phase")
			var ph_cn: String = _phase_label_cn(_current_phase)
			var ph_hdr := "TURN %d · %s" % [_current_turn, ph_cn]
			_hud.call("flash_step_banner", ph_hdr, 0.36 if is_sub_ph else 0.48)
			if is_sub_ph:
				return 0.0
			if _current_phase == "Battle" or _current_phase == "BattleStart":
				_hud.call("append_log_header", "⚔ TURN %d · 战斗阶段" % _current_turn)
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
					parts.append("表(正)" if iv != 0 else "里(反)")
				else:
					parts.append("%d 点" % iv)
			var title_rng := ("🪙 投掷硬币：" if rng_kind == "coin" else "🎲 投掷骰子：") + " / ".join(parts)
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
			if play_full_cutin and zk != "" and _board_3d.is_zone_empty(zk):
				for qi in range(mini(_event_queue.size(), 4)):
					var qitem: Dictionary = _event_queue[qi]
					if String(qitem.get("kind", "")) == "presentation" and String(qitem.get("event_type", "")) == "board_updated":
						_event_queue.remove_at(qi)
						BackendBridge.ack_duel_presentation(int(qitem.get("seq_id", 0)))
						deferred_board_payload = qitem.get("payload", {})
						break

			var start_stage2_landing := func() -> void:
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
			var log_verb: String = _summon_log_label(sum_cat)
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
			var cnt_msg := "◈ %s %s指示物 ×%d (现 %d)" % [
				_format_log_zone_tag(czk),
				"放置" if is_add_cnt else "取除",
				c_delta,
				c_total,
			]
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
			_hud.call("flash_step_banner", "⚡ 连锁 %d · %s" % [chain_idx, String(card.get("name", "卡片"))], 0.78)
			_append_log(side, card, "发动效果" if hint == "" else ("发动: " + hint), chain_zk)
			return dur
		"chain_solve":
			var card: Dictionary = step.get("card", {})
			var cidx: int = maxi(1, int(step.get("chain_index", 1)))
			var cname: String = String(card.get("name", "效果"))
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
			var rtitle: String = String(step.get("title", "公开卡片确认"))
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
				var fb_sub := "%s · ATK %d" % [String(atk_card.get("name", "决胜一击")), atk_val] if atk_val > 0 else "致命直接攻击！"
				_hud.call("show_battle_callout", "✦ FINAL BLOW · 终结一击！", fb_sub, true, 0.95)
			elif is_direct:
				var da_sub := "%s · ATK %d" % [String(atk_card.get("name", "直接攻击")), atk_val] if atk_val > 0 else ""
				_hud.call("show_battle_callout", "⚔ DIRECT ATTACK · 直接攻击！", da_sub, false, 0.72)
			else:
				_hud.call("flash_step_banner", "⚔ 宣言攻击：%s" % String(atk_card.get("name", atk_zone)), 0.65)
			_append_log(side, atk_card, "终结一击" if is_final_blow else ("直接攻击" if is_direct else "宣言攻击"), atk_zone)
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
			_append_log(side, {}, "%s %s%d" % ["回复 LP" if lp_kind == "recover" else "LP 变动", "+" if lp_kind == "recover" else "-", amt], "")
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
	var snap_start_lp: int = int(snap.get("start_lp", 16000 if snap_is_tag else 8000))
	var snap_partner: String = String(snap.get("partner_name", _partner_name))
	var snap_opp1: String = String(snap.get("opponent_name", _opp_name))
	var snap_opp2: String = String(snap.get("opponent2_name", _opp2_name))
	if snap_opp1 != "": _opp_name = snap_opp1
	if snap_is_tag and snap_partner != "": _partner_name = snap_partner
	if snap_is_tag and snap_opp2 != "": _opp2_name = snap_opp2
	_hud.call(
		"sync_tag_state",
		snap_is_tag,
		snap_start_lp,
		_partner_name,
		_opp_name,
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
	if ph != "" and ph != "Lobby": _current_phase = ph
	var turn_owner_str: String = String(snap.get("turn_owner", ""))
	if turn_owner_str != "": _is_self_turn = (turn_owner_str == "self")
	_aria_favor = int(snap.get("aria_favor", _aria_favor))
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
			_append_log("self", cdict, "抽卡", "")
	_recent_hand_flight_self = 0
	_prev_self_hand_codes = new_codes
	if opp_cnt > _prev_opp_hand_count:
		var drawn: int = opp_cnt - _prev_opp_hand_count
		var pure_draw_opp: int = maxi(0, drawn - _recent_hand_flight_oppo)
		if pure_draw_opp > 0:
			_active_board().call("play_draw_flight", "oppo", mini(pure_draw_opp, 5))
		_append_log("oppo", {"code": 0, "is_hidden": true}, ("抽卡 x %d" % drawn) if drawn > 1 else "抽卡", "")
	_recent_hand_flight_oppo = 0
	_prev_opp_hand_count = opp_cnt


# ---------------- 3. 手牌拖拽与棋盘直点交互 ----------------

func _on_hand_drag_started(hand_seq: int, card_data: Dictionary) -> void:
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
	var valid_zones: Array[String] = _get_valid_drop_zones(hand_seq, card_data, is_set_mode)
	var dropped_zone: String = _active_board().call("pick_zone_at_screen_pos", screen_pos, valid_zones)
	_sync_all_board_highlights(_idle_zone_highlights)
	if dropped_zone == "":
		return

	var acts: Array = _idle_actions_by_hand.get(hand_seq, [])
	var chosen: Dictionary = _pick_drag_action(acts, dropped_zone, is_set_mode)
	if chosen.is_empty():
		return

	_pending_drop_zone_key = dropped_zone
	_submit_single_action(int(_current_prompt.get("prompt_id", 0)), int(chosen.get("action_index", 0)))


func _refresh_drag_highlights(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool) -> void:
	var valid_zones: Array[String] = _get_valid_drop_zones(hand_seq, card_data, is_set_mode)
	var hl: Dictionary = {}
	var tag: String = "select" if is_set_mode else "action"
	for zk in valid_zones:
		hl[zk] = tag
	var hovered: String = _active_board().call("pick_zone_at_screen_pos", screen_pos, valid_zones)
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
	for want in desired:
		for item in acts:
			if item is Dictionary and String(item.get("kind", "")) == want:
				return item
	return {}


func _is_double_click(target_id: String) -> bool:
	var now: int = Time.get_ticks_msec()
	var dbl: bool = (_last_click_target == target_id and (now - _last_click_time_ms) <= 320)
	_last_click_target = "" if dbl else target_id
	_last_click_time_ms = 0 if dbl else now
	return dbl


func _pick_primary_quick_action(acts: Array) -> Dictionary:
	for want in PackedStringArray(["attack", "summon", "spsummon", "activate", "repos", "set_spell", "set_monster"]):
		for item in acts:
			if item is Dictionary and String(item.get("kind", "")) == want:
				return item
	return acts[0] if not acts.is_empty() and acts[0] is Dictionary else {}


func _on_hand_card_clicked(hand_seq: int, card_data: Dictionary, anchor: Vector2) -> void:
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
	_hud.call("open_context_menu", int(_current_prompt.get("prompt_id", 0)), String(card_data.get("name", "手牌")), acts, anchor)


func _on_board_zone_clicked(zone_key: String, card_data: Dictionary) -> void:
	if _board_select_mode != "":
		if _board_select_actions_by_zone.has(zone_key):
			var act_idx: int = int(_board_select_actions_by_zone[zone_key])
			var pid: int = int(_current_prompt.get("prompt_id", 0))
			var multi: bool = bool(_current_prompt.get("supports_multi_select", false))
			if not multi:
				_submit_single_action(pid, act_idx)
			else:
				var min_sel: int = int(_current_prompt.get("min_select", 1))
				var max_sel: int = int(_current_prompt.get("max_select", 1))
				if _multi_selected_indices.has(act_idx):
					_multi_selected_indices.erase(act_idx)
					_board_select_picked_zones.erase(zone_key)
				elif _multi_selected_indices.size() < max_sel:
					_multi_selected_indices.append(act_idx)
					_board_select_picked_zones.append(zone_key)
				var ok: bool = _multi_selected_indices.size() >= min_sel and _multi_selected_indices.size() <= max_sel
				_hud.call("show_board_prompt_bar", pid, "已选 %d / %d~%d（点击确认）" % [_multi_selected_indices.size(), min_sel, max_sel], true, ok, _board_select_cancel_idx, true, "确认选择")
				var hl: Dictionary = {}
				for zk in _board_select_actions_by_zone.keys():
					var zs: String = String(zk)
					hl[zs] = "attack" if _board_select_picked_zones.has(zs) else "select"
				_sync_all_board_highlights(hl)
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

	if prompt_type == "select_idle_cmd" or prompt_type == "select_battle_cmd":
		_pending_drop_zone_key = ""
		_pending_attack_target_zone = ""
		_present_idle_or_battle(payload)
		return

	if _smart_auto_select and _try_smart_auto_select(prompt_type, payload):
		return

	if prompt_type == "select_place" or prompt_type == "select_disfield":
		_pending_attack_target_zone = ""
		_present_board_place_prompt(payload)
		return

	if (prompt_type == "select_card" or prompt_type == "select_tribute" or prompt_type == "select_unselect") and _try_present_board_card_prompt(payload):
		return

	_pending_drop_zone_key = ""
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
	var can_cancel: bool = false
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
		if min_sel > 0 and min_sel == max_sel and real_indices.size() <= min_sel:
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
		enriched["verb"] = _short_verb(kind, String(c.get("label", "")))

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
			var zk: String = _parse_zone_key(zone_raw)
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
		_hud.call("set_action_hint", "战斗阶段 · 拖拽或点击发光怪兽攻击（按住 A/S/右键 控连锁 · P 切换阶段）")
	else:
		_hud.call("set_action_hint", "主要阶段 · 拖拽/双击发光手牌上场（V 2D/3D · G/E/B/D 区域 · A/S/C 连锁 · P 阶段）")


func _present_board_place_prompt(payload: Dictionary) -> void:
	var pid: int = int(payload.get("prompt_id", 0))
	var choices: Array = payload.get("choices", [])
	var hl: Dictionary = {}
	_board_select_actions_by_zone.clear()
	_board_select_cancel_idx = -999
	_board_select_finish_idx = -999

	for item in choices:
		if not (item is Dictionary): continue
		var c: Dictionary = item
		var kind: String = String(c.get("kind", ""))
		var act_idx: int = int(c.get("action_index", 0))
		if kind == "cancel":
			_board_select_cancel_idx = act_idx
			continue
		var zk: String = _parse_zone_key(String(c.get("zone", "")))
		if zk != "":
			_board_select_actions_by_zone[zk] = act_idx
			hl[zk] = "select"

	# 1. 拖牌精确落格自动提交，零弹窗！
	if _pending_drop_zone_key != "" and _board_select_actions_by_zone.has(_pending_drop_zone_key):
		var picked: int = int(_board_select_actions_by_zone[_pending_drop_zone_key])
		_pending_drop_zone_key = ""
		_submit_single_action(pid, picked)
		return

	var multi_place: bool = bool(payload.get("supports_multi_select", false))
	# 2. P1 智能免点：仅剩唯一合法格子且不可取消时自动落格
	if _smart_auto_select and not multi_place and _board_select_cancel_idx == -999 and _board_select_actions_by_zone.size() == 1:
		for only_zk in _board_select_actions_by_zone.keys():
			_pending_drop_zone_key = ""
			_submit_single_action(pid, int(_board_select_actions_by_zone[only_zk]))
			return

	# 3. P1 居中自动选格（YGOPro2 优先级：M3→M2→M4→M1→M5→EMZ→S3→S2→S4→S1→S5→F；不对 select_disfield 自动封格）
	if _auto_place_zone and not multi_place and String(payload.get("prompt_type", "")) == "select_place":
		var center_order := PackedStringArray([
			"self:M3", "self:M2", "self:M4", "self:M1", "self:M5",
			"shared:EMZ_L", "shared:EMZ_R",
			"self:S3", "self:S2", "self:S4", "self:S1", "self:S5", "self:F",
		])
		for pref_zk in center_order:
			if _board_select_actions_by_zone.has(pref_zk):
				_pending_drop_zone_key = ""
				_submit_single_action(pid, int(_board_select_actions_by_zone[pref_zk]))
				return

	_pending_drop_zone_key = ""
	_board_select_mode = "place"
	_multi_selected_indices.clear()
	_board_select_picked_zones.clear()
	_sync_all_board_highlights(hl)
	var min_sel: int = int(payload.get("min_select", 1))
	var max_sel: int = int(payload.get("max_select", 1))
	var place_hint: String = (
		"请点击棋盘上发光的空位（需选 %d~%d 格后点击确认）" % [min_sel, max_sel]
		if multi_place
		else "请点击棋盘上发光的空位落子"
	)
	_hud.call("show_board_prompt_bar", pid, place_hint, multi_place, false, _board_select_cancel_idx, false, "确认选择")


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
			var lbl := String(c.get("label", ""))
			if lbl.contains("完成"):
				finish_idx = act_idx
			else:
				cancel_idx = act_idx
			continue
		var zk: String = _parse_zone_key(String(c.get("zone", "")))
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

	_board_select_mode = "card"
	_board_select_actions_by_zone = zone_map
	_board_select_cancel_idx = cancel_idx
	_board_select_finish_idx = finish_idx
	_multi_selected_indices.clear()
	_board_select_picked_zones.clear()

	var hl: Dictionary = {}
	for zk in zone_map.keys():
		var zstr := String(zk)
		hl[zstr] = "attack" if preselected_zones.has(zstr) else "select"
	_sync_all_board_highlights(hl)

	var pid: int = int(payload.get("prompt_id", 0))
	var multi: bool = bool(payload.get("supports_multi_select", false))
	var show_confirm := multi or finish_idx != -999
	var confirm_enabled := finish_idx != -999
	var confirm_label := "完成选择" if finish_idx != -999 else "确认选择"
	var hint: String = _sanitize_player_hint(String(payload.get("hint_text", "请点击棋盘上发光的目标卡片")))
	_hud.call("show_board_prompt_bar", pid, hint, show_confirm, confirm_enabled, cancel_idx, true, confirm_label)
	return true


func _present_modal_prompt(ptype: String, payload: Dictionary) -> void:
	var pid: int = int(payload.get("prompt_id", 0))
	var hint: String = _sanitize_player_hint(String(payload.get("hint_text", "请选择操作")))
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
				ctx_body = "✦ 本次发动效果：%s\n\n%s" % [eff_txt, card_desc]
			elif eff_txt != "":
				ctx_body = eff_txt
			elif card_desc != "":
				ctx_body = card_desc
			else:
				ctx_body = hint
			var clean_title := "是否发动「%s」的效果？" % String(built.get("label", "卡片"))
			_hud.call("open_decision_modal_v2", pid, "effect_yn", ptype, clean_title, "", ctx_body, true, false, 1, 1, no_idx, "不发动", -999, "", [built])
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
			yn_items.append({"action_index": int(yes_c.get("action_index", 0)), "kind": "yes", "label": "是", "badge": "", "card_code": 0, "art_path": "", "hover_desc": "", "detail": {}})
		_hud.call("open_decision_modal_v2", pid, "yes_no", ptype, "◈ 效果确认", "", hint, false, false, 1, 1, no_idx2, "否", -999, "", yn_items)
		return

	# 3. MDPro3 PopupDuelPosition / YGOPro2 RMSshow_position (visual Attack / Defense / Set tiles!)
	if ptype == "select_position":
		var pos_items: Array = []
		for item in choices:
			if not (item is Dictionary): continue
			var c: Dictionary = item
			var raw_lbl := String(c.get("label", ""))
			var code := int(c.get("card_code", 0))
			var detail: Dictionary = BackendBridge.get_card_detail(code) if code > 0 else {}
			var pos_badge := "表侧攻击表示"
			var use_sleeve := false
			var rotate_90 := false
			if raw_lbl.contains("FaceDownDefence") or raw_lbl.contains("里侧守备"):
				pos_badge = "里侧守备盖放"
				use_sleeve = true
				rotate_90 = true
			elif raw_lbl.contains("FaceUpDefence") or raw_lbl.contains("表侧守备"):
				pos_badge = "表侧守备表示"
				rotate_90 = true
			elif raw_lbl.contains("FaceDownAttack") or raw_lbl.contains("里侧攻击"):
				pos_badge = "里侧攻击表示"
				use_sleeve = true
			pos_items.append({
				"action_index": int(c.get("action_index", 0)),
				"kind": "position",
				"label": String(detail.get("name", c.get("card_name", "怪兽"))),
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
	var cancel_label: String = "取消"
	var finish_idx: int = -999
	var finish_label: String = "完成选择"
	var sort_keep_default_idx: int = -999
	var modal_items: Array = []
	var has_card_art: bool = false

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
			cancel_label = "不连锁"
			continue
		if kind == "cancel":
			cancel_idx = act_idx
			cancel_label = "取消"
			continue
		if kind == "finish":
			var flbl := String(c.get("label", ""))
			if flbl.contains("完成"):
				finish_idx = act_idx
				finish_label = "完成选择"
			else:
				cancel_idx = act_idx
				cancel_label = "取消"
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
	var short_title := _short_modal_title(ptype, hint)
	var sub_txt := ""
	if ptype == "select_chain":
		sub_txt = hint
	elif ptype == "select_unselect":
		sub_txt = "点击卡片加入或取消选择，满足条件后点击【完成选择】"
	elif ptype == "select_sum":
		sub_txt = "点击卡片凑出目标数值和（支持双星级 / 实时合法剪枝），达成后点击确认"
	elif multi:
		sub_txt = "点击卡片勾选（共需 %d~%d 张），选好后点击【确认选择】" % [min_sel, max_sel]
	elif modal_mode == "card_strip":
		sub_txt = "单击预览并定位场地卡片，双击或按【Enter / 数字键】确认"
	else:
		sub_txt = "点击选项或按数字键确认"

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
	var detail: Dictionary = BackendBridge.get_card_detail(code).duplicate() if code > 0 else {}
	if not detail.is_empty() and zone_raw != "":
		if not detail.has("location") or String(detail.get("location", "")) == "":
			detail["location"] = zone_raw.to_lower()
		if not detail.has("side") or String(detail.get("side", "")) == "":
			detail["side"] = "opponent" if (zone_raw.begins_with("对方") or zone_raw.begins_with("1:")) else "self"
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
	var clean_label: String = card_name if (code > 0 and ptype != "select_option") else _clean_option_label(String(c.get("label", "")))

	var eff_text := String(c.get("effect_text", "")).strip_edges()
	var desc_clean := String(detail.get("desc", "")).strip_edges()
	var hover_txt := ("【%s】%s\n%s" % [card_name, (" — " + eff_text) if eff_text != "" else "", desc_clean]) if desc_clean != "" else clean_label

	var stat_line := ""
	if ptype == "select_sum" and (sum_v1 > 0 or sum_v2 > 0):
		stat_line = ("数值 %d / %d" % [sum_v1, sum_v2]) if (sum_v2 > 0 and sum_v2 != sum_v1) else ("数值 %d" % sum_v1)
	elif ptype == "select_counter" and max_cnt > 0:
		stat_line = "持有指示物 ×%d" % max_cnt
	elif code > 0:
		if (ctype & 0x1) != 0:
			var atk := int(c.get("attack", detail.get("attack", 0)))
			var def_v := int(c.get("defense", detail.get("defense", 0)))
			var atk_s := "?" if atk < 0 else str(atk)
			var def_s := "?" if def_v < 0 else str(def_v)
			if (ctype & 0x4000000) != 0:
				stat_line = "LINK-%d · ATK %s" % [lvl, atk_s]
			else:
				var star := "☆" if (ctype & 0x800000) != 0 else "★"
				stat_line = "%s%d · %s/%s" % [star, lvl, atk_s, def_s]
		elif (ctype & 0x2) != 0:
			stat_line = "魔法卡"
		elif (ctype & 0x4) != 0:
			stat_line = "陷阱卡"

	var short_eff := String(c.get("short_effect", "")).strip_edges()
	if ptype == "select_chain" and short_eff == "" and int(c.get("effect_description", 0)) > 0 and eff_text != "":
		short_eff = eff_text.substr(0, 26) + ("…" if eff_text.length() > 26 else "")

	var zk := _parse_zone_key(zone_raw)
	return {
		"action_index": act_idx,
		"kind": kind,
		"label": clean_label,
		"badge": _format_zone_badge(kind, zone_raw),
		"card_code": code,
		"type": ctype,
		"attribute": attr,
		"art_path": String(c.get("art_path", "")),
		"hover_desc": hover_txt,
		"detail": detail,
		"is_opponent": zone_raw.begins_with("对方") or zone_raw.begins_with("1:"),
		"pre_selected": kind == "unselect_card",
		"zone_key": zk,
		"stat_line": stat_line,
		"sum_val1": sum_v1,
		"sum_val2": sum_v2,
		"max_counters": max_cnt,
		"short_effect": short_eff,
	}


func _clean_option_label(raw: String) -> String:
	var s := raw.strip_edges()
	var colon := s.find("：")
	if s.begins_with("选项 #") and colon > 0:
		return s.substr(colon + 1).strip_edges()
	return s


func _on_prompt_hover_zone_changed(zone_key: String) -> void:
	if zone_key == "":
		_sync_all_board_highlights({})
	else:
		_sync_all_board_highlights({zone_key: "attack"})


func _summon_category_label(cat: String) -> String:
	match cat:
		"fusion": return "融合召唤 · FUSION"
		"synchro": return "同调召唤 · SYNCHRO"
		"xyz": return "超量召唤 · XYZ"
		"link": return "连接召唤 · LINK"
		"ritual": return "仪式召唤 · RITUAL"
		"pendulum": return "灵摆召唤 · PENDULUM"
		"tribute_high", "tribute_mid": return "上级召唤 · TRIBUTE"
		"flip": return "反转召唤 · FLIP"
		"special", "special_high": return "特殊召唤 · SPECIAL"
		_: return "通常召唤 · SUMMON"


func _submit_single_action(prompt_id: int, action_index: int) -> void:
	_clear_prompt_ui()
	BackendBridge.submit_duel_action(prompt_id, action_index)


func _submit_multi_action(prompt_id: int, indices: Array) -> void:
	_clear_prompt_ui()
	BackendBridge.submit_duel_multi_action(prompt_id, indices)


func _clear_prompt_ui() -> void:
	_current_prompt = {}
	_idle_actions_by_hand.clear()
	_idle_actions_by_zone.clear()
	_idle_zone_highlights.clear()
	_phase_transitions.clear()
	_board_select_mode = ""
	_board_select_actions_by_zone.clear()
	_board_select_picked_zones.clear()
	_multi_selected_indices.clear()
	_board_select_cancel_idx = -999
	_board_select_finish_idx = -999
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
		_hud.call("update_inspected_card", "里侧表示卡片", "未公开情报（战争迷雾保护）", "对手里侧盖放或未公开的手牌/场上卡片。", CardTextureCache.get_sleeve_texture())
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

	var meta_str: String = _format_card_meta_mdpro3(ctype, attr, race, card_data, full)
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
		stat_badge = ("ATK %s" % atk_val_s) if is_link else ("ATK %s / DEF %s" % [atk_val_s, def_val_s])
		if ov > 0:
			stat_badge += " · ✦超量素材×%d" % ov
		if atk < 0:
			atk_trend = 0
			atk_text = "ATK ?"
		elif base_atk < 0:
			atk_trend = 0
			atk_text = "ATK %d (原?)" % atk
		else:
			var atk_delta: int = atk - base_atk
			if atk_delta > 0:
				atk_trend = 1
				atk_text = "ATK %d (↑%d)" % [atk, atk_delta]
			elif atk_delta < 0:
				atk_trend = -1
				atk_text = "ATK %d (↓%d)" % [atk, -atk_delta]
			else:
				atk_text = "ATK %d" % atk

		if not is_link:
			if def_v < 0:
				def_trend = 0
				def_text = "DEF ?"
			elif base_def < 0:
				def_trend = 0
				def_text = "DEF %d (原?)" % def_v
			else:
				var def_delta: int = def_v - base_def
				if def_delta > 0:
					def_trend = 1
					def_text = "DEF %d (↑%d)" % [def_v, def_delta]
				elif def_delta < 0:
					def_trend = -1
					def_text = "DEF %d (↓%d)" % [def_v, -def_delta]
				else:
					def_text = "DEF %d" % def_v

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
	var g_lbl: String = String(full.get("gender_label", "无性别")) if (ctype & 0x1) != 0 else ""
	if (ctype & 0x1) != 0 and g_lbl == "":
		g_lbl = "无性别"
	var loc_badge: String = _format_inspector_location_badge(card_data, loc_str)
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
			counters_summary = "指示物 ×%d" % c_tot
	var raw_overlays: Variant = card_data.get("overlay_cards", [])
	var overlay_cards: Array = raw_overlays as Array if raw_overlays is Array else []
	var treated_as_name: String = String(card_data.get("treated_as_name", ""))
	_hud.call("update_inspected_card_tactical", atk_text, atk_trend, def_text, def_trend, is_disabled, counters_summary, overlay_cards, treated_as_name)
	if not _suppress_inspect_history and code > 0:
		_hud.call("push_inspect_history", card_data)


func _format_card_meta_mdpro3(ctype: int, attr: int, race: int, card_data: Dictionary, full: Dictionary) -> String:
	if (ctype & 0x1) != 0:
		var attr_name := _decode_attribute(attr)
		var race_name := _decode_race(race)
		var sub := _decode_monster_subtype(ctype)
		var lvl := int(card_data.get("level", full.get("level", 0)))
		var base_lvl := int(card_data.get("base_level", full.get("level", lvl)))
		var g_lbl := String(full.get("gender_label", "无性别"))
		if g_lbl == "":
			g_lbl = "无性别"
		if (ctype & 0x4000000) != 0:
			var lm := int(card_data.get("link_marker", full.get("link_marker", 0)))
			return "%s · %s · %s · LINK-%d %s · %s" % [attr_name, race_name, sub, lvl, _decode_link_arrows(lm), g_lbl]
		var star := "☆" if (ctype & 0x800000) != 0 else "★"
		var lvl_str := ("%s%d(原%d)" % [star, lvl, base_lvl]) if (base_lvl > 0 and lvl > 0 and lvl != base_lvl) else ("%s%d" % [star, lvl])
		var pen := ""
		if (ctype & 0x1000000) != 0:
			var lsc := int(card_data.get("l_scale", full.get("l_scale", 0)))
			var rsc := int(card_data.get("r_scale", full.get("r_scale", 0)))
			pen = " · 灵摆 ◁%d/%d▷" % [lsc, rsc]
		return "%s · %s · %s · %s%s · %s" % [attr_name, race_name, sub, lvl_str, pen, g_lbl]
	if (ctype & 0x2) != 0:
		if (ctype & 0x10000) != 0: return "速攻魔法 (Quick-Play)"
		if (ctype & 0x20000) != 0: return "永续魔法 (Continuous)"
		if (ctype & 0x40000) != 0: return "装备魔法 (Equip)"
		if (ctype & 0x80000) != 0: return "场地魔法 (Field)"
		if (ctype & 0x80) != 0: return "仪式魔法 (Ritual)"
		return "通常魔法 (Normal Spell)"
	if (ctype & 0x4) != 0:
		if (ctype & 0x20000) != 0: return "永续陷阱 (Continuous Trap)"
		if (ctype & 0x100000) != 0: return "反击陷阱 (Counter Trap)"
		return "通常陷阱 (Normal Trap)"
	return "卡片"


func _decode_attribute(a: int) -> String:
	match a:
		0x01: return "地"
		0x02: return "水"
		0x04: return "炎"
		0x08: return "风"
		0x10: return "光"
		0x20: return "暗"
		0x40: return "神"
		_: return "无属性"


func _decode_race(r: int) -> String:
	match r:
		0x1: return "战士族"
		0x2: return "魔法师族"
		0x4: return "天使族"
		0x8: return "恶魔族"
		0x10: return "不死族"
		0x20: return "机械族"
		0x40: return "水族"
		0x80: return "炎族"
		0x100: return "岩石族"
		0x200: return "鸟兽族"
		0x400: return "植物族"
		0x800: return "昆虫族"
		0x1000: return "雷族"
		0x2000: return "龙族"
		0x4000: return "兽族"
		0x8000: return "兽战士族"
		0x10000: return "恐龙族"
		0x20000: return "鱼族"
		0x40000: return "海龙族"
		0x80000: return "爬虫类族"
		0x100000: return "念动力族"
		0x200000: return "幻神兽族"
		0x400000: return "创造神族"
		0x800000: return "幻龙族"
		0x1000000: return "电子界族"
		0x2000000: return "幻想魔族"
		_: return "未知种族"


func _decode_monster_subtype(t: int) -> String:
	var tags: PackedStringArray = []
	if (t & 0x40) != 0: tags.append("融合")
	if (t & 0x80) != 0: tags.append("仪式")
	if (t & 0x2000) != 0: tags.append("同调")
	if (t & 0x800000) != 0: tags.append("超量")
	if (t & 0x1000000) != 0: tags.append("灵摆")
	if (t & 0x4000000) != 0: tags.append("连接")
	if (t & 0x1000) != 0: tags.append("调整")
	if (t & 0x20) != 0: tags.append("效果")
	elif (t & 0x10) != 0: tags.append("通常")
	return "/".join(tags) if tags.size() > 0 else "怪兽"


func _decode_link_arrows(mask: int) -> String:
	var arrows: PackedStringArray = []
	if (mask & 0x040) != 0: arrows.append("↖")
	if (mask & 0x080) != 0: arrows.append("↑")
	if (mask & 0x100) != 0: arrows.append("↗")
	if (mask & 0x008) != 0: arrows.append("←")
	if (mask & 0x020) != 0: arrows.append("→")
	if (mask & 0x001) != 0: arrows.append("↙")
	if (mask & 0x002) != 0: arrows.append("↓")
	if (mask & 0x004) != 0: arrows.append("↘")
	return ("[" + "".join(arrows) + "]") if arrows.size() > 0 else ""


func _populate_pile(zone_key: String, open_modal: bool = true) -> void:
	var is_self: bool = zone_key.begins_with("self:")
	var side_dict: Dictionary = _latest_snapshot.get("self" if is_self else "opponent", {})
	var prefix: String = "我方" if is_self else "对手"
	if zone_key.ends_with(":GY"):
		var cnt: int = int(side_dict.get("grave_count", 0))
		_hud.call("open_pile_viewer", zone_key, "%s墓地 (%d)" % [prefix, cnt], "最新送墓卡片排在最上方", side_dict.get("graveyard", []), open_modal)
	elif zone_key.ends_with(":BAN"):
		var cnt: int = int(side_dict.get("banished_count", 0))
		_hud.call("open_pile_viewer", zone_key, "%s除外区 (%d)" % [prefix, cnt], "表侧除外卡片可点击检视，里侧除外保持隐藏", side_dict.get("banished", []), open_modal)
	elif zone_key == "self:DECK":
		var cnt: int = int(side_dict.get("deck_count", 0))
		_hud.call("open_pile_viewer", zone_key, "我方主卡组 (%d)" % cnt, "剩余主卡组构成（按卡号排序，不暴露抽卡顺序）", side_dict.get("deck", []), open_modal)
	else:
		var cnt: int = int(side_dict.get("extra_count", 0))
		var sub: String = "我方全部额外卡组卡片" if is_self else "仅显示对手表侧公开的额外卡组卡片"
		_hud.call("open_pile_viewer", zone_key, "%s额外卡组 (%d)" % [prefix, cnt], sub, side_dict.get("known_extra", []), open_modal)


func _summon_log_label(cat: String) -> String:
	match cat:
		"fusion": return "融合召唤"
		"synchro": return "同调召唤"
		"xyz": return "超量召唤"
		"link": return "连接召唤"
		"ritual": return "仪式召唤"
		"pendulum": return "灵摆召唤"
		"tribute_high", "tribute_mid": return "上级召唤"
		"flip": return "反转召唤"
		"special", "special_high": return "特殊召唤"
		_: return "通常召唤"


func _format_log_zone_tag(zk: String) -> String:
	if zk == "": return ""
	if zk == "shared:EMZ_L": return "额外左"
	if zk == "shared:EMZ_R": return "额外右"
	if zk.begins_with("self:"): return "我" + zk.substr(5)
	if zk.begins_with("oppo:"): return "敌" + zk.substr(5)
	return zk


func _append_log(side: String, card_data: Dictionary, summary: String, zone_tag: String) -> void:
	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) or code <= 0
	var cname: String = "" if is_hidden else String(card_data.get("name", ""))
	var tex: Texture2D = null if is_hidden else CardTextureCache.get_card_art(code, String(card_data.get("art_path", "")), int(card_data.get("type", 0)), int(card_data.get("attribute", 0)))
	_hud.call("append_log_entry", side, cname, summary, _format_log_zone_tag(zone_tag), tex, card_data)


func _parse_zone_key(zone_raw: String) -> String:
	if zone_raw == "": return ""
	var side_prefix: String = "self"
	var body: String = zone_raw
	if zone_raw.begins_with("对方."):
		side_prefix = "oppo"
		body = zone_raw.substr(3)
	elif zone_raw.begins_with("我方."):
		body = zone_raw.substr(3)
	elif zone_raw.begins_with("1:"):
		side_prefix = "oppo"
		body = zone_raw.substr(2)
	elif zone_raw.begins_with("0:"):
		body = zone_raw.substr(2)

	var seq: int = _extract_bracket_index(body)
	if body.begins_with("MonsterZone["):
		if seq >= 0 and seq <= 4: return "%s:M%d" % [side_prefix, seq + 1]
		if side_prefix == "self": return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
		return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"
	if body.begins_with("SpellZone["):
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


func _sanitize_player_hint(raw: String) -> String:
	var s := raw.strip_edges()
	var cut_idx := s.find("（可传")
	if cut_idx >= 0:
		s = s.substr(0, cut_idx).strip_edges()
	var cut_idx2 := s.find("(可传")
	if cut_idx2 >= 0:
		s = s.substr(0, cut_idx2).strip_edges()
	return s if s != "" else "请选择目标卡片"


func _format_inspector_location_badge(card_data: Dictionary, loc_str: String) -> String:
	if loc_str == "":
		return ""
	var side_str: String = String(card_data.get("side", "")).to_lower()
	var is_opp: bool = side_str == "oppo" or side_str == "opponent" or int(card_data.get("controller", 0)) == 1
	var prefix := "对手·" if is_opp else "我方·"
	if loc_str.contains("hand"): return prefix + "手牌"
	if loc_str.contains("monster"): return prefix + "怪兽区"
	if loc_str.contains("spell") or loc_str.contains("field"): return prefix + "魔陷区"
	if loc_str.contains("grave"): return prefix + "墓地"
	if loc_str.contains("removed") or loc_str.contains("banish"): return prefix + "除外区"
	if loc_str.contains("extra"): return prefix + "额外卡组"
	if loc_str.contains("deck"): return prefix + "卡组"
	return ""


func _short_verb(kind: String, full_label: String) -> String:
	match kind:
		"summon": return "通常召唤"
		"spsummon": return "特殊召唤"
		"flipsummon": return "反转召唤"
		"set_monster": return "里侧盖放"
		"set_spell": return "盖放魔陷"
		"repos": return "变更表示"
		"attack": return "宣言攻击"
		"activate": return "发动效果"
		_:
			var clean := full_label.strip_edges()
			var dash := clean.find("—")
			if dash > 0:
				clean = clean.substr(0, dash).strip_edges()
			return clean.substr(0, 6) if clean.length() > 6 else clean


func _short_modal_title(ptype: String, hint: String) -> String:
	match ptype:
		"select_chain": return "连锁响应确认"
		"select_effect_yn", "select_effectyn": return "是否发动卡片效果"
		"select_yes_no", "select_yesno": return "效果确认"
		"select_card": return hint if hint.length() <= 34 else "请选择卡片"
		"select_tribute": return "选择上级召唤的解放祭品"
		"select_unselect": return "选择素材 / 目标卡片"
		"select_sum": return "选择卡片凑足等级 / 数值"
		"sort_card": return "排列卡片顺序"
		"sort_chain": return "排列连锁发动顺序"
		"select_counter": return "选择取除指示物的卡片"
		"announce_card", "announce_card_filter": return "宣言卡名"
		"announce_attrib": return "宣言属性"
		"announce_race": return "宣言种族"
		"announce_number": return "宣言数字"
		"select_position": return "选择怪兽表示形式"
		"select_option": return "选择发动的效果"
		"rock_paper_scissors": return "猜拳决定先后攻"
		"select_turn_order": return "选择先攻 / 后攻"
		_: return hint.substr(0, 34)


func _format_zone_badge(kind: String, z: String) -> String:
	var is_opp := z.begins_with("对方") or z.begins_with("1:")
	var prefix := "对方·" if is_opp else "我方·"
	var loc: String = ""
	if z.contains("Hand"): loc = prefix + "手牌"
	elif z.contains("MonsterZone"): loc = prefix + "怪兽区"
	elif z.contains("SpellZone"): loc = prefix + "魔陷区"
	elif z.contains("Grave"): loc = prefix + "墓地"
	elif z.contains("Removed"): loc = prefix + "除外区"
	elif z.contains("Extra"): loc = prefix + "额外卡组"
	elif z.contains("Deck"): loc = prefix + "卡组"
	if kind == "chain_activate" or kind == "activate":
		return ("%s · 发动" % loc) if loc != "" else "发动效果"
	return loc if loc != "" else "选项"


func _phase_label_cn(phase: String) -> String:
	match phase:
		"Draw": return "抽卡阶段"
		"Standby": return "准备阶段"
		"Main1": return "主要阶段 1"
		"Battle", "BattleStart": return "战斗阶段"
		"BattleStep": return "战斗步骤"
		"Damage": return "伤害步骤 (DMG STEP)"
		"DamageCal": return "伤害计算 (DMG CALC)"
		"Main2": return "主要阶段 2"
		"End": return "结束阶段"
		_: return phase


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
