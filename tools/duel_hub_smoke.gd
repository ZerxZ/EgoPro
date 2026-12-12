extends "res://tools/screen_smoke.gd"
## 经过真实触控和场景信号检查备战，不创建对局或写入任何决斗者档案。
var _lobby: Control
var _starts: Array[Dictionary] = []

func _hub() -> Dictionary:
	return _lobby.call("get_duel_hub_for_test")

func _tap(key: String) -> void:
	var area: Rect2 = _hub()[key]
	_check(area.size.x >= 40 and area.size.y >= 40, "无可点击区域 %s %s" % [key, area])
	for down in [true, false]:
		var event := InputEventScreenTouch.new()
		event.position = area.get_center()
		event.pressed = down
		root.push_input(event, true)
		await _frames(3)

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or OS.get_environment("EGOPRO_CAPTURE_HUB") != "1":
		return
	await RenderingServer.frame_post_draw
	var folder := ProjectSettings.globalize_path("res://.external/egopro-skill-ui")
	DirAccess.make_dir_recursive_absolute(folder)
	_check(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "无法保存预览")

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
	_lobby = main._lobby
	_lobby.disconnect("StartDuelFromLobbyRequested", Callable(main, "_on_lobby_start_duel"))
	_lobby.connect("StartDuelFromLobbyRequested", func(mode, player, bot, partner, other, watch, _vn):
		_starts.append({"mode":mode, "watch":watch, "decks":[player,bot,partner,other]}))
	_lobby.call("set_preview_screen_for_test", 2, 0)
	await _frames(5)
	for mode in [1, 0, 3, 2]:
		await _tap("mode%d" % mode)
		_check(_hub().mode == mode, "模式点选无效 %d" % mode)
		if mode == 3:
			await _tap("format")
			_check(_hub().tag, "未切到双打观战")
		await _tap("start")
	_check(_starts.size() == 4, "每次点选只能提交一次 %s" % [_starts])
	if _starts.size() == 4:
		for i in 4:
			_check(_starts[i].mode == ["match_bo3","single_1v1","tag_2v2","tag_2v2"][i] and _starts[i].watch == (i == 2), "开局参数错误 %s" % _starts[i])
			_check(not _starts[i].decks.has(""), "空卡组 %s" % _starts[i])
	await _frames(8)
	for key in ["player", "partner", "bot1", "bot2"]:
		await _tap(key)
		if _hub().picker == "":
			_check(false, "未打开选牌窗口 %s" % key)
			continue
		_check(_hub().picker == key, "席位选择错位 %s" % key)
		for down in [true, false]:
			var event := InputEventKey.new()
			event.keycode = KEY_ESCAPE
			event.pressed = down
			root.push_input(event, true)
			await _frames(3)
		_check(_hub().picker == "" and _hub().mode == 2, "选牌返回改变模式 %s" % key)
	var sizes := [Vector2i(1280,720), Vector2i(2560,1080), Vector2i(1080,2340), Vector2i(854,480)]
	for idx in sizes.size():
		root.size = sizes[idx]
		api.call("set_ui_theme", ["skyline","midnight","skyline","pine"][idx])
		_lobby.call("set_simulated_safe_area_for_test", 54, 28, 16, 36)
		_lobby.call("set_ui_font_scale", 2.0 if idx == 3 else 1.0)
		await _frames(9)
		_check(_lobby.call("get_lobby_profile_for_test").screen == "DuelModeHub", "备战页意外关闭")
		var view := _hub()
		var safe := Rect2(54, 28, _lobby.size.x - 70, _lobby.size.y - 64)
		var occupied: Array[Rect2] = []
		for key in ["mode0","mode1","mode2","mode3","player","partner","bot1","bot2","start"]:
			var rect: Rect2 = view[key]
			_check(safe.encloses(rect) and rect.size.y >= 44, "越界或热区太小 %s %s %s" % [key, rect, safe])
			for previous in occupied:
				_check(not previous.intersects(rect), "点击区域重叠 %s %s" % [previous, rect])
			occupied.append(rect)
		if idx > 0 and OS.get_environment("EGOPRO_CAPTURE_HUB") == "1" and DisplayServer.get_name() != "headless":
			await create_timer(3.2).timeout
		await _capture("lineup_%d" % idx)
	main.queue_free()
	await _frames()
	if not _failed: print("Duel hub UI smoke OK / 4 modes, 4 seats, 4 viewports")
	quit(1 if _failed else 0)
