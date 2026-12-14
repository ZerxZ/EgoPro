extends "res://tools/screen_smoke.gd"
## 直接渲染原创测试数据，不需要外部卡库和个人设置。
func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR")
	if not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 运行。")
		quit(1)
		return
	OS.set_environment("EGOPRO_CARD_SKIN_DIR", "builtin")
	var canvas := (load("res://bridge/ui/EgoGuiCanvasHost.cs") as Script).new() as Control
	root.add_child(canvas)
	if DisplayServer.get_name() != "headless":
		canvas.call("export_card_skin_for_test")
		for i in 300:
			await _frames(1)
			if canvas.call("preview_exported_for_test"):
				break
		_check(canvas.call("preview_exported_for_test"), "首次合成导出未完成")
		var png := Image.load_from_file(workspace.path_join("preview.png"))
		_check(png != null and png.get_size() == Vector2i(720, 1048), "合成尺寸错误")
	canvas.call("preview_card_skin_for_test", false)
	for i in 400:
		await _frames(1)
		if canvas.call("card_previews_ready_for_test") == 5:
			break
		await create_timer(0.01).timeout
	_check(canvas.call("card_previews_ready_for_test") == 5, "四张卡面或分层字体未载入")
	await _frames(3)
	var capture := DisplayServer.get_name() != "headless" and OS.get_environment("EGOPRO_CAPTURE_HUB") == "1"
	var folder := ProjectSettings.globalize_path("res://.external/egopro-skill-ui")
	if capture:
		await RenderingServer.frame_post_draw
		DirAccess.make_dir_recursive_absolute(folder)
		DirAccess.copy_absolute(workspace.path_join("preview.png"),folder.path_join("export_card.png"))
		_check(root.get_texture().get_image().save_png(folder.path_join("card_layers.png")) == OK, "无法保存卡面预览")
	root.size = Vector2i(1620, 1100)
	canvas.call("preview_card_skin_for_test", true)
	await _frames(8)
	_check(canvas.call("card_previews_ready_for_test") == 3, "放大卡面渲染失败")
	_check(canvas.call("enlarged_effects_fit_for_test"), "放大后中英文短效果没有完整显示")
	if capture:
		await RenderingServer.frame_post_draw
		_check(root.get_texture().get_image().save_png(folder.path_join("card_type.png")) == OK, "无法保存卡面字体预览")
	canvas.queue_free()
	await _frames()
	OS.set_environment("EGOPRO_CARD_SKIN_DIR", "off")
	var fallback := (load("res://bridge/ui/EgoGuiCanvasHost.cs") as Script).new() as Control
	root.add_child(fallback)
	fallback.call("preview_card_skin_for_test", false)
	await _frames(6)
	_check(fallback.call("card_previews_ready_for_test") == 0, "禁用卡面包后仍在使用专用图层或字库")
	fallback.queue_free()
	await _frames()
	if not _failed: print("Card skin UI smoke OK / 4 previews, 2 enlarged effects, 8 font faces")
	quit(1 if _failed else 0)
