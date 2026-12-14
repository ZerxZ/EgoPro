extends ColorRect
const StageSkin := preload("res://frontend/rpg/stage_skin.gd")
## 城市、街区与寻人共用一个只读视图。确认前只更新选中项，消耗与移动由后端结算。

class RouteCanvas extends Control:
	var points := {}
	var places: Array = []
	var route: Array = []
	var accent: Color

	func _draw() -> void:
		var grid := Color(accent, 0.06)
		for x in range(0, int(size.x), 32):
			draw_line(Vector2(x, 0), Vector2(x, size.y), grid)
		for y in range(0, int(size.y), 32):
			draw_line(Vector2(0, y), Vector2(size.x, y), grid)
		for place in places:
			for link in place.links:
				if points.has(link) and (link > place.id or not place.id in _links(link)):
					_connect_places(place.id, link, Color(accent, 0.35), 3)
		for i in range(1, route.size()):
			_connect_places(route[i - 1], route[i], accent, 5)

	func _links(id: String) -> PackedStringArray:
		for place in places:
			if place.id == id:
				return place.links
		return PackedStringArray()

	func _connect_places(a: String, b: String, tint: Color, width: float) -> void:
		var start: Vector2 = points[a]
		var finish: Vector2 = points[b]
		var mid := (start.x + finish.x) * 0.5
		draw_polyline(PackedVector2Array([start, Vector2(mid, start.y), Vector2(mid, finish.y), finish]), tint, width, true)


var residences: Control
var _host: Control
var _data: Dictionary
var _city := ""
var _atlas := false
var _layer := "home"
var _pending := ""
var _move_from := Vector2i(-1, -1)
var _restore: Control
var _old_focus: Control.FocusBehaviorRecursive
var _selected := ""
var _person := ""
var _reroll := false
var _finding := false
var _guest := ""
var _places: Array
var _cards := {}
var _by_id := {}
var _graph: RouteCanvas
var _details: VBoxContainer
var _confirm: Button
var _cities: OptionButton
var _board: ScrollContainer
var _font_scale := 1.0
var _queued := false
var _bold: FontVariation
var _scenery: TextureRect


func bind(host: Control) -> void:
	_host = host
	name = "WorldMap"
	z_index = 320
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	hide()
	host.connect("TransitViewChanged", _receive)
	resized.connect(_schedule_layout)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if event in ["locale_changed", "project_hot_reloaded"]: _schedule_layout())
	var face := SystemFont.new()
	face.font_names = PackedStringArray(["Microsoft YaHei UI", "Noto Sans CJK SC", "PingFang SC", "Droid Sans Fallback"])
	theme = Theme.new()
	theme.default_font = face
	_bold = FontVariation.new()
	_bold.base_font = face
	_bold.variation_embolden = 0.62


func _receive(view: Dictionary) -> void:
	if view.is_empty():
		if residences and residences.visible: residences.call("close_panel")
		hide()
		_host.focus_behavior_recursive = _old_focus
		if is_instance_valid(_restore) and _restore.is_visible_in_tree():
			_restore.grab_focus()
		_restore = null
		_data.clear()
		_cards.clear()
		_finding = false
		_guest = ""
		return
	if not visible:
		_restore = get_viewport().gui_get_focus_owner()
		_old_focus = _host.focus_behavior_recursive
		_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
	if not visible or view.preview != _data.get("preview") or view.atlas != _data.get("atlas"):
		_city = view.preview if not view.preview.is_empty() else view.city
		_atlas = view.atlas
		_layer = "world" if _atlas else ("district" if not view.preview.is_empty() or view.sites.is_empty() else "home")
		_selected = view.city if _atlas else ("home" if _layer == "home" else view.district)
		_pending = ""
		_move_from = Vector2i(-1, -1)
		_person = ""
		_reroll = false
	_data = view
	_data.merge(view.colors)
	_font_scale = view.scale
	color = _data.canvas
	show()
	_schedule_layout()


func _schedule_layout() -> void:
	if not visible or _queued:
		return
	_queued = true
	_layout.call_deferred()


func _input(event: InputEvent) -> void:
	if not visible or (residences and residences.visible):
		return
	if event.is_action_pressed("ui_cancel") or (event is InputEventKey and event.pressed and event.keycode in [KEY_M, KEY_P]):
		get_viewport().set_input_as_handled()
		if _finding or not _guest.is_empty() or _reroll or not _pending.is_empty() or _move_from.x >= 0:
			_finding = false
			_guest = ""
			_pending = ""
			_move_from = Vector2i(-1, -1)
			_reroll = false
			_show_details()
		else:
			_send("close")


func _send(action: String, id := "") -> void:
	_host.call("transit_action", action, id)


func _button(parent: Control, title: String, action: Callable, primary := false) -> Button:
	var btn := Button.new()
	btn.text = title
	btn.custom_minimum_size = Vector2(0, 46)
	btn.add_theme_font_size_override("font_size", roundi(14 * _font_scale))
	_style(btn, primary)
	btn.pressed.connect(action)
	parent.add_child(btn)
	return btn


func _style(btn: Button, primary: bool) -> void:
	StageSkin.style(btn, _data.colors, primary)
	for state in ["normal", "hover", "pressed", "disabled"]:
		var panel := btn.get_theme_stylebox(state) as StyleBoxFlat
		panel.content_margin_left = 12
		panel.content_margin_right = 12
	btn.add_theme_font_override("font", _bold)


func _label(parent: Control, title: String, font_size: int, tint: Color, wrap := false) -> Label:
	var label := Label.new()
	label.text = title
	label.add_theme_font_size_override("font_size", roundi(font_size * _font_scale))
	label.add_theme_color_override("font_color", tint)
	if wrap:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	else:
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	parent.add_child(label)
	return label


func _layout() -> void:
	_queued = false
	if not visible or _data.is_empty() or size.x < 1:
		return
	for child in get_children():
		remove_child(child)
		child.queue_free()
	_cards.clear()
	_scenery = TextureRect.new()
	_scenery.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_scenery.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_scenery.mouse_filter = MOUSE_FILTER_IGNORE
	_scenery.modulate = Color(1,1,1,0.28)
	add_child(_scenery)
	_scenery.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var safe: Vector4 = _data.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(44, 36)
	var portrait := area.y > area.x
	var column := VBoxContainer.new()
	add_child(column)
	column.position = Vector2(safe.x + 22, safe.y + 18)
	column.size = area
	column.add_theme_constant_override("separation", 14)
	var header := MarginContainer.new()
	header.add_theme_constant_override("margin_top", 6)
	header.add_theme_constant_override("margin_bottom", 6)
	header.add_theme_constant_override("margin_left", 8)
	header.add_theme_constant_override("margin_right", 8)
	column.add_child(header)
	var cut := mini(roundi(area.x * 0.37), roundi(110 + 128 * _font_scale))
	header.draw.connect(StageSkin.header.bind(header, _data.colors, cut))
	var bar := HBoxContainer.new()
	bar.add_theme_constant_override("separation", 10)
	header.add_child(bar)
	_button(bar, BackendBridge.ui_text("rpg.common.back"), _send.bind("close"))
	var title := _label(bar, BackendBridge.ui_text("rpg.map.title"), 20, Color.WHITE)
	title.add_theme_font_override("font", _bold)
	title.size_flags_horizontal = SIZE_EXPAND_FILL
	title.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_cities = OptionButton.new()
	_cities.add_theme_font_size_override("font_size", roundi(14 * _font_scale))
	_cities.fit_to_longest_item = false
	_cities.custom_minimum_size.x = clampf(area.x * 0.2, 150, 300)
	_cities.clip_text = true
	_style(_cities, false)
	bar.add_child(_cities)
	for city in _data.cities:
		_cities.add_item(city.name)
		if city.id == _city:
			_cities.select(_cities.item_count - 1)
	_cities.visible = _layer == "district" and _cities.item_count > 0
	_cities.item_selected.connect(func(idx: int): _switch(false, _data.cities[idx].id))
	var tabs := HBoxContainer.new()
	tabs.add_theme_constant_override("separation", 6)
	if area.x < (1080 if _layer == "district" else 860) * _font_scale:
		column.add_child(tabs)
	else:
		bar.add_child(tabs)
	for pair in [
		["home", BackendBridge.ui_text("rpg.map.home")], ["room", BackendBridge.ui_text("rpg.map.room")],
		["district", BackendBridge.ui_text("rpg.map.district")], ["world", BackendBridge.ui_text("rpg.map.world")],
	]:
		var tab := _button(tabs, pair[1], _set_layer.bind(pair[0]), _layer == pair[0])
		tab.size_flags_horizontal = SIZE_EXPAND_FILL
		tab.custom_minimum_size.x = 76
	if _data.housing: _button(tabs, BackendBridge.ui_text("rpg.map.apartment"), _open_residence)
	_button(tabs, BackendBridge.ui_text("rpg.map.dungeon"), _send.bind("dungeon"))
	if _layer == "district": _button(tabs, BackendBridge.ui_text("rpg.map.reroll"), _ask_reroll)
	var body := BoxContainer.new()
	body.vertical = portrait
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 14)
	column.add_child(body)

	var side_width := clampf(area.x * 0.28, 268, 410)
	var full_height := area.y - header.get_combined_minimum_size().y - 14
	if tabs.get_parent() == column: full_height -= tabs.get_combined_minimum_size().y + 14
	var board_size := Vector2(area.x, full_height * 0.62) if portrait else Vector2(area.x - side_width - 14, full_height)
	_board = ScrollContainer.new()
	_board.follow_focus = true
	_board.size_flags_horizontal = SIZE_EXPAND_FILL
	_board.size_flags_vertical = SIZE_EXPAND_FILL
	_board.add_theme_stylebox_override("panel", StageSkin.box(Color(_data.paper, 0.68), _data.line, 1))
	body.add_child(_board)
	_graph = RouteCanvas.new()
	_graph.accent = _data.accent
	_board.add_child(_graph)
	_build_graph(board_size - Vector2(24, 10))
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", StageSkin.raised(_data.surface, _data.colors, _data.line))
	body.add_child(panel)
	var inset := MarginContainer.new()
	for edge in ["top", "bottom", "left", "right"]:
		inset.add_theme_constant_override("margin_" + edge, 12)
	panel.add_child(inset)
	var side := VBoxContainer.new()
	side.add_theme_constant_override("separation", 12)
	panel.custom_minimum_size = Vector2(0, full_height - board_size.y - 14) if portrait else Vector2(side_width, 0)
	inset.add_child(side)
	var locate := HBoxContainer.new()
	locate.add_theme_constant_override("separation", 6)
	side.add_child(locate)
	var here := _button(locate, BackendBridge.format_ui_text("rpg.map.location", {"location": _data.location}), _set_layer.bind("room"))
	here.size_flags_horizontal = SIZE_EXPAND_FILL
	here.clip_text = true
	here.tooltip_text = BackendBridge.format_ui_text("rpg.map.location_tip", {"location": _data.location})
	_button(locate, BackendBridge.ui_text("rpg.map.locate"), _find_people)
	var info := ScrollContainer.new()
	info.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	info.size_flags_vertical = SIZE_EXPAND_FILL
	info.follow_focus = true
	side.add_child(info)
	_details = VBoxContainer.new()
	_details.size_flags_horizontal = SIZE_EXPAND_FILL
	_details.add_theme_constant_override("separation", 10)
	info.add_child(_details)
	_confirm = _button(side, BackendBridge.ui_text("rpg.map.confirm_travel"), _travel, true)
	_confirm.custom_minimum_size.y = 56
	_show_details()
	if _cards.has(_selected) and not (residences and residences.visible):
		_cards[_selected].grab_focus()


func _build_graph(available: Vector2) -> void:
	match _layer:
		"home": _places = _data.sites
		"room": _places = _data.rooms
		"world": _places = _data.cities
		_: _places = _data.districts.filter(func(d): return d.city == _city)
	_graph.places = _places
	_by_id.clear()
	var xs: Array[int] = []
	var ys: Array[int] = []
	var cells := {}
	for d in _places:
		_by_id[d.id] = d
		var coord := Vector2i(d.x, d.y)
		while coord in cells:
			coord.x += 1
		cells[coord] = d
		if not xs.has(coord.x): xs.append(coord.x)
		if not ys.has(coord.y): ys.append(coord.y)
	xs.sort()
	ys.sort()
	var step := Vector2(maxf(100 + 50 * _font_scale, available.x / maxi(1, xs.size())), maxf(112 + 24 * _font_scale, available.y / maxi(1, ys.size())))
	var tile := Vector2(minf(220, step.x - 24), minf(146, step.y - 22))
	_graph.custom_minimum_size = step * Vector2(xs.size(), ys.size())
	for coord: Vector2i in cells:
		var d: Dictionary = cells[coord]
		var center := (Vector2(xs.find(coord.x), ys.find(coord.y)) + Vector2(0.5, 0.5)) * step
		_graph.points[d.id] = center
		var card := _button(_graph, "", _select.bind(d.id))
		card.name = "Place_" + str(_cards.size())
		card.position = center - tile * 0.5
		card.custom_minimum_size = tile
		card.size = tile
		card.tooltip_text = d.name + "  " + d.detail
		var here: bool = d.id == _origin()
		var photo := d.get("image") is Texture2D
		if photo:
			_cover(card, d.image, Vector2(4,4), tile - Vector2(8,8))
			var tint := ColorRect.new()
			tint.position = Vector2(4, tile.y * 0.39)
			tint.size = Vector2(tile.x - 8, tile.y * 0.61 - 4)
			tint.color = Color(_data.navy, 0.90)
			tint.mouse_filter = MOUSE_FILTER_IGNORE
			card.add_child(tint)
		var heading := _label(card, d.name, 15, Color.WHITE if photo else _data.ink)
		heading.add_theme_font_override("font", _bold)
		heading.position = Vector2(10, tile.y * 0.40 if photo else 4)
		heading.size = Vector2(tile.x - 20, tile.y * (0.32 if photo else 0.5))
		heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		heading.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		var caption: String = d.get("caption", BackendBridge.ui_text("rpg.map.current") if here else BackendBridge.format_ui_text("rpg.map.minutes", {"minutes": d.get("minutes", 0)}))
		if d.events > 0 and not here:
			caption = BackendBridge.format_ui_text("rpg.map.caption_events", {"caption": caption, "count": d.events})
		var detail := _label(card, caption, 12, _data.sky if photo else (_data.accent if here else _data.muted))
		detail.position = Vector2(8, tile.y * (0.68 if photo else 0.5))
		detail.size = Vector2(tile.x - 16, tile.y * (0.28 if photo else 0.45))
		detail.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		detail.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		var people := _people(d)
		if not people.is_empty():
			var capacity := mini(4, floori((tile.x - 14) / 32))
			for j in mini(capacity, people.size()):
				var person: Dictionary = people[j]
				var extra := j == capacity - 1 and people.size() > capacity
				var badge := PanelContainer.new()
				badge.position = Vector2(7 + j * 32, -6)
				badge.size = Vector2(34, 34)
				badge.mouse_filter = MOUSE_FILTER_IGNORE
				badge.add_theme_stylebox_override("panel", StageSkin.box(_data.navy, _data.sky if here else _data.paper, 2, 8))
				card.add_child(badge)
				if not extra and person.get("face") is Texture2D:
					_cover(badge, person.face, Vector2.ZERO, Vector2(30, 30))
				else:
					var tag := _label(badge, "+%d" % (people.size() - j) if extra else person.name.left(1), 12, Color.WHITE)
					tag.add_theme_font_size_override("font_size", 14)
					tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
					tag.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
					tag.mouse_filter = MOUSE_FILTER_IGNORE
			card.tooltip_text += "\n" + "、".join(people.map(func(p): return p.name))
		_cards[d.id] = card
	if not _cards.has(_selected):
		_selected = "" if _places.is_empty() else _places[0].id
	if _cards.has(_selected):
		_board.ensure_control_visible.call_deferred(_cards[_selected])


func _origin() -> String:
	match _layer:
		"home": return "home"
		"room": return _data.room
		"world": return _data.city
	return _data.district


func _open_residence() -> void:
	if residences: residences.call("open_panel", _data.home)


func _set_layer(layer: String) -> void:
	_finding = false
	_guest = ""
	_city = _data.city
	_layer = layer
	_atlas = layer == "world"
	_selected = _origin()
	_reroll = false
	_person = ""
	_pending = ""
	_move_from = Vector2i(-1, -1)
	_schedule_layout()


func _switch(atlas: bool, city: String) -> void:
	_finding = false
	_guest = ""
	_layer = "world" if atlas else "district"
	_atlas = atlas
	_city = city
	_selected = city if atlas else _data.district
	_person = ""
	_reroll = false
	_schedule_layout()


func _select(id: String) -> void:
	_finding = false
	_guest = ""
	_selected = id
	_pending = ""
	if _cards.has(id):
		_board.ensure_control_visible(_cards[id])
	_person = ""
	_reroll = false
	_show_details()


func _ask_reroll() -> void:
	_reroll = true
	_show_details()


func _show_details() -> void:
	for child in _details.get_children():
		_details.remove_child(child)
		child.queue_free()
	var current: String = _origin()
	_graph.route = _highlight(current)
	_graph.queue_redraw()
	for key in _cards:
		var chosen: bool = key == _selected
		var fill: Color = _data.paper
		_cards[key].add_theme_stylebox_override("normal", StageSkin.raised(_data.wash if chosen else fill, _data.colors,
				_data.primary if chosen else _data.line, 3 if chosen else 1))
	_confirm.disabled = false
	if _finding:
		_confirm.disabled = true
		_confirm.text = BackendBridge.ui_text("rpg.map.locate_hint")
		_label(_details, BackendBridge.ui_text("rpg.map.roster"), 18, _data.ink)
		for p in _data.roster:
			var btn := _person_button(p, BackendBridge.format_ui_text("rpg.map.person_place", {"name": p.name, "room": p.room}), _locate.bind(p))
			btn.tooltip_text = BackendBridge.format_ui_text("rpg.map.person_tip", {"name": p.name, "district": p.district_name, "room": p.room})
		if _data.roster.is_empty(): _label(_details, BackendBridge.ui_text("rpg.map.no_positions"), 15, _data.muted)
		return
	if _reroll:
		_label(_details, BackendBridge.ui_text("rpg.map.reroll_ask"), 19, _data.ink, true)
		_label(_details, BackendBridge.ui_text("rpg.map.reroll_effect"), 14, _data.muted, true)
		_button(_details, BackendBridge.ui_text("rpg.common.cancel"), _select.bind(_selected))
		_confirm.text = BackendBridge.ui_text("rpg.map.reroll_confirm")
		return
	if _places.is_empty():
		_label(_details, BackendBridge.ui_text("rpg.map.no_places"), 16, _data.muted, true)
		_confirm.disabled = true
		return
	var place: Dictionary = _by_id[_selected]
	_scenery.texture = place.get("image")
	if place.get("image") is Texture2D:
		var photo := _cover(_details, place.image, Vector2.ZERO, Vector2(0, clampf(size.y * 0.145, 70, 180)))
		photo.custom_minimum_size.y = photo.size.y
	_label(_details, place.name, 22, _data.ink, true)
	var present := _people(place)
	if not present.is_empty():
		var visitors := _layer == "home" and _selected != "home"
		var count_key := "rpg.map.visitors" if visitors else "rpg.map.present"
		_label(_details, BackendBridge.format_ui_text(count_key, {"count": present.size()}), 14, _data.accent)
		for p in present:
			var btn := _person_button(p, p.name, _choose_person.bind(p))
			btn.tooltip_text = BackendBridge.ui_text("rpg.map.visit_tip") if visitors else BackendBridge.format_ui_text("rpg.map.go_room", {"room": p.room})
			if visitors and _guest == p.id:
				_button(_details, BackendBridge.ui_text("rpg.map.visit"), _site.bind("visit", p.id))
				_button(_details, BackendBridge.ui_text("rpg.map.work"), _site.bind("work", p.id))
				_button(_details, BackendBridge.ui_text("rpg.map.duty"), _site.bind("duty", p.id))
				_button(_details, BackendBridge.ui_text("rpg.map.team"), _site.bind("team", p.id))
				_button(_details, BackendBridge.format_ui_text("rpg.map.gift", {"cost": _data.gift_cost}), _site.bind("present", p.id))
	if _layer == "home":
		_site_details(place)
		return
	_label(_details, place.detail, 14, _data.muted, true)
	if _layer == "room":
		if place.events: _label(_details, BackendBridge.format_ui_text("rpg.map.events", {"count": place.events}), 15, _data.accent)
		_confirm.disabled = current == _selected
		_confirm.text = BackendBridge.ui_text("rpg.map.arrived") if _confirm.disabled else BackendBridge.ui_text("rpg.map.travel")
		for who in present:
			if who.id == _person: _choose_person(who)
		return
	var summary: String = BackendBridge.format_ui_text("rpg.map.summary", {"minutes": place.minutes, "people": place.people, "events": place.events})
	_label(_details, summary, 14, _data.accent, true)
	if _atlas:
		_button(_details, BackendBridge.ui_text("rpg.map.view_district"), _switch.bind(false, place.id))
	else:
		_label(_details, BackendBridge.format_ui_text("rpg.map.progress", {"visited": place.visited, "total": place.total}), 14, _data.ink)
		if place.hops > 0:
			_label(_details, BackendBridge.format_ui_text("rpg.map.route", {"count": place.hops}), 13, _data.muted)
	_confirm.text = BackendBridge.ui_text("rpg.map.arrived") if current == _selected else BackendBridge.ui_text("rpg.map.confirm_travel")
	_confirm.disabled = current == _selected
	if not _person.is_empty():
		for who in _data.roster:
			if who.id == _person:
				_confirm.text = BackendBridge.format_ui_text("rpg.map.to_person", {"name": who.name})
				_confirm.disabled = false
				break


func _find_people() -> void:
	_finding = not _finding
	_guest = ""
	_person = ""
	_reroll = false
	_pending = ""
	_move_from = Vector2i(-1, -1)
	_show_details()
	if _finding and _details.get_child_count() > 1:
		_details.get_child(1).grab_focus()


func _person_button(p: Dictionary, title: String, callback: Callable) -> Button:
	var btn := _button(_details, title, callback)
	btn.clip_text = true
	if p.get("face") is Texture2D:
		btn.icon = p.face
		btn.expand_icon = true
		btn.add_theme_constant_override("icon_max_width", 36)
	return btn


func _locate(person: Dictionary) -> void:
	_finding = false
	if person.district == _data.district and _data.rooms.any(func(r): return r.id == person.room_id):
		_set_layer("room")
		_selected = person.room_id
		_person = person.id
		return
	for district in _data.districts:
		if district.id == person.district:
			_city = district.city
			_layer = "district"
			_atlas = false
			_selected = district.id
			_person = person.id
			_schedule_layout()
			return


func _travel() -> void:
	if _reroll:
		_reroll = false
		_send("reroll")
	elif not _person.is_empty():
		_send("person", _person)
	elif _layer == "home":
		var place: Dictionary = _by_id[_selected]
		if _selected == "home":
			_send("room", _data.home)
		elif _move_from.x >= 0:
			_site("move")
		elif place.built:
			_site("explore")
		elif not _pending.is_empty():
			_site("place", _pending)
	elif _layer == "room":
		_send("room", _selected)
	elif not _selected.is_empty():
		_send("city" if _atlas else "district", _selected)


# 仅高亮快照中已发布的相邻边。可达性、耗时、结算均以服务端为准。
func _highlight(start: String) -> Array:
	if start == _selected or not _cards.has(start):
		return []
	var previous := {}
	previous[start] = ""
	var pending := [start]
	while not pending.is_empty():
		var id: String = pending.pop_front()
		for neighbor in _by_id[id].links:
			if not _cards.has(neighbor) or previous.has(neighbor):
				continue
			previous[neighbor] = id
			if neighbor == _selected:
				var path := [neighbor]
				while path.back() != start:
					path.append(previous[path.back()])
				return path
			pending.append(neighbor)
	return []


func _site(action: String, key := "") -> void:
	var place: Dictionary = _by_id[_selected]
	_host.call("site_action", action, place.tx, place.ty, key, _move_from.x, _move_from.y)
	_pending = ""
	_move_from = Vector2i(-1, -1)


func _choose_building(tile: Dictionary) -> void:
	_pending = tile.id
	_show_details()
	_confirm.text = BackendBridge.format_ui_text("rpg.sites.project", {"name": tile.name})
	_confirm.disabled = false
	_confirm.grab_focus()


func _begin_move(tile: Dictionary) -> void:
	_move_from = Vector2i(tile.tx, tile.ty)
	_show_details()
	_cards[_selected].grab_focus()


func _site_details(place: Dictionary) -> void:
	if not _data.notice.is_empty():
		_label(_details, _data.notice, 14, _data.accent, true)
	_label(_details, place.detail, 14, _data.muted, true)
	if _move_from.x >= 0:
		_confirm.text = BackendBridge.ui_text("rpg.sites.move_target") if place.id == "home" else BackendBridge.ui_text("rpg.sites.confirm_move")
		_confirm.disabled = place.id == "home" or _move_from == Vector2i(place.tx, place.ty)
		_button(_details, BackendBridge.ui_text("rpg.sites.cancel_move"), func(): _move_from = Vector2i(-1, -1); _show_details())
	elif place.id == "home":
		_confirm.text = BackendBridge.ui_text("rpg.sites.go_home") if _data.home != _data.room else BackendBridge.ui_text("rpg.sites.at_home")
		_confirm.disabled = _data.home.is_empty() or _data.home == _data.room
		if _data.housing: _button(_details, BackendBridge.ui_text("rpg.sites.manage"), _open_residence)
		_label(_details, BackendBridge.ui_text("rpg.sites.hint"), 14, _data.ink, true)
		_button(_details, BackendBridge.format_ui_text("rpg.sites.collect", {"amount": _data.pending}), _site.bind("collect"))
		_button(_details, BackendBridge.ui_text("rpg.sites.cycle"), _site.bind("cycle"))
		_button(_details, BackendBridge.format_ui_text("rpg.sites.mode", {"mode": _data.mode}), _site.bind("mode"))
		_button(_details, BackendBridge.ui_text("rpg.sites.swap"), _site.bind("swap"))
		_button(_details, BackendBridge.ui_text("rpg.sites.rescue"), _site.bind("rescue"))
		if _data.debt > 0:
			_label(_details, BackendBridge.format_ui_text("rpg.sites.debt", {"amount": _data.debt}), 14, _data.ink, true)
			_button(_details, BackendBridge.format_ui_text("rpg.sites.repay", {"amount": _data.repay_amount}), _site.bind("repay"))
			_button(_details, BackendBridge.ui_text("rpg.sites.bill"), _site.bind("bill"))
	elif place.built:
		_confirm.text = BackendBridge.ui_text("rpg.sites.explore") if place.reachable else BackendBridge.ui_text("rpg.sites.disconnected")
		_confirm.disabled = not place.reachable
		if place.reachable:
			_button(_details, BackendBridge.ui_text("rpg.sites.duel"), _site.bind("duel"))
		_button(_details, BackendBridge.ui_text("rpg.sites.unlock") if place.locked else BackendBridge.ui_text("rpg.sites.lock"), _site.bind("lock", "" if place.locked else "lock"))
		if not place.locked:
			_button(_details, BackendBridge.ui_text("rpg.sites.move"), _begin_move.bind(place))
			_button(_details, BackendBridge.ui_text("rpg.sites.merge"), _site.bind("merge"))
			_button(_details, BackendBridge.ui_text("rpg.sites.retrieve"), _ask_retrieve)
	else:
		_confirm.text = BackendBridge.ui_text("rpg.sites.pick") if _pending.is_empty() else BackendBridge.ui_text("rpg.sites.build")
		_confirm.disabled = _pending.is_empty()
		for tile in _data.hand:
			var option := _button(_details, BackendBridge.format_ui_text("rpg.sites.cost", {"name": tile.name, "cost": tile.dp}), _choose_building.bind(tile))
			option.tooltip_text = tile.detail
			option.clip_text = true
			if tile.id == _pending:
				_label(_details, tile.detail, 14, _data.muted, true)
				_button(_details, BackendBridge.ui_text("rpg.sites.unpin") if tile.pin else BackendBridge.ui_text("rpg.sites.pin"), _site.bind("unpin" if tile.pin else "pin", tile.id))
				_button(_details, BackendBridge.format_ui_text("rpg.sites.reforge", {"cost": _data.reforge_cost}), _site.bind("reforge", tile.id))
		if _data.hand.is_empty(): _label(_details, BackendBridge.ui_text("rpg.sites.empty"), 14, _data.ink, true)


func _ask_retrieve() -> void:
	_pending = "retrieve"
	for child in _details.get_children():
		_details.remove_child(child)
		child.queue_free()
	_confirm.disabled = true
	_label(_details, BackendBridge.ui_text("rpg.sites.ask_retrieve"), 16, _data.ink, true)
	_button(_details, BackendBridge.ui_text("rpg.common.cancel"), _select.bind(_selected)).grab_focus()
	_button(_details, BackendBridge.ui_text("rpg.sites.confirm_retrieve"), _site.bind("retrieve", "confirm"))


func _cover(parent: Control, tex: Texture2D, pos: Vector2, dimensions: Vector2) -> TextureRect:
	var rect := TextureRect.new()
	rect.texture = tex
	rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	rect.mouse_filter = MOUSE_FILTER_IGNORE
	rect.position = pos
	rect.size = dimensions
	parent.add_child(rect)
	return rect


func _people(place: Dictionary) -> Array:
	if _layer == "home" and place.id != "home": return place.visitors
	var key: String = {"district":"district", "room":"room_id", "home":"room_id", "world":"city"}[_layer]
	var id: String = _data.home if _layer == "home" else place.id
	return _data.roster.filter(func(p): return p[key] == id)


func _choose_person(person: Dictionary) -> void:
	if _layer == "home" and _selected != "home":
		_guest = "" if _guest == person.id else person.id
		_show_details()
	else:
		_person = person.id
		_confirm.disabled = false
		_confirm.text = BackendBridge.format_ui_text("rpg.map.to_person", {"name": person.name})
		_confirm.grab_focus()
