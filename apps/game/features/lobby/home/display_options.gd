extends CenterContainer

signal chosen(values: Dictionary)
signal cancelled

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Mark := preload("res://generated/starcity/art/icons/star.svg")

var _words: Dictionary
var _preset: String
var _full: bool
var _choices: Dictionary[String, Button] = {}
var _focus: Array[Button] = []
var _hint: Label


static func dimensions(pixels: Vector2i) -> String:
	return "%d × %d" % [pixels.x, pixels.y]


static func caption(window: Window, words: Dictionary) -> String:
	var mode: String = words["home.fullscreen"] if _fullscreen(window) else dimensions(window.size)
	return words["display.current"].format({"mode":mode})


static func _fullscreen(window: Window) -> bool:
	return window.mode in [Window.MODE_FULLSCREEN, Window.MODE_EXCLUSIVE_FULLSCREEN]


static func _pixels(preset: String) -> Vector2i:
	var parts := preset.split("x")
	return Vector2i(int(parts[0]), int(parts[1]))


static func _landscape(window: Window) -> void:
	# 竖置显示器全屏或系统强制分屏时，保持横向画布。
	var aspect := Window.CONTENT_SCALE_ASPECT_KEEP if window.size.y >= window.size.x else Window.CONTENT_SCALE_ASPECT_EXPAND
	if window.content_scale_aspect != aspect:
		window.content_scale_aspect = aspect


static func apply_window(window: Window, display: Dictionary) -> void:
	if DisplayServer.get_name() == "headless": return
	if display.has("restore_window"):
		# 首次载入只调整项目默认窗口。保留启动器指定的尺寸、全屏模式和热载时的位置。
		var resize := _landscape.bind(window)
		if window.size_changed.is_connected(resize): return
		window.size_changed.connect(resize)
		_landscape(window)
		var initial := Vector2i(ProjectSettings.get_setting("display/window/size/window_width_override"),
			ProjectSettings.get_setting("display/window/size/window_height_override"))
		if not display.restore_window or window.mode != Window.MODE_WINDOWED or window.size != initial: return
	if OS.has_feature("mobile"): return
	if display.fullscreen:
		window.mode = Window.MODE_FULLSCREEN
		return
	var bounds := DisplayServer.screen_get_usable_rect(window.current_screen)
	if not bounds.has_area(): return
	if window.mode != Window.MODE_WINDOWED:
		window.mode = Window.MODE_WINDOWED
		await window.get_tree().process_frame
	# 用客户区外的实际边框和标题栏预留空间，档案中仍保留原始选择。
	var frame := window.get_size_with_decorations() - window.size
	var space := (bounds.size - frame).max(Vector2i.ONE)
	var requested := _pixels(display.window_preset)
	var ratio := Vector2(space) / Vector2(requested)
	window.size = Vector2i(Vector2(requested) * minf(1.0, minf(ratio.x, ratio.y)))
	var inset := window.position - window.get_position_with_decorations()
	window.position = bounds.get_center() - Vector2i(Vector2(window.get_size_with_decorations()) * 0.5) + inset


func setup(words: Dictionary) -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_words = words
	var window := get_window()
	_full = _fullscreen(window)
	_preset = window.get_meta("window_preset")
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel",Style.sheet())
	add_child(panel)
	var body := Style.column(Style.pad(panel, 34, 28), 16)
	body.custom_minimum_size.x = 728
	body.add_child(Style.label(words["display.title"], 34, Palette.ink()))
	var screen_size := dimensions(DisplayServer.screen_get_size(window.current_screen))
	_choice(body, "", words["home.fullscreen"] + "     ·     " + screen_size)
	_grid(body, words["display.desktop"], window.get_meta("desktop_windows"))
	_grid(body, words["display.phone"], window.get_meta("phone_windows"))
	_hint = Style.label("", 20, Palette.muted())
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	body.add_child(_hint)
	var actions := Style.row(body, 16)
	var cancel := _button(actions, "DisplayCancel", words["common.cancel"], cancelled.emit)
	cancel.custom_minimum_size.x = 220
	Style.fill(_button(actions, "DisplayApply", words["display.apply"], _apply, true))
	for i in _focus.size():
		_focus[i].focus_previous = _focus[i].get_path_to(_focus[i - 1])
		_focus[i].focus_next = _focus[i].get_path_to(_focus[(i + 1) % _focus.size()])
	var selected := "" if _full else _preset
	_select(selected)
	_choices[selected].grab_focus.call_deferred()


func _button(parent: Control, id: String, text: String, action: Callable, primary := false) -> Button:
	var button := Style.button(text, primary)
	button.name = id
	button.pressed.connect(action)
	parent.add_child(button)
	_focus.append(button)
	return button


func _grid(body: Control, title: String, presets: PackedStringArray) -> void:
	body.add_child(Style.label(title, 23, Palette.ink()))
	var grid := GridContainer.new()
	grid.columns = 3
	grid.add_theme_constant_override("h_separation", 14)
	grid.add_theme_constant_override("v_separation", 12)
	body.add_child(grid)
	for id in presets:
		_choice(grid, id, dimensions(_pixels(id)))


func _choice(parent: Control, id: String, text: String) -> void:
	var button := _button(parent, "Fullscreen" if id == "" else "Window" + id, text, _select.bind(id))
	button.toggle_mode = true
	button.add_theme_color_override("icon_focus_color", Palette.accent())
	Style.fill(button)
	_choices[id] = button
	for state in ["pressed", "hover_pressed"]:
		var box := button.get_theme_stylebox(state).duplicate() as StyleBoxFlat
		box.set_border_width_all(3)
		box.border_color = Palette.accent()
		button.add_theme_stylebox_override(state, box)
		button.add_theme_color_override("icon_" + state + "_color", Palette.accent())


func _select(id: String) -> void:
	_full = id == ""
	if not _full: _preset = id
	for key in _choices:
		var button := _choices[key]
		button.set_pressed_no_signal(key == id)
		button.icon = Mark if key == id else null
	_hint.text = _words["display.native" if _full else "display.fit"]


func _input(event: InputEvent) -> void:
	if not is_visible_in_tree(): return
	for action in ["ui_left", "ui_up", "ui_right", "ui_down"]:
		if not event.is_action_pressed(action): continue
		get_viewport().set_input_as_handled()
		var current := get_viewport().gui_get_focus_owner()
		if not current or not is_ancestor_of(current):
			_choices["" if _full else _preset].grab_focus()
			return
		var next := current.find_valid_focus_neighbor(["ui_left", "ui_up", "ui_right", "ui_down"].find(action))
		if next and is_ancestor_of(next): next.grab_focus()
		return


func _apply() -> void:
	# 只有宿主成功写入显示偏好后才调整窗口，失败时保留选择。
	chosen.emit({"window_preset":_preset, "fullscreen":_full})
