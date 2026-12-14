extends "res://tools/deck_interaction_smoke.gd"
## 分栏布局使用正式卡组、卡池、禁表和触控路由。可在隔离工程导出各尺寸截图。


func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or OS.get_environment("EGOPRO_CAPTURE_DECK") != "1":
		return
	await RenderingServer.frame_post_draw
	var folder := OS.get_environment("EGOPRO_PROJECT_DIR")
	_check(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "无法保存卡组画面")


func _check_catalog_navigation(touch: bool) -> void:
	var before: Dictionary = _editor.call("deck_scroll_probe")
	var area: Rect2 = before.grid
	var tab: Vector2 = before.catalog_tab.get_center()
	if touch:
		var start := Vector2(area.end.x - 5, area.position.y + 10)
		await _touch(start, true)
		var drag := InputEventScreenDrag.new()
		drag.position = Vector2(start.x - 15, area.end.y - 10)
		drag.relative = drag.position - start
		root.push_input(drag, true)
		await _frames(6)
		var bottom: Dictionary = _editor.call("deck_scroll_probe")
		_check(bottom.scroll > bottom.maximum * 0.9 and bottom.catalog_first > 1, "卡池滚动条未定位到末段")
		await _touch(drag.position, false)
		await _touch(tab, true)
		await _touch(tab, false)
	else:
		await _move(area.get_center())
		await _mouse(area.get_center(), MOUSE_BUTTON_WHEEL_DOWN, true)
		await _frames(22)
		var down: Dictionary = _editor.call("deck_scroll_probe")
		_check(down.scroll > before.scroll, "桌面卡池未消费滚轮")
		await _move(tab)
		await _mouse(tab, MOUSE_BUTTON_LEFT, true)
		await _mouse(tab, MOUSE_BUTTON_LEFT, false)
	await _frames(6)
	var after: Dictionary = _editor.call("deck_scroll_probe")
	_check(after.catalog_first == 1 and after.scroll < 0.1 and not after.dragging and not after.modal, "卡池标签回顶失败")


func _run() -> void:
	var bridge := root.get_node("BackendBridge")
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = bridge.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("需要独立的卡组测试工程。")
		quit(1)
		return
	Engine.max_fps = 60
	root.size = Vector2i(1600, 720)
	root.content_scale_factor = 1.5
	var deck := "builtin:starlight_aria"
	if OS.get_environment("EGOPRO_DECK_MOUNT") == "1":
		for option in bridge.call("get_catalog_snapshot").player_decks:
			if option.main_count == 40 and option.extra_count == 15 and option.side_count > 0:
				deck = option.id
				break
	bridge.call("set_selected_player_deck_id", deck)
	bridge.call("set_active_banlist_id", "" if OS.get_environment("EGOPRO_DECK_MOUNT") == "1" else "lf:0:Duel Lab 2026")
	root.get_node("SceneRouter").call("goto_main_menu", true)
	await scene_changed
	current_scene.call("_on_open_deck_editor")
	_editor = current_scene.get_node("UILayer/DeckEditorOverlay")
	await _frames(18)
	var resume := _editor.size - Vector2(158, 36)
	await _touch(resume, true)
	await _touch(resume, false)
	await _frames(160 if OS.get_environment("EGOPRO_CAPTURE_DECK") == "1" else 16)
	var draft: String = _editor.call("export_deck_text")
	var probe: Dictionary = _editor.call("deck_scroll_probe")
	_check(probe.split and not probe.modal, "横屏手机未进入双栏编辑器")
	await _capture("split")
	var badge: Vector2 = probe.ban_button.get_center()
	await _touch(badge, true)
	await _touch(badge, false)
	await _frames(8)
	var field := _editor.get_node_or_null("EgoLineEdit_deck_banlist_search") as LineEdit
	_check(is_instance_valid(field) and field.visible, "禁限表未打开")
	if _failed:
		quit(1)
		return
	var before: Dictionary = _editor.call("deck_scroll_probe")
	var touch: Vector2 = before.ban_toggle.get_center()
	_check(before.ban_count > 0 and not before.ban_filtered, "禁限表无数据或默认筛选隐藏了条目")
	var start := field.get_global_rect().get_center() + Vector2(0, 246)
	await _touch(start, true)
	var drag := InputEventScreenDrag.new()
	drag.position = start - Vector2(0, 90)
	drag.relative = Vector2(0, -90)
	root.push_input(drag, true)
	await _frames(12)
	await _touch(drag.position, false)
	var scrolled: Dictionary = _editor.call("deck_scroll_probe")
	_check(scrolled.ban_scroll > 0 and is_equal_approx(scrolled.scroll, before.scroll), "禁表滑动未生效或穿透卡池")
	await _touch(touch, true)
	await _touch(touch, false)
	await _frames(24)
	var filtered: Dictionary = _editor.call("deck_scroll_probe")
	_check(filtered.ban_filtered and filtered.ban_scroll == 0 and filtered.ban_count > 0 and filtered.ban_count < before.ban_count,
		"仅本卡组没有恢复到筛选结果顶部 %s" % filtered)
	await _capture("banlist")
	await _move(touch)
	await _mouse(touch, MOUSE_BUTTON_LEFT, true)
	await _mouse(touch, MOUSE_BUTTON_LEFT, false)
	await _frames(4)
	var reset: Dictionary = _editor.call("deck_scroll_probe")
	_check(not reset.ban_filtered and reset.ban_count == before.ban_count, "鼠标未恢复完整禁表")
	await _key(KEY_ESCAPE)
	root.size = Vector2i(1280, 720)
	await _frames(9)
	await _capture("split-small")
	await _check_catalog_navigation(true)
	var scale: float = bridge.call("get_catalog_snapshot").ui_font_scale
	_editor.call("set_ui_font_scale", 2.0)
	await _frames(12)
	await _capture("large")
	_editor.call("set_ui_font_scale", scale)
	root.size = Vector2i(640, 960)
	await _frames(12)
	await _capture("portrait")
	root.size = Vector2i(1280, 720)
	root.content_scale_factor = 1.0
	await _frames(10)
	await _capture("desktop")
	await _check_catalog_navigation(false)
	_check(draft == _editor.call("export_deck_text"), "浏览后卡组草稿出现变化")
	if not _failed: print("Deck layout UI smoke OK")
	quit(1 if _failed else 0)
