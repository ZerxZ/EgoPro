extends "res://tools/screen_smoke.gd"
## 仅在带 .ui-test 标记的隔离项目中，使用游戏内 DP 验证卡店的真实桥接与输入。

func _tap(control: Control) -> void:
	var point := control.get_global_rect().get_center()
	_check(control.is_visible_in_tree() and root.get_visible_rect().has_point(point), "不可见按钮 %s" % control.name)
	for down in [true, false]:
		var touch := InputEventScreenTouch.new()
		touch.pressed = down
		touch.position = point
		root.push_input(touch, true)
		var mouse := InputEventMouseButton.new()
		mouse.device = -1
		mouse.button_index = MOUSE_BUTTON_LEFT
		mouse.position = point
		mouse.pressed = down
		root.push_input(mouse, true)
		await process_frame
	await _frames(5)


func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or OS.get_environment("EGOPRO_CAPTURE_PACK") != "1":
		return
	await RenderingServer.frame_post_draw
	var folder := ProjectSettings.globalize_path("res://.external/egopro-skill-ui")
	DirAccess.make_dir_recursive_absolute(folder)
	_check(root.get_texture().get_image().save_png(folder.path_join("pack_" + name + ".png")) == OK, "无法保存预览")


func _wait_catalog(catalog) -> void:
	for i in 120:
		if catalog._data.get("status", "loading") != "loading": break
		await create_timer(0.03).timeout
	await _frames(6)


func _check_catalog(market, workspace: String) -> void:
	var catalog = market._releases
	var balance: int = market._data.coins
	await _tap(market._keys.releases)
	await _wait_catalog(catalog)
	_check(catalog.visible and catalog._data.status in ["empty", "ready"], "发行目录加载失败")
	if catalog._data.status == "ready":
		await _capture("releases")
	# 两份原创测试清单只写到带 .ui-test 标记的独立工作区。
	var folder := workspace.path_join("pack")
	DirAccess.make_dir_recursive_absolute(folder)
	for stem in ["2010-02-04 FixtureBeacon", "2010-misc"]:
		var path := folder.path_join(stem + ".ydk")
		if FileAccess.file_exists(path): continue
		var file := FileAccess.open(path, FileAccess.WRITE)
		file.store_string("#fixture\n90027011\n90027012\n90027011\n")
		file.close()
	await _tap(catalog._keys.refresh)
	await _wait_catalog(catalog)
	await _tap(catalog._keys.year)
	_check(catalog._picker and catalog._rows._keys.has("2010"), "没有来自当前项目的发行年")
	await _tap(catalog._rows._keys["2010"])
	_check(catalog._year == 2010 and not catalog._picker, "未切换到指定年份")
	catalog._input_box.grab_focus()
	catalog._input_box.text = "FixtureBeacon"
	catalog._input_box.text_changed.emit("FixtureBeacon")
	catalog._input_box.text_submitted.emit("FixtureBeacon")
	await _frames(5)
	var detail: Dictionary = catalog._data.detail
	_check(catalog._data.matches == 1 and detail.date == "2010-02-04", "本地商品检索错误")
	_check(detail.cards.size() == 3 and detail.cards[0].code == detail.cards[2].code and detail.cards[1].code == 90027012, "收录原序或重复被丢弃")
	catalog._input_box.text = "2010-misc"
	catalog._input_box.text_changed.emit("2010-misc")
	catalog._input_box.text_submitted.emit("2010-misc")
	await _frames(5)
	_check(catalog._data.detail.annual and catalog._data.detail.date == "2010", "年度杂项被错误赋予月日")
	await _tap(catalog._keys.back)
	_check(not catalog.visible and market._data.coins == balance, "资料浏览修改了经营数据")


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var api := root.get_node("BackendBridge")
	var current: String = api.call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试存档。")
		quit(1)
		return
	var stage := Control.new()
	root.add_child(stage)
	stage.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	current_scene = stage
	var host := load("res://bridge/ui/ExplorationEgoUiHost.cs").new() as Control
	stage.add_child(host)
	host.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var world_map = load("res://frontend/rpg/world_map.gd").new()
	stage.add_child(world_map)
	world_map.bind(host)
	var market = load("res://frontend/rpg/shop_market.gd").new()
	stage.add_child(market)
	market.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	market.theme = world_map.theme
	market.bind(host)
	await _frames(15)
	host.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	host.call("set_input_suspended", true, true)
	host.hide()
	for i in 4: api.call("shop_claim_duel_reward", "")
	market.open_shop()
	await _frames(5)
	var desk = market._desk
	await _check_catalog(market, workspace)
	await _tap(market._keys.tab_supply)
	await _capture("shop")
	var coins: int = market._data.coins
	var packs: int = market._data.packs_opened
	await _tap(market._keys.single)
	_check(desk.visible and market._data.coins == coins, "查看单包报价不应扣款 %s %s %s %s" % [market._message, market._data.coins, market._data.playable_card_pool_count, market._keys.single.get_global_rect()])
	if not desk.visible:
		quit(1)
		return
	await _tap(desk._keys.cancel)
	_check(not desk.visible and market._data.coins == coins, "取消报价时发生扣款")
	await _tap(market._keys.batch)
	_check(desk.visible and desk._offer.count == 10, "十连报价未显示")
	var cost: int = desk._offer.cost
	await _capture("quote")
	await _tap(desk._keys.confirm)
	_check(desk.visible and desk._receipt.get("cards", []).size() == 50 and desk._index == 0, "十连发放次数或揭晓顺序错误 %s/%s/%s" % [market._message, desk._message, desk._offer.is_empty()])
	if desk._receipt.is_empty():
		quit(1)
		return
	_check(market._data.coins == coins - cost and market._data.packs_opened == packs + 10, "实际扣款或开包数量与报价不一致")
	var id: String = desk._receipt.id
	await _tap(desk._main.find_child("Card", true, false))
	_check(desk._index == 1, "触摸和模拟鼠标造成重复翻页")
	await _tap(desk._keys.previous)
	_check(desk._index == 0, "上一张失效")
	if DisplayServer.get_name() != "headless": await create_timer(0.45).timeout
	await _capture("card")
	await _tap(desk._keys.all)
	var page = desk._main.get_child(-1)
	_check(page._rows.get_child_count() == 50, "全部模式丢失卡片")
	await _capture("all")
	await _tap(page._keys.group)
	_check(page._grouped and page._rows.get_child_count() == desk._receipt.groups.size(), "同卡汇总数量不符")
	await _tap(page._keys.group)
	_check(not page._grouped and page._rows.get_child_count() == 50, "从同卡汇总切回原始顺序失败")
	await _tap(page._keys.card_2)
	_check(desk._index == 2, "点选收据卡片没有打开对应卡片")
	market.handle_back_action()
	await _frames(5)
	_check(desk._listing, "详情返回后应回到全部模式")
	await _tap(desk._main.get_child(-1)._keys.close)
	_check(not desk.visible and market.visible and market._keys.has("receipt"), "退出收据时卡店未恢复")
	market.close_panel()
	await _frames(6)
	api.call("set_ui_theme", "midnight")
	root.size = Vector2i(720, 1280)
	await _frames(6)
	market.open_shop()
	await _frames(6)
	await _tap(market._keys.tab_stock)
	await _tap(market._keys.receipt)
	_check(desk._receipt.id == id and desk._listing, "重进库存后找不到最后一笔收据")
	await _tap(desk._main.get_child(-1)._keys.again)
	_check(desk._index == 0 and not desk._listing, "重看没有从第一张开始")
	if DisplayServer.get_name() != "headless": await create_timer(0.45).timeout
	await _capture("portrait")
	await _tap(desk._keys.close)
	var after: Dictionary = api.call("shop_market_view")
	_check(after.coins == coins - cost and after.packs_opened == packs + 10 and after.receipt_id == id, "回看重发卡片或重复扣款")
	market.close_panel()
	stage.queue_free()
	await _frames()
	if not _failed: print("Pack receipt UI smoke OK / quote, cancel, ten packs, reveal, all, reload, replay")
	quit(1 if _failed else 0)
