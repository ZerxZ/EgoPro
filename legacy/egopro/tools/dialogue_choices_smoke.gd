extends "res://tools/story_start_smoke.gd"
## 从真实签约入口进入三个分支，Godot 渲染截图只写入隔离测试工程。

var _selection := 0


func _key(code: Key) -> void:
	if code < KEY_1 or code > KEY_9:
		await super._key(code)
		return
	_selection += 1
	await _capture("dialogue-%d" % _selection)
	if _selection == 1:
		# 同帧的按下与释放必须只选中「签约，选择一套新卡组」一次。
		for down in [true, false]:
			var touch := InputEventScreenTouch.new()
			touch.pressed = down
			touch.position = Vector2(800, 558)
			root.push_input(touch, true)
		await _frames(8)
		return
	if _selection == 3:
		var host := current_scene.get_node("ExplorationEgoUiHost")
		host.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
		host.call("set_ui_font_scale", 2.0)
		for viewport in [Vector2i(1680, 720), Vector2i(480, 900), Vector2i(1280, 720)]:
			root.size = viewport
			await _frames(8)
			await _capture("dialogue-%dx%d" % [viewport.x, viewport.y])
			if int(host.call("get_debug_overlay_flags_for_test").vn_choices) != 4:
				_fail("重排时提前选择了分支")
				return
			if viewport.y > viewport.x and root.get_visible_rect().size.y > root.get_visible_rect().size.x:
				await _tap_tool(Vector2(155, 104))
				if not host.call("get_debug_overlay_flags_for_test").backlog:
					_fail("竖屏的回顾按钮没有打开日志")
					return
				await _capture("dialogue-backlog")
				await super._key(KEY_ESCAPE)
				var flags: Dictionary = host.call("get_debug_overlay_flags_for_test")
				if flags.backlog or flags.vn_choices != 4:
					_fail("退出回顾后应保留原分支")
					return
				await _tap_tool(Vector2(1280, 104))
				if not host.call("get_debug_overlay_flags_for_test").ui_hidden:
					_fail("隐藏按钮未切换至纯画面")
					return
				await _tap_tool(Vector2(800, 1500))
				flags = host.call("get_debug_overlay_flags_for_test")
				if flags.ui_hidden or flags.vn_choices != 4:
					_fail("恢复对白时误选了分支")
					return
				host.call("set_ui_font_scale", 1.08)
				await _frames(8)
				await _capture("dialogue-portrait-default")
				host.call("set_ui_font_scale", 2.0)
		await super._key(KEY_DOWN)
		await super._key(KEY_UP)
		await super._key(KEY_ENTER)
		return
	await super._key(code)


func _tap_tool(position: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventScreenTouch.new()
		event.position = position
		event.pressed = down
		root.push_input(event, true)
		await _frames(2)
	await _frames(4)


func _capture(name: String) -> void:
	if OS.get_environment("EGOPRO_CAPTURE_DIALOGUE") != "1" or DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR")
	if root.get_texture().get_image().save_png(workspace.path_join(name + ".png")) != OK:
		_fail("无法保存剧场分支截图")
