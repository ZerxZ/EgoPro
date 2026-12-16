extends Control
## 同一份包装按封口分成两片。其余待拆包复用原封面，离场时不再参与命中。

const Packet := preload("res://features/world/booster/packet.gd")
const Seam := preload("seam.gdshader")
const CUT := 0.13

var _waiting: Array[Control] = []
var _current := Control.new()
var _pieces: Array[Control] = []
var _seam := ColorRect.new()
var _remaining := 1
var _span := 0.0


func setup(receipt: Dictionary) -> void:
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	hide()
	for i in receipt.pack_count - 1:
		var pouch := Packet.new()
		add_child(pouch)
		pouch.setup(receipt.cover, receipt.name)
		_waiting.push_front(pouch)
	add_child(_current)
	for i in 2:
		var clip := Control.new()
		clip.clip_contents = true
		_current.add_child(clip)
		_pieces.append(clip)
		var wrap := Packet.new()
		clip.add_child(wrap)
		wrap.setup(receipt.cover, receipt.name)
	var light := ShaderMaterial.new()
	light.shader = Seam
	_seam.material = light
	_current.add_child(_seam)


func arrange(height: float, span: float) -> void:
	_span = span
	size = Vector2(0.62, 1.0) * height
	for pouch in _waiting:
		pouch.size = size
		pouch.pivot_offset = size * 0.5
	_current.size = size
	_current.pivot_offset = size * 0.5
	for i in _pieces.size():
		var clip := _pieces[i]
		clip.size = Vector2(size.x, height * (CUT if i == 0 else 1.0 - CUT))
		var wrap := clip.get_child(0) as Control
		wrap.size = size
		wrap.position = Vector2(0, 0 if i == 0 else -height * CUT)
	_seam.size = size * Vector2(1.6, 0.24)
	_seam.position = size * Vector2(-0.3, CUT - 0.12)


func present(pack_index: int) -> void:
	_remaining = _waiting.size() + 2 - pack_index
	for i in _waiting.size(): _waiting[i].visible = i + 1 < _remaining
	show()


func pose(center: Vector2, approach: float, tear: float) -> void:
	position = center - size * 0.5
	var zoom := smoothstep(0.32, 0.81, approach) if _remaining > 1 else 1.0
	var spacing := 0.69 if _span < size.x * 3 else 0.87
	var thumb := minf(0.63, _span * 0.9 / (size.x * (1.0 + spacing * (_remaining - 1))))
	var gap := size.x * thumb * spacing
	for i in _remaining:
		var pouch := _current if i == 0 else _waiting[i - 1]
		var offset := i - (_remaining - 1) * 0.5
		var tilt := offset / maxf(1, (_remaining - 1) * 0.5)
		var dock := Vector2(offset * gap, tilt * tilt * size.y * thumb * 0.12)
		if i == 0:
			_current.position = dock * (1.0 - zoom) + Vector2.UP * size.y * 0.07 * sin(PI * zoom)
			_current.rotation = -0.09 * (1.0 - zoom)
			_current.scale = Vector2.ONE * lerpf(thumb * 1.1, 1, zoom)
		else:
			pouch.position = dock + Vector2.DOWN * size.y * zoom * 0.09
			pouch.rotation = tilt * 0.09
			pouch.scale = Vector2.ONE * thumb * (1 - 0.19 * zoom)
			pouch.modulate = Color(0.7, 0.8, 0.96, 1.0 - zoom)
	var sweep := smoothstep(0.68 if _remaining > 1 else 0.16, 1, approach)
	_seam.visible = sweep > 0 and tear < 0.17
	if _seam.visible:
		_seam.material.set_shader_parameter("sweep", sweep)
		_seam.material.set_shader_parameter("power", 1.0 - smoothstep(0, 0.17, tear))
	_pieces[0].position = Vector2(0.29, -0.24) * size.y * smoothstep(0, 0.52, tear)
	_pieces[1].position = Vector2.DOWN * size.y * (CUT + 0.98 * smoothstep(0.16, 0.9, tear))
	_pieces[0].modulate.a = 1.0 - smoothstep(0.16, 0.42, tear)
	_pieces[1].modulate.a = 1.0 - smoothstep(0.39, 0.72, tear)
