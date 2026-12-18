extends Control

## 邀约半身像。宽图保留完整构图，立绘优先保留头顶和表情。
const Skylight := preload("res://generated/egogui/skin.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _portrait: TextureRect

func setup(texture: Texture2D, status: String) -> void:
	name = "PortraitStage"
	clip_contents = true
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	Skylight.fill(self, true)

	var bg := TextureRect.new()
	bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	bg.stretch_mode = TextureRect.STRETCH_SCALE
	bg.texture = _vertical_gradient(
		PackedFloat32Array([0.0, 0.55, 1.0]),
		PackedColorArray([
			Palette.deep().lerp(Palette.primary(), 0.22),
			Palette.deep(),
			Palette.night()
		])
	)
	add_child(bg)
	bg.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	var glow := TextureRect.new()
	glow.mouse_filter = Control.MOUSE_FILTER_IGNORE
	glow.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	glow.stretch_mode = TextureRect.STRETCH_SCALE
	var halo_color := Palette.gold() if status == "due" else Palette.glow()
	glow.texture = _radial_glow(Color(halo_color, 0.28 if status == "due" else 0.20))
	add_child(glow)
	glow.set_anchors_and_offsets_preset(PRESET_FULL_RECT)

	_portrait = TextureRect.new()
	_portrait.name = "CharacterPortrait"
	_portrait.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_portrait.texture = texture
	_portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_portrait.stretch_mode = TextureRect.STRETCH_SCALE
	_portrait.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	if status in ["declined", "missed", "blocked"]:
		_portrait.modulate = Color(0.90, 0.93, 0.97, 0.92)
	add_child(_portrait)

	var vignette := TextureRect.new()
	vignette.mouse_filter = Control.MOUSE_FILTER_IGNORE
	vignette.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	vignette.stretch_mode = TextureRect.STRETCH_SCALE
	vignette.texture = _vertical_gradient(
		PackedFloat32Array([0.0, 1.0]),
		PackedColorArray([Color(Palette.night(), 0.0), Color(Palette.night(), 0.62)])
	)
	add_child(vignette)
	vignette.set_anchors_and_offsets_preset(PRESET_BOTTOM_WIDE)
	vignette.offset_top = -84

	resized.connect(_arrange_portrait)

func _arrange_portrait() -> void:
	if not _portrait or size.x <= 1.0 or size.y <= 1.0: return
	var tex := _portrait.texture.get_size()
	if tex.x / tex.y > 0.85:
		_portrait.size = tex * minf(size.x / tex.x, size.y / tex.y) * 0.94
		_portrait.position = (size - _portrait.size) * 0.5
	else:
		_portrait.size = tex * maxf(size.x / tex.x, size.y / tex.y) * 1.12
		_portrait.position = Vector2((size.x - _portrait.size.x) * 0.5, minf(12.0, size.y * 0.025))

static func _vertical_gradient(stops: PackedFloat32Array, colors: PackedColorArray) -> GradientTexture2D:
	var texture := GradientTexture2D.new()
	texture.gradient = Gradient.new()
	texture.gradient.offsets = stops
	texture.gradient.colors = colors
	texture.width = 4
	texture.height = 256
	texture.fill_from = Vector2(0.0, 0.0)
	texture.fill_to = Vector2(0.0, 1.0)
	return texture

static func _radial_glow(center_color: Color) -> GradientTexture2D:
	var texture := GradientTexture2D.new()
	texture.fill = GradientTexture2D.FILL_RADIAL
	texture.fill_from = Vector2(0.5, 0.34)
	texture.fill_to = Vector2(0.5, 0.95)
	texture.gradient = Gradient.new()
	texture.gradient.offsets = PackedFloat32Array([0.0, 0.55, 1.0])
	texture.gradient.colors = PackedColorArray([
		center_color,
		Color(center_color, center_color.a * 0.35),
		Color(center_color, 0.0)
	])
	texture.width = 128
	texture.height = 128
	return texture
