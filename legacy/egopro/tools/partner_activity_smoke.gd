extends SceneTree
## 验证 Mod 的真实行动入口、输入隔离、学习、撤销旧请求及返回。

func _initialize() -> void:
	_run.call_deferred()


func _frames() -> void:
	for i in 7: await process_frame


func _key(k: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = k
		event.pressed = down
		root.push_input(event, true)
		await _frames()


func _fail(reason: String) -> void:
	push_error(reason)
	quit(1)


func _run() -> void:
	var api := root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		_fail("请使用隔离工程。")
		return
	var stage := (load("res://frontend/rpg/era_rpg_stage.tscn") as PackedScene).instantiate()
	root.add_child(stage)
	current_scene = stage
	var host := stage.get_node("ExplorationEgoUiHost")
	var drawer = stage.get_node("ActionDrawer")
	var panel = stage.get_node("PartnerActivity")
	await _frames()
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _key(KEY_A)
	if not drawer.visible:
		_fail("无法打开行动总览。")
		return
	var rows: Array = drawer._view.tabs[0].rows
	if not rows.any(func(r): return r.code == 710 and r.enabled) or not rows.any(func(r): return r.code == 605):
		_fail("启用 Mod 后缺少行动或常用页原有剧场入口。")
		return
	host.call("stage_action", 0, 710)
	await _frames()
	if not panel.visible or drawer.visible or not panel.is_ancestor_of(root.gui_get_focus_owner()):
		_fail("伙伴面板未获得独占焦点。")
		return
	var old: Dictionary = api.call("partner_activity_view", 710, panel._npc)
	if not panel._keys.training_drill.disabled:
		_fail("未达到要求的演练不应开放。")
		return
	for id in ["training_listen", "training_signal", "training_drill", "training_reflect", "training_technique"]:
		var button: Button = panel._keys[id]
		if button.disabled:
			_fail("未能解锁 " + id + " / " + panel._reply)
			return
		button.grab_focus()
		await _key(KEY_ENTER)
		if panel._reply == "":
			_fail("缺失训练反馈。")
			return
	if api.call("partner_activity_action", 710, old.npc, "training_listen", old.revision).success:
		_fail("旧快照重复执行。")
		return
	if not panel._keys.training_rapport.disabled:
		_fail("共鸣珠被重复花费。")
		return
	for sz in [Vector2i(1280,720), Vector2i(2560,1080), Vector2i(1080,2340)]:
		root.content_scale_size = sz
		host.call("set_ui_font_scale", 2.0)
		panel._schedule()
		await _frames()
		if not panel.is_ancestor_of(root.gui_get_focus_owner()):
			_fail("面板重排丢失焦点。")
			return
	await _key(KEY_ESCAPE)
	if panel.visible or drawer.visible:
		_fail("无法正常退出伙伴面板。")
		return
	await _key(KEY_A)
	if not drawer.visible:
		_fail("返回后未恢复剧场输入。")
		return
	print("Partner activity UI smoke OK")
	quit(0)
