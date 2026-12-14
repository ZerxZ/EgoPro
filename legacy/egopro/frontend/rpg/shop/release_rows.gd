extends "res://frontend/rpg/stage_panel.gd"
## 年表中的发行物和卡号各自分页。选择只传不透明的清单 ID。

signal select(id: String)
signal turn(products: bool, step: int)
signal year_chosen(year: int)

var _list: ScrollContainer
var _focused: Control
var _width := 0.0


func _text(key: String, values: Dictionary = {}) -> String:
	return BackendBridge.format_ui_text("shop.release." + key, values)


func setup(context: Dictionary, area: Vector2, data: Dictionary, year_picker: bool, previous: int, focus_selection: bool) -> void:
	_setup_font()
	_context = context
	_scale = context.scale
	_c = context.colors
	_width = area.x
	color = _c.canvas
	size_flags_vertical = SIZE_EXPAND_FILL
	var split := BoxContainer.new()
	split.vertical = area.x < area.y
	split.add_theme_constant_override("separation", 14)
	add_child(split)
	split.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if year_picker:
		_years(split, data)
	elif data.status != "ready" or data.products.is_empty():
		_empty(split, data.status)
	else:
		_products(split, data)
		_cards(split, data.detail)
		_list.set_deferred("scroll_vertical", previous)
		if focus_selection and is_instance_valid(_focused): _focused.call_deferred("grab_focus")


func scroll_y() -> int:
	return _list.scroll_vertical if is_instance_valid(_list) else 0


func _empty(split: Control, status: String) -> void:
	var col := _column(_scroll(split), 18)
	var caption := _text("none")
	if status in ["empty", "loading", "error"]:
		caption = _text("failed" if status == "error" else status)
	_label(col, caption, 23, _c.ink, true, true)
	if status in ["empty", "error"]:
		_label(col, _text("guide"), 19, _c.muted, false, true)
		_label(col, _text("format"), 18, _c.ink, false, true)


func _years(split: Control, data: Dictionary) -> void:
	var col := _column(_scroll(split), 16)
	_label(col, _text("year_choice"), 20, _c.ink, true)
	var grid := GridContainer.new()
	grid.columns = clampi(floori((_width - 56) / (152 * _scale)), 1, 8)
	grid.add_theme_constant_override("h_separation", 10)
	grid.add_theme_constant_override("v_separation", 10)
	col.add_child(grid)
	for year: int in [0] + data.years:
		var caption := str(year) if year != 0 else _text("all")
		var btn := _button(grid, caption, year_chosen.emit.bind(year), year == data.year)
		if year == data.year: btn.call_deferred("grab_focus")


func _products(split: Control, data: Dictionary) -> void:
	var group := _column(split)
	group.size_flags_vertical = SIZE_EXPAND_FILL
	group.size_flags_stretch_ratio = 0.90
	_list = _scroll(group)
	var rows := _column(_list)
	_label(rows, _text("count", {"matches":data.matches}), 17, _c.muted, true)
	for item: Dictionary in data.products:
		var selected: bool = data.detail.id == item.id
		var btn := _button(rows, "", select.emit.bind(item.id), false, "", item.id)
		btn.tooltip_text = item.title
		btn.custom_minimum_size.y = maxf(76, 24 + 54 * _scale)
		if selected:
			_focused = btn
			btn.draw.connect(StageSkin.tab.bind(btn, _c))
			btn.add_theme_stylebox_override("normal", StageSkin.raised(_c.ice, _c, _c.accent, 2))
		var content := _column(btn, 2)
		content.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 10)
		content.mouse_filter = MOUSE_FILTER_IGNORE
		_label(content, item.title, 19, _c.ink, true)
		_label(content, _caption(item), 16, _c.accent if selected else _c.muted)
	_pager(group, data, true)


func _caption(item: Dictionary) -> String:
	var source := _text("project") if item.source == 0 else _text("mounted", {"number":item.source})
	var date: String = _text("annual", {"year":item.date}) if item.annual else item.date
	return _text("caption", {"date":date, "source":source, "count":item.count})


func _cards(split: Control, detail: Dictionary) -> void:
	var group := _column(split)
	group.size_flags_vertical = SIZE_EXPAND_FILL
	var rows := _column(_scroll(group), 9)
	_label(rows, detail.title, 24, _c.ink, true, true)
	_label(rows, _caption(detail), 17, _c.accent, true, true)
	if detail.annual: _label(rows, _text("annual_tip"), 17, _c.muted, false, true)
	if detail.english_hint: _label(rows, _text("region"), 17, _c.muted, false, true)
	var head := _bar(rows)
	head.custom_minimum_size.y = maxf(42, 30 * _scale)
	head.draw.connect(StageSkin.header.bind(head, _c, 134 * _scale))
	_label(head, "   " + _text("item"), 16, Color.WHITE, true)
	_label(head, _text("number") + "   ", 16, _c.ink, true).horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	for card: Dictionary in detail.cards:
		var line := _bar(rows)
		if card.matched or card.number % 2 == 0:
			line.draw.connect(_stripe.bind(line, card.matched))
		var index := _label(line, "  " + str(card.number).pad_zeros(2), 16, _c.accent, true)
		index.size_flags_horizontal = SIZE_SHRINK_BEGIN
		index.custom_minimum_size.x = 62 * _scale
		var name_text: String = _text("unknown") if card.name.is_empty() else card.name
		_label(line, name_text, 18, _c.ink if card.name else _c.muted, card.matched, true)
		var code := _label(line, str(card.code) + "   ", 16, _c.ink, true)
		code.size_flags_horizontal = SIZE_SHRINK_END
		code.custom_minimum_size.x = 125 * _scale
		code.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_label(rows, detail.filename, 15, _c.muted, false, true)
	_pager(group, detail, false)


func _stripe(line: HBoxContainer, matched: bool) -> void:
	line.draw_rect(Rect2(Vector2(0, -3), line.size + Vector2(0, 6)), _c.ice if matched else _c.paper)
	if matched: line.draw_rect(Rect2(0, -3, 5, line.size.y + 6), _c.accent)


func _pager(group: Control, data: Dictionary, products: bool) -> void:
	if data.pages < 2: return
	var bar := _bar(group)
	_button(bar, BackendBridge.ui_text("rpg.common.previous"), turn.emit.bind(products, -1)).disabled = data.page == 0
	var label := _label(bar, _text("page", {"page":data.page + 1, "pages":data.pages}), 17, _c.ink, true)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_button(bar, BackendBridge.ui_text("rpg.common.next"), turn.emit.bind(products, 1)).disabled = data.page + 1 >= data.pages
