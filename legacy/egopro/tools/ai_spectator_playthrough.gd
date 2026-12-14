extends Node
## 隔离的 Windows 观战回归。只走大厅入口，回放确认交给正常的决斗场景。
var _bridge: Node
var _folder := ""
var _mode := ""
var _session := ""
var _error := ""
var _last_seq := 0
var _result: Dictionary
var _totals := {}


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	for i in 24:
		await get_tree().process_frame
	_bridge = get_tree().root.get_node("BackendBridge")
	var expected := OS.get_environment("EGOPRO_PORTABLE_TEST").replace("\\", "/").simplify_path()
	var current: String = _bridge.call("get_workspace_info").game_root
	if expected.is_empty() or current.replace("\\", "/").simplify_path() != expected or not FileAccess.file_exists(expected.path_join(".ui-test")):
		push_error("需要隔离的 Windows 测试工程")
		get_tree().quit(1)
		return
	_folder = expected.get_base_dir()
	_bridge.connect("SystemEventEmitted", _system)
	_bridge.connect("DuelPresentationEmitted", _present)
	_bridge.connect("DuelPromptRequested", _prompt)
	_bridge.call("set_ocg_engine", "native")
	Engine.time_scale = 3.0
	for key in ["single_1v1", "tag_2v2"]:
		_mode = key
		await _play()
		if not _error.is_empty():
			push_error(_error + " " + str(_bridge.call("get_duel_diagnostics")))
			get_tree().quit(1)
			return
	print("All AI watch OK")
	get_tree().quit(0)


func _play() -> void:
	_session = ""
	_last_seq = 0
	_totals = {}
	_result = {}
	var lobby := get_tree().current_scene
	if not lobby or not lobby.has_method("_on_lobby_start_duel"):
		_error = "未进入大厅"
		return
	lobby.call("_on_lobby_start_duel", _mode, "builtin:astral_mecha", "builtin:lyra_magica",
			"builtin:chrono_dragon", "builtin:ego_resonance", true, false)
	await get_tree().scene_changed
	var stage := get_tree().current_scene
	var started := Time.get_ticks_msec()
	var last_progress := started
	var next_sample := started
	var last_ack := ""
	var last_seq := -1
	var captured_turn := 0
	var fast := false
	while _error.is_empty() and Time.get_ticks_msec() - started < 170000:
		await get_tree().process_frame
		if _session.is_empty():
			continue
		if not fast:
			stage.call("_on_hud_action", "toggle_speed")
			fast = true
		var turn := int(stage.get("_current_turn"))
		if turn > captured_turn and turn >= 2 and turn < 16 and not stage.get("_duel_result_recorded"):
			captured_turn = turn
			await _shot("turn%02d" % turn)
		var now := Time.get_ticks_msec()
		if now < next_sample:
			continue
		next_sample = now + 250
		var diag: String = _bridge.call("get_duel_diagnostics")
		var ack := diag.get_slice("ack=", 1).get_slice(" ", 0)
		if _last_seq != last_seq or ack != last_ack:
			last_seq = _last_seq
			last_ack = ack
			last_progress = now
		if now - last_progress > 21000:
			await _shot("wait")
			_error = "房间与前端确认同时停顿超过 21 秒"
			return
		if _result.is_empty() or not stage.get("_duel_result_recorded") or ack != "%d/%d" % [_last_seq, _last_seq]:
			continue
		for i in 40:
			await get_tree().process_frame
		await _shot("result")
		print("WATCHED ", _mode, " turns=", _result.turn_count, " LP=", _result.self_lp, "/", _result.oppo_lp,
				" reason=", _result.win_reason_code, " actions=", _totals, " ", diag)
		var reason := int(_result.win_reason_code)
		if diag.count("/windbot") != (4 if _mode == "tag_2v2" else 2) or (reason not in [1, 2] and reason < 16):
			_error = "席位或胜负原因异常"
			return
		get_tree().root.get_node("SceneRouter").call("goto_main_menu")
		await get_tree().scene_changed
		for i in 28:
			await get_tree().process_frame
		return
	if _error.is_empty():
		_error = "观战超时"


func _shot(key: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	var path := _folder.path_join(_mode + "-" + key + ".png")
	if get_tree().root.get_texture().get_image().save_png(path) != OK:
		_error = "截图写入失败"


func _system(kind: String, data: Dictionary) -> void:
	if kind == "duel_session_created":
		_session = data.session_id
		if data.is_tag != (_mode == "tag_2v2") or not data.spectate or data.ocg_engine != "native":
			_error = "观战房间模式或核心不匹配"
	elif kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
		_error = kind + " " + str(data.get("message", ""))


func _prompt(_id, _type, _args) -> void:
	_error = "观众收到了操作询问"


func _present(seq: int, kind: String, data: Dictionary) -> void:
	if _session.is_empty() or data.get("session_id") != _session:
		return
	if seq <= _last_seq:
		_error = "演出序号重复或倒退"
	_last_seq = seq
	if kind == "duel_step":
		var key: String = data.step_kind
		if key == "summon":
			print("SUMMON ", data.card.code, " ", data.card.name, " ", data.summon_category)
		_totals[key] = _totals.get(key, 0) + 1
	elif kind == "duel_ended":
		if not data.get("spectate", false) or not String(data.get("solo_reward_message", "")).is_empty():
			_error = "观战结算混入了个人奖励或席位"
		_result = data
