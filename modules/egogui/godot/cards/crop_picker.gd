extends Control
## 选框只保留原图归一坐标，横竖屏切换和不同分辨率的缩图共用同一取景。

signal adjusted

const MIN_SIDE := 0.11
const CORNERS := [Vector2.ZERO, Vector2.RIGHT, Vector2.ONE, Vector2.DOWN]
const AQUA := Color("71e4ff")

var image: Texture2D
var area := Rect2(0,0,1,1)
var _pointer := -2
var _corner := -1
var _offset := Vector2.ZERO


func _init() -> void:
	focus_mode = FOCUS_ALL
	mouse_force_pass_scroll_events = false
	mouse_default_cursor_shape = CURSOR_MOVE
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)


func _box() -> Rect2:
	var scale_fit := (size-Vector2(24,24))/image.get_size()
	var extent := image.get_size()*minf(scale_fit.x,scale_fit.y)
	return Rect2((size-extent)*0.5,extent)


func _draw() -> void:
	if not image or size.x<=24 or size.y<=24: return
	var box := _box()
	var window := Rect2(box.position+box.size*area.position,box.size*area.size)
	draw_rect(Rect2(Vector2.ZERO,size),Color("04101cb0"))
	draw_texture_rect(image,box,false)
	var shade := Color("020912bf")
	draw_rect(Rect2(box.position,Vector2(box.size.x,window.position.y-box.position.y)),shade)
	draw_rect(Rect2(box.position.x,window.end.y,box.size.x,box.end.y-window.end.y),shade)
	draw_rect(Rect2(box.position.x,window.position.y,window.position.x-box.position.x,window.size.y),shade)
	draw_rect(Rect2(window.end.x,window.position.y,box.end.x-window.end.x,window.size.y),shade)
	draw_rect(window,AQUA,false,2)
	if _pointer!=-2:
		for step: float in [1.0/3,2.0/3]:
			var p: Vector2 = window.position+window.size*step
			draw_line(Vector2(p.x,window.position.y),Vector2(p.x,window.end.y),Color.WHITE*0.55)
			draw_line(Vector2(window.position.x,p.y),Vector2(window.end.x,p.y),Color.WHITE*0.55)
	for corner: Vector2 in CORNERS:
		var point := window.position+corner*window.size
		var inward := Vector2.ONE-corner*2
		var ink := Color("ffe07c") if has_focus() else Color.WHITE
		draw_line(point,point+Vector2.RIGHT*inward.x*14,ink,5)
		draw_line(point,point+Vector2.DOWN*inward.y*14,ink,5)


func zoom() -> float:
	return 1.0/maxf(area.size.x,area.size.y)


func max_zoom() -> float:
	return maxf(zoom(),zoom()*minf(area.size.x,area.size.y)/MIN_SIDE)


func zoom_to(value: float, anchor := Vector2(-1,-1)) -> void:
	if not area.has_point(anchor): anchor = area.get_center()
	var extent := (area.size*zoom()/clampf(value,1.0,max_zoom())).min(Vector2.ONE)
	_move(anchor-(anchor-area.position)*extent/area.size,extent)


func _move(origin: Vector2, extent: Vector2) -> void:
	var next := Rect2(origin.clamp(Vector2.ZERO,Vector2.ONE-extent),extent)
	if next.is_equal_approx(area): return
	area = next
	queue_redraw()
	adjusted.emit()


func _button(index: int, pos: Vector2, pressed: bool) -> void:
	if pressed and _pointer==-2:
		grab_focus()
		_pointer = index
		var box := _box()
		var p := (pos-box.position)/box.size
		_corner = -1
		var nearest := 17.0
		for i in CORNERS.size():
			var handle: Vector2 = area.position+area.size*CORNERS[i]
			var distance := ((handle-p)*box.size).length()
			if distance<nearest:
				nearest = distance
				_corner = i
				_offset = p-handle
		if _corner<0:
			_offset = p-area.position if area.has_point(p) else area.size*0.5
			_drag(pos)
	elif not pressed and _pointer==index:
		_pointer = -2
	queue_redraw()


func _drag(pos: Vector2) -> void:
	var box := _box()
	var p := (pos-box.position)/box.size-_offset
	if _corner<0:
		_move(p,area.size)
		return
	var anchor: Vector2 = area.end-area.size*CORNERS[_corner]
	var direction: Vector2 = CORNERS[_corner]*2-Vector2.ONE
	var extent := ((p.clamp(Vector2.ZERO,Vector2.ONE)-anchor)*direction).max(Vector2.ONE*MIN_SIDE)
	_move(anchor.min(anchor+extent*direction),extent)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		if event.button_index==MOUSE_BUTTON_LEFT:
			_button(-1,event.position,event.pressed)
		elif event.pressed and event.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
			var box := _box()
			var factor := 1.12 if event.button_index==MOUSE_BUTTON_WHEEL_UP else 1.0/1.12
			zoom_to(zoom()*factor,(event.position-box.position)/box.size)
		else: return
	elif event is InputEventScreenTouch:
		_button(event.index,event.position,event.pressed)
	elif (event is InputEventMouseMotion and _pointer==-1) or (event is InputEventScreenDrag and event.index==_pointer):
		_drag(event.position)
	elif event is InputEventKey and event.pressed:
		var step := Vector2.ONE*(10.0 if event.shift_pressed else 1.0)/image.get_size()
		match event.keycode:
			KEY_LEFT: _move(area.position-Vector2.RIGHT*step,area.size)
			KEY_RIGHT: _move(area.position+Vector2.RIGHT*step,area.size)
			KEY_UP: _move(area.position-Vector2.DOWN*step,area.size)
			KEY_DOWN: _move(area.position+Vector2.DOWN*step,area.size)
			KEY_PLUS,KEY_EQUAL,KEY_KP_ADD: zoom_to(zoom()*1.1)
			KEY_MINUS,KEY_KP_SUBTRACT: zoom_to(zoom()/1.1)
			_: return
	else: return
	accept_event()
