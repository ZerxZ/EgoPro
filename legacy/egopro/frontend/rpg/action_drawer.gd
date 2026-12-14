extends ColorRect
## 行动和多人选择共用一个模态层。规则、价格和可用性来自当前 EraScript 快照。
const StageSkin := preload("res://frontend/rpg/stage_skin.gd")

var _host: Control
var _view: Dictionary
var _colors: Dictionary
var _panel: PanelContainer
var _tab := 0
var _page := 0
var _pages := 1
var _shown: Array = []
var _queued := false
var _scale := 1.0
var _sent := false
var _outside_touch := -1
var _chosen: Array[String] = []
var _bold: FontVariation
var _restore: Control
var _previous_focus: Control.FocusBehaviorRecursive
var _focus_slot := 0
var _gap := 12
var _keys: Array[Button] = []


func bind(host: Control) -> void:
	name = "ActionDrawer"
	z_index = 310
	_host = host
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_bold = FontVariation.new()
	_bold.base_font = get_theme_default_font()
	_bold.variation_embolden = 0.62
	hide()
	_host.connect("ActionViewChanged", _receive)
	resized.connect(_schedule)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if event in ["locale_changed", "project_hot_reloaded"]: _schedule())


func _receive(view: Dictionary) -> void:
	if view.is_empty():
		_outside_touch = -1
		hide()
		_shown.clear()
		_view = {}
		_host.focus_behavior_recursive = _previous_focus
		if is_instance_valid(_restore) and _restore.is_visible_in_tree():
			_restore.grab_focus()
		_restore = null
		return
	if not visible:
		_restore = get_viewport().gui_get_focus_owner()
		_previous_focus = _host.focus_behavior_recursive
		_host.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED
		_tab = view.selected
		_page = 0
		_focus_slot = 0
	if view.picking:
		if not visible or not _view.get("picking", false):
			_chosen.assign(view.members)
			if _chosen.is_empty() and not view.focus.is_empty():
				_chosen.append(view.focus)
			_page = 0
			_focus_slot = 0
		_chosen = _chosen.filter(func(id): return view.people.any(func(p): return p.id == id))
		for p in view.people:
			p.enabled = true
			p.duel = false
	_view = view
	_colors = view.colors
	color = _colors.scrim
	_tab = clampi(_tab, 0, _view.tabs.size() - 1)
	_scale = _view.scale
	_sent = false
	show()
	_schedule()


func _schedule() -> void:
	if not visible or _queued:
		return
	_queued = true
	_layout.call_deferred()


func _inset(parent: Control, left: int, top: int, right: int, bottom: int) -> MarginContainer:
	var margin := MarginContainer.new()
	margin.add_theme_constant_override("margin_left", left)
	margin.add_theme_constant_override("margin_right", right)
	margin.add_theme_constant_override("margin_top", top)
	margin.add_theme_constant_override("margin_bottom", bottom)
	margin.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(margin)
	return margin


func _row(parent: Control, gap: int) -> HBoxContainer:
	var line := HBoxContainer.new()
	line.add_theme_constant_override("separation", gap)
	line.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(line)
	return line


func _text(parent: Control, caption: String, font_size: int, tint: Color, bold := false) -> Label:
	var label := Label.new()
	label.text = caption
	label.add_theme_font_size_override("font_size", roundi(font_size * _scale))
	if bold: label.add_theme_font_override("font", _bold)
	label.add_theme_color_override("font_color", tint)
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.clip_text = true
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.size_flags_horizontal = SIZE_EXPAND_FILL
	label.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(label)
	return label


func _image(parent: Control, texture: Texture2D, side: int, tint: Color, portrait := false) -> TextureRect:
	var img := TextureRect.new()
	img.texture = texture
	img.self_modulate = tint
	img.custom_minimum_size = Vector2(side, side)
	img.size_flags_vertical = SIZE_SHRINK_CENTER
	img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED if portrait else TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	img.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(img)
	return img


func _button(parent: Control, title: String, on_press: Callable, active := false, quiet := false) -> Button:
	var btn := Button.new()
	btn.text = title
	btn.clip_text = true
	btn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	btn.custom_minimum_size = Vector2(48, 46)
	btn.size_flags_horizontal = SIZE_EXPAND_FILL
	btn.add_theme_font_size_override("font_size", roundi(15 * _scale))
	btn.add_theme_font_override("font", _bold)
	StageSkin.style(btn, _colors, active, quiet)
	btn.pressed.connect(on_press)
	parent.add_child(btn)
	_keys.append(btn)
	return btn


func _icon_button(parent: Control, symbol: String, title: String, on_press: Callable) -> Button:
	var btn := _button(parent, "", on_press)
	btn.tooltip_text = title
	btn.accessibility_name = title
	btn.size_flags_horizontal = SIZE_SHRINK_CENTER
	btn.size_flags_vertical = SIZE_SHRINK_CENTER
	var center := CenterContainer.new()
	center.mouse_filter = MOUSE_FILTER_IGNORE
	btn.add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_image(center, _view.symbols[symbol], 24, _colors.ink)
	return btn


func _header(stack: Control, w: float, h: int) -> void:
	var bar := Control.new()
	bar.custom_minimum_size.y = h
	stack.add_child(bar)
	var cut := mini(roundi(w - 118), mini(roundi(w * 0.58), roundi(116 + 145 * _scale)))
	bar.draw.connect(StageSkin.header.bind(bar, _colors, cut))
	var margin := _inset(bar, 18, 0, 14, 0)
	margin.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var line := _row(margin, 12)
	_image(line, _view.symbols.header, clampi(h / 2, 24, 34), _colors.sky)
	var title := _text(line, BackendBridge.ui_text("rpg.actions.group") if _view.picking else _view.title, 22, Color.WHITE, true)
	title.custom_minimum_size.x = cut - 76
	title.size_flags_horizontal = SIZE_SHRINK_BEGIN
	var space := Control.new()
	space.size_flags_horizontal = SIZE_EXPAND_FILL
	line.add_child(space)
	var context: String = BackendBridge.format_ui_text("rpg.actions.selected", {"count": _chosen.size()}) if _view.picking else _view.target
	if w - cut > 165 + 82 * _scale:
		_image(line, _view.symbols.target, 22, _colors.primary)
		var target := _text(line, context, 16, _colors.ink, true)
		target.size_flags_horizontal = SIZE_SHRINK_END
		target.custom_minimum_size.x = minf(w - cut - 180, _bold.get_string_size(context, HORIZONTAL_ALIGNMENT_LEFT, -1, roundi(16 * _scale)).x + 5)
	_icon_button(line, "close", BackendBridge.ui_text("rpg.common.close"), _send.bind(-1))


func _categories(parent: Control, side: bool, width: int, h: int) -> void:
	var scroll := ScrollContainer.new()
	scroll.follow_focus = true
	scroll.custom_minimum_size = Vector2(width, 0) if side else Vector2(0, h)
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED if side else ScrollContainer.SCROLL_MODE_SHOW_NEVER
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER if side else ScrollContainer.SCROLL_MODE_DISABLED
	parent.add_child(scroll)
	var rail: BoxContainer = VBoxContainer.new() if side else HBoxContainer.new()
	rail.add_theme_constant_override("separation", _gap)
	rail.size_flags_horizontal = SIZE_EXPAND_FILL
	rail.size_flags_vertical = SIZE_EXPAND_FILL
	scroll.add_child(rail)
	for i in _view.tabs.size():
		var tab: Dictionary = _view.tabs[i]
		var active: bool = i == _tab
		var btn := _button(rail, "", _switch.bind(i), active, not active)
		btn.tooltip_text = tab.title
		btn.accessibility_name = tab.title
		btn.custom_minimum_size = Vector2(0 if side else width, h)
		btn.size_flags_vertical = SIZE_EXPAND_FILL
		var margin := _inset(btn, 14 if side else 8, 0, 6, 0)
		margin.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		var line := _row(margin, 9)
		var ink: Color = _colors.on_primary if active else _colors.ink
		if width > 55 + 82 * _scale:
			_image(line, tab.icon, 22, ink)
		var title := _text(line, tab.title, 16, ink, true)
		if not side: title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		if active:
			btn.draw.connect(StageSkin.tab.bind(btn, _colors))
			scroll.ensure_control_visible.call_deferred(btn)


func _tile(grid: GridContainer, i: int, width: float, height: float) -> void:
	var item: Dictionary = _shown[i]
	var selected: bool = _view.picking and _chosen.has(item.id)
	var portrait: bool = item.get("portrait", false)
	var btn := _button(grid, "", _activate.bind(i))
	btn.name = "Tile%d" % i
	btn.custom_minimum_size = Vector2(width, height)
	btn.size_flags_vertical = SIZE_EXPAND_FILL
	btn.disabled = not item.enabled
	btn.tooltip_text = item.label + "\n" + item.detail
	btn.accessibility_name = item.label + " " + item.detail
	if selected:
		btn.add_theme_stylebox_override("normal", StageSkin.raised(_colors.wash, _colors, _colors.primary, 2))
	# 左侧斜切图标区与操作名称对齐。锁定与选中都使用有形符号。
	var split := clampi(roundi(width * 0.21), 44, 80)
	btn.draw.connect(StageSkin.tile.bind(btn, _colors, split, item.duel, selected))
	var ink: Color = _colors.ink if item.enabled else _colors.muted
	var label_size := 17 if width > 240 * _scale else 16
	var image_size := mini(split - 16, roundi(height - 16)) if portrait else clampi(split - 24, 23, 36)
	var margin := _inset(btn, (split - image_size) / 2, 0, 12, 0)
	margin.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var line := _row(margin, (split - image_size) / 2 + 19)
	var tint: Color = _colors.navy if item.duel else _colors.ink
	_image(line, item.icon, image_size, Color.WHITE if portrait else (tint if item.enabled else ink), portrait)
	var copy := VBoxContainer.new()
	copy.mouse_filter = MOUSE_FILTER_IGNORE
	copy.size_flags_horizontal = SIZE_EXPAND_FILL
	copy.alignment = BoxContainer.ALIGNMENT_CENTER
	copy.add_theme_constant_override("separation", 2)
	line.add_child(copy)
	var name_row := _row(copy, 2)
	_text(name_row, item.label, label_size, ink, true)
	if not item.enabled:
		_image(name_row, _view.symbols.lock, 16, ink)
	elif not selected and not DisplayServer.is_touchscreen_available() and i < 9 and width > 185 * _scale:
		var key := _text(name_row, str(i + 1), 11, _colors.muted)
		key.size_flags_horizontal = SIZE_SHRINK_END
		key.custom_minimum_size.x = 18
		key.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		key.add_theme_stylebox_override("normal", StageSkin.box(_colors.surface, _colors.line, 1, 4))
	if selected:
		btn.draw.connect(_draw_check.bind(btn))
	_text(copy, item.detail if item.enabled or not item.detail.is_empty() else BackendBridge.ui_text("rpg.actions.unavailable"), 13, _colors.muted)


func _draw_check(btn: Button) -> void:
	var p := Vector2(btn.size.x - 15, 14)
	btn.draw_polyline(PackedVector2Array([p + Vector2(-7, 0), p + Vector2(-2, 5), p + Vector2(6, -5)]), _colors.on_primary, 3.2, true)


func _pager(parent: Control, compact: bool) -> void:
	var line := _row(parent, 10)
	line.alignment = BoxContainer.ALIGNMENT_CENTER
	line.size_flags_horizontal = SIZE_EXPAND_FILL
	_icon_button(line, "prev", BackendBridge.ui_text("rpg.common.previous"), _move.bind(-1))
	var page := _text(line, BackendBridge.format_ui_text("rpg.common.page", {"page": _page + 1, "total": _pages}), 14, _colors.ink, true)
	page.size_flags_horizontal = SIZE_SHRINK_CENTER
	page.custom_minimum_size.x = 68 * _scale
	page.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if not compact and _pages <= 6:
		for i in _pages:
			var dot := ColorRect.new()
			dot.mouse_filter = MOUSE_FILTER_IGNORE
			dot.color = _colors.primary if _page == i else _colors.line
			dot.custom_minimum_size = Vector2(26 if _page == i else 8, 6)
			dot.size_flags_vertical = SIZE_SHRINK_CENTER
			line.add_child(dot)
	_icon_button(line, "next", BackendBridge.ui_text("rpg.common.next"), _move.bind(1))


func _layout() -> void:
	_queued = false
	if not visible:
		return
	if is_instance_valid(_panel):
		remove_child(_panel)
		_panel.queue_free()
	_keys.clear()
	var edges: Vector4 = _view.safe
	var safe := Rect2(edges.x, edges.y, size.x - edges.x - edges.z, size.y - edges.y - edges.w)
	var compact := safe.size.x < 1150 or safe.size.y < 680
	var portrait := safe.size.y > safe.size.x
	var max_w: int = 1070 if _view.picking and _view.people.size() <= 4 else 1336
	var w := floorf(minf(max_w, safe.size.x * (0.92 if compact else 0.84)))
	var available_h := floorf(safe.size.y * (0.95 if compact else 0.86)) - 4
	var header_h := maxi(60 if compact else 76, ceili(32 * _scale + 14))
	_gap = 10 if compact else 16
	var pad := 14 if compact else 24
	var inside := w - pad * 2
	var tab_h := maxi(46, ceili(22 * _scale + 12))
	var side: bool = not portrait and not _view.picking and w >= 800 and available_h > header_h + tab_h * 4 + 84
	var rail_w := mini(roundi(inside * (0.27 if _scale > 1.5 else 0.237)), roundi(75 + 128 * _scale)) if side else 0
	var grid_w := inside - rail_w - (_gap if side else 0)
	var items: Array = _view.people if _view.picking else _view.tabs[_tab].rows
	var cols := clampi(floori((grid_w + _gap) / (72 + 137 * _scale + _gap)), 1, 2 if portrait else 3)
	if _view.picking and items.size() <= 4: cols = mini(cols, 2)
	var row_h := maxi(76 if compact else 92, ceili(43 * _scale + 14))
	var grid_h := available_h - header_h - 2 * pad
	if not _view.picking and not side: grid_h -= tab_h + _gap
	if _view.picking: grid_h -= 50 + _gap
	var separate_pager: bool = not _view.picking or inside < 800 * _scale
	var rows := clampi(floori((grid_h + _gap) / (row_h + _gap)), 1, 5 if portrait else 3)
	if items.size() > cols * rows and separate_pager:
		grid_h -= 46 + _gap
		rows = clampi(floori((grid_h + _gap) / (row_h + _gap)), 1, rows)
	var per_page := cols * rows
	_pages = maxi(1, ceili(float(items.size()) / per_page))
	_page = clampi(_page, 0, _pages - 1)
	_shown = items.slice(_page * per_page, (_page + 1) * per_page)
	if _view.picking or portrait:
		rows = clampi(ceili(float(items.size()) / cols), 1, rows)
	var max_tile_h := 144 if portrait else (112 if compact else 136)
	var tile_h := clampf(floorf((grid_h - (rows - 1) * _gap) / rows), row_h, max_tile_h)
	var content_h := tile_h * rows + (rows - 1) * _gap
	if side: content_h = maxf(content_h, minf(grid_h, _view.tabs.size() * (tab_h + _gap) - _gap))
	_panel = PanelContainer.new()
	_panel.name = "ActionPanel"
	var shell := StageSkin.box(_colors.surface, _colors.paper, 2, 9)
	shell.shadow_color = _colors.shade
	shell.shadow_size = 24
	shell.shadow_offset = Vector2(0, 12)
	_panel.add_theme_stylebox_override("panel", shell)
	add_child(_panel)
	var stack := VBoxContainer.new()
	stack.add_theme_constant_override("separation", 0)
	_panel.add_child(stack)
	_header(stack, w, header_h)
	var frame := _inset(stack, pad, pad, pad, pad)
	frame.draw.connect(StageSkin.body.bind(frame, _colors))
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", _gap)
	frame.add_child(body)
	var split: BoxContainer = body
	if side:
		split = _row(body, _gap)
		split.custom_minimum_size.y = content_h
		_categories(split, true, rail_w, tab_h)
	elif not _view.picking:
		_categories(body, false, maxi(roundi(122 * _scale), floori((inside - 4 * _gap) / 5)), tab_h)
	var grid := GridContainer.new()
	grid.columns = cols
	grid.size_flags_horizontal = SIZE_EXPAND_FILL
	grid.custom_minimum_size.y = content_h
	grid.add_theme_constant_override("h_separation", _gap)
	grid.add_theme_constant_override("v_separation", _gap)
	split.add_child(grid)
	var first_tile := _keys.size()
	for i in _shown.size():
		_tile(grid, i, floorf((grid_w - (cols - 1) * _gap - 4) / cols), tile_h)
	if _shown.is_empty():
		_text(grid, BackendBridge.ui_text("rpg.actions.empty"), 16, _colors.muted)
	if _pages > 1 and separate_pager:
		_pager(body, compact)
	if _view.picking:
		var footer := _row(body, _gap)
		if _pages > 1 and not separate_pager: _pager(footer, true)
		_button(footer, BackendBridge.ui_text("rpg.actions.select_all") if _chosen.size() < items.size() else BackendBridge.ui_text("rpg.actions.clear"), _toggle_all)
		_button(footer, BackendBridge.ui_text("rpg.actions.single"), _single)
		var apply := _button(footer, BackendBridge.format_ui_text("rpg.actions.confirm", {"count": _chosen.size()}), _apply_group, true)
		apply.disabled = _chosen.size() < 2
	_panel.size = Vector2(w, _panel.get_combined_minimum_size().y)
	_panel.position = (safe.get_center() - _panel.size * 0.5).round()
	var initial := _keys[0]
	for step in _shown.size():
		var entry := _keys[first_tile + ((_focus_slot + step) % _shown.size())]
		if not entry.disabled:
			initial = entry
			break
	initial.grab_focus.call_deferred()


func _activate(index: int) -> void:
	if _queued or _sent or index >= _shown.size():
		return
	_focus_slot = index
	var item: Dictionary = _shown[index]
	if not _view.picking:
		if item.enabled:
			_send(item.code)
		return
	if _chosen.has(item.id):
		_chosen.erase(item.id)
	else:
		_chosen.append(item.id)
	_schedule()


func _toggle_all() -> void:
	if _chosen.size() < _view.people.size():
		_chosen.assign(_view.people.map(func(p): return p.id))
	else:
		_chosen.clear()
	_schedule()


func _single() -> void:
	_chosen.assign([_chosen[0] if _chosen.size() else _view.focus])
	_apply_group()


func _apply_group() -> void:
	if _sent: return
	_sent = true
	_host.call("stage_participants", PackedStringArray(_chosen))


func _switch(idx: int) -> void:
	if _view.picking:
		_move(idx - _tab)
		return
	_focus_slot = 0
	_tab = wrapi(idx, 0, _view.tabs.size())
	_page = 0
	_schedule()


func _move(delta: int) -> void:
	if _pages > 1:
		_focus_slot = 0
		_page = wrapi(_page + delta, 0, _pages)
		_schedule()


func _send(code: int) -> void:
	if _sent or not visible:
		return
	_sent = true
	_host.call("stage_action", _tab, code)


func _gui_input(event: InputEvent) -> void:
	if not is_instance_valid(_panel): return
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_LEFT and not event.pressed and not _panel.get_rect().has_point(event.position):
			_send(-1)
		elif event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_move(-1)
		elif event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_move(1)
		accept_event()


func _input(event: InputEvent) -> void:
	if not visible:
		return
	if event is InputEventScreenTouch and is_instance_valid(_panel):
		var outside := not _panel.get_global_rect().has_point(event.position)
		if event.pressed and outside:
			_outside_touch = event.index
		elif not event.pressed and _outside_touch == event.index:
			_outside_touch = -1
			if outside and not event.canceled:
				_send.call_deferred(-1)
		else:
			return
	elif event.is_action_pressed("ui_cancel"):
		_send(-1)
	elif event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_A, KEY_G: _send(-1)
			KEY_Q: _switch(_tab - 1)
			KEY_E: _switch(_tab + 1)
			KEY_PAGEUP: _move(-1)
			KEY_PAGEDOWN: _move(1)
			_:
				var i: int = event.keycode - KEY_1
				if i < 0 or i >= mini(9, _shown.size()): return
				_activate(i)
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		_switch(_tab + (1 if event.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1))
	else:
		return
	get_viewport().set_input_as_handled()
