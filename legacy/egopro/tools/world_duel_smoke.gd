extends SceneTree
## 仅在隔离测试项目中，从真实剧场发送挑战，确认故事卡组和战后返回。
var _error := ""
var _created: Dictionary
var _ended: Dictionary
var _bridge: Node
var _router: Node


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 5) -> void:
	for i in count:
		await process_frame


func _fail(reason: String) -> void:
	push_error(reason)
	quit(1)


func _key(k: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = k
		event.pressed = down
		root.push_input(event, true)
		await _frames(3)


func _invite() -> bool:
	var host := current_scene.get_node("ExplorationEgoUiHost")
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames()
	await _key(KEY_A)
	var drawer = current_scene.get_node("ActionDrawer")
	if not drawer.visible:
		return false
	for tab in drawer._view.tabs.size():
		for row in drawer._view.tabs[tab].rows:
			if row.code == 101 and row.enabled:
				host.call("stage_action", tab, 101)
				await _frames(8)
				return current_scene.get_node("DuelInvitation").visible
	return false


func _run() -> void:
	_bridge = root.get_node("BackendBridge")
	_router = root.get_node("SceneRouter")
	var dir := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = _bridge.call("get_workspace_info").game_root
	if dir.is_empty() or current.replace("\\", "/").simplify_path() != dir or not FileAccess.file_exists(dir.path_join(".ui-test")):
		_fail("请用 tools/test_ui.ps1 创建独立测试项目。")
		return
	Engine.max_fps = 40
	_engine_signals()
	_router.call("goto_world")
	await scene_changed
	await _frames(12)
	var pre: Dictionary = _bridge.call("get_rpg_world_snapshot")
	if not pre.get("selected_target") is Dictionary:
		_fail("同室缺少可挑战角色")
		return
	var npc: Dictionary = pre.selected_target
	if not await _invite():
		_fail("行动总览无法向当前角色发出挑战")
		return
	var panel = current_scene.get_node("DuelInvitation")
	if panel._view.npc != npc.id or panel._choice != "friendly" or panel._cards.is_empty():
		_fail("默认对手或友好切磋选项不正确")
		return
	if not panel.is_ancestor_of(root.gui_get_focus_owner()):
		_fail("赌约面板未获取焦点")
		return
	await _key(KEY_ESCAPE)
	if panel.visible or _bridge.call("get_rpg_world_snapshot").duels_played != pre.duels_played:
		_fail("取消筹备不应产生战斗结果")
		return
	if not await _invite():
		_fail("取消后无法重新邀请同一角色")
		return
	panel._send("edit")
	await scene_changed
	await _frames(8)
	if not current_scene.has_method("_on_return_to_duel") or not current_scene.get("_return_to_world"):
		_fail("调整卡组未进入故事卡组编辑器")
		return
	current_scene.call("_on_return_to_duel")
	await scene_changed
	await _frames(10)
	panel = current_scene.get_node("DuelInvitation")
	if not panel.visible or panel._view.npc != npc.id or panel._choice != "friendly":
		_fail("从编辑器返回后未恢复原角色和赌约")
		return
	var deck: String = _bridge.call("get_active_world_duel_deck_id")
	if not deck.begins_with("story:"):
		_fail("测试角色未使用独立故事卡组 %s" % deck)
		return
	if panel._confirm.disabled:
		_fail("默认故事卡组无法出战 %s" % panel._view.deck_warning)
		return
	panel._confirm.emit_signal("pressed")
	await scene_changed
	var stage = current_scene
	Engine.time_scale = 4.0
	stage._on_hud_action("toggle_speed")
	var started := Time.get_ticks_msec()
	while _error.is_empty() and _ended.is_empty():
		await process_frame
		if Time.get_ticks_msec() - started > 90000:
			_error = "剧场对局超时"
			break
		if stage._hud.call("is_reveal_hold_active"):
			stage._hud.call("dismiss_reveal_toast")
		if not stage._current_prompt.is_empty():
			stage._on_hud_action("auto_step")
	if not _error.is_empty():
		_fail(_error)
		return
	if _created.get("player_deck_id") != deck or _created.get("opponent_name") != npc.name:
		_fail("出战卡组或对手与邀请不符")
		return
	# 不等终场演出播完，真实输赢已由后台记录，不能被当成无效取消。
	stage._on_hud_action("open_main_lobby")
	await scene_changed
	Engine.time_scale = 1.0
	await _frames(10)
	var after: Dictionary = _bridge.call("get_rpg_world_snapshot")
	if not current_scene.has_node("ExplorationEgoUiHost") or after.duels_played != pre.duels_played + 1 or after.duels_won != pre.duels_won + int(_ended.won):
		_fail("剧场未正确恢复，或战绩与引擎终场不一致")
		return
	if after.selected_target.id != npc.id or after.selected_target.duels_fought != npc.duels_fought + 1 or after.selected_target.favorability <= npc.favorability:
		_fail("战后未回到原角色或好感结算缺失")
		return
	if not _router.call("consume_world_duel_return").is_empty():
		_fail("同一对局可以重复领奖")
		return
	print("World duel UI smoke OK / turns=", _ended.turn_count, " / npc=", npc.id, " / story deck / single settlement")
	_router.call("goto_main_menu")
	await _frames()
	quit(0)


func _engine_signals() -> void:
	_bridge.connect("SystemEventEmitted", func(kind: String, data: Dictionary):
		if kind == "duel_session_created": _created = data
		if kind in ["duel_start_failed", "duel_runtime_error", "duel_action_rejected"]:
			_error = data.get("message", kind))
	_bridge.connect("DuelPresentationEmitted", func(_seq: int, kind: String, data: Dictionary):
		if kind == "duel_ended": _ended = data)
