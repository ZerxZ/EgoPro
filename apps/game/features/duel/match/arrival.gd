extends RefCounted
## 只在空格落入明牌或翻开时出现。跟随卡面回收，不等待演出结束才能操作。
const Wave := preload("arrival.gdshader")
const Tempo := preload("duel_tempo.gd")

static func ring(opponent: bool, incoming := false) -> ColorRect:
	var pulse := ColorRect.new()
	pulse.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var light := ShaderMaterial.new()
	light.shader = Wave
	light.set_shader_parameter("tint",Color("ffa7b5" if opponent else "76efff"))
	light.set_shader_parameter("incoming",incoming)
	pulse.material = light
	return pulse

static func flash(face: Control, opponent: bool, monster: bool, tempo: Tempo) -> void:
	var pulse := ring(opponent)
	pulse.show_behind_parent = true
	face.add_child(pulse)
	var bleed := 0.45 if monster else 0.19
	pulse.set_anchor(SIDE_LEFT,-bleed)
	pulse.set_anchor(SIDE_TOP,-bleed)
	pulse.set_anchor(SIDE_RIGHT,1.0+bleed)
	pulse.set_anchor(SIDE_BOTTOM,1.0+bleed)
	var tween := tempo.tween(pulse)
	var advance := func(value: float): pulse.material.set_shader_parameter("progress",value)
	tween.tween_method(advance,0.0,1.0,0.52 if monster else 0.36)
	tween.tween_callback(pulse.queue_free)
