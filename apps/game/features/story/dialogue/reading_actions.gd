extends RefCounted

const Palette := preload("res://generated/egogui/palette.gd")
## 阅读快捷键保留原生 Button、焦点和辅助朗读，斜切只用于背景。
const Style := preload("res://generated/egogui/skin.gd")
const Arrow := preload("res://generated/starcity/art/icons/chevron-right.svg")
const Play := preload("res://generated/starcity/art/icons/play.svg")
const Pause := preload("res://generated/starcity/art/icons/pause.svg")
const Book := preload("res://generated/starcity/art/icons/book-open.svg")
const Skip := preload("res://generated/starcity/art/icons/skip-forward.svg")
const Fast := preload("res://generated/starcity/art/icons/fast-forward.svg")

static func decorate(button: Button, icon: Texture2D = null, accent := false, compact := false) -> void:
	button.accessibility_name = button.text
	button.tooltip_text = button.text
	button.icon = icon
	button.custom_minimum_size = Vector2(63 if compact else 110,51)
	if compact: button.text = ""
	button.add_theme_constant_override("icon_max_width",24)
	button.add_theme_constant_override("h_separation",7)
	button.add_theme_font_size_override("font_size",21)
	button.add_theme_font_override("font",button.get_tree().root.get_meta("card_emphasis"))
	var colors := {
		"normal":Palette.gold() if accent else Color(Palette.paper(),0.97),
		"hover":Palette.gold().lightened(0.1) if accent else Palette.paper().lerp(Palette.primary(),0.18),
		"pressed":Palette.deep(),
		"hover_pressed":Palette.deep().lightened(0.05)
	}
	for state: String in colors:
		var chip := Style.panel(colors[state],5)
		chip.skew = Vector2(-0.19,0)
		chip.set_content_margin_all(0)
		chip.content_margin_left = 16
		chip.content_margin_right = 16
		chip.shadow_color = Color("04182955")
		chip.shadow_size = 5
		chip.shadow_offset = Vector2(1,3)
		chip.border_width_bottom = 2
		chip.border_color = Color("052b481f")
		button.add_theme_stylebox_override(state,chip)
		var ink := Color.WHITE if state.ends_with("pressed") else (Palette.on_gold() if accent else Palette.ink())
		var prefix := "" if state=="normal" else state+"_"
		button.add_theme_color_override("font_"+prefix+"color",ink)
		button.add_theme_color_override("icon_"+state+"_color",ink)
	button.add_theme_color_override("font_focus_color",(Palette.on_gold() if accent else Palette.ink()))
	button.add_theme_color_override("icon_focus_color",(Palette.on_gold() if accent else Palette.ink()))
	var focus := Style.panel(Color.TRANSPARENT,6)
	focus.skew = Vector2(-0.19,0)
	focus.border_color = Palette.glow()
	focus.set_border_width_all(3)
	focus.set_expand_margin_all(3)
	button.add_theme_stylebox_override("focus",focus)

static func auto_state(button: Button, words: Dictionary, enabled: bool) -> void:
	button.text = words["dialogue.auto_on" if enabled else "dialogue.auto"]
	button.accessibility_name = button.text
	button.tooltip_text = button.text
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
	glyph.texture = Arrow
	glyph.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	glyph.size = Vector2(42,42)
	glyph.pivot_offset = glyph.size*.5
	glyph.rotation = PI*.5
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
		glyph.offset_bottom = y+42
	wave.tween_method(float_arrow,rest,rest+5,0.64)
	wave.tween_method(float_arrow,rest+5,rest,0.64)
