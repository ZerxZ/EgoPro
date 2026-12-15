extends RefCounted
## 浅蓝备战页与暗色自选主题共用的选组表面。仅由选组弹窗安装本地主题。

const Palette := preload("../palette.gd")
const Skylight := preload("../skin.gd")


static func dark() -> bool:
	return Palette.paper().get_luminance()<0.65


static func sky() -> Color:
	var tint := Palette.primary()
	if dark(): return Palette.glow()
	return Color.from_hsv(tint.h,minf(0.94,tint.s*2.7),clampf(tint.v*1.1,0.42,0.92))


static func tile() -> Color:
	if dark(): return Palette.paper().lerp(Palette.deep(),0.24)
	return Palette.paper().lerp(Color.WHITE,0.84)


static func warning() -> Color:
	return Color("ffc5ce") if dark() else Color("a0273f")


## 预选与悬停叠加时底色更接近主题色，给小字额外保留对比余量。
static func secondary() -> Color:
	return Palette.muted().lerp(Palette.ink(),0.28)


static func source_ink() -> Color:
	return Palette.accent().lerp(Palette.ink(),0.26)


static func sheet() -> StyleBoxFlat:
	var base := Palette.paper().lerp(Palette.night(),0.42) if dark() else Palette.paper().lerp(sky(),0.068)
	var box := Skylight.panel(base,20)
	box.set_content_margin_all(22)
	box.content_margin_top = 18
	box.content_margin_bottom = 18
	box.shadow_color = Color(Palette.night(),0.28)
	box.shadow_size = 24
	box.shadow_offset = Vector2(0,10)
	return box


static func make_theme(font: Font, emphasis: Font) -> Theme:
	var theme := Theme.new()
	theme.default_font = font
	# 来源筛选沿用 DeckOrigins 的选中状态，只在这棵弹窗子树内换为页签。
	_button(theme,&"WorkshopButton",Color.TRANSPARENT,secondary())
	_button(theme,&"WorkshopActive",Color(sky(),0.09),Palette.ink())
	_button(theme,&"PickerBack",tile(),Palette.ink())
	_button(theme,&"PickerAction",Palette.gold(),Palette.on_gold())
	theme.set_font("font","PickerAction",emphasis)
	theme.set_font("font","WorkshopActive",emphasis)
	theme.set_font_size("font_size","PickerAction",23)
	theme.set_constant("h_separation","PickerAction",12)
	theme.set_constant("icon_max_width","PickerAction",23)
	for part in ["scroll","grabber","grabber_highlight","grabber_pressed"]:
		var color := sky()
		if part=="scroll": color = Color(color,0.08)
		if part=="grabber": color.a = 0.62
		var bar := Skylight.panel(color,5)
		bar.set_content_margin_all(5)
		theme.set_stylebox(part,"VScrollBar",bar)
	return theme


static func _button(theme: Theme, role: StringName, fill: Color, ink: Color) -> void:
	theme.set_type_variation(role,"Button")
	var action := role==&"PickerAction"
	var back := role==&"PickerBack"
	var line := role==&"WorkshopActive"
	for state in ["normal","hover","focus","pressed","hover_pressed","disabled"]:
		var color := secondary() if state=="disabled" else ink
		if not action and not back and state in ["hover","pressed","focus"]: color = Palette.ink()
		theme.set_color("font_color" if state=="normal" else "font_"+state+"_color",role,color)
		theme.set_color("icon_"+state+"_color",role,color)
		if state=="focus":
			var focus := Skylight.panel(Color.TRANSPARENT,9)
			focus.set_border_width_all(2)
			focus.set_expand_margin_all(1)
			focus.border_color = Palette.glow() if dark() else Palette.accent()
			theme.set_stylebox("focus",role,focus)
			continue
		var bg := fill
		if state=="hover": bg = fill.lightened(0.14) if action else fill.blend(Color(sky(),0.10))
		if state in ["pressed","hover_pressed"]: bg = fill.darkened(0.08) if action else fill.blend(Color(sky(),0.19))
		if state=="disabled": bg = Color(Palette.muted(),0.13)
		var box := Skylight.panel(bg,24 if back else 8)
		if line:
			box.border_color = sky()
			box.border_width_bottom = 4
			box.corner_radius_bottom_left = 1
			box.corner_radius_bottom_right = 1
		if action:
			box.content_margin_left = 42
			box.content_margin_right = 42
			box.skew.x = -0.10
			box.corner_radius_top_right = 16
			box.corner_radius_bottom_left = 16
			if state=="normal":
				box.shadow_color = Color(Palette.night(),0.16)
				box.shadow_size = 5
				box.shadow_offset = Vector2(0,3)
		theme.set_stylebox(state,role,box)


static func search(field: LineEdit) -> void:
	field.clear_button_enabled = true
	field.custom_minimum_size.y = 49
	field.add_theme_font_size_override("font_size",20)
	field.add_theme_color_override("font_color",Palette.ink())
	field.add_theme_color_override("font_placeholder_color",secondary())
	field.add_theme_color_override("caret_color",Palette.accent())
	field.add_theme_color_override("clear_button_color",secondary())
	field.add_theme_color_override("selection_color",Color(sky(),0.30))
	field.add_theme_color_override("font_selected_color",Palette.ink())
	var field_box := Skylight.panel(tile(),12)
	field_box.content_margin_left = 46
	field_box.content_margin_right = 14
	field.add_theme_stylebox_override("normal",field_box)
	var focus := Skylight.panel(Color.TRANSPARENT,12)
	focus.border_color = sky()
	focus.set_border_width_all(2)
	field.add_theme_stylebox_override("focus",focus)
	var lens := TextureRect.new()
	lens.texture = preload("picker_search.svg")
	lens.self_modulate = source_ink()
	lens.mouse_filter = Control.MOUSE_FILTER_IGNORE
	field.add_child(lens)
	lens.set_anchors_and_offsets_preset(Control.PRESET_CENTER_LEFT,Control.PRESET_MODE_MINSIZE)
	lens.position.x = 14
