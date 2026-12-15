extends RefCounted

const Style := preload("res://generated/egogui/skin.gd")
const Sleeve := preload("res://generated/egogui/cards/sleeve.gd")
const LIGHT := Color("78e8ff")
const GOLD := Color("ffda82")
const PINK := Color("ff99ad")
const INK := Color("07182bf7")
const FOREGROUND := Color("f5faff")

static func compass_texture() -> Texture2D:
	return Sleeve.get_texture("res://generated/starcity/art/scenes/tide_sleeve.png")

static func panel(parent: Control, edge := LIGHT, pad := 14) -> void:
	var box := Style.panel(INK, 4)
	box.set_content_margin_all(pad)
	box.border_width_top = 3
	box.border_color = edge
	box.shadow_color = Color("010c1cc2")
	box.shadow_size = 12
	box.shadow_offset = Vector2(0, 5)
	parent.add_theme_stylebox_override("panel", box)

static func button(parent: Control, id: String, caption: String, click: Callable, accent := false, height := 49) -> Button:
	var btn := Button.new()
	btn.name = id
	btn.text = caption
	btn.clip_text = true
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	btn.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	btn.custom_minimum_size = Vector2(0, height)
	btn.pressed.connect(click)
	# 行动列表会按已选顺序切换前景色，保持深底供它标记所选候选。
	dress(btn, accent and not id.begins_with("Pick_"), accent)
	parent.add_child(btn)
	return btn

static func dress(btn: Button, primary := false, marked := false) -> void:
	btn.add_theme_font_size_override("font_size", 19 if primary else 18)
	var ink := Color("112135") if primary else FOREGROUND
	var icon := ink if primary else LIGHT
	for state in ["", "hover_", "focus_", "hover_pressed_", "pressed_"]:
		btn.add_theme_color_override("font_" + state + "color", ink)
	for state in ["normal", "hover", "focus", "hover_pressed", "pressed"]:
		btn.add_theme_color_override("icon_" + state + "_color", icon)
	btn.add_theme_color_override("font_disabled_color", Color("9cb5c7"))
	btn.add_theme_color_override("icon_disabled_color", Color("779bad"))
	var fill := Color("ffce68") if primary else Color("174c6e") if marked else Color("081d34ef")
	var line := GOLD if primary or marked else Color("4993b7")
	btn.add_theme_stylebox_override("normal", _surface(fill, line, primary))
	btn.add_theme_stylebox_override("hover", _surface(Color("ffe49b") if primary else Color("105477"), Color.WHITE if primary else LIGHT, primary))
	btn.add_theme_stylebox_override("pressed", _surface(Color("ecac43") if primary else Color("102b49"), line, false))
	btn.add_theme_stylebox_override("disabled", _surface(Color("0b1c2ed9"), Color("314c65"), false))
	var focus := Style.panel(Color.TRANSPARENT, 4)
	focus.skew.x = 0.075
	focus.set_border_width_all(2)
	focus.border_color = Color.WHITE if primary else GOLD
	focus.set_expand_margin_all(2)
	btn.add_theme_stylebox_override("focus", focus)

static func _surface(fill: Color, edge: Color, raised: bool) -> StyleBoxFlat:
	var box := Style.panel(fill, 4)
	box.skew.x = 0.075
	box.set_border_width_all(1)
	box.border_width_bottom = 3 if raised else 1
	box.border_color = edge
	box.content_margin_left = 9
	box.content_margin_right = 9
	box.content_margin_top = 3
	box.content_margin_bottom = 3
	box.shadow_color = Color("020a17a3")
	box.shadow_size = 5 if raised else 3
	box.shadow_offset = Vector2(0, 3)
	return box

static func strip(edge: Color) -> StyleBoxFlat:
	var box := _surface(INK, Color(edge, 0.57), false)
	box.skew.x = 0.29
	box.border_width_bottom = 2
	box.content_margin_left = 15
	box.content_margin_right = 15
	return box

static func scroll(parent: Control) -> VBoxContainer:
	var view := ScrollContainer.new()
	view.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	view.follow_focus = true
	Style.fill(view,true)
	parent.add_child(view)
	var stack := Style.column(view,7)
	Style.fill(stack)
	return stack

static func empty(parent: Node) -> void:
	for child in parent.get_children():
		parent.remove_child(child)
		child.queue_free()
