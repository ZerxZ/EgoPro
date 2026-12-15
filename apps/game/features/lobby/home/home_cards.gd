extends RefCounted

const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Arrow := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Compass := preload("res://generated/starcity/art/icons/compass.svg")

static func story(canvas: Control, id: String, title: String, hint: String, play: Callable) -> Button:
	var btn := _card(canvas,id,title,hint,play,Palette.primary())
	var icon := _image(btn, Compass, Color(Palette.on_primary(),0.13))
	icon.set_anchors_preset(Control.PRESET_CENTER_RIGHT)
	icon.offset_left = -133
	icon.offset_right = -33
	icon.offset_top = -50
	icon.offset_bottom = 50
	var heading := _caption(btn,title,38,Palette.on_primary(),28,8)
	heading.add_theme_font_override("font",canvas.get_tree().root.get_meta("card_heading"))
	_caption(btn,hint,19,Palette.on_primary(),31,68)
	_chevron(btn,Palette.on_primary())
	return btn

static func chapter(canvas: Control, title: String, hint: String, picture: String, open: Callable) -> void:
	var btn := _card(canvas,"Chapter",title,hint,open,Palette.night())
	var art := _image(btn,load(picture),Color.WHITE)
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var gradient := GradientTexture2D.new()
	gradient.gradient = Gradient.new()
	gradient.gradient.offsets = PackedFloat32Array([0.0,0.5,1.0])
	gradient.gradient.colors = PackedColorArray([Palette.night(),Color(Palette.deep(),0.8),Color(Palette.deep(),0.16)])
	var shade := _image(btn,gradient,Color.WHITE)
	shade.stretch_mode = TextureRect.STRETCH_SCALE
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_caption(btn,title,28,Palette.gold(),24,13)
	_caption(btn,hint,19,Color.WHITE,24,58)
	_chevron(btn,Color.WHITE)

static func greeting(canvas: Control, title: String, line: String, talk: Callable) -> Button:
	var btn := _card(canvas,"Greet",title,line,talk,Color(Palette.paper(),0.95))
	var heading := _caption(btn,title,20,Palette.accent(),24,12)
	heading.add_theme_font_override("font",canvas.get_tree().root.get_meta("card_heading"))
	var text := _caption(btn,line,22,Palette.ink(),24,48)
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.max_lines_visible = 2
	text.offset_bottom = 119
	text.offset_right = -34
	_chevron(btn,Palette.accent())
	if not canvas.get_tree().root.get_meta("reduce_motion",false):
		btn.modulate.a = 0.0
		btn.create_tween().tween_property(btn,"modulate:a",1.0,0.18)
	return btn

static func _card(canvas: Control, id: String, title: String, hint: String, action: Callable, bg: Color) -> Button:
	var btn := Button.new()
	btn.name = id
	btn.clip_contents = true
	btn.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	btn.accessibility_name = title
	btn.tooltip_text = title + "   " + hint
	btn.pressed.connect(action)
	canvas.add_child(btn)
	for key in ["normal","hover","pressed"]:
		var panel := Style.panel(bg, 8)
		panel.shadow_size = 12
		panel.shadow_color = Color(Palette.night(),0.23)
		panel.shadow_offset = Vector2(0,4)
		panel.skew = Vector2(-0.09,0)
		panel.border_color = Palette.gold() if id != "Greet" else Palette.primary()
		panel.border_width_left = 6
		if key != "normal":
			panel.set_border_width_all(3)
			panel.bg_color = bg.lightened(0.06) if key == "hover" else bg.darkened(0.08)
		btn.add_theme_stylebox_override(key,panel)
	btn.add_theme_stylebox_override("focus",Palette.ring())
	return btn

static func _caption(btn: Button, title: String, pt: int, color: Color, x: int, y: int) -> Label:
	var label := Style.label(title,pt,color)
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.clip_text = true
	btn.add_child(label)
	label.set_anchors_preset(Control.PRESET_TOP_WIDE)
	label.offset_left = x
	label.offset_right = -45
	label.offset_top = y
	label.offset_bottom = y+pt*1.5
	return label

static func _image(btn: Button, picture: Texture2D, color: Color) -> TextureRect:
	var rect := TextureRect.new()
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rect.texture = picture
	rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	rect.modulate = color
	btn.add_child(rect)
	return rect

static func _chevron(btn: Button, color: Color) -> void:
	var icon := _image(btn,Arrow,color)
	icon.set_anchors_preset(Control.PRESET_CENTER_RIGHT)
	icon.offset_left = -41
	icon.offset_right = -9
	icon.offset_top = -16
	icon.offset_bottom = 16
