extends Node
## 源工程与导出包共用同一条星讯、比赛、赛后回执验证路径。
var _error := ""
var _created: Dictionary
var _ended: Dictionary
var _bridge: Node
var _router: Node


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	await _frames(18)
	_run.call_deferred()


func _frames(count := 5) -> void:
	for i in count:
		await get_tree().process_frame


func _fail(reason: String) -> void:
	push_error(reason)
	get_tree().quit(1)


func _key(k: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = k
		event.pressed = down
		get_tree().root.push_input(event, true)
		await _frames(3)


func _engine_signals() -> void:
	_bridge.connect("SystemEventEmitted", func(kind: String, data: Dictionary):
		if kind == "duel_session_created": _created = data
		if kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
			_error = data.get("message", kind))
	_bridge.connect("DuelPresentationEmitted", func(_seq: int, kind: String, data: Dictionary):
		if kind == "duel_ended": _ended = data)


func _run() -> void:
	_bridge = get_tree().root.get_node("BackendBridge")
	_router = get_tree().root.get_node("SceneRouter")
	var portable := OS.get_environment("EGOPRO_PORTABLE_TEST")
	var expected := OS.get_environment("EGOPRO_PROJECT_DIR") if portable.is_empty() else portable
	var path := expected.replace("\\", "/").simplify_path()
	var current: String = _bridge.call("get_workspace_info").game_root
	if path.is_empty() or current.replace("\\", "/").simplify_path() != path or not FileAccess.file_exists(path.path_join(".ui-test")):
		_fail("请使用隔离测试档")
		return
	if not portable.is_empty():
		for mod in ["era_training", "ryugu_sisters"]:
			if not FileAccess.file_exists(path.path_join("mods/" + mod + "/mod.ers")):
				_fail("未释放内置 Mod " + mod)
				return
		for code in [90000106, 90000201, 90000205, 90000301, 90000313, 90000325, 90000337]:
			var card: Dictionary = _bridge.call("get_card_detail", code)
			var image: String = card.get("art_path", "")
			if image.get_file() != str(code) + ".png" or not FileAccess.file_exists(image):
				_fail("缺失预组卡图 " + str(code))
				return
	Engine.max_fps = 40
	_engine_signals()
	_router.call("goto_world")
	await get_tree().scene_changed
	await _frames(12)
	var before: Dictionary = _bridge.call("get_rpg_world_snapshot")
	var host := get_tree().current_scene.get_node("ExplorationEgoUiHost")
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames()
	await _key(KEY_Y)
	var hub = get_tree().current_scene.get_node("CircuitHub")
	for key in ["tab:cup", "join", "duel"]:
		if not hub.visible or not hub._keys.has(key):
			_fail("季度赛入口缺失 " + key)
			return
		hub._keys[key].grab_focus()
		await _key(KEY_ENTER)
	if not hub._keys.has("confirm"):
		_fail("缺少开赛确认")
		return
	await _capture("24-export-ready")
	hub._keys.confirm.pressed.emit()
	await get_tree().scene_changed
	var stage = get_tree().current_scene
	Engine.time_scale = 4.0
	stage._on_hud_action("toggle_speed")
	var started := Time.get_ticks_msec()
	var photographed := {}
	while _error.is_empty() and _ended.is_empty():
		await get_tree().process_frame
		if Time.get_ticks_msec() - started > 90000:
			_error = "季度赛超时"
			break
		if stage._hud.call("is_reveal_hold_active"): stage._hud.call("dismiss_reveal_toast")
		if not stage._current_prompt.is_empty():
			var prompt: String = stage._current_prompt.get("prompt_type", "")
			if prompt in ["select_idle_cmd", "select_battle_cmd"] and not photographed.has(prompt):
				photographed[prompt] = true
				await _capture("25-export-duel" if prompt == "select_idle_cmd" else "25b-export-battle")
			stage._on_hud_action("auto_step")
	if not _error.is_empty() or _created.get("player_deck_id") != "builtin:astral_mecha" or _created.is_tag:
		_fail("季度赛房间错误 " + _error + str(_created))
		return
	stage._on_hud_action("open_main_lobby")
	await get_tree().scene_changed
	Engine.time_scale = 1.0
	await _frames(12)
	var board = get_tree().current_scene.get_node("CircuitHub")
	var after: Dictionary = _bridge.call("get_rpg_world_snapshot")
	if not board.visible or board._view.id != "cup" or board._view.value != int(_ended.won):
		_fail("赛后没有回到正确的成绩页")
		return
	if after.duels_played != before.duels_played + 1 or after.duels_won != before.duels_won + int(_ended.won):
		_fail("世界与季度赛战绩不符")
		return
	if not _router.call("consume_world_duel_return").is_empty():
		_fail("同一张赛季门票重复结算")
		return
	await _capture("26-export-score")
	var result: String = board._view.note
	if not board._keys.has("investigate"):
		_fail("缺失赛后查档入口")
		return
	board._keys.investigate.grab_focus()
	await _key(KEY_ENTER)
	if not board._keys.has("report"):
		_fail("打完公开赛后没有赛后回执")
		return
	board._keys.report.grab_focus()
	await _key(KEY_ENTER)
	if not board._keys.has("compare"):
		_fail("回执没有解锁两份记录")
		return
	await _capture("27-export-report")
	print("Circuit duel UI smoke OK / turns=", _ended.turn_count, " / ", result)
	await _key(KEY_ESCAPE)
	_router.call("goto_main_menu")
	await _frames()
	get_tree().quit(0)


func _capture(label: String) -> void:
	var dir := OS.get_environment("EGOPRO_PORTABLE_TEST")
	if dir.is_empty() or DisplayServer.get_name() == "headless": return
	await _frames(8)
	await RenderingServer.frame_post_draw
	var dest := dir.get_base_dir().path_join(label + ".png")
	if get_tree().root.get_texture().get_image().save_png(dest) != OK:
		_fail("无法保存导出包截图 " + label)
