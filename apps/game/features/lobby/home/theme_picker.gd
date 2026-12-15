extends Control

signal chosen(id: String, custom: String)
signal cancelled

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Preview := preload("res://features/lobby/home/theme_picker_preview.gd")
const CHANNELS := ["accent", "base", "gold"]

var _preview := Preview.new()
var _presets: Dictionary[String, PackedColorArray] = {}
var _choices: Dictionary[String, Button] = {}
var _pickers: Array[ColorPickerButton] = []
var _codes: Array[Label] = []
var _focus: Array[Button] = []
var _selected := "sky"
var _custom := ""
var _popup: PopupPanel


func setup(words: Dictionary) -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_STOP
	var root := get_tree().root
	var themes: Array = root.get_meta("ui_themes", [])
	for item: Dictionary in themes:
		_presets[item.id] = PackedColorArray([Color(item.accent), Color(item.base), Color(item.gold)])
	if not _presets.has("sky"):
		themes = themes.duplicate()
		themes.push_front({"id": "sky", "name": words["theme.reset"]})
		_presets["sky"] = PackedColorArray(Palette.SKY.map(func(s: String): return Color(s)))
	_custom = root.get_meta("ui_custom", "")
	var saved := Array(_custom.split(","))
	if saved.size() == 3 and saved.all(func(s: String): return s.length() == 7 and Color.html_is_valid(s)):
		_presets["custom"] = PackedColorArray([Color(saved[0]), Color(saved[1]), Color(saved[2])])
	else:
		_custom = ""

	var layout := _sheet()
	var header := Style.row(layout)
	var title := Style.label(words["theme.title"], 34, Palette.ink())
	Style.fill(title)
	header.add_child(title)
	var reset := _button(header, "ThemeReset", words["theme.reset"], _select.bind("sky"))
	reset.icon = preload("res://generated/starcity/art/icons/refresh-cw.svg")
	reset.custom_minimum_size.y = 52
	for state in ["normal", "hover", "pressed", "focus"]:
		reset.add_theme_color_override("icon_" + state + "_color", Palette.accent())
	layout.add_child(_preview)
	_preview.setup(words)
	_options(layout, words, themes)
	_channels(layout, words)
	var actions := Style.row(layout, 16)
	var back := _button(actions, "ThemeCancel", words["common.back"], cancelled.emit)
	back.custom_minimum_size.x = 224
	Style.fill(_button(actions, "ThemeApply", words["theme.apply"], _apply, true))
	resized.connect(_keep_popup_inside, CONNECT_DEFERRED)
	for i in _focus.size():
		var button := _focus[i]
		button.focus_previous = button.get_path_to(_focus[i - 1])
		button.focus_next = button.get_path_to(_focus[(i + 1) % _focus.size()])
	var requested: String = root.get_meta("ui_theme", "sky")
	_select(requested if _presets.has(requested) else "sky")
	_choices[_selected].grab_focus.call_deferred()


func _sheet() -> VBoxContainer:
	var shade := ColorRect.new()
	shade.color = Color(Palette.night(), 0.63)
	shade.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(shade)
	shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", Style.sheet())
	center.add_child(panel)
	var body := Style.column(Style.pad(panel, 28, 24), 19)
	body.custom_minimum_size.x = 696
	return body


func _button(parent: Control, id: String, caption: String, action: Callable, primary := false) -> Button:
	var button := Style.button(caption, primary)
	button.name = id
	button.pressed.connect(action)
	parent.add_child(button)
	_focus.append(button)
	return button


func _options(layout: Control, words: Dictionary, themes: Array) -> void:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	scroll.custom_minimum_size.y = 88 if themes.size() <= 3 else 178
	layout.add_child(scroll)
	var margin := Style.pad(scroll, 5, 5)
	Style.fill(margin)
	var grid := GridContainer.new()
	grid.columns = mini(themes.size() + 1, 4)
	grid.add_theme_constant_override("h_separation", 13)
	grid.add_theme_constant_override("v_separation", 12)
	Style.fill(grid)
	margin.add_child(grid)
	for item: Dictionary in themes:
		_choice(grid, item.id, item.name)
	_choice(grid, "custom", words["theme.custom"])


func _choice(grid: GridContainer, id: String, caption: String) -> void:
	var button_name := "ThemeCustom" if id == "custom" else "Theme_" + id
	var button := _button(grid, button_name, caption, _select.bind(id))
	_choices[id] = button
	button.toggle_mode = true
	button.clip_text = true
	button.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	button.tooltip_text = caption
	button.accessibility_name = caption
	button.custom_minimum_size.y = 78
	button.add_theme_font_size_override("font_size", 20)
	Style.fill(button)
	for state in ["normal", "hover", "pressed", "hover_pressed"]:
		var box := button.get_theme_stylebox(state).duplicate() as StyleBoxFlat
		box.set_content_margin_all(9)
		box.content_margin_bottom = 24
		if "pressed" in state:
			box.set_border_width_all(3)
			box.border_color = Palette.accent()
		button.add_theme_stylebox_override(state, box)
		button.add_theme_color_override("icon_" + state + "_color", Palette.accent())
	button.add_theme_color_override("icon_focus_color", Palette.accent())
	var strip := Style.row(button, 3)
	strip.name = "Swatches"
	strip.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	strip.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	strip.offset_left = 15
	strip.offset_right = -15
	strip.offset_top = -23
	strip.offset_bottom = -13
	for i in CHANNELS.size():
		var swatch := ColorRect.new()
		Style.fill(swatch)
		strip.add_child(swatch)
		if _presets.has(id):
			swatch.color = _presets[id][i]


func _channels(layout: Control, words: Dictionary) -> void:
	var row := Style.row(layout, 16)
	for i in CHANNELS.size():
		var button := ColorPickerButton.new()
		button.name = "Theme" + CHANNELS[i].capitalize()
		button.edit_alpha = false
		button.edit_intensity = false
		button.picker_created.connect(_prepare_picker.bind(button))
		button.add_theme_stylebox_override("focus", Palette.ring())
		button.custom_minimum_size.y = 76
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.color_changed.connect(_edit)
		button.accessibility_name = words["theme." + CHANNELS[i]]
		Style.fill(button)
		row.add_child(button)
		_pickers.append(button)
		_focus.append(button)
		var inset := Style.pad(button, 17, 0)
		inset.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
		inset.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		var line := Style.row(inset, 6)
		var label := Style.label(button.accessibility_name, 20, Color.WHITE)
		Style.fill(label)
		line.add_child(label)
		var code := Style.label("", 18, Color.WHITE)
		line.add_child(code)
		_codes.append(code)
		var pencil := TextureRect.new()
		pencil.texture = preload("res://generated/starcity/art/icons/pencil.svg")
		pencil.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
		line.add_child(pencil)


func _prepare_picker(button: ColorPickerButton) -> void:
	var picker := button.get_picker()
	picker.presets_visible = false
	picker.hex_visible = true
	var popup := button.get_popup()
	popup.about_to_popup.connect(func():
		_popup = popup
		_keep_popup_inside.call_deferred())
	button.popup_closed.connect(func():
		if _popup == popup: _popup = null
		if button.is_visible_in_tree(): button.grab_focus())


func _keep_popup_inside() -> void:
	if not is_instance_valid(_popup) or not _popup.visible: return
	var bounds := Rect2i(get_viewport_rect()) if _popup.is_embedded() else Rect2i(get_window().position, get_window().size)
	var limit := (bounds.end - _popup.size).max(bounds.position)
	_popup.position = _popup.position.clamp(bounds.position, limit)


func _select(id: String) -> void:
	if id == "custom" and _custom.is_empty():
		_edit()
		return
	_selected = id
	for i in _pickers.size():
		_pickers[i].color = _presets[id][i]
	_refresh()


func _edit(_color := Color.WHITE) -> void:
	_selected = "custom"
	var colors := PackedColorArray()
	var codes := PackedStringArray()
	for button in _pickers:
		colors.append(button.color)
		codes.append("#" + button.color.to_html(false).to_upper())
	_custom = ",".join(codes)
	_presets["custom"] = colors
	_refresh()


func _refresh() -> void:
	var palette := _presets[_selected]
	for id in _choices:
		var button := _choices[id]
		button.set_pressed_no_signal(id == _selected)
		button.icon = preload("res://generated/starcity/art/icons/star.svg") if id == _selected else null
	var samples: PackedColorArray = _presets.get("custom", palette)
	var strip := _choices["custom"].get_node("Swatches")
	for i in _pickers.size():
		strip.get_child(i).color = samples[i]
		var picker := _pickers[i]
		var luma := picker.color.srgb_to_linear().get_luminance()
		_codes[i].get_parent().modulate = Color.BLACK if luma > 0.18 else Color.WHITE
		_codes[i].text = "#" + picker.color.to_html(false).to_upper()
		picker.tooltip_text = picker.accessibility_name + "  " + _codes[i].text
	_preview.update_sample(_choices[_selected].text, palette)


func _input(event: InputEvent) -> void:
	if not is_visible_in_tree(): return
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		if is_instance_valid(_popup) and _popup.visible: _popup.hide()
		else: cancelled.emit()
		return
	if is_instance_valid(_popup) and _popup.visible: return
	for action in ["ui_left", "ui_up", "ui_right", "ui_down"]:
		if not event.is_action_pressed(action): continue
		var current := get_viewport().gui_get_focus_owner()
		get_viewport().set_input_as_handled()
		if not current or not is_ancestor_of(current):
			_choices[_selected].grab_focus()
			return
		var direction := ["ui_left", "ui_up", "ui_right", "ui_down"].find(action)
		var next := current.find_valid_focus_neighbor(direction)
		if next and is_ancestor_of(next): next.grab_focus()
		return


func _apply() -> void:
	# Only the host can dismiss on success. A rejected write leaves the draft intact.
	chosen.emit(_selected, _custom)
