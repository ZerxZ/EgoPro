extends TextureRect
## 星潮神殿。波光和回合交接只作用于桌面，手牌和场上卡不受调色影响。

var _enemy := false
var _transition: Tween
var tempo := preload("duel_tempo.gd").new()
var _water := ShaderMaterial.new()

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	texture = preload("res://generated/starcity/art/scenes/tide_shrine.png")
	expand_mode = EXPAND_IGNORE_SIZE
	stretch_mode = STRETCH_KEEP_ASPECT_COVERED
	_water.shader = preload("tide_shrine.gdshader")
	_water.set_shader_parameter("enemy",0.0)
	material = _water

func _ready() -> void:
	_water.set_shader_parameter("still",get_tree().root.get_meta("reduce_motion",false))

func turn(opponent: bool) -> void:
	if _enemy == opponent: return
	_enemy = opponent
	var value := 1.0 if opponent else 0.0
	if _transition: _transition.kill()
	if get_tree().root.get_meta("reduce_motion",false):
		_water.set_shader_parameter("enemy",value)
	else:
		_transition = tempo.tween(self)
		_transition.tween_property(_water,"shader_parameter/enemy",value,0.45).set_trans(Tween.TRANS_SINE)
