extends Control

## 只在布置时截获输入。整个画幅可见，拖动与存储都按画幅而非屏幕计算。
signal picked(index: int)
signal moving
const Decor := preload("room_decor.gd")
const View := preload("room_view.gd")
const Palette := preload("res://generated/egogui/palette.gd")
var _photo := TextureRect.new()
var _pieces := Decor.new()
var _ring := Panel.new()
var _items: Array
var _selected := -1
var _dragging := false
var _changed := false
var _offset: Vector2

func _ready() -> void:
	add_child(_photo)
	_photo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_photo.stretch_mode = TextureRect.STRETCH_SCALE
	_photo.focus_mode = Control.FOCUS_CLICK
	_photo.gui_input.connect(_point)
	_pieces.attach(_photo)
	_photo.add_child(_ring)
	_ring.mouse_filter = MOUSE_FILTER_IGNORE
	var border := Palette.ring()
	border.skew = Vector2.ZERO
	border.shadow_size = 4
	border.shadow_color = Color(Palette.night(),.45)
	_ring.add_theme_stylebox_override("panel",border)
	_ring.hide()
	resized.connect(_arrange)

func preview(room: String, design: Dictionary, evening: bool) -> void:
	_dragging = false
	_items = design.items
	_photo.texture = View.picture(room,design)
	_photo.self_modulate = Decor.light(design,evening)
	_pieces.modulate = _photo.self_modulate
	_pieces.show_items(_items)
	_arrange()

func _arrange() -> void:
	if not _photo.texture: return
	var original := _photo.texture.get_size()
	var factor := size / original
	_photo.size = (original * minf(factor.x,factor.y)).round()
	_photo.position = ((size-_photo.size)*.5).round()
	_pieces.arrange()
	_highlight()

func select(index: int) -> void:
	_selected = index
	_highlight()

func resize_piece(value: int) -> void:
	if _selected < 0: return
	var item: Dictionary = _items[_selected]
	var center := _pieces.bounds(item).get_center()
	item["size"] = value
	_pieces.place(item,center)
	_highlight()

func _highlight() -> void:
	_ring.visible = _selected >= 0 and _selected < _items.size()
	if _ring.visible:
		var frame := _pieces.bounds(_items[_selected]).grow(5)
		_ring.position = frame.position
		_ring.size = frame.size

func _hit(point: Vector2) -> int:
	for i in range(_items.size()-1,-1,-1):
		if _pieces.bounds(_items[i]).grow(4).has_point(point): return i
	return -1

func _point(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_dragging = false
		if event.pressed:
			var index := _hit(event.position)
			picked.emit(index)
			if index >= 0:
				_dragging = true
				_changed = false
				_offset = _pieces.bounds(_items[index]).get_center() - event.position
		_photo.accept_event()
	elif event is InputEventMouseMotion:
		if not (event.button_mask & MOUSE_BUTTON_MASK_LEFT): _dragging = false
		_photo.mouse_default_cursor_shape = CURSOR_DRAG if _dragging else (CURSOR_POINTING_HAND if _hit(event.position)>=0 else CURSOR_ARROW)
		if _dragging and _selected >= 0:
			if not _changed: moving.emit()
			_changed = true
			_pieces.place(_items[_selected],event.position+_offset)
			_highlight()
			_photo.accept_event()
	elif event is InputEventKey and event.pressed and _selected >= 0:
		var motion := Vector2.ZERO
		match event.keycode:
			KEY_LEFT: motion = Vector2.LEFT
			KEY_RIGHT: motion = Vector2.RIGHT
			KEY_UP: motion = Vector2.UP
			KEY_DOWN: motion = Vector2.DOWN
			_: return
		if not event.echo: moving.emit()
		var item: Dictionary = _items[_selected]
		_pieces.place(item,_pieces.bounds(item).get_center()+motion*(10 if event.shift_pressed else 2))
		_highlight()
		_photo.accept_event()
