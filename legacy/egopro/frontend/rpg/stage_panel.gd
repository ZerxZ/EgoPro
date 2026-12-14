extends ColorRect

const StageSkin := preload("res://frontend/rpg/stage_skin.gd")
var _context: Dictionary
var _c: Dictionary
var _font: FontVariation
var _scale := 1.0
var _keys := {}


func _setup_font() -> void:
	_font = FontVariation.new()
	_font.base_font = theme.default_font
	_font.variation_embolden = 0.58


func _label(parent: Control, title: String, px: int, tint: Color, bold := false, wrap := false) -> Label:
	var label := Label.new()
	label.text = title
	label.add_theme_font_size_override("font_size", roundi(px * _scale))
	if bold: label.add_theme_font_override("font", _font)
	label.add_theme_color_override("font_color", tint)
	label.size_flags_horizontal = SIZE_EXPAND_FILL
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	if wrap: label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	else: label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(label)
	return label


func _button(parent: Control, title: String, action: Callable, active := false, symbol := "", key := "") -> Button:
	var btn := Button.new()
	btn.text = title
	btn.tooltip_text = title
	btn.size_flags_horizontal = SIZE_EXPAND_FILL
	btn.custom_minimum_size.y = maxf(52, 26 + 24 * _scale)
	btn.add_theme_font_size_override("font_size", roundi(17 * _scale))
	btn.add_theme_font_override("font", _font)
	btn.clip_text = true
	btn.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	StageSkin.style(btn, _c, active)
	if symbol != "":
		for state in ["normal", "hover", "pressed", "disabled"]:
			btn.get_theme_stylebox(state).content_margin_left = 16
		btn.icon = _context.icons[symbol]
		btn.expand_icon = true
		btn.add_theme_constant_override("icon_max_width", roundi(22 * _scale))
		for k in ["icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color"]:
			btn.add_theme_color_override(k, _c.on_primary if active else _c.accent)
	btn.pressed.connect(action)
	parent.add_child(btn)
	_keys[title if key == "" else key] = btn
	return btn


func _column(parent: Control, spacing := 10) -> VBoxContainer:
	var col := VBoxContainer.new()
	col.add_theme_constant_override("separation", spacing)
	col.size_flags_horizontal = SIZE_EXPAND_FILL
	parent.add_child(col)
	return col


func _bar(parent: Control) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	parent.add_child(row)
	return row


func _scroll(parent: Control) -> ScrollContainer:
	var surface := PanelContainer.new()
	surface.size_flags_horizontal = SIZE_EXPAND_FILL
	surface.size_flags_vertical = SIZE_EXPAND_FILL
	var style := StageSkin.raised(Color(_c.surface, 0.95), _c, _c.line)
	style.set_content_margin_all(14)
	surface.add_theme_stylebox_override("panel", style)
	parent.add_child(surface)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	surface.add_child(scroll)
	return scroll


func _photo(parent: Control, image: Texture2D) -> TextureRect:
	var photo := TextureRect.new()
	photo.texture = image
	photo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	photo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	photo.mouse_filter = MOUSE_FILTER_IGNORE
	parent.add_child(photo)
	return photo
