extends ColorRect

const Palette := preload("palette.gd")
const SKY := preload("shop_sky.gdshader")

var _sky := ShaderMaterial.new()

func setup(parent: Control) -> void:
	name = "ShopSky"
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_sky.shader = SKY
	material = _sky
	parent.add_child(self)
	parent.move_child(self, 0)
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	resized.connect(_sync_size)
	_sync_size()

func _ready() -> void:
	_sky.set_shader_parameter("still", get_tree().root.get_meta("reduce_motion", false))
	_sky.set_shader_parameter("night", Palette.night())
	_sky.set_shader_parameter("beam", Palette.glow().lerp(Color("4cdcff"), 0.32))
	_sky.set_shader_parameter("violet", Color("7543dc").lerp(Palette.primary(), 0.18))
	_sky.set_shader_parameter("spark", Palette.gold())

func _sync_size() -> void:
	_sky.set_shader_parameter("extent", size.max(Vector2.ONE))
