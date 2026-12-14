extends ColorRect

signal closed
var _close: Button

func show_art(texture: Texture2D, caption: String) -> void:
	color = Color("030a15fb")
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var art := TextureRect.new()
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	art.mouse_filter = MOUSE_FILTER_IGNORE
	art.texture = texture
	add_child(art)
	art.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	art.offset_bottom = -90
	_close = preload("res://generated/egogui/skin.gd").button(caption,true)
	_close.name = "ReturnToCard"
	add_child(_close)
	_close.set_anchors_and_offsets_preset(PRESET_CENTER_BOTTOM)
	_close.offset_left = -158
	_close.offset_right = 158
	_close.offset_bottom = -16
	_close.offset_top = -80
	_close.pressed.connect(closed.emit)
	_close.focus_next = _close.get_path_to(_close)
	_close.focus_previous = _close.focus_next
	_close.grab_focus.call_deferred()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index==MOUSE_BUTTON_LEFT:
		accept_event()
		closed.emit()
