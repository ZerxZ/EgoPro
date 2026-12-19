extends Control

## 阅读工具独占展开期间的输入。收起时不重发同一次点击给台词层。
signal opened(value: bool)
signal automatic(value: bool)
signal chosen(verb: String)

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Actions := preload("reading_actions.gd")
var _bar := HBoxContainer.new()
var _trigger := Button.new()
var _outside := Button.new()
var _panel := PanelContainer.new()
var _items: VBoxContainer

func setup(words: Dictionary, final: bool, playing: bool) -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_outside)
	_outside.flat = true
	_outside.focus_mode = FOCUS_NONE
	_outside.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for state in ["normal","hover","pressed"]:
		_outside.add_theme_stylebox_override(state,StyleBoxEmpty.new())
	_outside.hide()
	_outside.pressed.connect(close)
	add_child(_bar)
	_bar.add_theme_constant_override("separation",13)
	_bar.alignment = BoxContainer.ALIGNMENT_END
	_bar.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_bar.grow_horizontal = GROW_DIRECTION_BEGIN
	_bar.offset_top = 23
	_bar.offset_bottom = 23
	_bar.offset_right = -46
	_bar.offset_left = -46
	if not final:
		var auto_button := Button.new()
		auto_button.name = "AutoPlay"
		auto_button.text = words["dialogue.auto"]
		auto_button.toggle_mode = true
		auto_button.button_pressed = playing
		_bar.add_child(auto_button)
		Actions.header(auto_button)
		Actions.auto_state(auto_button,words,playing)
		auto_button.toggled.connect(func(enabled: bool) -> void:
			Actions.auto_state(auto_button,words,enabled)
			automatic.emit(enabled)
		)
	_trigger.name = "Menu"
	_trigger.icon = preload("res://generated/starcity/art/icons/menu.svg")
	_trigger.text = words["dialogue.menu"]
	_bar.add_child(_trigger)
	Actions.header(_trigger)
	_trigger.hide()
	_trigger.pressed.connect(_toggle)
	add_child(_panel)
	_panel.set_anchors_and_offsets_preset(PRESET_TOP_RIGHT)
	_panel.grow_horizontal = GROW_DIRECTION_BEGIN
	_panel.offset_right = -42
	_panel.offset_left = -42
	_panel.offset_top = 87
	_panel.offset_bottom = 87
	_panel.add_theme_stylebox_override("panel",Style.panel(Color(Palette.night(),.96),10))
	_items = Style.column(Style.pad(_panel,10,8),3)
	_panel.hide()

func note(text: String) -> void:
	var hint := Style.label(text,19,Palette.glow())
	hint.name = "ListeningNote"
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_items.add_child(hint)

func option(key: String, label: String, icon: Texture2D, verb: String) -> void:
	_trigger.show()
	var button := Button.new()
	button.name = key
	button.text = label
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	_items.add_child(button)
	Actions.decorate(button,icon)
	button.custom_minimum_size.x = 195
	button.pressed.connect(func() -> void:
		close()
		chosen.emit(verb)
	)

func _toggle() -> void:
	if close(): return
	_panel.show()
	_outside.show()
	opened.emit(true)
	_items.get_child(0).grab_focus()

func close() -> bool:
	if not _panel.visible: return false
	_panel.hide()
	_outside.hide()
	opened.emit(false)
	_trigger.grab_focus()
	return true

func restore_focus() -> void:
	_trigger.grab_focus()
