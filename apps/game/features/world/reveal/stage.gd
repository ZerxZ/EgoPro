extends Control
## 保持同一张卡面，撕封和翻页只移动展示节点。中断时不排队，也不推进收据。

signal turn(step: int)
signal unsealed

const Face := preload("res://generated/egogui/cards/card_face.gd")
const Packet := preload("res://features/world/booster/packet.gd")
const Seal := preload("seal.gd")
const NO_CONTACT := -2
const MOUSE := -1

var _face := Face.new()
var _seal: Seal
var _glow: ColorRect
var _animation: Tween
var _burst: Tween
var _batch := false
var _animate := true
var _origin := Vector2.ZERO
var _contact := NO_CONTACT
var _opening := false
var _center := Vector2.ZERO
var _approach := 0.0
var _tear := 0.0
var _slide := 0.0


func setup(receipt: Dictionary, glow: ColorRect, animate: bool) -> void:
	get_window().focus_exited.connect(_cancel_contact)
	resized.connect(_cancel_contact)
	_glow = glow
	_animate = animate
	_batch = receipt.pack_count > 1
	_glow.material.set_shader_parameter("motion", 1.0 if animate else 0.0)
	add_child(_face)
	_face.mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	_face.style_override = Face.showcase_style(get_tree().root)
	_face.feature(animate)
	if _animate:
		_seal = Seal.new()
		add_child(_seal)
		_seal.setup(receipt)


func arrange(area: Rect2, center: Vector2) -> void:
	position = area.position
	size = area.size
	_center = center - area.get_center()
	var h := minf(area.size.y * 0.95, area.size.x * 1.25)
	_face.size = Vector2(h * 5.0 / 7.0, h)
	_face.pivot_offset = _face.size * 0.5
	_glow.size = Vector2.ONE * h * 1.91
	if _animate: _seal.arrange(h, area.size.x + _center.x * 2)
	_update()


func display(pull: Dictionary, step: int, sealed: bool) -> void:
	stop()
	show()
	_glow.material.set_shader_parameter("tint", Packet.COLORS[pull.rarity])
	_face.setup(pull.card)
	_opening = sealed and _animate
	if _opening:
		_seal.present(pull.pack_index)
		_tear = 0.0
		_animate_approach(0.0)
		_animation = create_tween()
		var intro := (0.78 if pull.pack_index == 1 else 0.54) if _batch else 0.33
		_animation.tween_method(_animate_approach, 0.0, 1.0, intro)
		_animation.tween_callback(GameSfx.play.bind(self, &"pack"))
		_animation.tween_method(_animate_tear, 0.0, 1.0, 0.64 if _batch else 0.83)
		_animation.tween_callback(_finish)
	elif _animate:
		_animate_slide(float(step))
		_animation = create_tween()
		_animation.tween_method(_animate_slide, float(step), 0.0, 0.32).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	else:
		_animate_slide(0.0)
	if not _opening: unsealed.emit()


func stop() -> void:
	if _animation: _animation.kill()
	if _burst: _burst.kill()
	GameSfx.clear(self)
	_contact = NO_CONTACT
	_opening = false
	_glow.material.set_shader_parameter("flash", 0.0)
	_glow.material.set_shader_parameter("burst", 0.0)
	if _seal: _seal.hide()
	hide()


func _finish() -> void:
	_opening = false
	_seal.hide()
	_animate_slide(0.0)
	unsealed.emit()


func celebrate() -> void:
	if not _animate: return
	_burst = create_tween()
	if not is_zero_approx(_slide): _burst.tween_interval(0.09)
	_burst.tween_property(_glow.material, "shader_parameter/burst", 1.0, 0.42)
	_burst.tween_callback(func(): _glow.material.set_shader_parameter("burst", 0.0))


func _has_point(point: Vector2) -> bool:
	if not _opening: return Rect2(Vector2.ZERO, size).has_point(point)
	return Rect2(0, _center.y, size.x + _center.x * 2, size.y).has_point(point)


func _cancel_contact() -> void:
	_contact = NO_CONTACT


func _animate_slide(value: float) -> void:
	_slide = value
	_update()


func _animate_approach(value: float) -> void:
	_approach = value
	_update()


func _animate_tear(value: float) -> void:
	_tear = value
	_update()


func _update() -> void:
	var center := size * 0.5
	var flash := 0.0
	if _opening:
		center += _center * (1.0 - smoothstep(0.51, 1.0, _tear))
		var landing := smoothstep(0.23, 0.85, _tear)
		_face.scale = Vector2.ONE * lerpf(0.88, 1.0, landing)
		_face.modulate.a = landing
		_seal.pose(center, _approach, _tear)
		flash = sin(PI * smoothstep(0.09, 0.78, _tear))
	else:
		center.x += _slide * _face.size.x * 0.17
		_face.scale = Vector2.ONE * (1.0 - absf(_slide) * 0.1)
		_face.modulate.a = 1.0 - absf(_slide)
		flash = absf(_slide) * 0.45
	_face.position = center - _face.pivot_offset
	_glow.position = position + center - _glow.size * 0.5
	_glow.material.set_shader_parameter("flash", flash)


func _gui_input(event: InputEvent) -> void:
	if event.device == InputEvent.DEVICE_ID_EMULATION: return
	var contact := MOUSE
	if event is InputEventScreenTouch:
		contact = event.index
	elif not (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		return
	accept_event()
	if event.pressed and _contact == NO_CONTACT:
		_contact = contact
		_origin = event.position
	elif not event.pressed and _contact == contact:
		_contact = NO_CONTACT
		if event.canceled: return
		var delta: Vector2 = event.position - _origin
		if absf(delta.x) > maxf(52, absf(delta.y)):
			turn.emit(-1 if delta.x > 0 else 1)
		elif delta.length() < 24:
			if _opening:
				_animation.kill()
				_finish()
			else:
				turn.emit(1)
