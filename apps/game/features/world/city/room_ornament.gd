extends Control

## 卡画与家庭纪念品使用同一套相框。图像地址只来自宿主视图。
const Style := preload("res://generated/egogui/skin.gd")
const Memory := preload("room_memory.gd")
static var _falloff: Dictionary = {}
var item_id: String
var _mat: Panel
var _frame: StyleBoxFlat

func setup(item: Dictionary, texture: Texture2D) -> void:
	item_id = item.id
	mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	if item.has("art") or item.has("memory"):
		_mat = Panel.new()
		_frame = Style.panel(Color("fff3dc"),2)
		_frame.border_color = Color("51372b")
		_frame.shadow_color = Color("29171188")
		_mat.add_theme_stylebox_override("panel",_frame)
		add_child(_mat)
		_mat.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		resized.connect(_resize_mat)
	else:
		_glow(false)
		if item_id == "lamp": _glow(true)
	var picture: Control
	if item.has("memory"):
		picture = Memory.create(item.memory)
	else:
		var image := TextureRect.new()
		image.texture = texture
		image.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		image.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		picture = image
	add_child(picture)
	picture.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if _mat:
		picture.anchor_left = .078
		picture.anchor_top = .078
		picture.anchor_right = .922
		picture.anchor_bottom = .922

func _resize_mat() -> void:
	var rim := maxi(1,roundi(size.x*.037))
	_frame.set_border_width_all(rim)
	_frame.shadow_size = rim
	_frame.shadow_offset = Vector2(.42,.88)*rim

static func _soft_spot(lamp: bool) -> GradientTexture2D:
	if _falloff.has(lamp): return _falloff[lamp]
	var gradient := Gradient.new()
	var ink := Color("ffcb69a1") if lamp else Color("2c203481")
	gradient.colors = PackedColorArray([ink,Color(ink,0)])
	var texture := GradientTexture2D.new()
	texture.gradient = gradient
	texture.fill = GradientTexture2D.FILL_RADIAL
	texture.fill_from = Vector2(.5,.5)
	texture.fill_to = Vector2(1,.5)
	texture.width = 64
	texture.height = 64
	_falloff[lamp] = texture
	return texture

func _glow(lamp: bool) -> void:
	var wash := TextureRect.new()
	wash.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	wash.texture = _soft_spot(lamp)
	add_child(wash)
	wash.anchor_left = -.24 if lamp else -.08
	wash.anchor_right = 1.24 if lamp else 1.08
	wash.anchor_top = -.13 if lamp else .874
	wash.anchor_bottom = .92 if lamp else 1.06
