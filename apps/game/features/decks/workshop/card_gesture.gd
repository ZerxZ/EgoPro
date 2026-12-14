extends Node

## 只在按住卡片时捕获后续事件。卡池斜向起滑优先浏览，一旦滚动，本次手势不能再变成加卡。
signal chosen(code: int, zone: String, inspect: bool, index: int)
signal dropped(code: int, source: String, target: String, index: int, destination: int)
signal shortcut(action: String, tile: Button)

const Slot = preload("res://features/decks/workshop/slot.gd")
const Face = preload("thumbnail.gd")
enum Mode { PRESS, SCROLL, DRAG }
const SLOP := 14.0
const MOUSE := -1

var _canvas: Control
var _pool: Control
var _board: Control
var _finger := MOUSE
var _origin: Vector2
var _tile: Slot
var _preview: Face
var _hold := Timer.new()
var _start_y := 0
var _mode := Mode.PRESS
var _star: Texture2D

func setup(workspace: Control, pool: Control, board: Control, star: Texture2D) -> void:
	_star = star
	_canvas = workspace
	_pool = pool
	_board = board
	_preview = Face.new()
	_preview.hide()
	_preview.size = Vector2(102,143)
	_preview.modulate.a = 0.88
	_canvas.add_child(_preview)
	_hold.one_shot = true
	_hold.wait_time = 0.48
	_hold.timeout.connect(_inspect)
	add_child(_hold)
	set_process_input(false)
	get_window().focus_exited.connect(cancel)
	_canvas.resized.connect(cancel)

func attach(tile: Slot) -> void:
	tile.star = _star
	tile.gui_input.connect(_begin.bind(tile))
	tile.pressed.connect(func(): chosen.emit(tile.data.id,tile.zone,false,tile.get_index()))

func _begin(event: InputEvent, tile: Slot) -> void:
	if _tile: return
	if event is InputEventMouseButton and event.pressed:
		if event.button_index==MOUSE_BUTTON_RIGHT:
			tile.accept_event()
			shortcut.emit("switch" if event.shift_pressed else ("add" if tile.zone=="pool" else "remove"),tile)
			return
		if event.button_index==MOUSE_BUTTON_MIDDLE or (event.button_index==MOUSE_BUTTON_LEFT and event.double_click):
			tile.accept_event()
			shortcut.emit("add",tile)
			return
		if event.button_index!=MOUSE_BUTTON_LEFT: return
		_finger = MOUSE
	elif event is InputEventScreenTouch and event.pressed:
		_finger = event.index
	else: return
	tile.accept_event()
	_tile = tile
	_origin = tile.get_global_transform_with_canvas()*event.position
	_start_y = _pool.scroll.scroll_vertical
	_mode = Mode.PRESS
	set_process_input(true)
	_hold.start()

func _input(event: InputEvent) -> void:
	if not is_instance_valid(_tile) or not _tile.is_visible_in_tree() or _tile.get_mouse_filter_with_override()==Control.MOUSE_FILTER_IGNORE:
		cancel()
		return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_RIGHT and event.pressed):
		cancel()
		get_viewport().set_input_as_handled()
		return
	if _finger == MOUSE:
		if event is InputEventMouseMotion:
			_move(event.position)
		elif event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT and not event.pressed:
			_release(event.position)
		else: return
	elif event is InputEventScreenDrag and event.index==_finger:
		_move(event.position)
	elif event is InputEventScreenTouch and event.index==_finger and not event.pressed:
		if event.canceled: cancel()
		else: _release(event.position)
	else: return
	get_viewport().set_input_as_handled()

func _move(point: Vector2) -> void:
	var local := _canvas.get_global_transform_with_canvas().affine_inverse()
	var delta := local*point-local*_origin
	if _mode==Mode.PRESS:
		if delta.length()<SLOP: return
		_hold.stop()
		if _tile.zone=="pool" and absf(delta.x)<=absf(delta.y)*1.25:
			_mode = Mode.SCROLL
		else:
			_mode = Mode.DRAG
			_preview.setup(_tile.data)
			_preview.show()
	if _mode==Mode.SCROLL:
		_pool.scroll.scroll_vertical = _start_y-roundi(delta.y)
	else:
		_preview.position = local*point-_preview.size*Vector2(0.5,0.82)
		_board.highlight(_board.over(point))

func _release(point: Vector2) -> void:
	_move(point)
	var source := _tile.zone
	var id: int = _tile.data.id
	var index := _tile.get_index()
	var kind := _mode
	var target: String = "pool" if _pool.over(point) else _board.over(point)
	if kind==Mode.PRESS:
		_tile.grab_focus()
	cancel()
	if kind==Mode.PRESS:
		chosen.emit(id,source,false,index)
	elif kind==Mode.DRAG and not target.is_empty() and not (source=="pool" and target=="pool"):
		var destination: int = _board.index_at(target,point) if source==target else -1
		if source!=target or (destination>=0 and destination!=index):
			dropped.emit(id,source,target,index,destination)

func _inspect() -> void:
	if not is_instance_valid(_tile):
		cancel()
		return
	var source := _tile.zone
	var id: int = _tile.data.id
	var index := _tile.get_index()
	_tile.grab_focus()
	cancel()
	chosen.emit(id,source,true,index)

func cancel() -> void:
	set_process_input(false)
	_hold.stop()
	_preview.hide()
	_board.highlight("")
	_tile = null
