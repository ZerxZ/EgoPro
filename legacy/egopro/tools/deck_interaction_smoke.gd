extends SceneTree
## 使用一次性工作区的真实编辑器、后端和输入路由，校验每个动作后的 YDK。
var _editor: Control
var _failed := false


func _initialize() -> void:
	_run.call_deferred()


func _frames(count := 3) -> void:
	for frame in count: await process_frame


func _check(condition: bool, message: String) -> void:
	if condition: return
	push_error(message)
	_failed = true


func _key(code: Key, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.ctrl_pressed = ctrl
	event.pressed = true
	root.push_input(event, true)
	await _frames()


func _cards(section := "#main") -> Array[String]:
	var cards: Array[String] = []
	var active := false
	var raw: String = _editor.call("export_deck_text")
	for line in raw.replace("\r", "").split("\n"):
		if line.begins_with("#") or line.begins_with("!"):
			active = line == section
		elif active and line.is_valid_int():
			cards.append(line)
	return cards


func _mouse(point: Vector2, key: MouseButton, down: bool, shift := false) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = key
	event.position = point
	event.shift_pressed = shift
	event.pressed = down
	root.push_input(event, true)
	await _frames(2)


func _move(point: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point
	root.push_input(event, true)
	await _frames(2)


func _right_click(point: Vector2, shift := false) -> void:
	await _move(point)
	await _mouse(point, MOUSE_BUTTON_RIGHT, true, shift)
	await _mouse(point, MOUSE_BUTTON_RIGHT, false, shift)


func _touch(point: Vector2, down: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.position = point
	event.pressed = down
	root.push_input(event, true)
	await _frames(2)


func _assert_dense_grid(count: int, columns: int) -> void:
	var main: Array[String] = []
	var side: Array[String] = []
	for n in count:
		main.append(str(90070001 + n))
	for n in 15:
		side.append(str(90080001 + n))
	_editor.call("import_deck_text", "#main\n" + "\n".join(main) + "\n#extra\n!side\n" + "\n".join(side) + "\n")
	await _frames(8)
	await _key(KEY_RIGHT)
	for row in 3: await _key(KEY_DOWN)
	await _key(KEY_DELETE)
	var after := main.duplicate()
	after.remove_at(columns * 3)
	_check(_cards() == after, "第 4 行键盘列数与牌组密度不一致，张数 " + str(count))
	await _key(KEY_Z, true)
	await _key(KEY_DOWN)
	await _key(KEY_DELETE)
	_check(_cards("!side") == side.slice(1), "方向键没有跳过空额外区进入副卡组")
	await _key(KEY_Z, true)
	await _frames(10)
	await _right_click(Vector2(1050, 815))
	_check(_cards("!side") == side.slice(0, 14), "满副卡组最右卡片不可操作")


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = root.get_node("BackendBridge").call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return

	Engine.max_fps = 60
	root.size = Vector2i(1280, 720)
	root.content_scale_factor = 1.0
	root.get_node("SceneRouter").call("goto_main_menu", true)
	await scene_changed
	current_scene.call("_on_open_deck_editor")
	_editor = current_scene.get_node("UILayer/DeckEditorOverlay")
	var bridge := root.get_node("BackendBridge")
	var original_id: String = bridge.call("get_catalog_snapshot").selected_player_deck_id
	var original: String = _editor.call("export_deck_text")
	var codes: Array[String] = []
	for code in _cards():
		if not codes.has(code): codes.append(code)
		if codes.size() == 3: break
	if codes.size() != 3:
		push_error("临时项目的起始牌组需要至少三种主卡。")
		quit(1)
		return
	_editor.call("import_deck_text", "#main\n" + "\n".join(codes) + "\n#extra\n!side\n")
	await _frames(8)
	_check(_cards() == codes, "导入构筑后牌序不符")
	await _key(KEY_S, true)
	_check(not _editor.call("has_unsaved_changes"), "保存后仍然有未保存标记")
	await _key(KEY_RIGHT)
	await _key(KEY_ENTER)
	_check(_cards() == [codes[0], codes[0], codes[1], codes[2]], "一次按键跨越多个位置或复制错误")
	await _key(KEY_Z, true)
	_check(_cards() == codes and not _editor.call("has_unsaved_changes"), "撤销未回到已保存状态")
	await _key(KEY_Y, true)
	_check(_cards().size() == 4, "重做未恢复复制结果")
	await _key(KEY_Z, true)
	await _key(KEY_X)
	_check(_cards().size() == 2 and _cards("!side") == [codes[1]], "主卡组快捷换入副卡组失败")
	await _key(KEY_ESCAPE)
	await _key(KEY_Z, true)
	_check(_cards().size() == 2 and _editor.call("has_unsaved_changes"), "未保存提示穿透撤销")
	await _key(KEY_ESCAPE)
	await _key(KEY_Z, true)
	_check(_cards() == codes, "取消离开后未恢复编辑焦点")
	await _key(KEY_F, true)
	var search := _editor.get_node("EgoLineEdit_catalog_search") as LineEdit
	_check(search.has_focus(), "Ctrl+F 未定位检索框")
	search.select_all()
	search.insert_text_at_caret(codes[0])
	search.text_changed.emit(search.text)
	search.text_submitted.emit(search.text)
	await _frames(6)
	await _key(KEY_ESCAPE)
	_check(not search.has_focus(), "返回键没有先退出检索输入")
	# 固定 1600 × 900 设计视口。所有事件走 Viewport，验证实际点击区域与写入结果。
	var first := Vector2(435, 245)
	var second := Vector2(502, 245)
	var third := Vector2(566, 245)
	var side := Vector2(680, 795)
	var result := Vector2(1152, 260)
	await _right_click(result, true)
	_check(_cards("!side") == [codes[0]], "检索后 Shift + 右键没有将结果直接投入副卡组")
	await _key(KEY_Z, true)
	# 右键后沿途经过另一张卡，再按详情区的 +1，必须仍操作刚才的候选。
	await _right_click(result)
	await _move(second)
	var add_copy := Vector2(102, 695)
	await _move(add_copy)
	await _mouse(add_copy, MOUSE_BUTTON_LEFT, true)
	await _mouse(add_copy, MOUSE_BUTTON_LEFT, false)
	_check(_cards() == [codes[0], codes[1], codes[2], codes[0], codes[0]], "右键添加后详情被途经卡片抢走")
	await _key(KEY_Z, true)
	await _key(KEY_Z, true)
	await _right_click(first, true)
	_check(_cards("!side") == [codes[0]], "Shift + 右键没有将指定卡牌调至副卡组")
	await _key(KEY_Z, true)
	await _right_click(second)
	_check(_cards() == [codes[0], codes[2]], "右键移除了错误的卡牌")
	await _move(first)
	await _move(add_copy)
	await _mouse(add_copy, MOUSE_BUTTON_LEFT, true)
	await _mouse(add_copy, MOUSE_BUTTON_LEFT, false)
	_check(_cards() == [codes[0], codes[2], codes[1]], "右键移除后详情未停在被移除的卡片")
	await _key(KEY_Z, true)
	await _key(KEY_Z, true)
	await _move(first)
	await _mouse(first, MOUSE_BUTTON_LEFT, true)
	await _move(third)
	await _mouse(third, MOUSE_BUTTON_LEFT, false)
	_check(_cards() == [codes[1], codes[2], codes[0]], "拖动换序未落到指定卡位")
	await _key(KEY_Z, true)
	await _move(second)
	await _mouse(second, MOUSE_BUTTON_LEFT, true)
	await _move(side)
	await _key(KEY_ESCAPE)
	await _mouse(side, MOUSE_BUTTON_LEFT, false)
	_check(_cards() == codes and _cards("!side").is_empty(), "Esc 取消拖动后仍然发生换区")
	await _move(third)
	await _mouse(third, MOUSE_BUTTON_LEFT, true)
	await _move(second)
	await _mouse(second, MOUSE_BUTTON_RIGHT, true)
	await _mouse(second, MOUSE_BUTTON_RIGHT, false)
	await _mouse(second, MOUSE_BUTTON_LEFT, false)
	_check(_cards() == codes, "右键取消拖动时误删了目标卡牌")
	await _touch(first, true)
	var drag := InputEventScreenDrag.new()
	drag.position = side
	drag.relative = side - first
	root.push_input(drag, true)
	await _frames()
	var cancel := InputEventScreenTouch.new()
	cancel.position = side
	cancel.canceled = true
	root.push_input(cancel, true)
	await _frames()
	_check(_cards() == codes and _cards("!side").is_empty(), "系统取消触摸后仍提交了拖动")
	await _touch(first, true)
	root.push_input(drag, true)
	await _frames()
	await _touch(side, false)
	_check(_cards("!side") == [codes[0]], "触屏纵向拖动被滚动接管")
	await _key(KEY_Z, true)
	_check(not _editor.call("has_unsaved_changes"), "拖动撤销后未回到已保存状态")
	await _key(KEY_T)
	await _right_click(first)
	_check(_cards() == codes and not search.visible, "试手弹窗未打开或误触了底层卡牌")
	await _key(KEY_ESCAPE)
	_check(search.visible, "退出试手弹窗未恢复编辑界面")
	# 平板布局切换为紧凑模式后，以两次轻触调动当前卡片。
	root.content_scale_factor = 1.65
	root.size = Vector2i(990,720)
	root.content_scale_size = Vector2i(1280,900)
	await _frames(8)
	var card := Vector2(70, 250)
	await _touch(card, true)
	await _touch(card, false)
	await _frames()
	var move_action := _editor.size * 0.5 + Vector2(0, 173)
	await _touch(move_action, true)
	await _touch(move_action, false)
	_check(_cards("!side") == [codes[0]], "紧凑布局卡片菜单无法调入副卡组")
	await _key(KEY_Z, true)
	# 紧凑布局每行七张。用键盘移到初始视口外的第五行，再用触屏操作同一张。
	var scrolling: Array[String] = []
	for n in 28: scrolling.append(str(90070001 + n))
	scrolling.append(codes[1])
	_editor.call("import_deck_text", "#main\n" + "\n".join(scrolling) + "\n#extra\n!side\n")
	await _frames(8)
	await _key(KEY_RIGHT)
	for row in 4: await _key(KEY_DOWN)
	await _frames(4)
	var last_row := Vector2(70, 460)
	await _touch(last_row, true)
	await _touch(last_row, false)
	await _frames()
	await _touch(move_action, true)
	await _touch(move_action, false)
	_check(_cards("!side") == [codes[1]], "紧凑布局未滚动到键盘焦点所在行")
	root.size = Vector2i(1280,720)
	root.content_scale_size = Vector2i(1600,900)
	root.content_scale_factor = 1.0
	await _frames(6)
	await _assert_dense_grid(40, 10)
	await _assert_dense_grid(41, 11)
	await _assert_dense_grid(60, 15)
	_editor.call("import_deck_text", original)
	await _frames()
	await _key(KEY_S, true)
	bridge.call("set_selected_player_deck_id", original_id)
	_editor.call("close_editor_immediate")
	await _frames()
	if not _failed: print("Deck interaction UI smoke OK")
	quit(1 if _failed else 0)
