extends "res://frontend/rpg/stage_panel.gd"
## 住户以楼层分页展示，只创建当前一层和当前候选页的控件。
const TABS := [
	"rpg.housing.rooms", "rpg.housing.decor", "rpg.housing.expand",
	"rpg.housing.residents", "rpg.housing.public",
]
const PAGE := 10

var _host: Control
var _map: Control
var _root: Control
var _data: Dictionary
var _tab := 0
var _floor_index := 0
var _page := 0
var _id := ""
var _unit: Dictionary
var _pending: Dictionary
var _feedback := ""
var _previous: Control
var _old_focus: Control.FocusBehaviorRecursive
var _left: ScrollContainer
var _right: ScrollContainer
var _focus_key := ""


func bind(host: Control, world_map: Control) -> void:
	hide()
	_host = host
	_map = world_map
	z_index = 350
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = _map.theme
	_setup_font()
	resized.connect(_refresh)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if visible and event in ["project_hot_reloaded", "locale_changed"]:
			# 重新读取当前报价，避免使用上一次预览的确认文案或费用。
			_pending = {}
			_unit = {}
			_feedback = ""
			_refresh.call_deferred())


func open_panel(home: String) -> void:
	_previous = get_viewport().gui_get_focus_owner()
	_old_focus = _map.focus_behavior_recursive
	_map.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	show()
	_select(home)


func close_panel() -> void:
	hide()
	_map.focus_behavior_recursive = _old_focus
	if is_instance_valid(_previous) and _previous.is_visible_in_tree(): _previous.grab_focus()
	_previous = null


func handle_back_action() -> void:
	if not _pending.is_empty():
		if _pending.action == "move_out":
			_unit = {}
		_pending = {}
		_render()
	elif not _unit.is_empty():
		_unit = {}
		_render()
	else:
		close_panel()


func _input(event: InputEvent) -> void:
	if not visible: return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		handle_back_action()
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		get_viewport().set_input_as_handled()
		_tab_to(posmod(_tab + (1 if event.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1), TABS.size()))


func _select(id: String, level := 0) -> void:
	_id = id
	_floor_index = level
	_tab_to(0)


func _tab_to(index: int) -> void:
	_tab = index
	_page = 0
	_feedback = ""
	_unit = {}
	_pending = {}
	_refresh()


func _refresh() -> void:
	if not visible: return
	_data = BackendBridge.housing_view(_id, _floor_index)
	if _data.is_empty():
		close_panel()
		return
	_id = _data.id
	_floor_index = _data.floor
	_context = _host.call("market_context")
	_c = _context.colors
	_scale = _context.scale
	color = _c.canvas
	_render()


func _visit(id: String) -> void:
	close_panel()
	_host.call("transit_action", "room", id)


func _room(unit: Dictionary) -> void:
	_unit = unit
	_page = 0
	_feedback = ""
	if unit.npc != "":
		_ask("move_out", BackendBridge.format_ui_text("rpg.housing.move_out", {"name": unit.name, "room": unit.label}), 0, unit.npc)
	else:
		_render()


func _ask(action: String, title: String, cost: int, target := "", art := "") -> void:
	_pending = {"action":action, "title":title, "cost":cost, "target":target, "art":art}
	_feedback = ""
	_render()


func _execute() -> void:
	if _pending.is_empty(): return
	var op := _pending
	_pending = {}
	var result: Dictionary = BackendBridge.housing_action(op.action, _id, _unit.get("slot", -1), op.target)
	_feedback = result.message
	if op.action == "move_out": _unit = {}
	if result.success:
		if op.action in ["apartment", "outlet", "venue"]:
			var updated: Dictionary = BackendBridge.housing_view(_id, 0)
			_id = updated.buildings.back().id
			_tab = 0
			_floor_index = 0
		_unit = {}
	_refresh()


func _render() -> void:
	var scroll := _left.scroll_vertical if is_instance_valid(_left) else 0
	_keys = {}
	_focus_key = ""
	if is_instance_valid(_root):
		_root.hide()
		_root.queue_free()
	_root = Control.new()
	add_child(_root)
	_root.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var building: Dictionary = _data.buildings.filter(func(b): return b.id == _id).front()
	var art: String = _pending.get("art", "")
	var img: Texture2D = _host.call("housing_preview", art if art != "" else building.art)
	if img:
		var cover := _photo(_root, img)
		cover.modulate.a = 0.24
		cover.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var safe: Vector4 = _context.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(48, 36)
	var vertical := area.y > area.x
	var main := _column(_root, 14)
	main.position = Vector2(24 + safe.x, 18 + safe.y)
	main.size = area
	var header := _bar(main)
	header.custom_minimum_size.y = 64
	header.draw.connect(StageSkin.header.bind(header, _c, minf(area.x * 0.54, 300 * _scale)))
	var back := _button(header, BackendBridge.ui_text("rpg.common.back"), handle_back_action, false, "back")
	back.size_flags_horizontal = SIZE_SHRINK_BEGIN
	back.custom_minimum_size.x = 114 * _scale
	_label(header, BackendBridge.ui_text("rpg.housing.title"), 21, Color.WHITE, true)
	var summary: String = BackendBridge.format_ui_text("rpg.common.balance", {"amount": _data.coins})
	if area.x > 1040 * _scale: summary = BackendBridge.format_ui_text("rpg.housing.balance", {"amount": _data.yesterday, "balance": _data.coins})
	var funds := _label(header, summary, 19, _c.ink, true)
	funds.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	var tabs := _bar(main)
	for i in TABS.size():
		var tab := _button(tabs, BackendBridge.ui_text(TABS[i]), _tab_to.bind(i), i == _tab)
		if i == _tab: tab.draw.connect(StageSkin.tab.bind(tab, _c))
	var body := BoxContainer.new()
	body.vertical = vertical
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 14)
	main.add_child(body)
	_left = _scroll(body)
	var buildings := _column(_left)
	if img and (area.y >= 665 * _scale or vertical):
		var preview := _photo(buildings, img)
		preview.custom_minimum_size.y = clampf(area.y * 0.19, 105, 300)
	_label(buildings, BackendBridge.format_ui_text("rpg.housing.buildings", {"count": _data.buildings.size()}), 18, _c.ink, true)
	for b in _data.buildings:
		var text: String = BackendBridge.format_ui_text("rpg.housing.building_level", {"name": b.name, "level": b.level})
		if b.id == _data.home: text = BackendBridge.format_ui_text("rpg.housing.floor_home", {"floor": _data.first_floor, "title": text})
		if b.id == _data.shop: text = BackendBridge.format_ui_text("rpg.housing.floor_shop", {"title": text})
		var bbtn := _button(buildings, text, _select.bind(b.id), _id == b.id, "counter" if b.store or b.venue else "team", b.id)
		bbtn.tooltip_text = text
		if b.id == _id: bbtn.draw.connect(StageSkin.tab.bind(bbtn, _c))
	_right = _scroll(body)
	_right.get_parent().size_flags_stretch_ratio = 1.65
	var col := _column(_right, 12)
	_label(col, BackendBridge.format_ui_text("rpg.housing.building_level", {"name": _data.name, "level": _data.level}), 24, _c.ink, true, true)
	var sub: String
	if _data.store or _data.venue:
		sub = BackendBridge.format_ui_text("rpg.housing.dividend", {"income": _data.income})
	else:
		sub = BackendBridge.format_ui_text("rpg.housing.rent", {
			"used": _data.used, "capacity": _data.capacity, "income": _data.income,
		})
	_label(col, sub, 17, _c.accent, true, true)
	if not _pending.is_empty():
		if img and _pending.art != "":
			var sample := _photo(col, img)
			sample.custom_minimum_size.y = clampf(area.y * 0.18, 100, 240)
		_label(col, _pending.title, 20, _c.ink, true, true)
		var enough: bool = _pending.cost >= 0 and _pending.cost <= _data.coins
		if _pending.cost < 0:
			_label(col, BackendBridge.ui_text("rpg.housing.unavailable"), 17, _c.muted)
		elif not enough:
			_label(col, BackendBridge.format_ui_text("rpg.housing.shortfall", {"amount": _pending.cost - _data.coins}), 17, _c.muted)
		var actions := _bar(col)
		_button(actions, BackendBridge.ui_text("rpg.common.cancel"), handle_back_action, false, "", "cancel")
		var confirm: String = BackendBridge.ui_text("rpg.common.confirm")
		if _pending.cost > 0:
			confirm = BackendBridge.format_ui_text("rpg.housing.charge", {"cost": _pending.cost})
		_button(actions, confirm, _execute, true, "", "confirm").disabled = not enough
		_focus_key = "cancel"
	elif not _unit.is_empty():
		_people(col, true)
	elif _tab == 0:
		_rooms(col)
	elif _tab == 1:
		_finishes(col)
	elif _tab == 2:
		_construct(col)
	elif _tab == 4:
		_public_shops(col)
	else:
		_people(col, false)
	var note: String = _feedback if not _feedback.is_empty() else BackendBridge.ui_text("rpg.housing.hint")
	var foot := _label(main, note, 16, _c.ink, true, true)
	foot.max_lines_visible = 2
	_left.set_deferred("scroll_vertical", scroll)
	var next: Control = _keys.get(_focus_key, _keys[_id])
	next.call_deferred("grab_focus")


func _rooms(col: Control) -> void:
	var visit := _button(col, BackendBridge.ui_text("rpg.housing.here" if _data.here == _id else "rpg.housing.visit"), _visit.bind(_id), true, "", "visit")
	visit.disabled = _data.here == _id
	if _data.venue:
		_label(col, _data.description, 17, _c.ink, false, true)
		_label(col, BackendBridge.ui_text("rpg.housing.public_hint"), 16, _c.muted, false, true)
		_button(col, BackendBridge.ui_text("rpg.housing.to_shop"), _visit.bind(_data.shop))
		return
	if _data.store:
		_label(col, BackendBridge.ui_text("rpg.housing.store_hint"), 17, _c.ink, false, true)
		_button(col, BackendBridge.ui_text("rpg.housing.to_home"), _visit.bind(_data.home))
		return
	if _id == _data.home:
		_button(col, BackendBridge.format_ui_text("rpg.housing.downstairs", {"number": _data.home_number}), _visit.bind(_data.shop), false, "counter")
	var floors := _bar(col)
	_button(floors, BackendBridge.ui_text("rpg.housing.floor_up"), _select.bind(_id, _floor_index - 1)).disabled = _floor_index == 0
	var picker := OptionButton.new()
	picker.fit_to_longest_item = false
	picker.size_flags_horizontal = SIZE_EXPAND_FILL
	picker.add_theme_font_size_override("font_size", roundi(16 * _scale))
	StageSkin.style(picker, _c)
	floors.add_child(picker)
	for i in _data.floors: picker.add_item(BackendBridge.format_ui_text("rpg.housing.floor", {"floor": i + _data.first_floor}))
	picker.select(_floor_index)
	picker.item_selected.connect(func(i): _select(_id, i))
	_button(floors, BackendBridge.ui_text("rpg.housing.floor_down"), _select.bind(_id, _floor_index + 1)).disabled = _floor_index + 1 == _data.floors
	var grid := GridContainer.new()
	grid.columns = 2 if size.x > 740 * _scale else 1
	grid.add_theme_constant_override("h_separation", 10)
	grid.add_theme_constant_override("v_separation", 10)
	col.add_child(grid)
	for unit in _data.units:
		var label: String = BackendBridge.format_ui_text("rpg.housing.unit", {"room": unit.label, "name": unit.name})
		var btn := _button(grid, label, _room.bind(unit), false, "", "unit" + str(unit.slot))
		_face(btn, unit.npc)


func _face(btn: Button, id: String) -> void:
	if id == "": return
	for p in _context.people:
		if p.id == id and p.face:
			btn.icon = p.face
			btn.expand_icon = true
			btn.add_theme_constant_override("icon_max_width", 42)
			return


func _people(col: Control, assigning: bool) -> void:
	var people: Array = _data.people.filter(func(p): return (p.slot != _unit.get("slot", -1) or p.building != _id) if assigning else p.building != "")
	var heading: String
	if assigning:
		heading = BackendBridge.format_ui_text("rpg.housing.assign", {"room": _unit.label})
	else:
		heading = BackendBridge.format_ui_text("rpg.housing.tenants", {"count": people.size()})
	_label(col, heading, 18, _c.ink, true, true)
	if people.is_empty(): _label(col, BackendBridge.ui_text("rpg.housing.no_candidates" if assigning else "rpg.housing.no_tenants"), 17, _c.muted, false, true)
	var pages := maxi(1, ceili(float(people.size()) / PAGE))
	_page = mini(_page, pages - 1)
	if pages > 1:
		var pager := _bar(col)
		_button(pager, BackendBridge.ui_text("rpg.common.previous"), _turn.bind(-1), false, "", "people_previous").disabled = _page == 0
		_label(pager, BackendBridge.format_ui_text("rpg.common.page", {"page": _page + 1, "total": pages}), 17, _c.ink)
		_button(pager, BackendBridge.ui_text("rpg.common.next"), _turn.bind(1), false, "", "people_next").disabled = _page + 1 == pages
	for p in people.slice(_page * PAGE, (_page + 1) * PAGE):
		var address: String = p.address if p.address else BackendBridge.ui_text("rpg.housing.unassigned")
		var action := _select.bind(p.building, p.floor)
		if assigning:
			var title: String = BackendBridge.format_ui_text("rpg.housing.move_in", {"name": p.name, "room": _unit.label})
			if p.address: title = BackendBridge.format_ui_text("rpg.housing.change_room", {"name": p.name, "address": p.address, "room": _unit.label})
			if p.staff or p.following: title = BackendBridge.format_ui_text("rpg.housing.keep_schedule", {"prompt": title})
			action = _ask.bind("move_in", title, 0, p.id)
		var btn := _button(col, BackendBridge.format_ui_text("rpg.housing.address", {"name": p.name, "address": address}), action, false, "", "person" + p.id)
		_face(btn, p.id)


func _turn(step: int) -> void:
	_page += step
	_render()


func _finishes(col: Control) -> void:
	_label(col, BackendBridge.ui_text("rpg.housing.finish_hint"), 16, _c.muted, false, true)
	for f in _data.finishes:
		var active: bool = _data.finish == f.id
		var price: String
		if active:
			price = BackendBridge.ui_text("rpg.housing.applied")
		elif f.owned:
			price = BackendBridge.ui_text("rpg.housing.purchased")
		elif f.cost < 0:
			price = BackendBridge.ui_text("rpg.housing.unavailable")
		else:
			price = BackendBridge.format_ui_text("rpg.common.balance", {"amount": f.cost})
		var title: String = BackendBridge.format_ui_text("rpg.housing.finish", {"name": f.title, "price": price})
		var detail: String = BackendBridge.format_ui_text("rpg.housing.finish_preview", {"name": f.title, "detail": f.detail})
		var btn := _button(col, title, _ask.bind("finish", detail, f.cost, f.id, f.art), active, "", "finish_" + f.id)
		btn.disabled = active or f.cost < 0
	if _data.finish: _button(col, BackendBridge.ui_text("rpg.housing.reset"), _ask.bind("finish", BackendBridge.ui_text("rpg.housing.confirm_reset"), 0))


func _construct(col: Control) -> void:
	if _data.upgrade >= 0:
		var goal: String = BackendBridge.ui_text("rpg.housing.upgrade_store")
		if not (_data.store or _data.venue):
			goal = BackendBridge.format_ui_text("rpg.housing.upgrade_housing", {"capacity": _data.next_capacity})
		var price: String = BackendBridge.format_ui_text("rpg.housing.upgrade", {"cost": _data.upgrade})
		var prompt: String = BackendBridge.format_ui_text("rpg.housing.confirm_upgrade", {"goal": goal})
		_button(col, price, _ask.bind("upgrade", prompt, _data.upgrade), true, "", "upgrade")
		_label(col, goal, 16, _c.muted, false, true)
	else:
		_label(col, BackendBridge.ui_text("rpg.housing.max_level"), 17, _c.accent)
	if _data.can_build:
		_label(col, BackendBridge.ui_text("rpg.housing.add"), 18, _c.ink, true)
		_button(col, BackendBridge.format_ui_text("rpg.housing.apartment", {"cost": _data.apartment}),
			_ask.bind("apartment", BackendBridge.ui_text("rpg.housing.confirm_apartment"), _data.apartment), false, "team", "apartment")
		_button(col, BackendBridge.format_ui_text("rpg.housing.outlet", {"cost": _data.outlet}),
			_ask.bind("outlet", BackendBridge.ui_text("rpg.housing.confirm_outlet"), _data.outlet), false, "counter", "outlet")
	else:
		_label(col, BackendBridge.ui_text("rpg.housing.no_space"), 16, _c.muted)


func _public_shops(col: Control) -> void:
	_label(col, BackendBridge.ui_text("rpg.housing.public_title"), 19, _c.ink, true)
	for venue in _data.venues:
		if venue.built:
			_button(col, BackendBridge.format_ui_text("rpg.housing.view_venue", {"name": venue.title}), _select.bind(venue.built), false, "counter")
		else:
			var title: String = BackendBridge.format_ui_text("rpg.housing.venue", {"name": venue.title, "cost": venue.cost})
			var prompt: String = BackendBridge.format_ui_text("rpg.housing.confirm_venue", {
				"name": venue.title, "detail": venue.detail
			})
			var action := _ask.bind("venue", prompt, venue.cost, venue.id, venue.art)
			_button(col, title, action, false, "counter", venue.id).disabled = not _data.can_build
	if _data.venues.is_empty(): _label(col, BackendBridge.ui_text("rpg.housing.no_venues"), 16, _c.muted)
