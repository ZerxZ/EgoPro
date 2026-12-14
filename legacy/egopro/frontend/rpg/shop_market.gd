extends "res://frontend/rpg/stage_panel.gd"
## 经营视图只记录当前页、选中项和确认对象。交易与库存均由后端校验。
signal Closed
signal LaunchCustomerDuel(customer_id: String, customer_name: String)
signal EquipShopBlueprint(district: String)

const ShopTools := preload("res://bridge/ui/CardShopEgoUiHost.cs")
const PackDesk := preload("res://frontend/rpg/shop/pack_receipt.tscn")
const ReleaseCatalog := preload("res://frontend/rpg/shop/release_catalog.tscn")
const PAGES := ["counter", "supply", "stock", "team"]
const TITLES := {
	"counter": ["rpg.shop.counter", "rpg.shop.counter_short"],
	"supply": ["rpg.shop.supply", "rpg.shop.supply_short"],
	"stock": ["rpg.shop.stock", "rpg.shop.stock_short"],
	"team": ["rpg.shop.team", "rpg.shop.team_short"],
}
const KINDS := {"card":"rpg.shop.card", "deck":"rpg.shop.deck", "pack":"rpg.shop.pack"}
const EMPTY := {"counter":"rpg.shop.empty_counter", "stock":"rpg.shop.empty_stock", "deck":"rpg.shop.empty_deck"}
const PAGE_SIZE := 24

var _host: Control
var _tools: Control
var _desk = PackDesk.instantiate()
var _releases = ReleaseCatalog.instantiate()
var _resume_tools := false
var _opening_desk := false
var _resume_key: Variant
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
	_tools.connect("PackOpened", _show_receipt, CONNECT_DEFERRED)
	_desk.theme = theme
	add_child(_desk)
	_desk.closed.connect(_resume_market)
	_desk.settled.connect(_schedule)
	_desk.locate.connect(_locate_product)
	_releases.theme = theme
	add_child(_releases)
	_releases.closed.connect(_resume_market)
	_tools.connect("EquipShopBlueprint", EquipShopBlueprint.emit)
	_tools.connect("LaunchCustomerDuel", func(id: String, title: String):
		_bot_deck = _tools.call("get_last_customer_bot_deck_id")
		LaunchCustomerDuel.emit(id, title))
	resized.connect(_schedule)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if visible and event in ["locale_changed", "project_hot_reloaded"]:
			_message = ""
			_schedule())


func open_shop(tab := -1) -> void:
	_restore = get_viewport().gui_get_focus_owner()
	show()
	_elapsed = 0
	_target = {}
	_go("counter")
	if tab >= 0:
		_advanced(tab)


func close_panel() -> void:
	_desk.dismiss(true)
	_releases.dismiss(true)
	_resume_tools = false
	hide()
	if _tools.visible: _tools.call("close_panel")
	Closed.emit()
	if is_instance_valid(_restore) and _restore.is_visible_in_tree():
		_restore.grab_focus()
	_restore = null


func handle_back_action() -> bool:
	if _releases.visible:
		_releases.back()
		return true
	if _desk.visible:
		_desk.back()
		return true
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


func _pause_market(overlay: Control) -> void:
	# 隐藏已按下的控件时，触摸与模拟鼠标可能同时释放。先锁定入口，防止第二次报价或扣库存。
	_opening_desk = true
	_resume_key = _keys.find_key(get_viewport().gui_get_focus_owner())
	_resume_tools = _tools.visible
	_tools.hide()
	if is_instance_valid(_panel): _panel.hide()
	move_child(overlay, -1)


func _overlay_open() -> bool:
	return _desk.visible or _releases.visible or _opening_desk


func _show_releases() -> void:
	if _overlay_open(): return
	_pause_market(_releases)
	_releases.display(_context)
	_opening_desk = false


func _show_receipt(id: String, replay := false) -> void:
	if not visible or _overlay_open(): return
	_pause_market(_desk)
	_desk.display(_host, id, replay)
	_opening_desk = false
	_schedule()


func _quote(id: String, count: int) -> void:
	if _overlay_open(): return
	var offer: Dictionary = BackendBridge.shop_pack_quote(id, count)
	if not offer.success:
		_message = offer.message
		_schedule()
		return
	_pause_market(_desk)
	_desk.confirm(_host, offer)
	_opening_desk = false


func _resume_market(message: String) -> void:
	_message = message
	if _resume_tools:
		_resume_tools = false
		_tools.call("open_shop", -1)
	else:
		_schedule()


func _locate_product(id: String) -> void:
	# 只定位商品，是否购买由决斗者在采购页另行确认。
	_go("supply", id)


func refresh_settings_from_bridge() -> void:
	_tools.call("refresh_settings_from_bridge")
	_schedule()


func _process(delta: float) -> void:
	if not visible or _tools.visible or _overlay_open() or not _data.get("is_open", false): return
	_elapsed += delta
	if _elapsed >= 0.5:
		BackendBridge.shop_tick(_elapsed)
		_elapsed = 0


func _input(event: InputEvent) -> void:
	if not visible or _tools.visible or _overlay_open(): return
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
	_desk.dismiss(true)
	_releases.dismiss(true)
	_resume_tools = false
	_resume_key = null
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
	if _overlay_open(): return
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
	if result.get("success", false) and result.has("receipt_id"):
		_show_receipt(result.receipt_id)
	_schedule()


func _reload() -> void:
	_queued = false
	if not visible or _tools.visible: return
	_data = BackendBridge.shop_market_view()
	_context = _host.call("market_context")
	if _releases.visible:
		_releases.layout(_context)
		return
	if _desk.visible:
		_desk.refresh(_context, _data.receipt_id)
		return
	# 重载后按 ID 匹配确认对象，避免沿用已失效的库存和角色名。
	if _page in ["gift", "deck"]:
		var candidates: Array = _data.stock if _page == "gift" else _context.people
		var index := candidates.find_custom(func(candidate): return candidate.id == _target.get("id", ""))
		if index < 0:
			_go("stock" if _page == "gift" else "team")
			return
		_target = candidates[index]
	_c = _context.colors
	_scale = _context.scale
	color = _c.canvas
	_render()


func _render() -> void:
	var y := _list.scroll_vertical if is_instance_valid(_list) else 0
	var detail_y := _info.scroll_vertical if is_instance_valid(_info) else 0
	var prev = _keys.find_key(get_viewport().gui_get_focus_owner()) if is_instance_valid(_list) else null
	if _resume_key != null:
		prev = _resume_key
		_resume_key = null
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
	var back := _button(header, BackendBridge.ui_text("rpg.common.back"), handle_back_action, false, "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = 108 * _scale
	var title := _label(header, _data.shop_name, 21, Color.WHITE, true)
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	title.custom_minimum_size.x = maxf(0, cut - back.custom_minimum_size.x - 12)
	var balance: String
	if narrow:
		balance = BackendBridge.format_ui_text("rpg.common.balance", {"amount": _data.coins})
	else:
		balance = BackendBridge.format_ui_text("rpg.shop.revenue", {"revenue": _data.today_revenue, "balance": _data.coins})
	var total := _label(header, balance, 20, _c.ink, true)
	total.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var tabs := _bar(main)
	for page: String in PAGES:
		var active: bool = page == _page or (page == "stock" and _page == "gift") or (page == "team" and _page == "deck")
		var caption: String = BackendBridge.ui_text(TITLES[page][1 if narrow else 0])
		var tab := _button(tabs, caption, _go.bind(page), active, "" if narrow else page, "tab_" + page)
		if active: tab.draw.connect(StageSkin.tab.bind(tab, _c))
	var releases: String = BackendBridge.ui_text("shop.release.short" if narrow else "shop.release.entry")
	_button(tabs, releases, _show_releases, false, "" if narrow else "deck", "releases")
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
			_button(tools, BackendBridge.ui_text("rpg.shop.close" if _data.is_open else "rpg.shop.open"), _run.bind("hours"), not _data.is_open, "", "hours").disabled = not _data.can_toggle_open
			_button(tools, BackendBridge.ui_text("rpg.shop.auto"), _run.bind("auto"))
			_button(tools, BackendBridge.ui_text("rpg.shop.expand"), _advanced.bind(3))
			for client in _data.customers:
				entries.append({"key":client.customer_id, "kind":"client", "name":client.name, "item":client})
			for shelf in _data.shelves:
				if not shelf.occupied: continue
				var kind: String = shelf.product_id.get_slice(":", 0) if shelf.product_id != "" else "card"
				entries.append({"key":"shelf%d" % shelf.slot_index, "kind":kind, "name":shelf.name, "item":shelf})
		"supply", "stock":
			var tools := _bar(rows)
			_label(tools, BackendBridge.ui_text("rpg.shop.supply_list" if _page == "supply" else "rpg.shop.available"), 20, _c.ink, true)
			if not _data.receipt_id.is_empty():
				_button(tools, BackendBridge.ui_text("shop.receipt.latest"), _show_receipt.bind(_data.receipt_id, true), false, "", "receipt")
			_button(tools, BackendBridge.ui_text("rpg.shop.open_many" if _page == "supply" else "rpg.shop.market"), _advanced.bind(1 if _page == "supply" else 2))
			for product in _data[_page]:
				entries.append({"key":product.id, "kind":product.kind, "name":product.name, "item":product})
		"team", "gift":
			if _page == "team":
				var tools := _bar(rows)
				_label(tools, BackendBridge.format_ui_text("rpg.shop.staff", {"count": _data.assigned_staff_count, "limit": _data.max_staff}), 19, _c.ink, true)
				var delegate: String = BackendBridge.ui_text("rpg.shop.stop_delegating" if _data.delegated else "rpg.shop.delegate")
				_button(tools, delegate, _run.bind("delegate"), true, "", "delegate").disabled = not _data.can_delegate
			else:
				_label(rows, BackendBridge.format_ui_text("rpg.shop.recipient", {"name": _target.name}), 20, _c.ink, true, true)
			for person in _context.people:
				entries.append({"key":person.id, "kind":"team", "name":person.name, "item":person})
		"deck":
			_label(rows, BackendBridge.format_ui_text("rpg.shop.deck_target", {"name": _target.name}), 20, _c.ink, true, true)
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
			_button(pager, BackendBridge.ui_text("rpg.common.previous"), _turn.bind(-1)).disabled = _offset == 0
			_button(pager, BackendBridge.ui_text("rpg.common.next"), _turn.bind(1)).disabled = _offset + PAGE_SIZE >= entries.size()
	else:
		_label(rows, BackendBridge.ui_text(EMPTY.get(_page, "rpg.shop.empty")), 17, _c.muted, false, true)
		if _page in ["counter", "stock"]:
			_button(rows, BackendBridge.ui_text("rpg.shop.to_supply"), _go.bind("supply"), true, "supply")
	_inspect(detail, entries[current] if current >= 0 else {}, area.y)
	var notice := _message
	if notice.is_empty():
		notice = BackendBridge.format_ui_text("rpg.shop.trend", {
			"title": _data.market_trend_title, "detail": _data.market_trend_detail
		})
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
			if entry.kind == "client": line = BackendBridge.format_ui_text("rpg.shop.offer", {"price": item.offer_price, "card": item.card_name})
			else:
				line = BackendBridge.format_ui_text("rpg.shop.shelf", {
					"slot": str(item.slot_index + 1).pad_zeros(2),
					"kind": BackendBridge.ui_text(KINDS[entry.kind]), "price": item.ask_price
				})
		"supply", "stock":
			var kind: String = BackendBridge.ui_text(KINDS[entry.kind])
			if _page == "supply":
				var cost: String = BackendBridge.ui_text("rpg.shop.sold_out")
				if item.quota != 0:
					cost = BackendBridge.format_ui_text("rpg.common.balance", {"amount": item.cost})
				line = BackendBridge.format_ui_text("rpg.shop.supply_product", {"kind": kind, "rarity": item.rarity, "cost": cost})
			else:
				line = BackendBridge.format_ui_text("rpg.shop.stock_product", {
					"kind": kind, "rarity": item.rarity, "stock": item.stock, "price": item.price
				})
		"team", "gift": line = BackendBridge.format_ui_text("rpg.shop.on_duty", {"room": item.room}) if item.staff else item.room
		"deck": line = BackendBridge.ui_text("rpg.shop.local_deck" if item.source in ["story", "local"] else "rpg.shop.other_deck")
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
				if entry.kind == "client": _customer(col, item)
				else: _shelf(col, item)
			"supply", "stock": _product(col, item)
			"team", "gift": _partner(col, item)
			"deck":
				var slot: String = BackendBridge.format_ui_text("rpg.shop.current_deck", {
					"name": _target.name, "deck": _target.deck
				})
				_label(col, slot, 17, _c.muted, false, true)
				_button(col, BackendBridge.ui_text("rpg.shop.confirm_deck"), _run.bind("deck", _target.id, item.id), true)
	_sales(col)


func _customer(col: Control, item: Dictionary) -> void:
	var offer: String = BackendBridge.format_ui_text("rpg.shop.offered_card", {"card": item.card_name, "price": item.offer_price})
	var speech: String = BackendBridge.format_ui_text("rpg.shop.quote", {
		"ask": item.ask_price, "price": item.market_price, "speech": item.speech
	})
	_label(col, offer, 19, _c.accent, true, true)
	_label(col, speech, 16, _c.ink, false, true)
	var deal := _bar(col)
	_button(deal, BackendBridge.ui_text("rpg.shop.accept"), _run.bind("accept", item.customer_id), true)
	_button(deal, BackendBridge.ui_text("rpg.shop.haggle"), _run.bind("haggle", item.customer_id))
	var other := _bar(col)
	_button(other, BackendBridge.ui_text("rpg.shop.duel"), _run.bind("duel", item.customer_id, item.name))
	_button(other, BackendBridge.ui_text("rpg.shop.refuse"), _run.bind("refuse", item.customer_id))


func _shelf(col: Control, item: Dictionary) -> void:
	var asking: String = BackendBridge.format_ui_text("rpg.shop.prices", {"ask": item.ask_price, "price": item.market_price})
	_label(col, asking, 19, _c.accent, true, true)
	var price := _bar(col)
	for key in ["price_down", "price_up"]:
		var delta: String = BackendBridge.format_ui_text("rpg.common.balance", {"amount": "%+d" % item[key + "_delta"]})
		_button(price, delta, _run.bind("price", str(item.slot_index), str(item[key])), false, "", key).disabled = item[key] == item.ask_price
	_button(col, BackendBridge.ui_text("rpg.shop.remove"), _run.bind("remove", str(item.slot_index)), false, "", "remove_shelf")


func _product(col: Control, item: Dictionary) -> void:
	var detail: String = BackendBridge.format_ui_text("rpg.shop.product_detail", {
		"kind": BackendBridge.ui_text(KINDS[item.kind]), "count": item.size, "stock": item.stock
	})
	var heat: String = BackendBridge.format_ui_text("rpg.shop.heat", {
		"price": item.price, "heat": item.heat, "limit": _data.heat_limit
	})
	_label(col, detail, 17, _c.muted, false, true)
	_label(col, heat, 19, _c.accent, true, true)
	if _page == "supply":
		if item.quota >= 0: _label(col, BackendBridge.format_ui_text("rpg.shop.quota", {"quota": item.quota}), 16, _c.muted)
		var verb: String = BackendBridge.ui_text("rpg.shop.buy_card" if item.kind == "card" else "rpg.shop.buy_product")
		var buy: String = BackendBridge.format_ui_text("rpg.shop.buy", {"verb": verb, "cost": item.cost})
		_button(col, buy, _run.bind("buy", item.id), true, "", "buy").disabled = not item.can_buy
		if item.kind == "pack":
			var quick := _bar(col)
			_button(quick, BackendBridge.ui_text("shop.receipt.single"), _quote.bind(item.id, 1), false, "", "single")
			if _data.purchase_batch_limit > 1:
				var batch: String = BackendBridge.format_ui_text("shop.receipt.batch", {"count": _data.purchase_batch_limit})
				_button(quick, batch, _quote.bind(item.id, _data.purchase_batch_limit), false, "", "batch")
		_button(col, BackendBridge.ui_text("rpg.shop.to_stock"), _go.bind("stock", item.id), false, "", "to_stock").disabled = item.stock == 0
	else:
		_button(col, BackendBridge.ui_text("rpg.shop.list"), _run.bind("list", item.id), true, "", "list").disabled = not item.can_list
		if item.kind != "card":
			var unpack: String = BackendBridge.ui_text("rpg.shop.open_pack" if item.kind == "pack" else "rpg.shop.disassemble")
			_button(col, unpack, _run.bind("open", item.id), false, "", "open_pack" if item.kind == "pack" else "disassemble").disabled = not item.can_open
		_button(col, BackendBridge.ui_text("rpg.shop.choose_recipient"), _go.bind("gift", "", item), false, "", "choose_recipient")


func _partner(col: Control, item: Dictionary) -> void:
	var detail: String = BackendBridge.format_ui_text("rpg.shop.partner", {
		"favor": item.favor, "room": item.room, "deck": item.deck
	})
	_label(col, detail, 17, _c.ink, false, true)
	if _page == "gift":
		_label(col, BackendBridge.format_ui_text("rpg.shop.gift", {"name": _target.name}), 17, _c.accent, true, true)
		_button(col, BackendBridge.ui_text("rpg.shop.confirm_gift"), _run.bind("gift", item.id, _target.id), true, "", "confirm_gift")
	else:
		var action: String = BackendBridge.ui_text("rpg.shop.remove_staff" if item.staff else "rpg.shop.add_staff")
		_button(col, action, _run.bind("staff", item.id), true)
		_button(col, BackendBridge.ui_text("rpg.shop.change_deck"), _go.bind("deck", "", item), false, "deck", "change_deck")
		var hint: String = BackendBridge.format_ui_text("rpg.shop.delegate_hint", {"percent": _data.minimum_offer_percent})
		_label(col, hint, 16, _c.muted, false, true)


func _sales(col: Control) -> void:
	var state: String = BackendBridge.ui_text("rpg.shop.open_now" if _data.is_open else "rpg.shop.closed")
	if _data.delegated: state = BackendBridge.format_ui_text("rpg.shop.delegated", {"state": state})
	var summary: String = BackendBridge.format_ui_text("rpg.shop.status", {
		"state": state, "level": _data.shop_level, "reputation": _data.reputation
	})
	_label(col, summary, 16, _c.accent, true, true)
	_label(col, BackendBridge.format_ui_text("rpg.shop.sales", {"total": _data.total_sales, "staff": _data.staff_sales}), 16, _c.muted, false, true)
	if _data.leader != "": _label(col, BackendBridge.format_ui_text("rpg.shop.leader", {"name": _data.leader}), 17, _c.ink, true, true)
	for note in _data.logs.slice(0, 3):
		_label(col, note, 15, _c.muted, false, true)
