extends TextureRect
## 共用桌布。换边只影响底图色温，保持卡面和数字原色。

var _enemy := false
var _transition: Tween

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	texture = preload("res://generated/starcity/art/scenes/tide_table.png")
	expand_mode = EXPAND_IGNORE_SIZE
	stretch_mode = STRETCH_KEEP_ASPECT_COVERED

func turn(opponent: bool) -> void:
	if _enemy == opponent: return
	_enemy = opponent
	var tint := Color("ffdbeb") if opponent else Color.WHITE
	if _transition: _transition.kill()
	if get_tree().root.get_meta("reduce_motion",false):
		self_modulate = tint
	else:
		_transition = create_tween()
		_transition.tween_property(self,"self_modulate",tint,0.28)
