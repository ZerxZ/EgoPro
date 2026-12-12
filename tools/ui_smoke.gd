extends SceneTree
## 编译 EgoPro.csproj 后用 tools/test_ui.ps1 从隔离工作区运行。
## 使用真实 HUD 和原生 LineEdit。只检查事件传递，系统输入法仍需要手机验证。

const TITLE := 0
const SPINE_GALLERY := 9
const NEW_GAME := 11

var _failed := false


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 5) -> void:
	for i in count:
		await process_frame


func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)


func _tap(point: Vector2, emulate_mouse := true) -> void:
	for down in [true, false]:
		var touch := InputEventScreenTouch.new()
		touch.pressed = down
		touch.position = point
		root.push_input(touch, true)
		if emulate_mouse:
			var mouse := InputEventMouseButton.new()
			mouse.device = -1
			mouse.pressed = down
			mouse.button_index = MOUSE_BUTTON_LEFT
			mouse.position = point
			root.push_input(mouse, true)
		await process_frame
	await _frames()


func _press(keycode: Key, unicode := 0) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.unicode = unicode
	event.pressed = true
	root.push_input(event, true)
	await process_frame


func _check_edit(host: Node, slot: String, emulate_mouse: bool) -> LineEdit:
	var edit := host.get_node_or_null("EgoLineEdit_" + slot) as LineEdit
	_check(edit != null and edit.is_visible_in_tree(), slot + " 输入框不可见")
	if edit == null:
		return null
	var rect := edit.get_global_rect()
	_check(root.get_visible_rect().encloses(rect), slot + " 超出视口")
	_check(edit.virtual_keyboard_enabled and edit.virtual_keyboard_show_on_focus, slot + " 未启用软键盘")
	await _tap(rect.get_center(), emulate_mouse)
	_check(root.gui_get_focus_owner() == edit and edit.is_editing(), slot + " 触摸未进入编辑状态")
	edit.select_all()
	await _press(KEY_NONE, "星".unicode_at(0))
	await _press(KEY_NONE, "河".unicode_at(0))
	await _press(KEY_SPACE, 32)
	await _press(KEY_X, 88)
	await _frames()
	_check(edit.text == "星河 X" and edit.is_editing(), slot + " 中文、空格或字母录入失败")
	return edit


func _check_engine_settings(lobby: Control, settings: Control) -> void:
	var api := root.get_node("BackendBridge")
	var initial: Dictionary = api.call("get_catalog_snapshot")
	_check(initial.ocg_engine == "native" and not initial.developer_mode, "全新项目应默认使用原生核心")
	lobby.emit_signal("LobbyActionRequested", "open_engine_picker")
	await _frames()
	_check(settings.call("is_settings_open") and not lobby.visible, "大厅核心选择入口未打开设置")
	settings.call("handle_back_action")
	await _frames()
	_check(settings.call("is_settings_open"), "普通模式应可选择核心，返回先关闭选择器")

	var save_dir: String = api.call("get_workspace_info").saves_root
	for engine in ["edo", "kcg"]:
		settings.emit_signal("SettingsActionRequested", "set_ocg_engine:" + engine)
		await _frames()
		_check(api.call("get_ocg_engine") == engine and api.call("get_catalog_snapshot").ocg_engine == engine, "核心选项未同步到目录 " + engine)
		var json := FileAccess.get_file_as_string(save_dir.path_join("launcher_settings.json")).trim_prefix("\uFEFF")
		var saved = JSON.parse_string(json)
		_check(saved is Dictionary and saved.get("ocg_engine") == engine, "核心选项未写入隔离项目设置 " + engine)

	settings.emit_signal("SettingsActionRequested", "set_ocg_engine:ego_ocg")
	_check(api.call("get_ocg_engine") == "native", "普通模式不应启用实验核心")
	settings.emit_signal("SettingsActionRequested", "set_developer_mode:1")
	settings.emit_signal("SettingsActionRequested", "set_ocg_engine:ego_ocg")
	_check(api.call("get_ocg_engine") == "ego_ocg", "开发者模式未能启用实验核心")
	settings.emit_signal("SettingsActionRequested", "set_ocg_engine:kcg")
	settings.emit_signal("SettingsActionRequested", "set_developer_mode:0")
	_check(api.call("get_ocg_engine") == "kcg", "关闭开发者模式后丢失了正式核心选择")
	api.call("set_developer_mode", initial.developer_mode)
	api.call("set_ocg_engine", initial.ocg_engine)
	settings.call("handle_back_action")
	await _frames()
	_check(lobby.visible and not settings.call("is_settings_open"), "关闭核心设置后未返回大厅")


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = root.get_node("BackendBridge").call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试存档。")
		quit(1)
		return
	root.content_scale_factor = 1.5
	var main := (load("res://frontend/main/main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	current_scene = main
	var lobby := main.get_node("UILayer/MainLobbyOverlay")
	await _frames(12)
	lobby.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
	lobby.call("set_preview_screen_for_test", TITLE, 0)
	await _frames()
	await _press(KEY_ENTER)
	await _frames()
	_check(not lobby.call("is_on_title_screen"), "标题页确认未进入大厅")
	await _check_engine_settings(lobby, main.get_node("UILayer/GameSettingsOverlay"))

	var picker = main.get_node("UILayer/PortraitPicker")
	lobby.emit_signal("PortraitPickerRequested", "")
	await _frames()
	_check(picker.visible and picker._labels.has("npc:guest_fixture"), "首页未发现 Mod 立绘")
	if picker.visible:
		picker._reset()
		picker._search.text = "guest_fixture"
		picker._fill()
		await _frames()
		if picker._keys.has("tile0"):
			await _tap(picker._keys.tile0.get_global_rect().get_center())
		_check(picker._chosen == PackedStringArray(["npc:guest_fixture"]), "首页筛选后未正确选择 Mod")
		picker._search.clear()
		picker._fill()
		await _frames()
		picker._keys.tile0.pressed.emit()
		picker._keys.tile1.pressed.emit()
		var cast: PackedStringArray = picker._chosen.duplicate()
		_check(cast.size() == 3, "首页未能多选三人")
		picker._keys.confirm.pressed.emit()
		await _frames()
		lobby.call("sync_catalog_snapshot", root.get_node("BackendBridge").call("get_catalog_snapshot"))
		_check(not picker.visible and lobby.visible and lobby.call("portrait_options", "").chosen == cast, "首页同台顺序未保存")
		picker.open_picker("")
		picker._reset()
		await _press(KEY_ESCAPE)
		_check(lobby.visible and lobby.call("portrait_options", "").chosen == cast, "取消预览修改了首页名单")

	lobby.call("set_preview_screen_for_test", NEW_GAME, 1)
	await _frames()
	var name_edit := await _check_edit(lobby, "newgame_player_name", false)
	await _tap(Vector2(90, 260))
	_check(root.gui_get_focus_owner() == null, "点空白未释放焦点")
	var menu := InputEventJoypadButton.new()
	menu.button_index = JOY_BUTTON_START
	menu.pressed = true
	root.push_input(menu, true)
	await _frames()
	_check(name_edit != null and not name_edit.is_visible_in_tree(), "姓名框穿透菜单")
	lobby.call("handle_back_action")
	await _frames()
	_check(name_edit != null and name_edit.is_visible_in_tree() and name_edit.text == "星河 X", "关闭菜单后姓名丢失")
	lobby.call("set_ui_font_scale", 2.0)
	await _frames()
	await _check_edit(lobby, "newgame_player_name", true)
	lobby.call("handle_back_action")
	await _frames()
	_check(root.gui_get_focus_owner() == null and name_edit != null and name_edit.visible, "返回未先结束姓名编辑")

	lobby.call("set_ui_font_scale", 1.08)
	lobby.call("set_preview_screen_for_test", SPINE_GALLERY, 0)
	await _frames()
	await _check_edit(lobby, "lobby_spine_search", true)
	main.call("_on_open_deck_editor")
	await _frames(10)
	await _check_edit(main.get_node("UILayer/DeckEditorOverlay"), "deck_search", true)
	main.queue_free()
	await _frames()
	# 决斗舞台依赖 SceneRouter 等 Autoload，在项目运行环境中检查脚本加载。
	var duel := load("res://frontend/duel/duel_stage.tscn") as PackedScene
	_check(duel != null and duel.can_instantiate(), "决斗舞台场景无法加载")
	if duel != null and duel.can_instantiate():
		var stage := duel.instantiate()
		_check(stage.get_script() != null and stage.get_script().can_instantiate(), "决斗舞台脚本编译失败")
		stage.free()
	if not _failed:
		print("UI smoke OK")
	quit(1 if _failed else 0)
