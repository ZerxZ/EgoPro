extends Node

## 只在按住卡片时捕获后续事件。卡池斜向起滑优先浏览，一旦滚动，本次手势不能再变成加卡。
signal chosen(code: int, zone: String, inspect: bool, index: int)
signal dropped(code: int, source: String, target: String, index: int, destination: int)
signal shortcut(action: String, tile: Button)

const Slot = preload("res://features/decks/workshop/slot.gd")
const Face = preload("thumbnail.gd")
enum Mode { PRESS, SCROLL, DRAG }
const TOUCH_SLOP := 14.0
const MOUSE_SLOP := 8.0
const MOUSE := -1

var _canvas: Control
var _pool: Control
var _board: Control
var _finger := MOUSE
var _origin: Vector2
var _tile: Slot
var _binding := 0
var _code := 0
var _source := ""
var _index := -1
var _preview: Face
var _hold := Timer.new()
var _scroll_y := 0.0
var _velocity := 0.0
var _last_motion := 0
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
	var begin := _begin.bind(tile)
	if tile.gui_input.is_connected(begin): return
	tile.star = _star
	tile.gui_input.connect(begin)
	tile.pressed.connect(_activate.bind(tile))

func _activate(tile: Slot) -> void:
	if not is_processing_input() and tile.is_visible_in_tree():
		chosen.emit(tile.data.id,tile.zone,false,tile.get_index())

func _begin(event: InputEvent, tile: Slot) -> void:
	if is_processing_input(): return
	if event is InputEventMouseButton and event.pressed and not event.canceled:
		# 触屏已用原生事件判向，不让模拟鼠标双击再次提交加卡。
		if event.device==InputEvent.DEVICE_ID_EMULATION:
			tile.accept_event()
			return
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
	elif event is InputEventScreenTouch and event.pressed and not event.canceled:
		_finger = event.index
	else: return
	tile.accept_event()
	_tile = tile
	_binding = tile.binding_revision
	_code = tile.data.id
	_source = tile.zone
	_index = tile.get_index()
	_origin = tile.get_global_transform_with_canvas()*event.position
	_scroll_y = _pool.scroll.scroll_vertical
	_velocity = 0.0
	_mode = Mode.PRESS
	set_process_input(true)
	_hold.start()

func _active() -> bool:
	# 一旦纵滑，输入归卡池。起点的卡位可以换牌、隐藏甚至被释放。
	if _mode==Mode.SCROLL:
		return _pool.is_visible_in_tree() and _pool.get_mouse_filter_with_override()!=Control.MOUSE_FILTER_IGNORE
	return is_instance_valid(_tile) and _tile.is_visible_in_tree() and _tile.binding_revision==_binding \
		and _tile.data.id==_code and _tile.get_mouse_filter_with_override()!=Control.MOUSE_FILTER_IGNORE

func _input(event: InputEvent) -> void:
	if not _active():
		cancel()
		return
	if _finger!=MOUSE and event is InputEventMouse and event.device==InputEvent.DEVICE_ID_EMULATION:
		get_viewport().set_input_as_handled()
		return
	if event.is_action_pressed("ui_cancel") or (event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_RIGHT and event.pressed):
		cancel()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventScreenTouch and event.index==_finger and event.canceled:
		cancel()
	elif event is InputEventScreenTouch and event.pressed and event.index!=_finger:
		# 第二指不能在拖动过程中操作另一张牌或触发下方按钮。
		cancel()
	elif _finger == MOUSE:
		if event is InputEventMouseMotion:
			_move(event.position)
		elif event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT and not event.pressed:
			if event.canceled: cancel()
			else: _release(event.position)
		elif event is InputEventMouseButton and event.pressed:
			cancel()
			return
		else: return
	elif event is InputEventScreenDrag and event.index==_finger:
		_move(event.position)
		if _mode==Mode.SCROLL:
			_velocity = -_canvas.get_global_transform_with_canvas().affine_inverse().basis_xform(event.velocity).y
			_last_motion = Time.get_ticks_msec()
	elif event is InputEventScreenTouch and event.index==_finger and not event.pressed:
		_release(event.position)
	else: return
	get_viewport().set_input_as_handled()

func _move(point: Vector2) -> void:
	var local := _canvas.get_global_transform_with_canvas().affine_inverse()
	var delta := local*point-local*_origin
	if _mode==Mode.PRESS:
		if delta.length()<(MOUSE_SLOP if _finger==MOUSE else TOUCH_SLOP): return
		_hold.stop()
		# 快速甩到牌盘时第一帧可能已经越过卡池。只有仍在卡池、且确实能滚动时才锁定纵滑。
		var bar: VScrollBar = _pool.scroll.get_v_scroll_bar()
		if _source=="pool" and absf(delta.x)<=absf(delta.y)*1.25 and bar.max_value>bar.page and _board.over(point).is_empty():
			_mode = Mode.SCROLL
			_tile = null
		else:
			_mode = Mode.DRAG
			_preview.setup(_tile.data)
			_preview.show()
	if _mode==Mode.SCROLL:
		# 到边界时丢弃超拖距离，反向一像素也能立即跟手。
		var bar: VScrollBar = _pool.scroll.get_v_scroll_bar()
		_scroll_y = clampf(_scroll_y-delta.y,0.0,maxf(0,bar.max_value-bar.page))
		_pool.scroll.scroll_vertical = roundi(_scroll_y)
		_origin = point
	else:
		_preview.position = local*point-_preview.size*Vector2(0.5,0.82)
		_board.highlight(_board.over(point))

func _release(point: Vector2) -> void:
	_move(point)
	var kind := _mode
	if kind==Mode.SCROLL:
		cancel()
		if _finger!=MOUSE and Time.get_ticks_msec()-_last_motion<100: _pool.glide(_velocity)
		return
	var target: String = "pool" if _pool.over(point) else _board.over(point)
	if kind==Mode.PRESS:
		_tile.grab_focus()
	cancel()
	if kind==Mode.PRESS:
		chosen.emit(_code,_source,false,_index)
	elif kind==Mode.DRAG and not target.is_empty() and not (_source=="pool" and target=="pool"):
		var destination: int = _board.index_at(target,point) if _source==target else -1
		if _source!=target or (destination>=0 and destination!=_index):
			dropped.emit(_code,_source,target,_index,destination)

func _inspect() -> void:
	if not _active() or _mode!=Mode.PRESS:
		cancel()
		return
	_tile.grab_focus()
	cancel()
	chosen.emit(_code,_source,true,_index)

func cancel() -> void:
	set_process_input(false)
	_hold.stop()
	_pool.stop_glide()
	_preview.hide()
	_board.highlight("")
	_tile = null
	_mode = Mode.PRESS

func _notification(what: int) -> void:
	if what==NOTIFICATION_APPLICATION_PAUSED and is_instance_valid(_pool): cancel()
