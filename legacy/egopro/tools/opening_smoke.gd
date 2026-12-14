extends SceneTree
## 通过隔离项目中启用的渡口序章，检查脚本选项能直接交给剧场邀约面板。


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 5) -> void:
	for i in count:
		await process_frame


func _key(code: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = pressed
		root.push_input(event, true)
		await _frames(4)


func _run() -> void:
	var api := root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return
	Engine.max_fps = 60
	var stage := (load("res://frontend/rpg/era_rpg_stage.tscn") as PackedScene).instantiate()
	root.add_child(stage)
	current_scene = stage
	await _frames(15)
	var host := stage.get_node("ExplorationEgoUiHost")
	var panel = stage.get_node("DuelInvitation")
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	host.call("set_preview_overlay_for_test", false, false, 0, "", false, false, "", false, 4)
	await _frames()
	var flags: Dictionary = host.call("get_debug_overlay_flags_for_test")
	for i in 12:
		if flags.vn_choices > 0 or not flags.vn:
			break
		await _key(KEY_SPACE)
		flags = host.call("get_debug_overlay_flags_for_test")
	if not flags.vn or flags.vn_choices != 2 or not flags.vn_saved:
		push_error("开局 Mod 未显示切磋和离开两个选项 %s" % flags)
		quit(1)
		return
	# 空格可结束打字，也可确认首个选项。
	for i in 3:
		if panel.visible or not host.call("get_debug_overlay_flags_for_test").vn:
			break
		await _key(KEY_SPACE)
	await _frames(10)
	if not panel.visible or panel._view.npc != "tushan_feiying" or panel._choice != "friendly":
		push_error("序章未立即交给指定对手的切磋面板 %s" % host.call("get_debug_overlay_flags_for_test"))
		quit(1)
		return
	await _key(KEY_ESCAPE)
	await _key(KEY_A)
	if panel.visible or not stage.get_node("ActionDrawer").visible:
		push_error("取消邀约后行动异常")
		quit(1)
		return
	print("Mod opening UI smoke OK")
	quit(0)
