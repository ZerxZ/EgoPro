extends Node
## 在舞台中部横滑翻阅同室角色。卡片点击、滚动区和上层面板保留自己的输入。
var host: Control
var _pointer := -1
var _start: Vector2
var _stride := 0.0
var _dragging := false
var _shown := 0.0
var _offset := 0.0
var _last_x := 0.0
var _last_ms := 0
var _speed := 0.0
var _snap: Tween


func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and is_instance_valid(host):
		_cancel()


func _cancel() -> void:
	_pointer = -1
	if _snap and _snap.is_valid(): _snap.kill()
	if _dragging or not is_zero_approx(_shown):
		host.call("drag_portraits", 0.0, true)
	_dragging = false
	_shown = 0


func _local(point: Vector2) -> Vector2:
	return host.get_global_transform_with_canvas().affine_inverse() * point


func _input(event: InputEvent) -> void:
	if not host.is_visible_in_tree() or get_viewport().gui_get_focus_owner() is LineEdit:
		_cancel()
		return
	if event is InputEventKey and event.pressed and not event.echo and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		_turn(-1 if event.keycode == KEY_LEFT else 1)
	elif event is InputEventJoypadButton and event.pressed and event.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		_turn(-1 if event.button_index == JOY_BUTTON_LEFT_SHOULDER else 1)
	elif event is InputEventScreenDrag and event.index == _pointer:
		_slide(_local(event.position))
	elif event is InputEventMouseMotion and event.device != -1 and _pointer == -2:
		_slide(_local(event.position))
	elif event is InputEventScreenTouch:
		_point(event.index, event.position, event.pressed, event.canceled)
	elif event is InputEventMouseButton and event.device != -1 and event.button_index == MOUSE_BUTTON_LEFT:
		_point(-2, event.position, event.pressed, event.canceled)


func _point(id: int, point: Vector2, down: bool, canceled: bool) -> void:
	var local := _local(point)
	if down and _pointer == -1:
		_stride = host.call("cast_stride_at", local)
		if _stride < 1: return
		if _snap and _snap.is_valid():
			_snap.kill()
			_dragging = true
			get_viewport().set_input_as_handled()
		_pointer = id
		_start = local
		_last_x = local.x
		_last_ms = Time.get_ticks_msec()
		_speed = 0
		_offset = _shown
	elif not down and _pointer == id:
		if not canceled: _slide(local)
		_pointer = -1
		if not _dragging: return
		get_viewport().set_input_as_handled()
		if canceled:
			_cancel()
			return
		_dragging = false
		var goal := roundf(_shown)
		var quick := Time.get_ticks_msec() - _last_ms < 90 and absf(_speed) > 0.95
		if quick: goal = roundf(_shown + clampf(_speed * 0.105, -1.6, 1.6))
		if is_zero_approx(goal) and (absf(_shown) >= 0.19 or (quick and absf(_shown) > 0.06)):
			goal = signf(_shown)
		var count := goal
		_snap = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_snap.tween_method(_paint, _shown, goal, clampf(0.10 + absf(_shown - goal) * 0.09, 0.10, 0.25))
		_snap.tween_callback(func():
			host.call("drag_portraits", count, true)
			_shown = 0.0)


func _slide(local: Vector2) -> void:
	var distance := local - _start
	if not _dragging:
		if absf(distance.y) > 14 and absf(distance.y) > absf(distance.x):
			_pointer = -1
			return
		if absf(distance.x) < 9 or absf(distance.x) <= absf(distance.y): return
		_dragging = true
	var now := Time.get_ticks_msec()
	if absf(local.x - _last_x) > 0.1:
		_speed = (_last_x - local.x) / _stride * 1000 / maxi(12, now - _last_ms)
		_last_x = local.x
		_last_ms = now
	_paint(_offset - distance.x / _stride)
	get_viewport().set_input_as_handled()


func _paint(cards: float) -> void:
	_shown = cards
	if not host.call("drag_portraits", cards, false): _cancel()


func _turn(step: int) -> void:
	if host.call("browse_portraits", step):
		get_viewport().set_input_as_handled()
