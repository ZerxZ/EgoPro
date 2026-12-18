extends PanelContainer

## 街区日历中的人物立绘卡片。立绘优先保留头顶与表情，缺图时以首字徽标兜底。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _stage: Control
var _portrait: TextureRect

func setup(person_name: String, texture: Texture2D, active_now: bool) -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	custom_minimum_size = Vector2(132, 156)
	var card_style := Skylight.panel(Palette.deep(), 10)
	card_style.set_border_width_all(1)
	card_style.border_width_top = 3
	card_style.border_color = Palette.gold() if active_now else Color(Palette.glow(), 0.50)
	card_style.shadow_color = Color(Palette.night(), 0.22)
	card_style.shadow_size = 6
	card_style.shadow_offset = Vector2(0, 3)
	add_theme_stylebox_override("panel", card_style)

	var col := Skylight.column(self, 0)
	col.mouse_filter = Control.MOUSE_FILTER_IGNORE

	_stage = Control.new()
	_stage.clip_contents = true
	_stage.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_stage.custom_minimum_size = Vector2(128, 112)
	Skylight.fill(_stage)
	Skylight.fill(_stage, true)
	col.add_child(_stage)

	var bg := TextureRect.new()
	bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	bg.stretch_mode = TextureRect.STRETCH_SCALE
	bg.texture = _vertical_gradient(
		PackedFloat32Array([0.0, 0.58, 1.0]),
		PackedColorArray([
			Palette.deep().lerp(Palette.primary(), 0.26),
			Palette.deep(),
			Palette.night()
		])
	)
	_stage.add_child(bg)
	bg.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	var glow := TextureRect.new()
	glow.mouse_filter = Control.MOUSE_FILTER_IGNORE
	glow.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	glow.stretch_mode = TextureRect.STRETCH_SCALE
	var halo_color := Palette.gold() if active_now else Palette.glow()
	glow.texture = _radial_glow(Color(halo_color, 0.28 if active_now else 0.20))
	_stage.add_child(glow)
	glow.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	if texture:
		_portrait = TextureRect.new()
		_portrait.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_portrait.texture = texture
		_portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		_portrait.stretch_mode = TextureRect.STRETCH_SCALE
		_portrait.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		_stage.add_child(_portrait)
		_stage.resized.connect(_arrange_portrait)
		_arrange_portrait.call_deferred()
	else:
		var fallback := Skylight.label(person_name.left(1), 34, Palette.glow())
		fallback.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		fallback.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		fallback.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		_stage.add_child(fallback)

	var vignette := TextureRect.new()
	vignette.mouse_filter = Control.MOUSE_FILTER_IGNORE
	vignette.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	vignette.stretch_mode = TextureRect.STRETCH_SCALE
	vignette.texture = _vertical_gradient(
		PackedFloat32Array([0.0, 1.0]),
		PackedColorArray([Color(Palette.night(), 0.0), Color(Palette.night(), 0.68)])
	)
	_stage.add_child(vignette)
	vignette.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	vignette.offset_top = -34

	var plate := PanelContainer.new()
	plate.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var plate_style := Skylight.panel(Palette.night(), 0)
	plate_style.corner_radius_bottom_left = 9
	plate_style.corner_radius_bottom_right = 9
	plate_style.content_margin_left = 8
	plate_style.content_margin_right = 8
	plate_style.content_margin_top = 6
	plate_style.content_margin_bottom = 6
	plate.add_theme_stylebox_override("panel", plate_style)
	col.add_child(plate)

	var name_lbl := Skylight.label(person_name, 17, Color.WHITE)
	name_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	name_lbl.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	var em := _font("card_emphasis")
	if em:
		name_lbl.add_theme_font_override("font", em)
	plate.add_child(name_lbl)

func _arrange_portrait() -> void:
	if not _portrait or not _portrait.texture or not _stage:
		return
	var box := _stage.size
	if box.x <= 1.0 or box.y <= 1.0:
		return
	var tex := _portrait.texture.get_size()
	if tex.x <= 0.0 or tex.y <= 0.0:
		return
	if tex.x / tex.y > 0.85:
		_portrait.size = tex * minf(box.x / tex.x, box.y / tex.y) * 0.94
		_portrait.position = (box - _portrait.size) * 0.5
	else:
		var zoom := maxf(box.x / tex.x, box.y / tex.y) * 1.32
		_portrait.size = tex * zoom
		_portrait.position = Vector2((box.x - _portrait.size.x) * 0.5, minf(6.0, box.y * 0.03))

static func _vertical_gradient(stops: PackedFloat32Array, colors: PackedColorArray) -> GradientTexture2D:
	var tex := GradientTexture2D.new()
	tex.gradient = Gradient.new()
	tex.gradient.offsets = stops
	tex.gradient.colors = colors
	tex.width = 4
	tex.height = 128
	tex.fill_from = Vector2(0.0, 0.0)
	tex.fill_to = Vector2(0.0, 1.0)
	return tex

static func _radial_glow(center_color: Color) -> GradientTexture2D:
	var tex := GradientTexture2D.new()
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.34)
	tex.fill_to = Vector2(0.5, 0.95)
	tex.gradient = Gradient.new()
	tex.gradient.offsets = PackedFloat32Array([0.0, 0.55, 1.0])
	tex.gradient.colors = PackedColorArray([
		center_color,
		Color(center_color, center_color.a * 0.35),
		Color(center_color, 0.0)
	])
	tex.width = 96
	tex.height = 96
	return tex

func _font(meta_key: String) -> Font:
	var tree := get_tree()
	if tree and tree.root and tree.root.has_meta(meta_key):
		return tree.root.get_meta(meta_key) as Font
	return null
