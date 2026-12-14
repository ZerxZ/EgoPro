extends SceneTree
## 主动暂停真实四席观战，让房间先推进。恢复后沿用正式演出队列与 ACK。

var _session := ""
var _previous_session := ""
var _failure := ""
var _last_seq := 0
var _ended := false
var _captures := 0
var _mixed := false
var _manual_actions := 0


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var bridge := root.get_node("BackendBridge")
	var router := root.get_node("SceneRouter")
	_mixed = "mixed" in OS.get_cmdline_user_args()
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = bridge.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".duel-lab")):
		push_error("需要隔离的对战测试工程，见 docs/DUEL_DIAGNOSTICS.md")
		quit(1)
		return

	bridge.call("set_ocg_engine", "native")
	bridge.connect("SystemEventEmitted", _on_system)
	bridge.connect("DuelPresentationEmitted", _on_presentation)
	bridge.connect("DuelPromptRequested", _on_prompt)
	Engine.max_fps = 40
	Engine.time_scale = 4.0
	router.call("goto_duel", {
		"mode_key": "tag_2v2",
		"spectate": true,
		"player_deck_id": "builtin:starlight_aria",
		"partner_deck_id": "builtin:vanguard_leon",
		"bot_deck_id": "builtin:vanguard_leon",
		"opp2_deck_id": "builtin:starlight_aria",
	})
	await scene_changed
	var stage = current_scene
	var started := Time.get_ticks_msec()
	var interrupted := false
	var paused_at := 0
	var resumed := _mixed
	var caught_up := false
	var capture := DisplayServer.get_name() != "headless" and OS.get_environment("EGOPRO_CAPTURE_TAG") == "1"
	var next_capture := 0
	while _failure.is_empty() and Time.get_ticks_msec() - started < 90000:
		await process_frame
		if _session.is_empty(): continue
		if not interrupted:
			if _last_seq == 0: continue
			_previous_session = _session
			_session = ""
			_last_seq = 0
			interrupted = true
			stage._on_hud_action("rematch" if _mixed else "rematch_spectate")
			continue
		if paused_at == 0:
			if stage._duel_result_recorded or stage._current_prompt.get("session_id", _session) != _session:
				_failure = "重开后仍保留旧局操作或结算"
				break
			stage._on_hud_action("toggle_speed" if _mixed else "toggle_pause")
			paused_at = Time.get_ticks_msec()
		if not resumed:
			if Time.get_ticks_msec() - paused_at < 14000: continue
			if _last_seq <= 0 or stage._event_queue.is_empty() or not stage._is_paused:
				_failure = "暂停时没有保留观战队列"
				break
			stage._on_hud_action("toggle_pause")
			stage._on_hud_action("toggle_speed")
			resumed = true
		if stage._hud.call("is_reveal_hold_active"):
			stage._hud.call("dismiss_reveal_toast")
		if _mixed and not stage._current_prompt.is_empty():
			_manual_actions += 1
			stage._on_hud_action("auto_step")
		if capture and stage._current_turn >= 3 and not stage._duel_result_recorded and _captures < 12 and Time.get_ticks_msec() >= next_capture:
			next_capture = Time.get_ticks_msec() + 550
			await _capture(workspace)
		if not _ended or not stage._duel_result_recorded: continue
		var line: String = bridge.call("get_duel_diagnostics")
		if line.contains("session=" + _session) and line.contains("ack=%d/%d " % [_last_seq, _last_seq]):
			caught_up = true
			break

	var summary: String = bridge.call("get_duel_diagnostics")
	if _mixed and _manual_actions == 0 and _failure.is_empty():
		_failure = "混合双打没有出现本地操作"
	if not _failure.is_empty() or not caught_up or not stage._current_prompt.is_empty():
		push_error("四席观战未完成 %s / %s" % [_failure, summary])
		quit(1)
		return
	print("Duel diagnostics UI smoke OK / actions=", _manual_actions, " / ", summary)
	router.call("goto_main_menu")
	for i in 4: await process_frame
	quit(0)


func _on_system(kind: String, data: Dictionary) -> void:
	if kind == "duel_session_created":
		_session = data.session_id
		if _session == _previous_session: _failure = "重开后会话 ID 未切换"
		var expect_spectator := _previous_session.is_empty() or not _mixed
		if not data.get("is_tag") or data.get("spectate") != expect_spectator or data.get("ocg_engine") != "native":
			_failure = "核心、双打或观战标志不符"
	elif kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
		_failure = kind


func _on_presentation(seq: int, kind: String, data: Dictionary) -> void:
	if data.get("session_id") != _session: return
	if seq <= _last_seq: _failure = "演出序号倒退"
	_last_seq = seq
	if kind == "duel_ended":
		_ended = true
		if int(data.win_reason_code) in [0, 3, 4]: _failure = "投降、超时或断线"


func _on_prompt(_id: int, _kind: String, _data: Dictionary) -> void:
	if not _mixed or _previous_session.is_empty():
		_failure = "观众收到操作询问"


func _capture(workspace: String) -> void:
	await RenderingServer.frame_post_draw
	_captures += 1
	var path := workspace.path_join("tag-%02d.png" % _captures)
	if root.get_texture().get_image().save_png(path) != OK:
		_failure = "无法保存对战画面"
