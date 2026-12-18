extends RefCounted

const Palette := preload("res://generated/egogui/palette.gd")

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

static func sheet() -> StyleBoxFlat:
	var box := panel(Palette.paper(), 12)
	box.border_width_top = 4
	box.border_color = Palette.primary()
	box.shadow_color = Color(Palette.night(), 0.28)
	box.shadow_size = 18
	box.shadow_offset = Vector2(0, 7)
	return box

static func button(caption: String, primary: bool = false) -> Button:
	var btn := Button.new()
	btn.text = caption
	btn.custom_minimum_size = Vector2(0, 62)
	btn.add_theme_font_size_override("font_size", 22)
	var base := Palette.primary() if primary else Palette.paper()
	var text := Palette.on_primary() if primary else Palette.ink()
	var tint := Palette.on_primary() if primary else Palette.primary()
	for key in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		var intensity: float = {"normal":0.0, "hover":0.09, "pressed":0.16, "hover_pressed":0.14,"disabled":0.04}[key]
		var color := base.lerp(tint, intensity)
		if key == "disabled": color = Palette.paper().lerp(Palette.ink(),0.05)
		var style := panel(color, 6)
		style.skew = Vector2(-0.085,0)
		style.corner_radius_bottom_right = 2
		style.content_margin_left = 22
		style.content_margin_right = 22
		style.border_width_bottom = 3
		style.border_color = color.lerp(text,0.22)
		style.shadow_color = Color(Palette.night(), 0.12)
		style.shadow_size = 4 if key in ["normal","hover"] else 0
		style.shadow_offset = Vector2(0,2)
		btn.add_theme_stylebox_override(key, style)
	for state in ["font_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color", "font_pressed_color"]:
		btn.add_theme_color_override(state, text)
	btn.add_theme_color_override("font_disabled_color", Palette.muted())
	btn.add_theme_stylebox_override("focus", Palette.ring())
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	return btn

# 白色线框图标跟随同一状态的文字色，不改变彩色卡图或头像。
static func line_icon(btn: Button, texture: Texture2D, width: int) -> void:
	btn.icon = texture
	btn.add_theme_constant_override("icon_max_width", width)
	for state: String in ["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]:
		var key := "font_color" if state == "normal" else "font_" + state + "_color"
		btn.add_theme_color_override("icon_" + state + "_color", btn.get_theme_color(key))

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
