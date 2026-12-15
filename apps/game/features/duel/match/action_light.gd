extends ColorRect
## 发光只表示当前询问提供了操作。悬停、点按和确认发动是三个独立状态。
const Ribbon := preload("action_light.gdshader")
const GOLD := Color("ffaa21")
const BLUE := Color("289dff")
const PICKED := Color("78ffe2")
const PAD := 18.0
var _shine := ShaderMaterial.new()

static func show_for(face: Control, options: Array, selected: bool) -> void:
	var light := face.get_node_or_null("ActionLight") as ColorRect
	if options.is_empty():
		if light: light.hide()
		return
	if not light:
		light = new()
		light.name = "ActionLight"
		face.add_child(light)
	var available := options.any(func(item): return item.kind=="activate")
	var ink := GOLD if available else BLUE
	var shader := light.material as ShaderMaterial
	shader.set_shader_parameter("tint",PICKED if selected else ink)
	shader.set_shader_parameter("selected",selected)
	light.show()

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	show_behind_parent = true
	_shine.shader = Ribbon
	_shine.set_shader_parameter("padding",PAD)
	_shine.set_shader_parameter("still",get_tree().root.get_meta("reduce_motion",false))
	material = _shine
	var face := get_parent_control()
	face.resized.connect(_fit)
	_fit()

func _fit() -> void:
	var face := get_parent_control()
	var dim := Vector2(5,7)*minf(face.size.x/5.0,face.size.y/7.0)
	_shine.set_shader_parameter("card_size",dim.max(Vector2.ONE))
	size = dim+Vector2.ONE*PAD*2.0
	position = (face.size-size)*0.5
