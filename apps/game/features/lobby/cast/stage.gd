extends Control

signal talk(id: String)
signal changed(ids: Array)

const Portrait := preload("res://features/lobby/cast/portrait.gd")
const CastOrder := preload("res://features/lobby/cast/cast_order.gd")
const IDLE := -2
const MOUSE := -1

var _order := CastOrder.new()
var _art := {}
var _hit_zones: Array[Dictionary] = []
var _pointer := IDLE
var _start := Vector2.ZERO
var _moved := false
var _pressed_at := 0
var _offset := 0.0
var _snap: Tween
var _focused := -1


func setup(residents: Array, selected: Array) -> void:
	_cancel()
	var previous := _art
	_art = {}
	for person in residents:
		var existing: Portrait = previous.get(person.id)
		if existing and existing.texture and existing.texture.resource_path == person.portrait:
			_art[person.id] = existing
		else:
			_art[person.id] = Portrait.new(person.portrait)
	set_members(selected)


func set_members(selected: Array) -> void:
	_order.load_members(_art.keys(), selected)
	_focused = -1
	focus_mode = FOCUS_NONE if _order.count == 0 else FOCUS_ALL
	mouse_filter = MOUSE_FILTER_IGNORE if _order.count == 0 else MOUSE_FILTER_STOP
	queue_redraw()


func _ready() -> void:
	resized.connect(_cancel)
	focus_exited.connect(queue_redraw)
	focus_entered.connect(_focus_cast)
	get_window().focus_exited.connect(_cancel)


func _focus_cast() -> void:
	if _pointer == IDLE:
		_focused = floori(_order.count * 0.5)
		queue_redraw()


func _cancel() -> void:
	if _snap:
		_snap.kill()
	_offset = 0
	_pointer = IDLE
	queue_redraw()


func _spacing() -> float:
	return size.x * [0.0, 0.78, 0.39, 0.286][_order.count]


func _draw() -> void:
	_hit_zones.clear()
	if not _order.count or minf(size.x, size.y) < 1:
		return
	# Draw the outside actors first. The actor nearest the centre owns the foreground.
	var first := floori(-_offset)
	var last := first + _order.count
	var middle := (_order.count - 1) * 0.5
	while first <= last:
		if absf(first + _offset - middle) >= absf(last + _offset - middle):
			_draw_actor(first, middle)
			first += 1
		else:
			_draw_actor(last, middle)
			last -= 1


func _draw_actor(index: int, middle: float) -> void:
	var slot := index + _offset
	var distance := absf(slot - middle)
	var fade := clampf(1 + middle - distance, 0, 1)
	if fade <= 0:
		return
	var id := _order.at(index)
	var art: Portrait = _art[id]
	if not art.texture:
		return
	var x := size.x * 0.5 + (slot - middle) * _spacing()
	var width := minf(size.y * 1.16, minf(_spacing() * 1.94, size.x * 0.97))
	var head_y := 8 + distance * size.y * 0.06
	# On tall screens the foreground must reach behind the navigation strip.
	if size.y > size.x:
		var ratio := float(art.texture.get_width()) / art.texture.get_height()
		var cover := (size.y - head_y) * ratio / (1.0 - art.top)
		width = minf(size.x*1.12, maxf(width,cover))
	var rect := art.bounds(x, head_y, width * (1 - 0.055 * distance))
	draw_texture_rect(art.texture, rect, false, Color(1, 1, 1, fade))
	_hit_zones.append({"id": id, "rect": rect})
	if has_focus() and index == _focused and _focused >= 0:
		var y := maxf(8, rect.position.y + rect.size.y * art.top - 5)
		draw_line(Vector2(x - 24, y), Vector2(x + 24, y), Color("ffdd66"), 6, true)


func _gui_input(event: InputEvent) -> void:
	if _order.count == 0 or (_snap and _snap.is_running()):
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_press(MOUSE, event.position, event.pressed, event.canceled)
	elif event is InputEventScreenTouch:
		_press(event.index, event.position, event.pressed, event.canceled)
	elif event is InputEventMouseMotion and _pointer == MOUSE:
		_move(event.position)
	elif event is InputEventScreenDrag and event.index == _pointer:
		_move(event.position)
	elif event.is_action_pressed("ui_accept") and has_focus():
		accept_event()
		talk.emit(_order.at(maxi(_focused, 0)))
	elif event.is_action_pressed("ui_left") or event.is_action_pressed("ui_right"):
		var direction := -1 if event.is_action_pressed("ui_left") else 1
		var position_next := _focused + direction
		if position_next >= 0 and position_next < _order.count:
			_focused = position_next
			accept_event()
			queue_redraw()


func _press(pointer: int, local: Vector2, down: bool, cancelled: bool) -> void:
	if down and _pointer == IDLE:
		_pointer = pointer
		_start = local
		_pressed_at = Time.get_ticks_msec()
		_moved = false
		_focused = -1
		queue_redraw()
	elif pointer == _pointer and not down:
		_pointer = IDLE
		if cancelled:
			_cancel()
			return
		_move(local)
		if not _moved:
			for i in range(_hit_zones.size() - 1, -1, -1):
				var zone: Dictionary = _hit_zones[i]
				if _art[zone.id].covers(zone.rect, local):
					talk.emit(zone.id)
					return
			return
		var flick := Time.get_ticks_msec() - _pressed_at < 260 and absf(local.x - _start.x) > 42
		var steps := roundi(_offset)
		if steps == 0 and (absf(_offset) > 0.22 or flick):
			steps = int(signf(_offset))
		_snap = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_snap.tween_method(_slide, _offset, float(steps), 0.14)
		_snap.tween_callback(_finish.bind(steps))


func _move(local: Vector2) -> void:
	var delta := local - _start
	if not _moved and delta.length() < 12:
		return
	_moved = true
	if absf(delta.x) > absf(delta.y) and _order.ids.size() > 1:
		_slide(delta.x / maxf(1, _spacing()))


func _slide(value: float) -> void:
	_offset = value
	queue_redraw()


func _finish(steps: int) -> void:
	_offset = 0
	queue_redraw()
	if steps % _order.ids.size() != 0:
		changed.emit(_order.window(-steps))
