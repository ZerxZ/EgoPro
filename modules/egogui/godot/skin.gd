extends RefCounted

const INK := Color("193653")
const BLUE := Color("075f9d")
const FOG := Color("e4f4fb")
const DIM := Color("42617c")
const SUN := Color("ffe07c")

static func panel(color: Color = Color("f5fbffed"), radius: int = 16) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = color
	box.set_corner_radius_all(radius)
	box.anti_aliasing = true
	return box

static func label(caption: String, size: int = 24, color: Color = INK) -> Label:
	var item := Label.new()
	item.text = caption
	item.add_theme_font_size_override("font_size", size)
	item.add_theme_color_override("font_color", color)
	item.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	item.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return item

static func button(caption: String, primary: bool = false) -> Button:
	var btn := Button.new()
	btn.text = caption
	btn.custom_minimum_size = Vector2(0, 62)
	btn.add_theme_font_size_override("font_size", 22)
	for key in ["normal", "hover", "pressed", "disabled"]:
		var color: Color = {
			"normal": BLUE if primary else Color("f3fbff"),
			"hover": Color("147cb7") if primary else Color("cfecff"),
			"pressed": Color("104874") if primary else Color("b7dcee"),
			"disabled": Color("dae6ed")
		}[key]
		var style := panel(color, 11)
		style.corner_radius_bottom_right = 3
		style.content_margin_left = 22
		style.content_margin_right = 22
		style.border_width_bottom = 3
		style.border_color = Color("08426a") if primary else Color("abc6d9")
		btn.add_theme_stylebox_override(key, style)
	for state in ["font_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color", "font_pressed_color"]:
		btn.add_theme_color_override(state, Color.WHITE if primary else INK)
	btn.add_theme_color_override("font_disabled_color", DIM)
	var ring := panel(Color.TRANSPARENT, 12)
	ring.set_border_width_all(3)
	ring.border_color = Color("ffc950")
	ring.set_expand_margin_all(3)
	btn.add_theme_stylebox_override("focus", ring)
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	return btn

static func pad(parent: Control, horizontal: int, vertical: int) -> MarginContainer:
	var node := MarginContainer.new()
	for side in ["left","right","top","bottom"]:
		node.add_theme_constant_override("margin_" + side, horizontal if side in ["left","right"] else vertical)
	parent.add_child(node)
	return node

static func column(parent: Control, gap: int = 12) -> VBoxContainer:
	var node := VBoxContainer.new()
	node.add_theme_constant_override("separation", gap)
	parent.add_child(node)
	return node

static func row(parent: Control, gap: int = 12) -> HBoxContainer:
	var node := HBoxContainer.new()
	node.add_theme_constant_override("separation", gap)
	parent.add_child(node)
	return node

static func fill(node: Control, vertical := false) -> void:
	if vertical:
		node.size_flags_vertical = Control.SIZE_EXPAND_FILL
	else:
		node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
