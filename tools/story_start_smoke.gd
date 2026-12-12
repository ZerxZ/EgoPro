extends SceneTree
## 真实签约、序章选牌、切磋筹备。使用 test_ui.ps1 的 1600 × 900 设计坐标。

const NEW_GAME := 11


func _initialize() -> void:
	_run.call_deferred()


func _frames(count: int) -> void:
	for i in count:
		await process_frame


func _key(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		if code >= KEY_1 and code <= KEY_9:
			event.unicode = code
		event.pressed = down
		root.push_input(event, true)
		await _frames(4)


func _fail(reason: String) -> void:
	push_error(reason)
	quit(1)


func _run() -> void:
	var api := root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		_fail("请用 tools/test_ui.ps1 创建独立测试项目。")
		return
	Engine.max_fps = 40
	root.size = Vector2i(1280, 720)
	root.content_scale_size = Vector2i(1600, 900)
	var main := (load("res://frontend/main/main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	current_scene = main
	await _frames(18)
	main.get_node("UILayer/MainLobbyOverlay").call("set_preview_screen_for_test", NEW_GAME, 2)
	await _frames(18)
	for down in [true, false]:
		var touch := InputEventScreenTouch.new()
		touch.pressed = down
		touch.position = Vector2(1260, 770)
		root.push_input(touch, true)
		await process_frame
	for i in 200:
		if current_scene != null and current_scene.has_node("ExplorationEgoUiHost"):
			break
		await process_frame
	if current_scene == null or not current_scene.has_node("ExplorationEgoUiHost"):
		_fail("触摸签署契约后未进入剧场 %s / %s" % [root.get_visible_rect(), current_scene])
		return
	var host := current_scene.get_node("ExplorationEgoUiHost")
	var panel = current_scene.get_node("DuelInvitation")
	await _frames(18)
	var route := [KEY_2, KEY_1] # 签约、第一副牌
	route.append_array(_trial_choices())
	var choice_step := 0
	for step in 60:
		if panel.visible: break
		var flags: Dictionary = host.call("get_debug_overlay_flags_for_test")
		if not flags.vn:
			await _frames(6)
			break
		if flags.vn_choices == 0:
			await _key(KEY_SPACE)
			continue
		if flags.vn_choices != (4 if choice_step == 2 else 3) or route.is_empty() or not flags.vn_saved:
			_fail("序章分支或存档异常 %s" % flags)
			return
		await _frames(55)
		await _key(route.pop_front())
		choice_step += 1
		await _frames(8)
	if not route.is_empty() or not panel.visible or panel._view.npc != _trial_opponent() or panel._choice != "friendly" or panel._confirm.disabled:
		_fail("从建档进入试牌时对手、赌约或出战状态有误 %s" % host.call("get_debug_overlay_flags_for_test"))
		return
	if not String(api.call("get_active_world_duel_deck_id")).begins_with("story:"):
		_fail("序章选牌未装入独立故事卡组")
		return
	await _trial_ready(panel)


func _trial_choices() -> Array:
	return [KEY_1]


func _trial_opponent() -> String:
	return "tushan_feiying"


func _trial_ready(_panel) -> void:
	await _key(KEY_ESCAPE)
	await _after_registration()


func _after_registration() -> void:
	await _key(KEY_A)
	if current_scene.get_node("DuelInvitation").visible or not current_scene.get_node("ActionDrawer").visible:
		_fail("退出试牌后无法打开行动总览")
		return
	print("Story registration UI smoke OK / touch / 3 choices / trial / actions")
	quit(0)
