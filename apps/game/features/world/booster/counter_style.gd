extends RefCounted

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

static func glass(alpha := 0.94) -> StyleBoxFlat:
	var style := Skylight.panel(Color(Palette.deep(),alpha),14)
	style.set_border_width_all(1)
	style.border_color = Color(Palette.glow(),0.55)
	style.shadow_color = Color("0614225c")
	style.shadow_size = 12
	style.shadow_offset = Vector2(0,5)
	return style

static func button(parent: Control, id: String, caption: String, handler: Callable) -> Button:
	var btn := Skylight.button(caption)
	btn.name = id
	btn.custom_minimum_size = Vector2(0,58)
	btn.pressed.connect(handler)
	btn.add_theme_font_size_override("font_size",22)
	btn.add_theme_stylebox_override("focus",Palette.ring())
	parent.add_child(btn)
	paint(btn)
	return btn

static func paint(btn: Button, selected := false, gold := false) -> void:
	var fill := Palette.gold() if gold else Palette.primary() if selected else Palette.deep()
	var ink := Palette.on_gold() if gold else Palette.on_primary() if selected else Color.WHITE
	for state in ["normal","hover","pressed","disabled"]:
		var panel := Skylight.panel(fill,9)
		panel.set_content_margin_all(14)
		panel.content_margin_top = 6
		panel.content_margin_bottom = 6
		panel.set_border_width_all(1)
		panel.border_color = Color(ink,0.24)
		panel.border_width_bottom = 3
		if state == "hover": panel.bg_color = fill.lerp(ink,0.08)
		if state == "pressed": panel.bg_color = fill.lerp(ink,0.16)
		if state == "disabled": panel.bg_color = Palette.night()
		btn.add_theme_stylebox_override(state,panel)
	for state in ["font_color","font_hover_color","font_pressed_color","font_focus_color"]:
		btn.add_theme_color_override(state,ink)
	btn.add_theme_color_override("font_disabled_color",Color("a7bbca"))
