extends TextureRect

const Palette := preload("res://generated/egogui/palette.gd")

func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var sky := material as ShaderMaterial
	sky.set_shader_parameter("paper",Palette.paper())
	sky.set_shader_parameter("accent",Palette.primary())
	sky.set_shader_parameter("dusk",1.0 if Palette.ink() == Color.WHITE else 0.0)
	sky.set_shader_parameter("motion",0.0 if get_tree().root.get_meta("reduce_motion",false) else 1.0)
