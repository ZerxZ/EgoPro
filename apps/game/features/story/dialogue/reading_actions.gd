extends RefCounted

const Palette := preload("res://generated/egogui/palette.gd")
## 阅读快捷键保留原生 Button、焦点和辅助朗读，仅在需要决定去向时强调主操作。
const Style := preload("res://generated/egogui/skin.gd")
const Back := preload("res://generated/starcity/art/icons/return_route.svg")
const Arrow := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Play := preload("res://generated/starcity/art/icons/play.svg")
const Pause := preload("res://generated/starcity/art/icons/pause.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")
const Skip := preload("res://generated/starcity/art/icons/skip-forward.svg")
const Fast := preload("res://generated/starcity/art/icons/fast-forward.svg")

static func decorate(button: Button, icon: Texture2D, primary := false) -> void:
	button.accessibility_name = button.text
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.icon = icon
	button.custom_minimum_size = Vector2(0,58)
	button.add_theme_constant_override("icon_max_width",24 if primary else 21)
	button.add_theme_constant_override("h_separation",15 if primary else 8)
	button.add_theme_font_size_override("font_size",24 if primary else 20)
	if primary:
		button.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		button.add_theme_font_override("font",button.get_tree().root.get_meta("card_emphasis"))
	for state: String in ["normal","hover","pressed","hover_pressed","focus"]:
		var active := state != "normal"
		var ink := Color.WHITE if active else Color("bed4e6")
		var chip := Style.panel(Color(Palette.glow(),.11 if active else 0),8)
		chip.set_content_margin_all(0)
		chip.content_margin_left = 22 if primary else 12
		chip.content_margin_right = chip.content_margin_left
		if primary:
			chip.bg_color = Palette.glow().lerp(Color.WHITE,.54 if active else .28)
			chip.skew = Vector2(-.085,0)
			ink = Palette.night()
		if state == "focus":
			chip.bg_color = Color.TRANSPARENT
			chip.border_color = Color(Palette.glow(),.68)
			chip.border_width_bottom = 2
			chip.expand_margin_bottom = 4
		elif state.ends_with("pressed") and not primary:
			ink = Palette.glow()
		button.add_theme_stylebox_override(state,chip)
		var prefix := "" if state == "normal" else state+"_"
		button.add_theme_color_override("font_"+prefix+"color",ink)
		button.add_theme_color_override("icon_"+state+"_color",ink)

static func header(button: Button) -> void:
	button.custom_minimum_size = Vector2(124,52)
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.add_theme_font_override("font",button.get_tree().root.get_meta("card_emphasis"))
	button.add_theme_font_size_override("font_size",22)
	for state: String in ["normal","hover","pressed","hover_pressed","focus"]:
		var enabled := state.ends_with("pressed")
		var base := Palette.gold() if enabled else Palette.paper()
		var ink := Palette.on_gold() if enabled else Palette.ink()
		var face := Style.panel(base,5)
		face.skew = Vector2(-.15,0)
		face.content_margin_left = 20
		face.content_margin_right = 20
		face.shadow_color = Color(Palette.night(),.26)
		face.shadow_size = 5
		face.shadow_offset.y = 3
		if state.begins_with("hover"):
			face.border_width_bottom = 3
			face.border_color = Palette.primary()
		if state == "focus":
			face.bg_color = Color.TRANSPARENT
			face.shadow_size = 0
			face.border_color = Palette.glow()
			face.set_border_width_all(2)
			face.set_expand_margin_all(2)
		button.add_theme_stylebox_override(state,face)
		var prefix := "" if state == "normal" else state+"_"
		button.add_theme_color_override("font_"+prefix+"color",ink)
		button.add_theme_color_override("icon_"+state+"_color",ink)
	button.add_theme_constant_override("icon_max_width",21)
	button.add_theme_constant_override("h_separation",9)

static func auto_state(button: Button, words: Dictionary, enabled: bool) -> void:
	button.accessibility_name = words["dialogue.auto_on" if enabled else "dialogue.auto"]
	button.icon = Pause if enabled else Play

static func arrow_only(button: Button) -> void:
	button.tooltip_text = button.text
	button.accessibility_name = button.text
	button.text = ""
	button.custom_minimum_size = Vector2(68,55)
	var empty := StyleBoxEmpty.new()
	for state in ["normal","disabled","focus"]:
		button.add_theme_stylebox_override(state,empty)
	button.add_theme_stylebox_override("hover",Style.panel(Color("65d9ff29"),8))
	button.add_theme_stylebox_override("pressed",Style.panel(Color("65d9ff55"),8))
	var glyph := TextureRect.new()
	glyph.mouse_filter = Control.MOUSE_FILTER_IGNORE
	glyph.texture = preload("continue.svg")
	glyph.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	glyph.size = Vector2(24,24)
	glyph.pivot_offset = glyph.size*.5
	button.add_child(glyph)
	glyph.set_anchors_and_offsets_preset(Control.PRESET_CENTER,Control.PRESET_MODE_KEEP_SIZE)
	glyph.self_modulate = Palette.glow()
	button.focus_entered.connect(func(): glyph.self_modulate = Palette.glow())
	button.focus_exited.connect(func(): glyph.self_modulate = Color("8baabf"))
	if button.get_tree().root.get_meta("reduce_motion",false): return
	var wave := glyph.create_tween().set_loops().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	var rest := glyph.offset_top
	var float_arrow := func(y: float) -> void:
		glyph.offset_top = y
		glyph.offset_bottom = y+24
	wave.tween_method(float_arrow,rest,rest+5,0.64)
	wave.tween_method(float_arrow,rest+5,rest,0.64)
