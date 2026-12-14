extends SceneTree
## 使用一次性项目和真实后端试手，不指定卡组、卡号或 LP。
var _session: Dictionary = {}
var _expected_core := "native"
var _failure := ""
var _placed := false
var _idle_frames := 0
var _handoff_id := -1
var _prior_count := 0
var _target := ""
var _last_prompt := ""


func _initialize() -> void:
	_run.call_deferred()


func _stat_labels_fit() -> bool:
	const Display := preload("res://frontend/duel/components/duel_stat_label.gd")
	var board := load("res://frontend/duel/components/duel_zone_grid.gd")
	var text := preload("res://frontend/duel/duel_board_text.gd").new()
	text.bind_view(root)
	var pitch: float = board.COL_X[1] - board.COL_X[0]
	var label := Label3D.new()
	label.font = root.get_node("CardTextureCache").get_ui_font(true)
	var card := {"attack": 12345, "defense": 9900, "base_attack": 2500, "base_defense": 10000, "overlay_count": 12}
	Display.apply(label, text, card, pitch, false, true, false)
	var width := label.font.get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1, label.font_size).x
	var fits := (width + label.outline_size) * label.pixel_size < pitch
	var correct := label.text.contains("12345↑") and label.text.contains("9900↓")
	Display.apply(label, text, card, pitch, true, false, true)
	correct = correct and not label.text.contains("9900")
	label.free()
	return fits and correct


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var bridge := root.get_node("BackendBridge")
	var current: String = bridge.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return

	if not _stat_labels_fit():
		push_error("3D 对战数值跨格或变动标记不符")
		quit(1)
		return
	var router := root.get_node("SceneRouter")
	var args := OS.get_cmdline_user_args()
	if not args.is_empty(): _expected_core = args[0]
	bridge.call("set_ocg_engine", _expected_core)
	bridge.connect("SystemEventEmitted", _on_backend_event)
	Engine.max_fps = 40
	root.size = Vector2i(1280, 720)
	router.call("goto_main_menu", true)
	await scene_changed
	current_scene.call("_on_open_deck_editor")
	var editor := current_scene.get_node("UILayer/DeckEditorOverlay")
	var original: String = editor.call("export_deck_text")
	editor.call("import_deck_text", original + "#grave\n#723\n")
	var draft: String = editor.call("export_deck_text")
	if draft == original or not editor.call("has_unsaved_changes"):
		push_error("临时卡组编辑器未生成未保存草稿。")
		quit(1)
		return
	editor.call("launch_solitaire_hand_test", true, 7, true)
	var started := Time.get_ticks_msec()
	for frame in 550:
		await process_frame
		if _failure != "" or Time.get_ticks_msec() - started > 30000: break
		if current_scene == null or _session.is_empty(): continue
		var stage = current_scene
		if stage._hud.call("is_reveal_hold_active"): stage._hud.call("dismiss_reveal_toast")
		if stage._current_prompt.is_empty(): continue
		_last_prompt = stage._current_prompt.prompt_type
		if _handoff_id == -1:
			if stage._current_prompt.prompt_type != "select_idle_cmd": continue
			_idle_frames += 1
			# 手牌入场需要几个渲染帧。使用实际坐标，不绕过 Godot 的输入路由。
			if _idle_frames < 20: continue
			if _session.start_hand != 7 or _session.start_lp != 9301 or stage._self_lp != _session.start_lp or stage._hand_fan._slots.size() < 7:
				_failure = "首个操作询问到达时，起手或 LP 与会话不符"
				break
			var empty: Dictionary = stage._hud.call("monster_talk_view", _session.session_id, stage._current_prompt.prompt_id)
			if empty.is_empty() or not empty.targets.is_empty():
				_failure = "空场互动未识别己方表侧怪兽名单"
				break
			_play_hand(stage)
		elif stage._current_prompt.prompt_id != _handoff_id:
			if _last_prompt in ["select_chain", "select_effect_yn", "select_effectyn", "select_yes_no", "select_yesno"]:
				for option in stage._current_prompt.choices:
					if option.kind in ["no", "cancel", "pass"]:
						stage._submit_single_action(stage._current_prompt.prompt_id, option.action_index)
						break
				continue
			if stage._current_prompt.prompt_type == "select_position":
				var choice: Dictionary = stage._current_prompt.choices[0]
				stage._submit_single_action(stage._current_prompt.prompt_id, choice.action_index)
				continue
			if stage._current_prompt.prompt_type == "select_idle_cmd" and stage._hand_fan._slots.size() < _prior_count and not stage._active_board().get_zone_card_data(_target).is_empty():
				_placed = true
				await _check_monster_talk(stage)
				break
	if _placed and _failure.is_empty():
		current_scene.call("_on_hud_action", "return_to_deck_editor")
		await scene_changed
		var restored := current_scene.get_node_or_null("UILayer/DeckEditorOverlay")
		if not restored or not restored.visible or not restored.call("has_unsaved_changes") or restored.call("export_deck_text") != draft:
			_failure = "试手结束后未恢复卡组编辑器或者草稿内容发生变化。"
		elif bridge.call("has_unsaved_editor_draft"):
			_failure = "编辑器已恢复，但跨场景暂存仍然存在。"
		else:
			restored.call("refresh_after_external_data_change")
			if restored.call("export_deck_text") != draft:
				_failure = "刷新外部数据后草稿丢失。"
	if _placed and _failure.is_empty():
		print("Duel live UI smoke OK / core=", _expected_core, " / LP=", _session.start_lp, " / hand=", _session.start_hand, " / zone=", _target, " / 3D + 2D spirit talk / draft restored")
		router.call("goto_main_menu")
		for i in 3: await process_frame
		quit(0)
	else:
		push_error(_failure if _failure != "" else "真实试手超时，最后询问 %s，落点 %s，初始询问 #%s" % [_last_prompt, _target, _handoff_id])
		quit(1)


func _on_backend_event(kind: String, data: Dictionary) -> void:
	if kind == "duel_session_created":
		_session = data
		if data.get("ocg_engine") != _expected_core:
			_failure = "试手使用的核心与设置不符，期望 %s，实际 %s" % [_expected_core, data.get("ocg_engine")]
	elif kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
		_failure = data.get("message", kind)


func _play_hand(stage: Node) -> void:
	var hand = stage._hand_fan
	for action in stage._current_prompt.choices:
		if action.kind != "summon" or not action.zone.begins_with("Hand["):
			continue
		var face_down: bool = action.kind != "summon"
		var index: int = stage._extract_bracket_index(action.zone)
		var slot: Dictionary = hand._slots[index]
		var zones: Array = stage._get_valid_drop_zones(slot.hand_seq, slot.card_data, face_down)
		if zones.is_empty(): continue
		_target = zones[0]
		for preferred in ["self:M3", "self:S3"]:
			if preferred in zones: _target = preferred
		_handoff_id = stage._current_prompt.prompt_id
		_prior_count = hand._slots.size()
		var end: Vector2 = stage._active_board().get_zone_screen_pos(_target)
		_touch(1, slot.pos, true)
		var move := InputEventScreenDrag.new()
		move.index = 1
		move.position = end
		root.push_input(move, true)
		if hand._drag_is_set_mode != face_down:
			_touch(2, end, true)
			_touch(2, end, false)
		if not hand.is_dragging() or hand._drag_is_set_mode != face_down:
			_failure = "原生触屏拖放或表示切换未响应"
		_touch(1, end, false)
		return
	_failure = "默认卡组试手没有可上场的候选牌"


func _check_monster_talk(stage: Node) -> void:
	var pid: int = stage._current_prompt.prompt_id
	var sid: String = _session.session_id
	var hud: Control = stage._hud
	var view: Dictionary = hud.call("monster_talk_view", sid, pid)
	if view.is_empty() or view.targets.size() != 1 or view.targets[0].zone != _target:
		_failure = "表侧怪兽名单与实际召唤区域不一致"
		return
	var code: int = view.targets[0].code
	if hud.call("monster_talk_response", sid, pid, "oppo:M1", code, "call") != "" or hud.call("monster_talk_response", sid, pid, _target, code + 1, "call") != "" or hud.call("monster_talk_response", sid, pid, _target, code, "unlisted") != "" or hud.call("monster_talk_response", sid, _handoff_id, _target, code, "listen") != "" or not hud.call("monster_talk_view", "other", pid).is_empty():
		_failure = "错误会话、区域、卡片、动作或过期询问触发了互动"
		return
	for flat in [false, true]:
		stage._set_view_mode_2d(flat)
		if flat:
			var key := InputEventKey.new()
			key.keycode = KEY_T
			key.pressed = true
			root.push_input(key, true)
			key.pressed = false
			root.push_input(key, true)
		else:
			stage._on_hud_action("gal_talk")
		await process_frame
		var panel = stage._spirit_panel
		if not panel.visible or hud.is_processing_input():
			_failure = "互动面板未打开或未独占输入"
			return
		for action in ["call", "listen", "encourage"]:
			if not panel._keys.has(action):
				_failure = "互动选项未加载：" + action
				return
			var before: String = panel._reply.text
			if flat and action == "call":
				var point: Vector2 = panel._keys[action].get_global_rect().get_center()
				_touch(1, point, true)
				_touch(1, point, false)
				await process_frame
			else:
				panel._keys[action].pressed.emit()
			if panel._line.is_empty() or panel._reply.text.is_empty() or panel._reply.text == before:
				_failure = "缺少怪兽回应 %s / 2D=%s / code=%d / visible=%s / before=%s / after=%s" % [
					action, flat, code, panel.visible, before, panel._reply.text]
				return
		stage._on_hud_action("auto_step")
		if not stage._handle_cancel_or_back() or panel.visible or not hud.is_processing_input() or stage._current_prompt.get("prompt_id") != pid:
			_failure = "互动后原询问被推进或未正确恢复输入"
			return
		await process_frame


func _touch(index: int, point: Vector2, down: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.position = point
	event.pressed = down
	root.push_input(event, true)
