extends "res://tools/deck_interaction_smoke.gd"
## 通过真正的触摸输入验证双栏卡池的方向锁定、跨栏滚动和单独拖放。


func _probe() -> Dictionary:
	return _editor.call("deck_scroll_probe")


func _drag(previous: Vector2, point: Vector2) -> void:
	var event := InputEventScreenDrag.new()
	event.position = point
	event.relative = point - previous
	root.push_input(event, true)
	await _frames(2)


func _release_stationary(point: Vector2) -> void:
	# 按住后再松开，避免将松手后的惯性计入手指的实际位移。
	var start := Time.get_ticks_msec()
	while Time.get_ticks_msec() - start < 110:
		await process_frame
	await _touch(point, false)


func _check_scroll(window: Vector2i) -> void:
	root.size = window
	root.content_scale_factor = 1.5
	await _frames(10)
	var label := "%s / 150%%" % window
	var search := _editor.get_node("EgoLineEdit_catalog_search") as LineEdit
	var info := _probe()
	var grid: Rect2 = info.grid
	var main: Rect2 = info.main
	var side: Rect2 = info.side
	var box := search.get_global_rect()
	var origin := Vector2(box.position.x + 36.0, grid.position.y + 52.0)
	_check(info.split and search.is_visible_in_tree() and box.position.x > _editor.size.x * 0.5,
		"%s 未进入左牌组右检索双栏，实际画布 %s，检索框 %s" % [label, _editor.size, box])
	_check(grid.has_point(origin) and info.maximum > 100.0 and main.has_area() and side.has_area(),
		"%s 卡池或牌组布局无效 %s" % [label, info])
	if _failed: return

	var original: String = _editor.call("export_deck_text")
	var first := origin + Vector2(0, -38)
	var cross := Vector2(main.get_center().x, clampf(origin.y - 82, main.position.y + 8, main.end.y - 8))
	_check(cross.y < first.y and main.has_point(cross), "%s 跨栏目标不在主卡组" % label)
	await _touch(origin, true)
	_check(_probe().candidate > 0, "%s 起点没有命中右侧卡片 %s" % [label, origin])
	# 两个宽度分别覆盖直上、拇指先斜移再向上。起手略斜也不应把卡拖出。
	var diagonal := origin + Vector2(-20, -18)
	if window.x == 1280:
		await _drag(origin, diagonal)
		_check(not _probe().dragging and absf(_probe().scroll - 18.0) < 1, "%s 斜向滑动误触拖卡" % label)
		if _failed: return
		await _drag(diagonal, first)
	else:
		await _drag(origin, first)
	info = _probe()
	_check(absf(info.scroll - 38.0) < 1 and not info.dragging and info.candidate == 0,
		"%s 竖滑没有逐像素跟手，或误触拖卡 %s" % [label, info])
	await _drag(first, cross)
	info = _probe()
	_check(absf(info.scroll - (origin.y - cross.y)) < 1 and not info.dragging,
		"%s 跨到牌组后卡池停止跟手或切成拖卡 %s" % [label, info])
	await _release_stationary(cross)
	info = _probe()
	_check(not info.modal and not info.dragging and info.candidate == 0 and
		_editor.call("export_deck_text") == original, "%s 跨栏竖滑误改牌组或打开动作菜单" % label)
	if _failed: return

	var previous: float = info.scroll
	var reverse := origin + Vector2(0, 32)
	await _touch(origin, true)
	await _drag(origin, reverse)
	_check(absf(_probe().scroll - (previous - 32)) < 1, "%s 反向拖动有跳跃或延迟" % label)
	var end := origin + Vector2(0, previous + 25)
	await _drag(reverse, end)
	await _release_stationary(end)
	info = _probe()
	_check(info.scroll < 0.1 and not info.modal and _editor.call("export_deck_text") == original,
		"%s 反向滑动未停在顶部或误触卡片" % label)
	if _failed: return

	# 重新按下并水平拖出，方向锁应释放。副卡组可接受主卡或额外卡。
	await _touch(origin, true)
	var code: int = _probe().candidate
	var horizontal := origin + Vector2(-60, 0)
	await _drag(origin, horizontal)
	_check(code > 0 and _probe().dragging, "%s 独立横向手势未开始拖卡" % label)
	await _drag(horizontal, side.get_center())
	_check(_probe().over_side, "%s 拖动未锁定副卡组" % label)
	await _touch(side.get_center(), false)
	info = _probe()
	_check(_cards("!side") == [str(code)] and info.scroll < 0.1 and not info.modal and not info.dragging,
		"%s 横向拖卡未精确加入一张，或拖卡时卡池也滚动 %s" % [label, info])
	await _key(KEY_Z, true)
	_check(_editor.call("export_deck_text") == original, "%s 撤销后牌组不一致" % label)


func _tap_menu(point: Vector2) -> void:
	await _touch(point, true)
	await _touch(point, false)
	await _frames(3)


func _check_filter_and_sort() -> void:
	var grid: Rect2 = _probe().grid
	var draft: String = _editor.call("export_deck_text")
	await _tap_menu(Vector2(grid.get_center().x, grid.position.y - 24))
	_check(_probe().modal, "卡池排序未打开")
	if _failed: return
	root.content_scale_factor = 2.1
	await _frames(8)
	await _tap_menu(Vector2(_editor.size.x / 2, _editor.size.y - 34))
	_check(not _probe().modal, "紧凑窗口无法触摸取消排序")
	if _failed: return

	await _key(KEY_TAB)
	await _frames(8)
	_check(_probe().modal, "筛选没有打开")
	var found := false
	var start := _editor.size * Vector2(0.13, 0.68)
	var end := start - Vector2(0, 115)
	for step in 18:
		await _touch(start, true)
		await _drag(start, end)
		await _release_stationary(end)
		var field := _editor.get_node_or_null("EgoLineEdit_flt_lv_min") as LineEdit
		if field and field.is_visible_in_tree():
			found = true
			var rect := field.get_global_rect()
			_check(rect.position.y >= 68 and rect.end.y < _editor.size.y - 65,
				"筛选输入框越过滚动区域 %s" % rect)
		elif found: break
	_check(found, "滚动后无法使用等级筛选")
	var level := _editor.get_node_or_null("EgoLineEdit_flt_lv_min") as LineEdit
	_check(not level or not level.is_visible_in_tree(), "移出视口的筛选输入框仍在拦截触摸")
	await _key(KEY_ESCAPE)
	_check(not _probe().modal and _editor.call("export_deck_text") == draft, "关闭筛选异常或误改卡组")
	root.content_scale_factor = 1.5
	await _frames(8)


func _check_submenu() -> void:
	var bridge := root.get_node("BackendBridge")
	var saved_scale: float = bridge.call("get_catalog_snapshot").ui_font_scale
	var draft: String = _editor.call("export_deck_text")
	_editor.call("set_ui_font_scale", 1.0)
	await _frames(6)
	await _tap_menu(Vector2(_editor.size.x - 32, 34))
	_check(_probe().modal, "未能用触摸打开右上菜单")
	await _tap_menu(_editor.size - Vector2(53, 37))
	var increased: float = bridge.call("get_catalog_snapshot").ui_font_scale
	_check(is_equal_approx(increased, 1.12), "150% 缩放时菜单底部 A+ 不可用")

	# 切到 429 逻辑像素高的紧凑窗口。滚动中间指令后，字号栏与关闭按钮仍须固定。
	root.content_scale_factor = 2.1
	await _frames(8)
	var first := Vector2(_editor.size.x - 152, 215)
	var last := first - Vector2(0, 110)
	await _touch(first, true)
	await _drag(first, last)
	await _release_stationary(last)
	_check(_probe().modal and _editor.call("export_deck_text") == draft, "滚动菜单误触编辑指令")
	await _tap_menu(_editor.size - Vector2(109, 37))
	var reduced: float = bridge.call("get_catalog_snapshot").ui_font_scale
	_check(is_equal_approx(reduced, 1.0), "紧凑窗口菜单滑动后 A- 不可用")
	await _tap_menu(Vector2(_editor.size.x - 34, 32))
	_check(not _probe().modal, "紧凑窗口菜单关闭按钮不可用")
	bridge.call("set_ui_font_scale", saved_scale)
	_editor.call("set_ui_font_scale", saved_scale)
	root.content_scale_factor = 1.5
	await _frames(6)


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = root.get_node("BackendBridge").call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试项目。")
		quit(1)
		return
	Engine.max_fps = 60
	root.size = Vector2i(1600, 720)
	root.content_scale_factor = 1.5
	root.get_node("SceneRouter").call("goto_main_menu", true)
	await scene_changed
	current_scene.call("_on_open_deck_editor")
	_editor = current_scene.get_node("UILayer/DeckEditorOverlay")
	if not _editor.has_method("deck_scroll_probe") or _cards().is_empty():
		push_error("需要调试版的卡组编辑器和临时项目的起始牌组。")
		quit(1)
		return
	var bridge := root.get_node("BackendBridge")
	var original_id: String = bridge.call("get_catalog_snapshot").selected_player_deck_id
	var original: String = _editor.call("export_deck_text")
	_editor.call("import_deck_text", "#main\n" + _cards()[0] + "\n#extra\n!side\n")
	_check(_cards().size() == 1 and _cards("!side").is_empty(), "测试牌组导入失败")
	for window in [Vector2i(1600, 720), Vector2i(1280, 720)]:
		await _check_scroll(window)
		if _failed: break
	if not _failed: await _check_filter_and_sort()
	if not _failed: await _check_submenu()
	_editor.call("import_deck_text", original)
	bridge.call("set_selected_player_deck_id", original_id)
	_editor.call("close_editor_immediate")
	await _frames()
	if not _failed: print("Deck scroll UI smoke OK")
	quit(1 if _failed else 0)
