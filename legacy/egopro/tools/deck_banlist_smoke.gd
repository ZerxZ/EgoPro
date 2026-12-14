extends "res://tools/deck_interaction_smoke.gd"
## 从真实编辑器打开卡表，验证弹窗搜索、切表、窄屏详情及编辑焦点恢复。
const FIRST := "lf:0:FixtureA"
const SECOND := "lf:1:FixtureB"


func _activate(pos: Vector2, mobile: bool) -> void:
	if mobile:
		await _touch(pos, true)
		await _touch(pos, false)
	else:
		await _move(pos)
		await _mouse(pos, MOUSE_BUTTON_LEFT, true)
		await _mouse(pos, MOUSE_BUTTON_LEFT, false)
	await _frames(4)


func _exercise(mobile: bool) -> void:
	root.content_scale_factor = 1.5 if mobile else 1.0
	await _frames(8)
	var bridge := root.get_node("BackendBridge")
	var main_search := _editor.get_node("EgoLineEdit_catalog_search") as LineEdit
	var draft: String = _editor.call("export_deck_text")
	var active: String = bridge.call("get_catalog_snapshot").active_banlist_id
	# 宽屏顶栏包含试手、对战。分栏模式收起这两项。
	var badge := Vector2(_editor.size.x - (221 if mobile else 501), 34)
	await _activate(badge, mobile)
	var field := _editor.get_node_or_null("EgoLineEdit_deck_banlist_search") as LineEdit
	if not is_instance_valid(field) or not field.visible:
		_check(false, "无法从卡组顶部打开禁限卡列表 %s @ %s" % [_editor.size, badge])
		return
	var frame := field.get_global_rect()
	_check(not main_search.visible and root.get_visible_rect().encloses(frame), "禁表输入框越界或与卡池重叠")
	await _activate(frame.get_center(), mobile)
	_check(field.has_focus(), "禁表输入框无法通过点击或触屏获取焦点")
	field.insert_text_at_caret("90078")
	field.text_changed.emit(field.text)
	await _frames(4)
	await _key(KEY_ESCAPE)
	_check(not field.has_focus() and field.visible and field.text == "90078", "返回键没有只关闭输入")
	for i in [1, 2, 3, 0]:
		await _activate(frame.position + Vector2(frame.size.x * (i + 0.5) / 4.0, frame.size.y + 28), mobile)
		_check(field.visible and field.text == "90078", "分组切换清空了当前表检索")
	await _activate(frame.position + Vector2(102, 124), mobile)
	await _key(KEY_DELETE)
	_check(_editor.call("export_deck_text") == draft, "检视禁表卡片时按键透传到卡组")
	var panel := Rect2((_editor.size - Vector2(1140, 798)).max(Vector2(20, 20)) / 2.0,
		(_editor.size - Vector2(20, 20)).min(Vector2(1140, 798)))
	var switch_at := panel.position + Vector2(panel.size.x - 120, 28)
	await _activate(switch_at, mobile)
	_check(not field.visible, "选择卡表时仍显示卡名检索框")
	await _activate(panel.position + Vector2(160, 92 if active == SECOND else 146), mobile)
	var next := FIRST if active == SECOND else SECOND
	_check(bridge.call("get_catalog_snapshot").active_banlist_id == next, "没有应用选中卡表")
	_check(field.visible and field.text.is_empty(), "切表没有立即展示新表")
	if mobile:
		root.content_scale_factor = 2.1
		await _frames(8)
		# 竖向详情页独占位置，返回时恢复原列表，再用触控关闭。
		await _activate(field.get_global_rect().position + Vector2(100, 124), true)
		_check(not field.visible, "窄屏触控没有打开单卡详情")
		await _key(KEY_ESCAPE)
		_check(field.visible, "退出单卡详情时丢失列表")
		root.content_scale_factor = 1.5
		await _frames(8)
		await _activate(panel.position + Vector2(panel.size.x - 32, 28), true)
	else:
		await _key(KEY_ESCAPE)
	_check(main_search.visible and main_search.text == "90070005", "原卡池检索未恢复")
	_check(_editor.call("export_deck_text") == draft, "浏览与切表修改了编辑中的卡组")


func _run() -> void:
	var bridge := root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = bridge.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return
	Engine.max_fps = 60
	root.size = Vector2i(1280, 720)
	root.content_scale_factor = 1.0
	var settings: Dictionary = bridge.call("get_catalog_snapshot")
	bridge.call("set_active_banlist_id", FIRST)
	root.get_node("SceneRouter").call("goto_main_menu", true)
	await scene_changed
	current_scene.call("_on_open_deck_editor")
	_editor = current_scene.get_node("UILayer/DeckEditorOverlay")
	_editor.call("import_deck_text", "#main\n90070001\n90070002\n90070003\n#extra\n!side\n")
	await _frames(8)
	await _key(KEY_RIGHT)
	await _key(KEY_RIGHT)
	await _key(KEY_F, true)
	var search := _editor.get_node("EgoLineEdit_catalog_search") as LineEdit
	search.insert_text_at_caret("90070005")
	search.text_changed.emit(search.text)
	search.text_submitted.emit(search.text)
	await _frames(4)
	await _key(KEY_ESCAPE)
	await _exercise(false)
	if not _failed: await _exercise(true)
	if not _failed:
		await _key(KEY_DELETE)
		_check(_cards() == ["90070001", "90070003"], "关闭禁表后卡位焦点改变")
	_editor.call("close_editor_immediate")
	bridge.call("set_active_banlist_id", settings.active_banlist_id)
	bridge.call("set_selected_player_deck_id", settings.selected_player_deck_id)
	await _frames(3)
	if not _failed: print("Deck banlist UI smoke OK")
	quit(1 if _failed else 0)
