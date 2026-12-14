extends SceneTree
## 在一次性外部项目中跑剧场交互回归。该测试会在临时项目写入互动记录。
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


func _contrast(a: Color, b: Color) -> float:
	var l1 := a.srgb_to_linear().get_luminance() + 0.05
	var l2 := b.srgb_to_linear().get_luminance() + 0.05
	return maxf(l1, l2) / minf(l1, l2)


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


var host: Control


func _flags() -> Dictionary:
	return host.call("get_debug_overlay_flags_for_test")


func _key(k: Key) -> void:
	for down in [true, false]:
		var ev := InputEventKey.new()
		ev.keycode = k
		ev.pressed = down
		root.push_input(ev, true)
		await _frames(3)


func _run() -> void:
	var workspace := OS.get_environment("EGOPRO_PROJECT_DIR").replace("\\", "/").simplify_path()
	var current: String = root.get_node("BackendBridge").call("get_workspace_info").game_root
	if workspace.is_empty() or current.replace("\\", "/").simplify_path() != workspace or not FileAccess.file_exists(workspace.path_join(".ui-test")):
		push_error("请用 tools/test_ui.ps1 创建独立测试存档。")
		quit(1)
		return
	var api := root.get_node("BackendBridge")
	api.call("set_locale", "en-US")
	_check(api.call("format_ui_text", "test.greeting", {"user": "{user} $1"}) == "Hello {user} $1", "Mod 英文译文或命名占位符失效 %s" % api.call("ui_text", "test.greeting"))
	api.call("set_locale", "zh-CN")
	_check(api.call("ui_text", "test.greeting") == "Default {user}", "缺译时未采用项目原文")
	# 此处验证手动重载，避免自动监听与手动刷新同时重建随后的立绘选择器。
	var watching: bool = api.call("get_workspace_info").hot_reload_enabled
	api.call("set_hot_reload_enabled", false)
	var file := FileAccess.open(workspace.path_join("mods/ui_fixture/data/z_override.erc"), FileAccess.WRITE)
	file.store_string('ui_text("test.greeting")\n    set_text("Updated {user}")\n')
	file.close()
	var result_reload: Dictionary = api.call("reload_external_project")
	api.call("set_hot_reload_enabled", watching)
	_check(result_reload.success and api.call("ui_text", "test.greeting") == "Updated {user}", "热重载未替换项目原文")
	root.size = Vector2i(1280, 720)
	root.content_scale_factor = 1.5
	var stage := (load("res://frontend/rpg/era_rpg_stage.tscn") as PackedScene).instantiate()
	root.add_child(stage)
	current_scene = stage
	host = stage.get_node("ExplorationEgoUiHost")
	var drawer = stage.get_node("ActionDrawer")
	var transit = stage.get_node("WorldMap")
	await _frames(15)
	var initial_engine: String = api.call("get_ocg_engine")
	var settings := stage.get_node("EraRpgGameSettingsOverlay")
	settings.emit_signal("SettingsActionRequested", "set_ocg_engine:edo")
	_check(api.call("get_catalog_snapshot").ocg_engine == "edo", "故事模式设置没有保留 EDO 核心")
	api.call("set_ocg_engine", initial_engine)
	await _frames()
	host.call("set_simulated_safe_area_for_test", 54, 19, 16, 30)
	host.call("set_ui_font_scale", 1.08)
	host.call("set_help_or_onboarding_preview_for_test", false, false, 0)
	await _frames()
	var cast: PackedStringArray = _flags().cast
	_check(not _flags().solo and cast.size() == 3, "默认应为多人同台")
	var center: float = _flags().stage_center
	var events := root.get_node("BackendBridge")
	var notices: Array[String] = []
	for i in 2:
		var result: Dictionary = events.call("storyteller_trigger_now", "zone_starlight_city", "")
		notices.append(result.incident.incident_id)
		host.call("refresh_snapshot_from_bridge")
		await _frames()
		_check(_flags().cast == cast and is_equal_approx(_flags().stage_center, center), "紧急事件改变了同台位置")
	for id in notices: events.call("storyteller_dismiss_incident", id)
	host.call("refresh_snapshot_from_bridge")
	await _frames()
	var picker = stage.get_node("PortraitPicker")
	host.call("cycle_npc_outfit_for_test", "aria")
	await _frames()
	_check(picker.visible and picker._labels.has("CASUAL"), "剧场未显示 Mod 立绘选项")
	if picker.visible and picker._keys.has("tile1"):
		await _tap(picker._keys.tile1.get_global_rect().get_center())
		_check(host.call("portrait_options", "aria").chosen[0] == "BODY", "预览不应写入服装")
		await _tap(picker._keys.confirm.get_global_rect().get_center())
		_check(not picker.visible and host.visible and host.call("portrait_options", "aria").chosen[0] == "CASUAL", "服装确认未生效")
	for down in [true, false]:
		var touch := InputEventScreenTouch.new()
		touch.pressed = down
		touch.position = host.size * Vector2(0.67 if down else 0.43, 0.57)
		root.push_input(touch, true)
		await _frames(3)
		if down:
			var drag := InputEventScreenDrag.new()
			drag.position = host.size * Vector2(0.56, 0.57)
			drag.relative = drag.position - touch.position
			root.push_input(drag, true)
			await _frames(2)
			_check(_flags().dragging and _flags().drag_cards > 0.1, "松开前立绘必须实时跟手")
			drag.position = host.size * Vector2(0.43, 0.57)
			root.push_input(drag, true)
			await create_timer(0.12).timeout
	await create_timer(0.30).timeout
	_check(not _flags().dragging and is_zero_approx(_flags().drag_cards), "滑动未吸附到整格")
	_check(_flags().cast != cast and _flags().portrait_menu.is_empty() and not _flags().dialogue, "滑动应切换同室角色且不触发点击")
	await _key(KEY_G)
	drawer._single()
	await _frames()
	_check(_flags().solo, "单人显示未生效")
	await _tap(host.size * Vector2(0.52, 0.46), false)
	_check(not _flags().portrait_menu.is_empty(), "点击立绘未打开互动")
	await _key(KEY_ESCAPE)
	_check(_flags().portrait_menu.is_empty(), "返回未关闭立绘菜单")
	var target: String = _flags().focus_id
	await _tap(host.size * Vector2(0.96, 0.53), false)
	_check(_flags().focus_id != target and _flags().portrait_menu.is_empty(), "切换角色时应只切换焦点")
	await _tap(host.size * Vector2(0.9, 0.89), false)
	_check(drawer.visible and not drawer._shown.is_empty(), "行动总览未打开")
	if not drawer.visible:
		stage.queue_free()
		await _frames()
		quit(1)
		return
	var last := drawer._shown.back().code as int
	await _key(KEY_PAGEDOWN)
	_check(drawer._shown.back().code != last, "行动翻页无效")
	await _key(KEY_E)
	_check(drawer._tab == 1 and drawer._page == 0, "切分类未回到第一页")
	var focused := root.gui_get_focus_owner()
	_check(focused != null and drawer._panel.is_ancestor_of(focused), "切换分类后焦点离开了行动总览")
	for down in [true, false]:
		var shoulder := InputEventJoypadButton.new()
		shoulder.button_index = JOY_BUTTON_RIGHT_SHOULDER
		shoulder.pressed = down
		root.push_input(shoulder, true)
		await _frames(3)
	_check(drawer._tab == 2, "手柄肩键未切换行动分类")
	await _key(KEY_Q)
	var bridge := root.get_node("BackendBridge")
	var original: Color = drawer._colors.primary
	_check(original.is_equal_approx(Color("#69A5D3")) and drawer._colors.sky.is_equal_approx(Color("#ADD8E6")), "默认浅空蓝未应用到剧场")
	for id in ["skyline", "azure", "lagoon", "iris", "midnight", "dusk", "pine"]:
		bridge.call("set_ui_theme", id)
		await _frames(5)
		var colors: Dictionary = drawer._colors
		_check(bridge.call("get_ui_theme") == id and drawer.visible and drawer._tab == 1, id + " 切换失败或丢失当前分类")
		_check((colors.primary == original) == (id == "skyline"), id + " 未刷新行动总览")
		_check(_contrast(colors.ink, colors.paper) >= 4.5 and _contrast(colors.ink, colors.wash) >= 4.5, id + " 面板文字对比度不足")
		_check(_contrast(colors.on_primary, colors.primary) >= 4.5 and _contrast(colors.on_primary, colors.primary_hover) >= 4.5, id + " 按钮文字对比度不足")
	bridge.call("set_ui_theme", "cyber_lime")
	await _frames(8)
	_check(bridge.call("get_ui_theme") == "skyline" and drawer._colors.primary == original, "旧配色未回退到浅空蓝")
	await _key(KEY_ESCAPE)
	_check(not drawer.visible, "行动面板未关闭")
	await _key(KEY_A)
	var before_close: String = _flags().focus_id
	var outside := host.size * Vector2(0.078, 0.53)
	_check(drawer.visible and not drawer._panel.get_global_rect().has_point(outside), "触摸应落在面板外的上一位按钮上")
	await _tap(outside)
	_check(not drawer.visible and _flags().focus_id == before_close, "触摸收起面板时点穿了下层切人按钮")
	await _tap(host.size * Vector2(0.152, 0.895), false)
	_check(_flags().player_sheet, "底部人物入口未打开")
	await _key(KEY_ESCAPE)
	await _tap(host.size * Vector2(0.213, 0.895), false)
	_check(transit.visible and transit._cards.size() > 1, "地图未加载")
	if transit.visible and transit._cards.size() > 1:
		_check(transit._layer == "home" and transit._cards.has("home"), "地图应从住家出发")
		_check(transit._by_id.home.image is Texture2D, "住家背景缺失")
		for tile in transit._data.sites:
			if tile.built and tile.reachable:
				transit._select(tile.id)
				_check(not transit._confirm.disabled and tile.image is Texture2D, "建筑探索或背景未接通")
				break
		transit._set_layer("room")
		await _frames()
		var current_room: Dictionary = transit._by_id[transit._data.room]
		var occupants: Array = transit._people(current_room)
		_check(current_room.image is Texture2D and not occupants.is_empty(), "当前建筑缺背景或在场者")
		if not occupants.is_empty():
			transit._choose_person(occupants.front())
			_check(not transit._confirm.disabled and transit._person == occupants.front().id, "在场人物无法定位")
		transit._set_layer("district")
		await _frames()
		var here: String = transit._data.district
		for place in transit._cards:
			if place != here:
				transit._select(place)
				_check(transit._data.district == here and not transit._confirm.disabled, "预览时不应移动")
				break
		transit._switch(true, transit._city)
		await _frames()
		_check(transit._atlas and not transit._cards.is_empty(), "跨城线路切换失败")
		await _key(KEY_ESCAPE)
	_check(not transit.visible, "地图返回无效")
	await _key(KEY_G)
	_check(drawer.visible and drawer._view.picking, "多人互动选择未打开")
	if drawer.visible:
		drawer._chosen.clear()
		var first: Button = drawer._panel.find_child("Tile0", true, false)
		await _tap(first.get_global_rect().get_center())
		_check(drawer._chosen.size() == 1, "触摸选人触发次数异常")
		_check(root.gui_get_focus_owner() == drawer._panel.find_child("Tile0", true, false), "触摸选人后焦点丢失")
		await _key(KEY_2)
		await _key(KEY_3)
		drawer._apply_group()
		await _frames()
		_check(_flags().group and _flags().members.size() == 3, "没有按勾选名单组成三人互动")
		await _tap(host.size * Vector2(0.35, 0.775), false)
		_check(_flags().dialogue, "群聊的末尾结算不应吞掉对话")
		var speakers := {}
		for step in 16:
			var flags := _flags()
			if not flags.dialogue: break
			if flags.speaker in flags.members: speakers[flags.speaker] = true
			await _key(KEY_SPACE)
		_check(speakers.size() == 3 and not _flags().dialogue, "应轮流显示三位参与者的台词，结束后返回剧场")
		await _tap(host.size * Vector2(0.52, 0.46))
		_check(_flags().dialogue and _flags().members.size() == 3, "点击同台角色应继续与已选成员群聊")
		await _key(KEY_ESCAPE)
		await _key(KEY_G)
		if drawer.visible:
			drawer._single()
			await _frames()
		_check(not _flags().group and not drawer.visible, "多人互动未切回单人")
	host.call("set_preview_overlay_for_test", false, false, 0, "", false, false, "", false, 1)
	await _frames()
	_check(_flags().vn and _flags().dialogue, "脚本分支对话未打开 %s %s" % [_flags().vn_script, _flags().vn_error])
	_check(_flags().vn_saved and _flags().vn_choices > 0, "分支选项没有记录挂起位置")
	var cues: Dictionary = host.call("get_vn_stage_state")
	_check(cues.background == "dist_commercial" and cues.bgm == "menu" and is_equal_approx(cues.zoom_target, 1.08), "剧场演出未送达")
	await _key(KEY_F5)
	await _key(KEY_F9)
	_check(_flags().vn and _flags().save_load, "剧场中无法打开存读档")
	await _key(KEY_ESCAPE)
	_check(_flags().vn and not _flags().save_load, "关闭存读档时意外退出剧场")
	await _key(KEY_ESCAPE)
	_check(not _flags().vn, "退出分支对话失败")
	cues = host.call("get_vn_stage_state")
	_check(cues.background == "" and cues.bgm == "" and is_equal_approx(cues.zoom_target, 1.0), "退出后舞台未复原")
	bridge.call("set_ui_theme", "midnight")
	await _frames()
	stage.call("_on_open_card_shop_requested")
	await _frames()
	var market = stage.get_node("EraRpgCardShopEgoUiHost")
	_check(market.visible and market._c.ink.get_luminance() > market._c.paper.get_luminance(), "卡店未应用深色主题")
	if market.visible:
		await _tap(market._keys["tab_supply"].get_global_rect().get_center())
		_check(market._page == "supply", "采购页无法触摸切换")
		var pack: Dictionary = market._data.supply.front()
		var coins: int = market._data.coins
		market._keys.buy.pressed.emit()
		await _frames()
		_check(market._data.coins == coins - pack.cost, "采购扣款异常")
		_check(not market._keys.to_stock.disabled, "新进货商品应可转到库存")
		market._keys.to_stock.pressed.emit()
		await _frames()
		_check(market._selected == pack.id and market._keys.has("open_pack"), "未找到新入库卡包")
		market._keys["choose_recipient"].pressed.emit()
		await _frames()
		_check(market._page == "gift" and market._keys.has("confirm_gift"), "送礼确认缺失")
		await _key(KEY_ESCAPE)
		_check(market.visible and market._page == "stock", "送礼返回应保留库存页")
		market._keys.list.pressed.emit()
		await _frames()
		_check(market._data.shelves.any(func(d): return d.get("product_id") == pack.id), "密封卡包未上架")
		var slot: Dictionary = market._data.shelves.filter(func(d): return d.get("product_id") == pack.id).front()
		market._go("counter", "shelf%d" % slot.slot_index)
		await _frames(3)
		market._keys.price_up.pressed.emit()
		await _frames(3)
		_check(market._data.shelves[slot.slot_index].ask_price == slot.price_up, "货架加价与后端报价不符")
		market._keys.remove_shelf.pressed.emit()
		await _frames(3)
		market._go("stock", pack.id)
		await _frames(3)
		_check(not market._keys.open_pack.disabled, "下架卡包应回到库存并可拆封")
		var previous_packs: int = market._data.packs_opened
		market._keys.open_pack.pressed.emit()
		await _frames(3)
		_check(market._data.packs_opened == previous_packs + 1 and market._data.coins == coins - pack.cost, "拆开自有卡包重复扣款或没有增加开包数")
		_check(not market._data.stock.any(func(d): return d.id == pack.id), "拆开的卡包仍在库存中")
		market._go("team")
		await _frames()
		var recipient: String = market._selected
		market._run("staff", recipient)
		await _frames()
		_check(market._data.assigned_staff_count == 1, "委派店员失败")
		market._keys.delegate.pressed.emit()
		await _frames(3)
		_check(market._data.delegated, "开启委托代售失败")
		market._keys["change_deck"].pressed.emit()
		await _frames()
		_check(market._page == "deck" and not market._data.decks.is_empty(), "无可更换的构筑")
		var chosen: Dictionary = market._data.decks.front()
		market._run("deck", recipient, chosen.id)
		await _frames()
		_check(market._page == "team" and market._context.people.any(func(p): return p.id == recipient and p.deck == chosen.name), "角色卡组未写入")
		await _key(KEY_ESCAPE)
		_check(not market.visible and host.visible, "卡店关闭未返回剧场")
	await _key(KEY_M)
	var residence = stage.get_node("Residence")
	_check(transit.visible and transit._data.housing, "未发现住家入口")
	transit._open_residence()
	await _frames()
	_check(residence.visible and residence._data.capacity == 8, "公寓房间加载错误")
	if residence.visible:
		residence._keys.unit0.pressed.emit()
		await _frames()
		var person: Dictionary = residence._data.people.front()
		residence._keys["person" + person.id].pressed.emit()
		await _frames()
		_check(residence._data.used == 0, "预览入住不应提前写档")
		residence._keys.confirm.pressed.emit()
		await _frames()
		_check(residence._data.used == 1, "入住未生效")
		residence._keys.unit0.pressed.emit()
		await _frames(2)
		residence._keys.cancel.pressed.emit()
		await _frames(2)
		_check(residence._keys.has("unit0") and residence._data.used == 1, "取消退租后应回到房间页并保留原租约")
		residence._keys.unit1.pressed.emit()
		await _frames(2)
		# 已有住所的角色排在未入住者之后。使用实际翻页控件找到原租户。
		var tenant_key: String = "person" + person.id
		for page in range(residence._data.people.size()):
			if residence._keys.has(tenant_key): break
			if not residence._keys.has("people_next") or residence._keys.people_next.disabled: break
			residence._keys.people_next.pressed.emit()
			await _frames(2)
		_check(residence._keys.has(tenant_key), "迁居候选列表翻到底也找不到原租户")
		if not residence._keys.has(tenant_key):
			quit(1)
			return
		residence._keys[tenant_key].pressed.emit()
		await _frames(2)
		residence._keys.confirm.pressed.emit()
		await _frames(2)
		_check(residence._data.units[0].npc == "" and residence._data.units[1].npc == person.id and residence._data.used == 1, "迁居重复占用房间")
		residence._keys.unit1.pressed.emit()
		await _frames(2)
		residence._keys.confirm.pressed.emit()
		await _frames(2)
		_check(residence._data.used == 0 and residence._data.income == 0, "退租后仍计算租金")
		residence._tab_to(4)
		await _frames()
		_check(residence._keys.has("venue_cafe") and residence._keys.has("venue_fixture"), "1F 公共区域缺少内置或 Mod 店面")
		await _key(KEY_ESCAPE)
		_check(transit.visible and not residence.visible, "退出公寓应回到地图")
		await _key(KEY_ESCAPE)
	bridge.call("set_ui_theme", "skyline")
	stage.queue_free()
	await _frames()
	if not _failed: print("World UI smoke OK")
	quit(1 if _failed else 0)
