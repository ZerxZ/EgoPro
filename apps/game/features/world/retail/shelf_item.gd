extends Button

const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

func setup(item: Dictionary, chosen: bool, words: Dictionary, personal: bool) -> void:
	name = "SKU_"+item.id
	var stock: String = words["retail.personal_stock" if personal else "retail.stock"].format(item)
	accessibility_name = item.name + " " + stock
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	clip_contents = true
	var accent := Color.from_string(item.accent,Palette.glow())
	for state in ["normal","hover","pressed","focus"]:
		var shape := Skylight.panel(Palette.night(),9)
		shape.set_border_width_all(4 if chosen or state != "normal" else 1)
		shape.border_color = Palette.gold() if chosen else accent
		if state == "focus": shape.border_color = Color.WHITE
		add_theme_stylebox_override(state,shape)
	var art := TextureRect.new()
	art.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	art.texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	var crop := AtlasTexture.new()
	crop.atlas = load(item.art)
	art.texture = crop
	# 宽幅货架优先保留封面上方的人脸和机甲头部。
	art.resized.connect(func():
		if art.size.x <= 0 or art.size.y <= 0: return
		var source := crop.atlas.get_size()
		var h := minf(source.y,source.x*art.size.y/art.size.x)
		crop.region = Rect2(0,(source.y-h)*0.26,source.x,h))
	art.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	add_child(art)
	art.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,5)
	art.anchor_left = 0.3
	var shade := TextureRect.new()
	var gradient := GradientTexture2D.new()
	gradient.gradient = Gradient.new()
	gradient.gradient.offsets = PackedFloat32Array([0.0,0.22,0.62,1.0])
	gradient.gradient.colors = PackedColorArray([Palette.night(),Color(Palette.night(),0.93),Color(Palette.night(),0.06),Color(Palette.night(),0.0)])
	gradient.fill_from = Vector2(0,0.5)
	gradient.fill_to = Vector2(1,0.32)
	shade.texture = gradient
	shade.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	art.add_child(shade)
	shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var body := VBoxContainer.new()
	body.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	body.alignment = BoxContainer.ALIGNMENT_CENTER
	body.add_theme_constant_override("separation",6)
	add_child(body)
	body.set_anchors_and_offsets_preset(PRESET_FULL_RECT,PRESET_MODE_MINSIZE,14)
	body.offset_left = 26
	var nameplate := Skylight.label(item.name,26,Palette.gold() if chosen else Color.WHITE)
	nameplate.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	body.add_child(nameplate)
	body.add_child(Skylight.label(stock,20,Skylight.FOG))
	var status := "retail.recipe"
	if not personal:
		status = "retail.price" if item.price else ("retail.out" if not item.quantity and item.sold else "retail.off")
	var sign := Skylight.label(words[status].format(item),19,accent.lightened(0.36))
	sign.size_flags_horizontal = SIZE_SHRINK_BEGIN
	body.add_child(sign)
