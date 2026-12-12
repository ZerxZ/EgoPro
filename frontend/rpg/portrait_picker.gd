extends "res://frontend/rpg/stage_panel.gd"
## 首页和剧场共用。只保留当前页缩略图与待确认的预览，关闭时释放。
var _host: Control
var _target := ""
var _chosen := PackedStringArray()
var _previous: Control
var _layout: VBoxContainer
var _grid: GridContainer
var _preview: HBoxContainer
var _search: LineEdit
var _page_number: Label
var _message: Label
var _page := 0
var _cache := {}
var _labels := {}
var _thumb_height := 0.0


func bind(host: Control) -> void:
	hide()
	_host = host
	z_index = 400
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if theme == null:
		theme = Theme.new()
		var face := SystemFont.new()
		face.font_names = PackedStringArray(["Microsoft YaHei UI", "Noto Sans CJK SC", "PingFang SC", "Droid Sans Fallback"])
		theme.default_font = face
	_setup_font()
	_host.connect("PortraitPickerRequested", open_picker, CONNECT_DEFERRED)
	resized.connect(_build)
	BackendBridge.SystemEventEmitted.connect(func(event: String, _payload: Dictionary):
		if not visible or event not in ["project_hot_reloaded", "locale_changed"]: return
		_reload.call_deferred())


func open_picker(target: String) -> void:
	if visible or not _host.is_visible_in_tree(): return
	_target = target
	_previous = get_viewport().gui_get_focus_owner()
	_page = 0
	_chosen.clear()
	_host.hide()
	show()
	_reload()


func _reload() -> void:
	if not visible: return
	_context = _host.call("portrait_options", _target)
	if _context.is_empty() or _context.options.is_empty():
		close_panel()
		return
	_c = _context.colors
	color = _c.canvas
	_scale = _context.scale
	_cache.clear()
	_labels.clear()
	for item in _context.options: _labels[item.id] = item.label
	for id in _chosen.duplicate():
		if not _labels.has(id): _chosen.remove_at(_chosen.find(id))
	if not is_instance_valid(_layout): _chosen = _context.chosen.duplicate()
	while _chosen.size() > _context.limit: _chosen.remove_at(_chosen.size() - 1)
	_build()


func close_panel() -> void:
	if not visible: return
	hide()
	_cache.clear()
	_keys.clear()
	if is_instance_valid(_layout): _layout.queue_free()
	_layout = null
	_search = null
	_host.call("end_portrait_picker")
	_host.show()
	if is_instance_valid(_previous) and _previous.is_visible_in_tree(): _previous.grab_focus()
	_previous = null


func _input(event: InputEvent) -> void:
	if not visible or not is_instance_valid(_search): return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		if _search.has_focus(): _search.release_focus()
		else: close_panel()
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		get_viewport().set_input_as_handled()
		_turn(-1 if event.button_index == JOY_BUTTON_LEFT_SHOULDER else 1)


func _build() -> void:
	if not visible or _context.is_empty(): return
	var term := _search.text if is_instance_valid(_search) else ""
	var editing := is_instance_valid(_search) and _search.has_focus()
	var caret := _search.caret_column if editing else 0
	if is_instance_valid(_layout):
		_layout.hide()
		_layout.queue_free()
	_keys.clear()
	var safe: Vector4 = _context.safe
	var area := size - Vector2(safe.x + safe.z, safe.y + safe.w) - Vector2(48, 36)
	var tall := area.y > area.x
	_layout = _column(self, 14)
	_layout.position = Vector2(24 + safe.x, 18 + safe.y)
	_layout.size = area
	_layout.draw.connect(StageSkin.body.bind(_layout, _c))
	var header := _bar(_layout)
	header.custom_minimum_size.y = 68
	var cut := minf(area.x * 0.58, 380 * _scale)
	header.draw.connect(StageSkin.header.bind(header, _c, cut))
	var heading := _label(header, "    " + _context.title, 24, Color.WHITE, true)
	heading.size_flags_horizontal = SIZE_SHRINK_BEGIN
	heading.custom_minimum_size.x = cut
	var space := Control.new()
	space.size_flags_horizontal = SIZE_EXPAND_FILL
	header.add_child(space)
	var cancel := _button(header, BackendBridge.ui_text("rpg.common.back"), close_panel, false, "", "back")
	cancel.size_flags_horizontal = SIZE_SHRINK_END
	cancel.custom_minimum_size.x = maxf(120, 84 * _scale)
	var body: BoxContainer = VBoxContainer.new() if tall else HBoxContainer.new()
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 18)
	_layout.add_child(body)
	var pane := PanelContainer.new()
	pane.size_flags_horizontal = SIZE_EXPAND_FILL
	pane.size_flags_vertical = SIZE_EXPAND_FILL
	pane.size_flags_stretch_ratio = 0.88
	var bg := StageSkin.raised(_c.surface, _c, _c.line)
	bg.set_content_margin_all(14)
	pane.add_theme_stylebox_override("panel", bg)
	body.add_child(pane)
	var left := _column(pane)
	_preview = _bar(left)
	_preview.size_flags_vertical = SIZE_EXPAND_FILL
	_message = _label(left, "", 17, _c.ink, true, true)
	_message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var actions := _bar(left)
	if _context.limit > 1:
		_button(actions, BackendBridge.ui_text("rpg.portrait.reset"), _reset, false, "", "clear")
	_button(actions, BackendBridge.ui_text("rpg.common.confirm"), _apply, true, "", "confirm")
	var right := _column(body)
	right.size_flags_vertical = SIZE_EXPAND_FILL
	_search = LineEdit.new()
	_search.placeholder_text = BackendBridge.ui_text("rpg.portrait.search_person") if _context.limit > 1 else BackendBridge.ui_text("rpg.portrait.search_portrait")
	_search.text = term
	_search.clear_button_enabled = true
	_search.custom_minimum_size.y = maxf(54, 30 * _scale)
	_search.add_theme_font_size_override("font_size", roundi(18 * _scale))
	_search.add_theme_color_override("font_color", _c.ink)
	_search.add_theme_color_override("font_placeholder_color", _c.muted)
	_search.add_theme_color_override("caret_color", _c.accent)
	var box := StageSkin.box(_c.paper, _c.line, 1)
	box.set_content_margin_all(10)
	_search.add_theme_stylebox_override("normal", box)
	_search.add_theme_stylebox_override("focus", StageSkin.box(Color.TRANSPARENT, _c.primary, 2))
	_search.text_changed.connect(func(_value: String): _page = 0; _fill())
	_search.text_submitted.connect(func(_value: String): _search.release_focus(); _focus_first())
	right.add_child(_search)
	var scroll := _scroll(right)
	_grid = GridContainer.new()
	_grid.columns = 2 if area.x < 1050 or _scale > 1.55 else 3
	_grid.add_theme_constant_override("h_separation", 12)
	_grid.add_theme_constant_override("v_separation", 12)
	_grid.size_flags_horizontal = SIZE_EXPAND_FILL
	scroll.add_child(_grid)
	_thumb_height = clampf(((area.y * (0.50 if tall else 1.0)) - 310.0) / 2.0, 144, 340)
	var pager := _bar(right)
	_button(pager, BackendBridge.ui_text("rpg.common.previous"), _turn.bind(-1), false, "", "prev")
	_page_number = _label(pager, "", 17, _c.ink, true)
	_page_number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_button(pager, BackendBridge.ui_text("rpg.common.next"), _turn.bind(1), false, "", "next")
	_fill()
	if editing:
		_search.grab_focus()
		_search.caret_column = caret
	else:
		_focus_first()


func _focus_first() -> void:
	var btn: Button = _keys.get("tile0", _keys.back)
	if btn.is_visible_in_tree() and not btn.disabled: btn.grab_focus()


func _turn(step: int) -> void:
	if (_keys.prev if step < 0 else _keys.next).disabled: return
	_page += step
	_fill()
	_focus_first()


func _empty(node: Control) -> void:
	for child in node.get_children():
		node.remove_child(child)
		child.queue_free()


func _image(id: String, pixels: int) -> Texture2D:
	var key := str(pixels) + "/" + id
	if not _cache.has(key):
		_cache[key] = _host.call("portrait_preview", _target, id, pixels)
	return _cache[key]


func _fill() -> void:
	var term := _search.text.strip_edges()
	var items: Array = _context.options.filter(func(d): return term == "" or d.label.findn(term) >= 0 or d.id.findn(term) >= 0)
	var per := _grid.columns * 2
	var pages := maxi(1, ceili(float(items.size()) / per))
	_page = clampi(_page, 0, pages - 1)
	_page_number.text = BackendBridge.format_ui_text("rpg.common.page", {"page": _page + 1, "total": pages})
	_keys.prev.disabled = _page == 0
	_keys.next.disabled = _page + 1 >= pages
	_empty(_grid)
	for i in 6: _keys.erase("tile" + str(i))
	if _cache.size() > 18: _cache.clear()
	for i in mini(per, items.size() - _page * per):
		var item: Dictionary = items[_page * per + i]
		var key := "tile" + str(i)
		var btn := _button(_grid, "", _select.bind(item.id, key), false, "", key)
		btn.tooltip_text = item.label + "  " + item.id
		btn.set_meta("id", item.id)
		btn.custom_minimum_size.y = _thumb_height
		var art := _photo(btn, _image(item.id, 320))
		art.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		art.offset_left = 5
		art.offset_right = -5
		art.offset_top = 5
		art.offset_bottom = -roundi(18 * _scale + 18)
		art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		btn.disabled = art.texture == null
		var nameplate := _label(btn, item.label, 16, _c.ink, true)
		nameplate.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
		nameplate.offset_top = art.offset_bottom
		nameplate.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if items.is_empty(): _label(_grid, BackendBridge.ui_text("rpg.portrait.empty"), 17, _c.muted)
	_refresh_preview()


func _select(id: String, key: String) -> void:
	if _context.limit == 1: _chosen = PackedStringArray([id])
	elif id in _chosen: _chosen.remove_at(_chosen.find(id))
	elif _chosen.size() < _context.limit: _chosen.append(id)
	else:
		_message.text = BackendBridge.format_ui_text("rpg.portrait.limit", {"limit": _context.limit})
		return
	_refresh_preview()
	_keys[key].grab_focus()


func _reset() -> void:
	_chosen.clear()
	_refresh_preview()
	_focus_first()


func _refresh_preview() -> void:
	for btn in _grid.get_children():
		if not btn is Button: continue
		var id: String = btn.get_meta("id")
		var index := _chosen.find(id)
		StageSkin.style(btn, _c, index >= 0)
		var tag := btn.get_child(1) as Label
		tag.text = (str(index + 1) + "  " if index >= 0 else "") + _labels[id]
		tag.add_theme_color_override("font_color", _c.on_primary if index >= 0 else _c.ink)
	_empty(_preview)
	var valid := not _chosen.is_empty()
	var names := PackedStringArray()
	for id in _chosen:
		var photo := _photo(_preview, _image(id, 900))
		photo.size_flags_horizontal = SIZE_EXPAND_FILL
		photo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		names.append(_labels[id])
		if photo.texture == null: valid = false
	_keys.confirm.disabled = not valid
	if _context.limit > 1:
		var detail: String = BackendBridge.ui_text("rpg.portrait.order_hint") if _chosen.is_empty() else "  ·  ".join(names)
		_message.text = BackendBridge.format_ui_text("rpg.portrait.selection", {"count": _chosen.size(), "limit": _context.limit, "detail": detail})
	else: _message.text = "  ·  ".join(names)
	if not valid and not _chosen.is_empty(): _message.text = BackendBridge.ui_text("rpg.portrait.error_image")


func _apply() -> void:
	if _host.call("portrait_apply", _target, _chosen): close_panel()
	else: _message.text = BackendBridge.ui_text("rpg.portrait.error_apply")
