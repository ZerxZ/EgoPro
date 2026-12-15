extends RefCounted

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Sleeve := preload("res://generated/egogui/cards/sleeve.gd")
# 敌我、行动与警告沿用对局语义色。界面容器和操作按钮随玩家主题切换。
const LIGHT := Color("78e8ff")
const GOLD := Color("ffda82")
const PINK := Color("ff99ad")
const INK := Color("07182bf7")
const FOREGROUND := Color("f5faff")

static func compass_texture() -> Texture2D:
	return Sleeve.get_texture("res://generated/starcity/art/scenes/tide_sleeve.png")

static func panel(parent: Control, edge := Color.TRANSPARENT, pad := 14) -> void:
	var box := Style.panel(Color(Palette.night(), 0.97), 8)
	box.set_content_margin_all(pad)
	box.border_width_top = 3
	box.border_color = Palette.glow() if edge == Color.TRANSPARENT else edge
	box.shadow_color = Color(Palette.night().darkened(0.55), 0.76)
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
	var glow := Palette.glow()
	var gold := Palette.gold()
	var deep := Palette.deep()
	var night := Palette.night()
	var ink := Palette.on_gold() if primary else FOREGROUND
	var icon := ink if primary else glow
	for state in ["", "hover_", "focus_", "hover_pressed_", "pressed_"]:
		btn.add_theme_color_override("font_" + state + "color", ink)
	for state in ["normal", "hover", "focus", "hover_pressed", "pressed"]:
		btn.add_theme_color_override("icon_" + state + "_color", icon)
	btn.add_theme_color_override("font_disabled_color", Color("9cb5c7"))
	btn.add_theme_color_override("icon_disabled_color", Color("779bad"))
	var fill := gold if primary else deep.lerp(glow,0.12) if marked else Color(deep,0.95)
	var line := gold.darkened(0.23) if primary else gold if marked else Color(glow,0.55)
	btn.add_theme_stylebox_override("normal", _surface(fill, line, primary))
	var hover := gold.lightened(0.18) if primary else deep.lerp(glow,0.18)
	btn.add_theme_stylebox_override("hover", _surface(hover, Color.WHITE if primary else glow, primary))
	var pressed := _surface(gold.darkened(0.07) if primary else night, line, false)
	btn.add_theme_stylebox_override("pressed", pressed)
	btn.add_theme_stylebox_override("hover_pressed", pressed)
	btn.add_theme_stylebox_override("disabled", _surface(Color(night,0.85), Color(glow,0.17), false))
	btn.add_theme_stylebox_override("focus", Palette.ring())

static func mode_button(caption: String) -> Button:
	var btn := Button.new()
	btn.text = caption
	btn.custom_minimum_size.y = 62
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	dress(btn)
	btn.add_theme_font_size_override("font_size",22)
	for state in ["pressed","hover_pressed"]:
		var fill := Palette.gold() if state=="pressed" else Palette.gold().lightened(0.18)
		btn.add_theme_stylebox_override(state,_surface(fill,fill.darkened(0.23),true))
		btn.add_theme_color_override("font_"+state+"_color",Palette.on_gold())
		btn.add_theme_color_override("icon_"+state+"_color",Palette.on_gold())
	return btn

static func _surface(fill: Color, edge: Color, raised: bool) -> StyleBoxFlat:
	var box := Style.panel(fill, 5)
	box.skew.x = -0.10
	box.set_border_width_all(1)
	box.border_width_bottom = 2 if raised else 1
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
	var box := _surface(Color(Palette.night(),0.97), Color(edge, 0.57), false)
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
