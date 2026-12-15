extends ColorRect
## 玩家瞄准用和攻击宣言相同的方向标，未到目标询问时只指向手指。
var _ink := ShaderMaterial.new()

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	z_index = 1
	_ink.shader = preload("impact.gdshader")
	_ink.set_shader_parameter("mode",3)
	_ink.set_shader_parameter("preview",true)
	_ink.set_shader_parameter("t",.54)
	_ink.set_shader_parameter("tint",Color("3ccaff"))
	material = _ink
	hide()

func point(origin: Vector2, dest: Vector2, unit: float) -> void:
	visible = origin.distance_to(dest)>28
	if not visible: return
	var bounds := Rect2(origin,dest-origin).abs().grow(unit*.82)
	position = bounds.position
	size = bounds.size
	_ink.set_shader_parameter("origin",origin-position)
	_ink.set_shader_parameter("destination",dest-position)
	_ink.set_shader_parameter("extent",size)
	_ink.set_shader_parameter("unit",maxf(1.,unit))
