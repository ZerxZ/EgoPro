extends Control

## 场景图就是按钮的缩略图，显示顺序固定。当前地点不是另一个可点击的入口。
const Style := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const View := preload("room_view.gd")
const ICONS := "res://generated/starcity/art/icons/"
var _left := VBoxContainer.new()
var _right := VBoxContainer.new()

func setup() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE
	for side: VBoxContainer in [_left,_right]:
		add_child(side)
		side.mouse_filter = MOUSE_FILTER_IGNORE
		side.add_theme_constant_override("separation",12 if side == _left else 9)
		side.minimum_size_changed.connect(_layout)
	resized.connect(_layout)

func action(key: String, title: String, icon: String, activate: Callable) -> Button:
	var button := _button(_left,key,title,activate)
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	button.text = title
	button.icon = load(ICONS+icon+".svg")
	button.add_theme_color_override("icon_normal_color",Palette.accent())
	button.add_theme_constant_override("icon_max_width",31)
	button.add_theme_constant_override("h_separation",18)
	button.add_theme_font_size_override("font_size",22 if title.length() > 7 else 25)
	button.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	button.tooltip_text = title if title.length() > 8 else ""
	return button

func room(id: String, title: String, current: bool, activate: Callable, design := {}) -> void:
	var button := _button(_right,"Move_"+id,title,activate,current)
	var row := Style.row(button,13)
	row.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	row.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	row.offset_left = 7
	row.offset_top = 6
	row.offset_bottom = -6
	row.offset_right = -11
	var photo := TextureRect.new()
	photo.texture = View.picture(id,design)
	photo.custom_minimum_size.x = 94
	photo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	photo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	row.add_child(photo)
	View.decorate(photo,design)
	if title.length() > 4: button.tooltip_text = title
	if id.begins_with("bedroom") and design.get("title",""):
		var number := id.trim_prefix("bedroom")
		var marker := Style.label(number if number else "1",17,Color.WHITE)
		marker.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		marker.custom_minimum_size = Vector2(26,26)
		marker.add_theme_stylebox_override("normal",Style.panel(Color(Palette.night(),.82),4))
		photo.add_child(marker)
	var label := Style.label(title,23,Palette.on_gold() if current else Palette.ink())
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Style.fill(label)
	row.add_child(label)

func outside(title: String, activate: Callable) -> void:
	var button := _button(_right,"ExploreDistrict",title,activate,false,true)
	button.icon = preload("res://generated/starcity/art/icons/compass.svg")
	button.add_theme_constant_override("icon_max_width",29)
	button.add_theme_constant_override("h_separation",16)
	button.text = title
	button.add_theme_font_size_override("font_size",27)

static func _button(parent: Control, key: String, title: String, activate: Callable, current := false, exit := false) -> Button:
	var item := Button.new()
	item.name = key
	item.custom_minimum_size.y = 76 if exit else 71
	item.accessibility_name = title
	item.disabled = current
	if not current:
		item.pressed.connect(activate)
		item.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	parent.add_child(item)
	style_button(item,current,exit)
	return item

static func style_button(item: Button, current := false, exit := false) -> void:
	item.add_theme_font_override("font",item.get_tree().root.get_meta("card_emphasis"))
	var ink := Palette.on_gold() if current else (Palette.on_primary() if exit else Palette.ink())
	for state: String in ["normal","hover","pressed","disabled","focus"]:
		var base := Palette.gold() if current else (Palette.primary() if exit else Palette.paper())
		var color := Color(base,.95)
		if state == "hover": color = base.lerp(Palette.glow(),.17)
		if state == "pressed": color = base.lerp(Palette.accent(),.22)
		var face := Style.panel(color,8)
		face.skew = Vector2(-.085,0)
		face.shadow_size = 6
		face.shadow_color = Color(Palette.night(),.27)
		face.shadow_offset.y = 4
		face.border_width_left = 5
		face.border_color = Palette.on_gold() if current else Palette.primary()
		face.content_margin_left = 20
		face.content_margin_right = 15
		if state == "focus":
			face.draw_center = false
			face.set_expand_margin_all(3)
			face.set_border_width_all(3)
			face.border_color = Palette.glow()
			face.shadow_size = 0
		item.add_theme_stylebox_override(state,face)
		var prefix := "" if state == "normal" else state+"_"
		item.add_theme_color_override("font_"+prefix+"color",ink)
		item.add_theme_color_override("icon_"+state+"_color",ink)

func _layout() -> void:
	if not is_inside_tree() or size.x<=0: return
	var margin := 32.0
	for side: VBoxContainer in [_left,_right]:
		var width := 262.0 if side==_left else 240.0
		side.size = Vector2(width,side.get_combined_minimum_size().y)
		var y := (size.y-side.size.y)*.5+30.0
		# 右上角留出第六扇门的门牌，外出键也不能越过安全区。
		if side == _right: y = minf(maxf(y,184.0),size.y-side.size.y-22.0)
		side.position = Vector2(margin if side==_left else size.x-margin-side.size.x,roundf(y))
