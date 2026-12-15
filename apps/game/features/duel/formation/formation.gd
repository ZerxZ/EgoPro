extends RefCounted
## 两种备战面共用的纸面、按键与动作。对局中的暗色按钮仍由牌桌管理。
const Palette := preload("res://generated/egogui/palette.gd")
const Style := preload("res://generated/egogui/skin.gd")
const ReturnIcon := preload("res://generated/starcity/art/icons/return_route.svg")
const Finish := preload("res://generated/starcity/art/icons/raceway.svg")
const Emblem := preload("res://generated/starcity/art/icons/faceoff.svg")

static func heavy(control: Control) -> Font:
	return control.get_tree().root.get_meta("card_emphasis",control.get_theme_default_font()) as Font

static func team(rival: bool) -> Color:
	return Color("c6406b") if rival else Color("0675b7")

static func back(button: Button) -> void:
	button.tooltip_text = button.text
	button.accessibility_name = button.text
	button.text = ""
	button.icon = ReturnIcon
	button.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	button.custom_minimum_size = Vector2(78,56)
	paint(button,"back")
	button.add_theme_constant_override("icon_max_width",31)

static func paint(button: Button, role := "tool") -> void:
	var begin := role == "start"
	var tab := role == "tab"
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.add_theme_font_size_override("font_size",32 if begin else (21 if tab else 19))
	button.add_theme_constant_override("h_separation",12 if begin else 8)
	button.add_theme_constant_override("icon_max_width",34 if begin else 24)
	for state: String in ["normal","hover","pressed","hover_pressed","disabled"]:
		var active := tab and state.ends_with("pressed")
		var base := Palette.paper().lerp(Color.WHITE,0.5 if Palette.ink()!=Color.WHITE else 0.02)
		var ink := Palette.ink()
		if begin:
			base = Palette.gold()
			ink = Palette.on_gold()
		elif active or role=="back":
			base = Palette.deep()
			ink = Color.WHITE
		if state.begins_with("hover"): base = base.lerp(Color.WHITE,0.12) if begin else base.lerp(Palette.primary(),0.18)
		if state=="pressed" and not active: base = base.lerp(ink,0.12)
		if state=="disabled":
			base = Palette.paper().lerp(Palette.primary(),0.15)
			ink = Palette.muted()
		var box := Style.panel(base,10 if begin else 7)
		box.skew = Vector2(-0.15,0)
		box.shadow_color = Color(Palette.night(),0.17)
		box.shadow_offset = Vector2(0,4)
		box.shadow_size = 8 if begin else 5
		box.border_width_bottom = 4 if active else 2
		box.border_color = Palette.glow() if active else base.lerp(Palette.deep(),0.14)
		box.content_margin_left = 12
		box.content_margin_right = 12
		button.add_theme_stylebox_override(state,box)
		button.add_theme_color_override("font_color" if state=="normal" else "font_"+state+"_color",ink)
		button.add_theme_color_override("icon_"+state+"_color",Palette.glow() if active else ink)
	var ring := Palette.ring()
	ring.skew = Vector2(-0.15,0)
	ring.border_color = Palette.deep() if begin else Palette.gold()
	button.add_theme_stylebox_override("focus",ring)
	# 浅底聚焦时不可沿用 Godot 默认的白色前景。
	var foreground := Palette.on_gold() if begin else Color.WHITE if role=="back" else Palette.ink()
	button.add_theme_color_override("font_focus_color",foreground)
	button.add_theme_color_override("icon_focus_color",foreground)

static func launch(parent: Control, id: String, caption: String, icon: Texture2D, start: Callable) -> Button:
	var button := Button.new()
	button.name = id
	button.accessibility_name = caption
	button.pressed.connect(start)
	parent.add_child(button)
	paint(button,"start")
	# 图文共用一层固定前景。焦点只改变外框，触摸、悬停或手柄聚焦不改变字色。
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation",13)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	button.add_child(row)
	row.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	row.modulate = Palette.on_gold()
	_symbol(row,icon,33)
	var label := Style.label(caption,31,Color.WHITE)
	label.add_theme_font_override("font",heavy(parent))
	row.add_child(label)
	_symbol(row,Finish,24)
	return button

static func _symbol(parent: Control, graphic: Texture2D, pixels: int) -> void:
	var image := TextureRect.new()
	image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	image.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	image.custom_minimum_size = Vector2(pixels,pixels)
	image.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	image.texture = graphic
	image.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(image)

static func arrive(node: Control, delay := 0.0) -> void:
	if not node.is_inside_tree() or node.get_tree().root.get_meta("reduce_motion",false): return
	if node.has_meta("arrival"):
		var previous: Tween = node.get_meta("arrival")
		if previous and previous.is_valid(): previous.kill()
	node.pivot_offset = node.size * 0.5
	node.scale = Vector2.ONE*0.955
	node.modulate.a = 0.54
	var tween := node.create_tween().set_parallel().set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_OUT)
	node.set_meta("arrival",tween)
	tween.tween_property(node,"scale",Vector2.ONE,0.28).set_delay(delay)
	tween.tween_property(node,"modulate:a",1.0,0.18).set_delay(delay)
