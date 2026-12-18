extends Button

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

func setup(place: Dictionary, icon: Texture2D, here: String, image: Texture2D, design := {}) -> void:
	name = "Location_"+place.id
	toggle_mode = true
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	Skylight.fill(self)
	Skylight.fill(self,true)
	# 场景图、名称和在场者共同构成一个触控目标。
	var frame := Skylight.pad(self,5,5)
	if here: frame.add_theme_constant_override("margin_left",11)
	frame.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	frame.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	var body := Skylight.column(frame,0)
	var preview := TextureRect.new()
	preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	preview.texture = image
	body.add_child(preview)
	preload("room_view.gd").decorate(preview,design)
	Skylight.fill(preview,true)
	if here:
		var badge := Skylight.label(here,18,Palette.on_gold())
		var paint := Skylight.panel(Palette.gold(),3)
		paint.content_margin_left = 10
		paint.content_margin_right = 10
		badge.add_theme_stylebox_override("normal",paint)
		badge.position = Vector2(8,8)
		preview.add_child(badge)
	var bar := Skylight.row(Skylight.pad(body,12,7),10)
	var mark := TextureRect.new()
	mark.texture = icon
	mark.modulate = Palette.accent()
	mark.stretch_mode = TextureRect.STRETCH_KEEP_CENTERED
	bar.add_child(mark)
	var caption := Skylight.label(place.name,24,Palette.ink())
	caption.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	Skylight.fill(caption)
	bar.add_child(caption)
	var names := PackedStringArray()
	for person: Dictionary in place.people: names.append(person.name)
	if not names.is_empty():
		var occupants := Skylight.label("   ·   ".join(names),19,Palette.ink())
		occupants.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		body.add_child(occupants)
		occupants.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	accessibility_name = "  ".join([place.name,here,"  ".join(names)])
	for key in ["normal","hover","pressed","hover_pressed","focus"]:
		var box := Skylight.panel(Color(Palette.paper(),0.97),8)
		box.border_color = Palette.gold() if here else Palette.primary()
		box.set_border_width_all(1 if key=="normal" else 5)
		box.shadow_color = Color(Palette.night(),0.3)
		box.shadow_size = 8
		if here:
			box.border_width_left = 10
			box.bg_color = Palette.paper().lerp(Palette.gold(),0.22)
		if key.contains("pressed"):
			box.bg_color = box.bg_color.lerp(Palette.primary(),.28)
			box.border_color = Palette.accent()
			box.shadow_color = Color(box.border_color,0.42)
			box.shadow_size = 12
		if key=="focus":
			box.draw_center = false
			box.shadow_size = 0
			box.set_expand_margin_all(4)
			box.set_border_width_all(2)
		add_theme_stylebox_override(key,box)
