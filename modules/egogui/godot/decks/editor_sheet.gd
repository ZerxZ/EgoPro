extends ColorRect

signal dismissed

const Skylight = preload("res://generated/egogui/skin.gd")
const Ui = preload("editor_style.gd")

var words: Dictionary
var content: VBoxContainer
var body: VBoxContainer
var _panel: PanelContainer
var _back: Button
var restore: Control

func open_sheet(text: Dictionary, title: String, close_id: String) -> void:
	words = text
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	color = Color(Ui.Palette.night(),0.85)
	var center := CenterContainer.new()
	add_child(center)
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_panel = Ui.plate(center,Color(Ui.Palette.deep(),0.99),23)
	body = Skylight.column(_panel,14)
	var bar := Skylight.row(body)
	var heading := Skylight.label(words[title],27,Ui.PAPER)
	Skylight.fill(heading)
	bar.add_child(heading)
	_back = Ui.button(bar,close_id,words["workshop.back"])
	_back.pressed.connect(dismissed.emit)
	focus_back()
	var scroll := ScrollContainer.new()
	Skylight.fill(scroll,true)
	scroll.follow_focus = true
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	body.add_child(scroll)
	content = Skylight.column(scroll,12)
	Skylight.fill(content)
	resized.connect(_fit_sheet)
	_fit_sheet()

func _fit_sheet() -> void:
	_panel.custom_minimum_size = Vector2(minf(size.x-54.0,978.0),minf(size.y-60.0,950.0))

func focus_back() -> void:
	_back.grab_focus.call_deferred()

func close() -> void:
	hide()
	queue_free()
	if is_instance_valid(restore) and restore.is_visible_in_tree(): restore.grab_focus.call_deferred()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or focus_behavior_recursive==Control.FOCUS_BEHAVIOR_DISABLED: return
	if event is InputEventMouseButton and event.pressed and event.button_index==MOUSE_BUTTON_RIGHT:
		get_viewport().set_input_as_handled()
		dismissed.emit()
