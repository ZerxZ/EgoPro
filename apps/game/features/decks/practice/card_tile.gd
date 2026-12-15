extends Button

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
var _face := Face.new()
var _number: Label


func setup(card: Dictionary, compact: bool) -> void:
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	size_flags_horizontal = SIZE_EXPAND_FILL
	size_flags_vertical = SIZE_EXPAND_FILL
	tooltip_text = card.name
	accessibility_name = card.name
	for key in ["normal","hover","pressed"]:
		var color := Palette.deep() if key == "normal" else Palette.deep().lerp(Palette.glow(),0.17)
		var style := Skylight.panel(color, 9)
		style.set_border_width_all(3)
		style.border_color = Color.TRANSPARENT
		add_theme_stylebox_override(key, style)
	var ring := Skylight.panel(Color.TRANSPARENT, 9)
	ring.border_color = Palette.gold()
	ring.set_border_width_all(2)
	ring.set_expand_margin_all(2)
	add_theme_stylebox_override("focus", ring)
	add_child(_face)
	_face.set_anchors_and_offsets_preset(PRESET_FULL_RECT, PRESET_MODE_MINSIZE, 6)
	# 外部卡只为选中卡读取原图，手牌和额外区也共用缩图。
	_face.setup(card, compact or card.get("external",false))
	if card.get("missing",false):
		var number := Skylight.label(card.name,16,Skylight.SUN)
		number.mouse_filter = MOUSE_FILTER_IGNORE
		var strip := Skylight.panel(Color("071930f5"),5)
		strip.set_content_margin_all(5)
		number.add_theme_stylebox_override("normal",strip)
		add_child(number)
		_number = number
		number.set_anchors_and_offsets_preset(PRESET_CENTER,PRESET_MODE_MINSIZE)


func restore_card(card: Dictionary) -> void:
	if _number:
		_number.queue_free()
		_number = null
	tooltip_text = card.name
	accessibility_name = card.name
	_face.setup(card,true)


func refresh_style() -> void:
	_face.refresh_style()


func set_selected(active: bool) -> void:
	for key in ["normal","hover","pressed"]:
		var style := get_theme_stylebox(key) as StyleBoxFlat
		style.border_color = Palette.glow() if active else Color.TRANSPARENT
		style.bg_color = Palette.deep().lerp(Palette.glow(),0.17) if active or key != "normal" else Palette.deep()
