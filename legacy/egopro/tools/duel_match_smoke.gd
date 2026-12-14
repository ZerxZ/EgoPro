extends SceneTree
## 用项目自带的测试卡组走完一局，沿用正式询问、代打、演出队列与结算。
var _failure := ""
var _session := ""
var _finished := false
var _expected_core := "native"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var bridge := root.get_node("BackendBridge")
	var current: String = bridge.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return
	var router := root.get_node("SceneRouter")
	var args := OS.get_cmdline_user_args()
	if not args.is_empty(): _expected_core = args[0]
	bridge.call("set_ocg_engine", _expected_core)
	bridge.connect("SystemEventEmitted", _on_system)
	bridge.connect("DuelPresentationEmitted", _on_step)
	Engine.max_fps = 40
	Engine.time_scale = 4.0
	router.call("goto_duel", {
		"mode_key": "single_1v1",
		"player_deck_id": "builtin:starlight_aria",
		"bot_deck_id": "builtin:vanguard_leon",
	})
	await scene_changed
	var stage = current_scene
	stage._on_hud_action("toggle_speed")
	var started := Time.get_ticks_msec()
	var seen := {}
	var kinds := {}
	while _failure.is_empty() and not stage._duel_result_recorded:
		await process_frame
		if Time.get_ticks_msec() - started > 90000:
			_failure = "对局未在时限内结算，已提交 %d 步，队列中剩余 %d 条演出" % [seen.size(), stage._event_queue.size()]
			break
		if stage._hud.call("is_reveal_hold_active"):
			stage._hud.call("dismiss_reveal_toast")
		if stage._current_prompt.is_empty(): continue
		var request: Dictionary = stage._current_prompt
		if _session.is_empty() or request.get("session_id") != _session or seen.has(request.prompt_id):
			_failure = "询问重复或不属于当前会话"
			break
		seen[request.prompt_id] = true
		kinds[request.prompt_type] = int(kinds.get(request.prompt_type, 0)) + 1
		stage._on_hud_action("auto_step")
		# 连击不能替下一次询问做选择。
		stage._on_hud_action("auto_step")
		if not stage._current_prompt.is_empty():
			_failure = "代打后旧询问仍在接受操作"
	if not _finished or not stage._duel_result_recorded or not stage._current_prompt.is_empty() or not kinds.has("select_idle_cmd"):
		if _failure.is_empty(): _failure = "缺少真实主要阶段、终场事件，或结算时仍有未关闭的询问"
	if not _failure.is_empty():
		push_error("%s / %s" % [_failure, kinds])
		quit(1)
		return
	print("Duel match UI smoke OK / core=", _expected_core, " / turns=", stage._current_turn, " / prompts=", seen.size(), " / ", kinds)
	router.call("goto_main_menu")
	for i in 4: await process_frame
	quit(0)


func _on_system(kind: String, data: Dictionary) -> void:
	if kind == "duel_session_created":
		_session = data.session_id
		if data.get("ocg_engine") != _expected_core:
			_failure = "实际对局核心与备战选择不符，期望 %s，实际 %s" % [_expected_core, data.get("ocg_engine")]
	elif kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
		_failure = data.get("message", kind)


func _on_step(_seq: int, kind: String, _data: Dictionary) -> void:
	if kind == "duel_ended": _finished = true
