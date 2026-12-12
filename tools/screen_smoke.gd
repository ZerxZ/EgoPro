extends SceneTree
## 在临时项目中渲染大厅子页，检查切换界面后残留的输入焦点和面板。
var _failed := false

func _initialize() -> void:
	_run.call_deferred()

func _frames(count := 3) -> void:
	for i in count:
		await process_frame

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)

func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var api := root.get_node("BackendBridge")
	var current: String = api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试存档。")
		quit(1)
		return
	var main := (load("res://frontend/main/main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	current_scene = main
	await _frames(12)
	var lobby: Control = main._lobby
	lobby.call("set_simulated_safe_area_for_test", 54, 28, 16, 36)
	var sizes := [Vector2i(1280,720), Vector2i(2560,1080), Vector2i(1080,2340), Vector2i(854,480)]
	var themes := ["skyline", "midnight", "dusk", "pine"]
	var locales := ["zh-CN", "en-US", "ja-JP", "zh-CN"]
	for idx in sizes.size():
		root.size = sizes[idx]
		api.call("set_ui_theme", themes[idx])
		api.call("set_locale", locales[idx])
		lobby.call("set_ui_font_scale", 2.0 if idx == 3 else 1.0)
		await _frames()
		for screen in [0, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 12]:
			lobby.call("set_preview_screen_for_test", screen, 1)
			await _frames()
			_check(lobby.is_visible_in_tree() and lobby.size.x > 0 and lobby.size.y > 0, "大厅页面不可见 %s" % screen)
			var focused := root.gui_get_focus_owner()
			_check(focused == null or focused.is_visible_in_tree(), "已隐藏的控件保留焦点 %s" % screen)
		main.call("_on_open_settings", 0)
		await _frames()
		_check(main._settings.visible and not lobby.visible, "设置未获得独立焦点")
		main.call("_on_open_character_editor")
		await _frames()
		_check(main._chara_editor.visible and not main._settings.visible, "工作台打开失败")
		main._chara_editor.call("close_editor_immediate")
		main.call("_on_character_editor_closed")
		await _frames()
		_check(lobby.visible and not main._chara_editor.visible, "关闭工作台未返回大厅")
	api.call("set_ui_theme", "skyline")
	api.call("set_locale", "zh-CN")
	main.queue_free()
	await _frames()
	if not _failed: print("Screen UI smoke OK / 12 screens x 4 viewports")
	quit(1 if _failed else 0)
