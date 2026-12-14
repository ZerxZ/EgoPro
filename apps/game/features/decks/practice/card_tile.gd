extends Button

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
var _face := Face.new()


func setup(card: Dictionary, compact: bool) -> void:
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	size_flags_horizontal = SIZE_EXPAND_FILL
	size_flags_vertical = SIZE_EXPAND_FILL
	tooltip_text = card.name
	accessibility_name = card.name
	for key in ["normal","hover","pressed"]:
		var color := Color("102d49") if key == "normal" else Color("205273")
		var style := Skylight.panel(color, 9)
		style.set_border_width_all(3)
		style.border_color = Color.TRANSPARENT
		add_theme_stylebox_override(key, style)
	var ring := Skylight.panel(Color.TRANSPARENT, 9)
	ring.border_color = Skylight.SUN
	ring.set_border_width_all(2)
	ring.set_expand_margin_all(2)
	add_theme_stylebox_override("focus", ring)
	add_child(_face)
	_face.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 6)
	_face.setup(card, compact)


func refresh_style() -> void:
	_face.refresh_style()


func set_selected(active: bool) -> void:
	for key in ["normal","hover","pressed"]:
		var style := get_theme_stylebox(key) as StyleBoxFlat
		style.border_color = Color("4fd1ff") if active else Color.TRANSPARENT
		style.bg_color = Color("1e5273") if active or key != "normal" else Color("102d49")
