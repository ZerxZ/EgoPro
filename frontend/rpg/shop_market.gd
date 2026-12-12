extends "res://frontend/rpg/stage_panel.gd"
## 经营视图只记录当前页、选中项和确认对象。交易与库存均由后端校验。
signal Closed
signal LaunchCustomerDuel(customer_id: String, customer_name: String)
signal EquipShopBlueprint(district: String)

const ShopTools := preload("res://bridge/ui/CardShopEgoUiHost.cs")
const PAGES := ["counter", "supply", "stock", "team"]
const TITLES := ["营业柜台", "采购回收", "商品库存", "店员伙伴"]
const KINDS := {"card":"单卡", "deck":"卡组", "pack":"卡包"}
const PAGE_SIZE := 24

var _host: Control
var _tools: Control
var _panel: Control
var _list: ScrollContainer
var _info: ScrollContainer
var _data: Dictionary
var _page := "counter"
var _offset := 0
var _selected := ""
var _target: Dictionary
var _message := ""
var _bot_deck := ""
var _queued := false
var _focus: Control
var _restore: Control
var _elapsed := 0.0


func bind(host: Control) -> void:
	_host = host
	z_index = 48
	hide()
	_setup_font()
	_tools = ShopTools.new() as Control
	add_child(_tools)
	_tools.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_tools.connect("Closed", _reload)
	_tools.connect("EquipShopBlueprint", EquipShopBlueprint.emit)
	_tools.connect("LaunchCustomerDuel", func(id: String, title: String):
		_bot_deck = _tools.call("get_last_customer_bot_deck_id")
		LaunchCustomerDuel.emit(id, title))
	resized.connect(_schedule)


func open_shop(tab := -1) -> void:
	_restore = get_viewport().gui_get_focus_owner()
	show()
	_elapsed = 0
	_target = {}
	_go("counter")
	if tab >= 0:
		_advanced(tab)


func close_panel() -> void:
	hide()
	if _tools.visible: _tools.call("close_panel")
	Closed.emit()
	if is_instance_valid(_restore) and _restore.is_visible_in_tree():
		_restore.grab_focus()
	_restore = null


func handle_back_action() -> bool:
	if _tools.visible: return _tools.call("handle_back_action")
	if not _target.is_empty():
		_go("stock" if _page == "gift" else "team", _target.id)
	else:
		close_panel()
	return true


func get_last_customer_bot_deck_id() -> String:
	return _bot_deck


func _advanced(index: int) -> void:
	if is_instance_valid(_panel): _panel.hide()
	_tools.call("open_shop", index)


func refresh_settings_from_bridge() -> void:
	_tools.call("refresh_settings_from_bridge")
	_schedule()


func _process(delta: float) -> void:
	if not visible or _tools.visible or not _data.get("is_open", false): return
	_elapsed += delta
	if _elapsed >= 0.5:
		BackendBridge.shop_tick(_elapsed)
		_elapsed = 0


func _input(event: InputEvent) -> void:
	if not visible or _tools.visible: return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		handle_back_action()
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		get_viewport().set_input_as_handled()
		var step := 1 if event.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1
		_go(PAGES[posmod(PAGES.find(_page) + step, PAGES.size())])


func refresh_from_bridge(payload: Dictionary = {}) -> void:
	if _tools.visible:
		_tools.call("refresh_from_bridge")
		return
	# 只变更顾客耐心时保持正在触摸的控件。成交、到店和离店会刷新列表。
	if not payload.is_empty() and not _data.is_empty():
		var same: bool = payload.coins == _data.coins and payload.is_open == _data.is_open and payload.logs == _data.logs
		if same and payload.customers.size() == _data.customers.size():
			var ids := func(d): return d.customer_id
			if payload.customers.map(ids) == _data.customers.map(ids): return
	_schedule()


func _schedule() -> void:
	if not visible or _queued or _tools.visible: return
	_queued = true
	_reload.call_deferred()


func _go(page: String, selected := "", target: Dictionary = {}) -> void:
	_page = page
	_offset = 0
	_selected = selected
	_target = target
	_message = ""
	_list = null
	_info = null
	_schedule()


func _pick(key: String) -> void:
	_selected = key
	_info = null
	_message = ""
	_render()


func _turn(step: int) -> void:
	_offset += step * PAGE_SIZE
	_selected = ""
	_list = null
	_info = null
	_render()


func _run(action: String, id := "", value := "") -> void:
	var result: Dictionary
	match action:
		"hours": result = BackendBridge.shop_set_open(not _data.is_open)
		"auto": result = BackendBridge.shop_auto_stock_shelves()
		"remove": result = BackendBridge.shop_remove_shelf(int(id))
		"price": result = BackendBridge.shop_reprice_shelf(int(id), int(value))
		"accept", "duel", "haggle", "refuse":
			result = BackendBridge.shop_serve_customer(id, action)
			if result.get("launch_duel", false):
				_bot_deck = result.bot_deck_id
				LaunchCustomerDuel.emit(id, value)
				return
		"staff", "deck", "gift":
			result = BackendBridge.shop_social(action, id, value)
			if result.success and action != "staff": handle_back_action()
		_: result = BackendBridge.shop_trade(action, id)
	_message = result.get("message", "")
	_schedule()


func _reload() -> void:
	_queued = false
	if not visible or _tools.visible: return
	_data = BackendBridge.shop_market_view()
	_context = _host.call("market_context")
	_c = _context.colors
	_scale = _context.scale
	color = _c.canvas
	_render()


func _render() -> void:
	var y := _list.scroll_vertical if is_instance_valid(_list) else 0
	var detail_y := _info.scroll_vertical if is_instance_valid(_info) else 0
	var prev = _keys.find_key(get_viewport().gui_get_focus_owner()) if is_instance_valid(_list) else null
	_keys = {}
	_focus = null
	if is_instance_valid(_panel):
		_panel.hide()
		_panel.queue_free()
	_panel = Control.new()
	add_child(_panel)
	_panel.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if _context.image:
		var photo := _photo(_panel, _context.image)
		photo.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		photo.modulate.a = 0.22
	var safe: Vector4 = _context.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(48, 36)
	var narrow := area.x < 820 * _scale
	var portrait := area.x < area.y
	var main := _column(_panel, 14)
	main.position = Vector2(safe.x + 24, safe.y + 18)
	main.size = area
	var header := _bar(main)
	header.custom_minimum_size.y = 68
	var cut := minf(area.x * 0.43, 320 * _scale)
	header.draw.connect(StageSkin.header.bind(header, _c, cut))
	var back := _button(header, "返回", handle_back_action, false, "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = 108 * _scale
	var title := _label(header, _data.shop_name, 21, Color.WHITE, true)
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	title.custom_minimum_size.x = maxf(0, cut - back.custom_minimum_size.x - 12)
	var total := _label(header, ("%s DP  " % _data.coins) if narrow else "今日营业额  %s DP       持有  %s DP    " % [_data.today_revenue, _data.coins], 20, _c.ink, true)
	total.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var tabs := _bar(main)
	for i in PAGES.size():
		var page: String = PAGES[i]
		var active := page == _page or (page == "stock" and _page == "gift") or (page == "team" and _page == "deck")
		var tab := _button(tabs, TITLES[i].left(2) if narrow else TITLES[i], _go.bind(page), active, "" if narrow else page)
		if active: tab.draw.connect(StageSkin.tab.bind(tab, _c))
	var body := BoxContainer.new()
	body.vertical = portrait
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 16)
	main.add_child(body)
	_list = _scroll(body)
	_list.get_parent().size_flags_stretch_ratio = 1.18
	var rows := _column(_list)
	_info = _scroll(body)
	var detail := _column(_info, 12)
	var entries: Array = []
	match _page:
		"counter":
			var tools := _bar(rows)
			_button(tools, "打烊" if _data.is_open else "开始营业", _run.bind("hours"), not _data.is_open)
			_button(tools, "自动补架", _run.bind("auto"))
			_button(tools, "装修扩建", _advanced.bind(3))
			for client in _data.customers:
				entries.append({"key":client.customer_id, "kind":"client", "name":client.name, "item":client})
			for shelf in _data.shelves:
				if not shelf.occupied: continue
				var kind: String = shelf.product_id.get_slice(":", 0) if shelf.product_id != "" else "card"
				entries.append({"key":"shelf%d" % shelf.slot_index, "kind":kind, "name":shelf.name, "item":shelf})
		"supply", "stock":
			var tools := _bar(rows)
			_label(tools, "进货清单" if _page == "supply" else "可用库存", 20, _c.ink, true)
			_button(tools, "批量开包" if _page == "supply" else "藏卡行情", _advanced.bind(1 if _page == "supply" else 2))
			for product in _data[_page]:
				entries.append({"key":product.id, "kind":product.kind, "name":product.name, "item":product})
		"team", "gift":
			if _page == "team":
				var tools := _bar(rows)
				_label(tools, "驻店  %d / %d" % [_data.assigned_staff_count, _data.max_staff], 19, _c.ink, true)
				_button(tools, "收回委托" if _data.delegated else "委托代售", _run.bind("delegate"), true).disabled = _data.assigned_staff_count < 1
			else:
				_label(rows, "将「%s」送给谁？" % _target.name, 20, _c.ink, true, true)
			for person in _context.people:
				entries.append({"key":person.id, "kind":"team", "name":person.name, "item":person})
		"deck":
			_label(rows, "为 %s 选择决斗卡组" % _target.name, 20, _c.ink, true, true)
			for deck in _data.decks:
				entries.append({"key":deck.id, "kind":"deck", "name":deck.name, "item":deck})
	var current := entries.find_custom(func(e): return e.key == _selected)
	if current < 0:
		_offset = mini(_offset, maxi(0, entries.size() - 1))
		current = _offset if entries.size() else -1
	if current >= 0:
		_selected = entries[current].key
		_offset = current - current % PAGE_SIZE
		for i in range(_offset, mini(entries.size(), _offset + PAGE_SIZE)):
			_entry(rows, entries[i])
		if entries.size() > PAGE_SIZE:
			var pager := _bar(rows)
			_button(pager, "上一页", _turn.bind(-1)).disabled = _offset == 0
			_button(pager, "下一页", _turn.bind(1)).disabled = _offset + PAGE_SIZE >= entries.size()
	else:
		_label(rows, {"counter":"展柜空着，先从库存上架商品吧。","stock":"库存为空，可采购卡包、卡组或回收单卡。","deck":"尚无可选卡组，请先在编辑器保存一套卡组。"}.get(_page, "暂无可用项目"), 17, _c.muted, false, true)
		if _page in ["counter", "stock"]:
			_button(rows, "前往采购", _go.bind("supply"), true, "supply")
	_inspect(detail, entries[current] if current >= 0 else {}, area.y)
	var notice: String = _message if _message != "" else _data.market_trend_title + "   " + _data.market_trend_detail
	var foot := _label(main, notice, 16, _c.ink, true, true)
	foot.max_lines_visible = 2
	foot.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_list.set_deferred("scroll_vertical", y)
	_info.set_deferred("scroll_vertical", detail_y)
	var next: Control = _keys.get(prev, _focus if _focus else back)
	if next is Button and next.disabled: next = _focus if _focus else back
	next.call_deferred("grab_focus")


func _entry(parent: Control, entry: Dictionary) -> void:
	var item: Dictionary = entry.item
	var chosen: bool = entry.key == _selected
	var btn := _button(parent, "", _pick.bind(entry.key), false, "", entry.key)
	btn.tooltip_text = entry.name
	btn.custom_minimum_size.y = 28 + 54 * _scale
	if chosen:
		_focus = btn
		btn.add_theme_stylebox_override("normal", StageSkin.raised(_c.ice, _c, _c.accent, 2))
		btn.draw.connect(StageSkin.tab.bind(btn, _c))
	var row := _bar(btn)
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 10)
	row.mouse_filter = MOUSE_FILTER_IGNORE
	var face: Texture2D = item.get("face")
	var art := _photo(row, face if face else _context.icons[entry.kind])
	art.custom_minimum_size.x = 52 * _scale
	if not face:
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		art.modulate = _c.accent
	var col := _column(row, 2)
	col.mouse_filter = MOUSE_FILTER_IGNORE
	var line := ""
	match _page:
		"counter":
			if entry.kind == "client": line = "来客报价   %d DP   ·   %s" % [item.offer_price, item.card_name]
			else: line = "%02d 号柜   ·   %s   ·   %s DP" % [item.slot_index + 1, KINDS[entry.kind], item.ask_price]
		"supply", "stock":
			line = KINDS[entry.kind] + "  " + item.rarity
			if _page == "supply": line += "   ·   %s" % ("售罄" if item.quota == 0 else "%d DP" % item.cost)
			else: line += "   × %d   ·   市价 %d DP" % [item.stock, item.price]
		"team", "gift": line = ("值班中   ·   " if item.staff else "") + item.room
		"deck": line = "本地构筑" if item.source in ["story", "local"] else "可用构筑"
	_label(col, entry.name, 18, _c.ink, true)
	_label(col, line, 15, _c.accent if chosen else _c.muted)


func _inspect(col: Control, entry: Dictionary, height: float) -> void:
	var item: Dictionary = entry.get("item", {})
	var face: Texture2D = item.get("face")
	if _context.image and height > 680 * _scale:
		var photo := _photo(col, _context.image)
		photo.custom_minimum_size.y = clampf(height * 0.18, 110, 228)
		if face:
			var portrait := _photo(photo, face)
			portrait.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
			portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_label(col, entry.get("name", _data.shop_name), 24, _c.ink, true, true)
	if not entry.is_empty():
		match _page:
			"counter":
				if entry.kind == "client":
					_label(col, "%s   ·   报价 %d DP" % [item.card_name, item.offer_price], 19, _c.accent, true, true)
					_label(col, "标价 %d DP    市价 %d DP\n%s" % [item.ask_price, item.market_price, item.speech], 16, _c.ink, false, true)
					var deal := _bar(col)
					_button(deal, "成交", _run.bind("accept", item.customer_id), true)
					_button(deal, "议价", _run.bind("haggle", item.customer_id))
					var other := _bar(col)
					_button(other, "决斗", _run.bind("duel", item.customer_id, item.name))
					_button(other, "婉拒", _run.bind("refuse", item.customer_id))
				else:
					_label(col, "标价 %d DP    市价 %d DP" % [item.ask_price, item.market_price], 19, _c.accent, true, true)
					var price := _bar(col)
					for step in [-10, 10]:
						_button(price, "%+d DP" % step, _run.bind("price", str(item.slot_index), str(item.ask_price + step))).disabled = item.ask_price + step < 1
					_button(col, "下架并退回库存", _run.bind("remove", str(item.slot_index)))
			"supply", "stock":
				_label(col, "%s   ·   %d 张   ·   已持有 %d" % [KINDS[item.kind], item.size, item.stock], 17, _c.muted, false, true)
				_label(col, "市价 %d DP     热度 %d / 12" % [item.price, item.heat], 19, _c.accent, true, true)
				if _page == "supply":
					if item.quota >= 0: _label(col, "剩余货源  %d" % item.quota, 16, _c.muted)
					var verb := "收购单卡" if item.kind == "card" else "整件入库"
					_button(col, "%s   −%d DP" % [verb, item.cost], _run.bind("buy", item.id), true).disabled = item.quota == 0 or item.cost > _data.coins
					_button(col, "查看库存", _go.bind("stock", item.id)).disabled = item.stock == 0
				else:
					_button(col, "按市价上架", _run.bind("list", item.id), true)
					if item.kind != "card":
						_button(col, "拆开卡包" if item.kind == "pack" else "拆组为单卡", _run.bind("open", item.id))
					_button(col, "选择收礼人", _go.bind("gift", "", item))
			"team", "gift":
				_label(col, "好感 %d   ·   %s\n当前卡组   %s" % [item.favor, item.room, item.deck], 17, _c.ink, false, true)
				if _page == "gift":
					_label(col, "赠送「%s」 × 1" % _target.name, 17, _c.accent, true, true)
					_button(col, "确认赠送", _run.bind("gift", item.id, _target.id), true)
				else:
					_button(col, "结束值班" if item.staff else "安排驻店", _run.bind("staff", item.id), true)
					_button(col, "更换决斗卡组", _go.bind("deck", "", item), false, "deck")
					_label(col, "开启委托并营业后，店员会自动接受达到市价 %d%% 的报价。" % _data.minimum_offer_percent, 16, _c.muted, false, true)
			"deck":
				_label(col, "%s 当前使用「%s」" % [_target.name, _target.deck], 17, _c.muted, false, true)
				_button(col, "确认更换", _run.bind("deck", _target.id, item.id), true)
	var state := "营业中" if _data.is_open else "已打烊"
	if _data.delegated: state += "  ·  委托中"
	_label(col, "%s   ·   Lv.%d     声望 %d" % [state, _data.shop_level, _data.reputation], 16, _c.accent, true, true)
	_label(col, "累计成交 %d 笔    店员代售 %d 笔" % [_data.total_sales, _data.staff_sales], 16, _c.muted, false, true)
	if _data.leader != "": _label(col, "本地热门构筑   " + _data.leader, 17, _c.ink, true, true)
	for note in _data.logs.slice(0, 3):
		_label(col, note, 15, _c.muted, false, true)
