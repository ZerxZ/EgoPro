extends PanelContainer

## 街区日历左栏：按时序展示未来 30 天的日期、时段、地点与活动条目，支持触控滚动与焦点跟随。
signal selected(index: int)

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _words: Dictionary = {}
var _scroll: ScrollContainer
var _list: VBoxContainer
var _group := ButtonGroup.new()
var _rows: Array[Dictionary] = []
var _current := -1

func setup(outings: Array, words: Dictionary) -> void:
	name = "OutingsList"
	_words = words
	var frame_style := Skylight.panel(Palette.paper().lerp(Palette.ink(), 0.045), 11)
	frame_style.set_border_width_all(1)
	frame_style.border_color = Color(Palette.muted(), 0.24)
	add_theme_stylebox_override("panel", frame_style)

	_scroll = ScrollContainer.new()
	_scroll.name = "OutingsListScroll"
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.scroll_deadzone = 14
	_scroll.follow_focus = true
	Skylight.fill(_scroll)
	Skylight.fill(_scroll, true)
	add_child(_scroll)

	var inset := Skylight.pad(_scroll, 9, 9)
	Skylight.fill(inset)
	_list = Skylight.column(inset, 8)
	Skylight.fill(_list)

	_rows.clear()
	for idx in outings.size():
		var item: Dictionary = outings[idx] if outings[idx] is Dictionary else {}
		var row := _build_row(item, idx)
		_rows.append(row)
		_list.add_child(row.button)

func set_selected(index: int) -> void:
	if index < 0 or index >= _rows.size():
		return
	_current = index
	for idx in _rows.size():
		var active := idx == index
		var row: Dictionary = _rows[idx]
		var btn: Button = row.button
		btn.set_pressed_no_signal(active)
		_tint_row(row, active)
	var target: Button = _rows[index].button
	if is_instance_valid(target) and is_inside_tree():
		_scroll.ensure_control_visible.call_deferred(target)

func first_button() -> Button:
	return _rows[0].button if not _rows.is_empty() else null

func selected_button() -> Button:
	if _current >= 0 and _current < _rows.size():
		return _rows[_current].button
	return first_button()

func buttons() -> Array[Button]:
	var result: Array[Button] = []
	for row in _rows:
		result.append(row.button)
	return result

func _build_row(item: Dictionary, index: int) -> Dictionary:
	var id := str(item.get("id", ""))
	var day := int(item.get("day", 0))
	var weekday := str(item.get("weekday", ""))
	var when := str(item.get("when", ""))
	var title := str(item.get("title", ""))
	if title.is_empty():
		title = _t("fallback_title")
	var place_name := str(item.get("place_name", item.get("place", "")))
	var is_now := bool(item.get("now", false))
	var is_delayed := bool(item.get("delayed", false))
	var is_here := bool(item.get("here", false))
	var names := PackedStringArray()
	for person in item.get("people", []):
		if person is Dictionary:
			var person_name := str(person.get("name", ""))
			if not person_name.is_empty():
				names.append(person_name)

	var btn := Button.new()
	btn.name = "Outing_%s_%d" % [id, day]
	btn.toggle_mode = true
	btn.button_group = _group
	btn.custom_minimum_size = Vector2(0, 98)
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	Skylight.fill(btn)

	var a11y := _t("a11y_item", {
		"day": day,
		"weekday": weekday,
		"when": when,
		"title": title,
		"place": place_name
	})
	btn.accessibility_name = a11y
	btn.tooltip_text = title if place_name.is_empty() else (title + "  ·  " + place_name)
	_style_row_button(btn, is_now, is_delayed)

	var pad := Skylight.pad(btn, 12, 8)
	pad.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	pad.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED

	var layout := Skylight.row(pad, 11)
	layout.alignment = BoxContainer.ALIGNMENT_CENTER

	var stamp := PanelContainer.new()
	stamp.custom_minimum_size = Vector2(70, 74)
	stamp.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	layout.add_child(stamp)

	var stamp_col := Skylight.column(Skylight.pad(stamp, 6, 5), 2)
	stamp_col.alignment = BoxContainer.ALIGNMENT_CENTER

	var em := _font("card_emphasis")
	var day_lbl := Skylight.label(_t("day", {"day": day}), 14, Palette.accent())
	day_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	day_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if em:
		day_lbl.add_theme_font_override("font", em)
	stamp_col.add_child(day_lbl)

	var week_lbl := Skylight.label(weekday, 18, Palette.ink())
	week_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	week_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	week_lbl.visible = not weekday.is_empty()
	if em:
		week_lbl.add_theme_font_override("font", em)
	stamp_col.add_child(week_lbl)

	var body := Skylight.column(layout, 3)
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	Skylight.fill(body)

	var meta_row := Skylight.row(body, 6)
	var when_lbl := Skylight.label(when, 15, Palette.accent())
	when_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(when_lbl)
	if em:
		when_lbl.add_theme_font_override("font", em)
	meta_row.add_child(when_lbl)

	if is_now:
		meta_row.add_child(_badge(_t("badge_now"), Palette.gold(), Palette.on_gold()))
	if is_delayed:
		meta_row.add_child(_badge(_t("badge_delayed"), Palette.primary(), Palette.on_primary()))

	var here_pill: PanelContainer = null
	var here_lbl: Label = null
	if is_here and not (is_now and is_delayed):
		var here_parts := _dynamic_badge(_t("badge_here"))
		here_pill = here_parts.panel
		here_lbl = here_parts.label
		meta_row.add_child(here_pill)

	var title_lbl := Skylight.label(title, 20, Palette.ink())
	title_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if em:
		title_lbl.add_theme_font_override("font", em)
	body.add_child(title_lbl)

	var place_line := place_name
	if not names.is_empty():
		var roster := "、".join(names)
		place_line = roster if place_line.is_empty() else (place_line + "  ·  " + roster)
	var meta_lbl := Skylight.label(place_line, 15, Palette.muted())
	meta_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body.add_child(meta_lbl)

	btn.pressed.connect(_on_row_pressed.bind(index))

	var row := {
		"button": btn,
		"stamp": stamp,
		"day_lbl": day_lbl,
		"week_lbl": week_lbl,
		"when_lbl": when_lbl,
		"title_lbl": title_lbl,
		"meta_lbl": meta_lbl,
		"here_pill": here_pill,
		"here_lbl": here_lbl,
		"now": is_now,
		"delayed": is_delayed
	}
	_tint_row(row, false)
	return row

func _on_row_pressed(index: int) -> void:
	if index == _current:
		_rows[index].button.set_pressed_no_signal(true)
		return
	selected.emit(index)

func _style_row_button(btn: Button, is_now: bool, is_delayed: bool) -> void:
	var accent := Palette.gold() if is_now else (Palette.primary() if is_delayed else Color(Palette.primary(), 0.72))
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var active := state.contains("pressed")
		var bg := Palette.deep() if active else Palette.paper()
		if state == "hover":
			bg = Palette.paper().lerp(Palette.primary(), 0.14)
		elif state == "hover_pressed":
			bg = Palette.deep().lerp(Palette.primary(), 0.14)
		var face := Skylight.panel(bg, 9)
		face.set_border_width_all(1)
		face.border_width_left = 6 if active else (5 if is_now else 4)
		if active:
			face.border_color = Palette.gold() if is_now else Palette.primary()
			face.shadow_color = Color(Palette.night(), 0.24)
			face.shadow_size = 8
			face.shadow_offset = Vector2(0, 3)
		elif state == "hover":
			face.border_color = Palette.gold() if is_now else Palette.primary()
		else:
			face.border_color = Color(accent, 0.90 if (is_now or is_delayed) else 0.45)
		btn.add_theme_stylebox_override(state, face)

	var ring := Palette.ring()
	ring.skew = Vector2.ZERO
	ring.set_corner_radius_all(9)
	btn.add_theme_stylebox_override("focus", ring)

func _tint_row(row: Dictionary, active: bool) -> void:
	var is_now: bool = row.now
	var stamp: PanelContainer = row.stamp
	var stamp_bg := Palette.night().lerp(Palette.gold() if is_now else Palette.primary(), 0.24) if active \
		else Palette.paper().lerp(Palette.gold() if is_now else Palette.primary(), 0.18 if is_now else 0.14)
	var stamp_style := Skylight.panel(stamp_bg, 7)
	stamp_style.border_width_top = 2
	stamp_style.border_color = Palette.gold() if is_now else (Palette.glow() if active else Palette.primary())
	stamp.add_theme_stylebox_override("panel", stamp_style)

	var day_lbl: Label = row.day_lbl
	var week_lbl: Label = row.week_lbl
	var when_lbl: Label = row.when_lbl
	var title_lbl: Label = row.title_lbl
	var meta_lbl: Label = row.meta_lbl

	day_lbl.add_theme_color_override("font_color", Palette.gold() if (active and is_now) else (Palette.glow() if active else Palette.accent()))
	week_lbl.add_theme_color_override("font_color", Color.WHITE if active else Palette.ink())
	when_lbl.add_theme_color_override("font_color", Palette.gold() if (active and is_now) else (Palette.glow() if active else Palette.accent()))
	title_lbl.add_theme_color_override("font_color", Color.WHITE if active else Palette.ink())
	meta_lbl.add_theme_color_override("font_color", Palette.glow() if active else Palette.muted())

	if row.here_pill and row.here_lbl:
		var pill: PanelContainer = row.here_pill
		var lbl: Label = row.here_lbl
		var bg := Palette.night() if active else Palette.paper().lerp(Palette.ink(), 0.08)
		var pill_style := Skylight.panel(bg, 5)
		pill_style.content_margin_left = 7
		pill_style.content_margin_right = 7
		pill_style.content_margin_top = 2
		pill_style.content_margin_bottom = 2
		pill.add_theme_stylebox_override("panel", pill_style)
		lbl.add_theme_color_override("font_color", Palette.glow() if active else Palette.muted())

func _badge(caption: String, bg: Color, fg: Color) -> PanelContainer:
	var pill := PanelContainer.new()
	pill.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var style := Skylight.panel(bg, 5)
	style.skew = Vector2(-0.08, 0.0)
	style.content_margin_left = 8
	style.content_margin_right = 8
	style.content_margin_top = 2
	style.content_margin_bottom = 2
	pill.add_theme_stylebox_override("panel", style)
	var lbl := Skylight.label(caption, 13, fg)
	var em := _font("card_emphasis")
	if em:
		lbl.add_theme_font_override("font", em)
	pill.add_child(lbl)
	return pill

func _dynamic_badge(caption: String) -> Dictionary:
	var pill := PanelContainer.new()
	pill.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var lbl := Skylight.label(caption, 13, Palette.muted())
	pill.add_child(lbl)
	return {"panel": pill, "label": lbl}

func _t(key: String, params: Dictionary = {}) -> String:
	var raw := str(_words.get("outings." + key, ""))
	if raw.is_empty() or params.is_empty():
		return raw
	return raw.format(params)

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
