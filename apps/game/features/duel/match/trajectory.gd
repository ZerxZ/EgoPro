extends Control
## 仅提示拖动方向和引擎已给出的目标，不标记尚待询问的卡为合法目标。
var _start := Vector2.ZERO
var _end := Vector2.ZERO
var _aim := false
var _lock := Rect2()
var _lane := preload("attack_lane.gd").new()

func _ready() -> void:
	add_child(_lane)

func aim(origin: Vector2, dest: Vector2, attacking: bool, cell: Rect2) -> void:
	_start = origin
	_end = dest
	_aim = not attacking
	if attacking: _lane.point(origin,cell.get_center() if cell.has_area() else dest,cell.size.y if cell.has_area() else 92.)
	else: _lane.hide()
	_lock = cell
	queue_redraw()

func clear() -> void:
	_aim = false
	_lane.hide()
	queue_redraw()

func _draw() -> void:
	if not _aim or _start.distance_to(_end)<28: return
	var shade := Color("58e6ff")
	var offset := (_end-_start).orthogonal().normalized()*minf(67,_start.distance_to(_end)*0.22)
	var mid := (_start+_end)*0.5+offset
	var path := PackedVector2Array()
	for i in 41:
		var t := i/40.0
		path.append(_start.lerp(mid,t).lerp(mid.lerp(_end,t),t))
	if _lock.has_area():
		draw_rect(_lock,Color(shade,0.18))
		draw_rect(_lock,shade,false,4,true)
	draw_polyline(path,Color("071329cc"),10,true)
	draw_polyline(path,shade,5,true)
	for j in range(2,38,4):
		draw_circle(path[j],3.7,Color.WHITE,true,-1,true)
	var axis := _end.direction_to(mid)
	var normal := axis.orthogonal()
	var head := PackedVector2Array([_end-axis*7,_end+axis*27+normal*16,_end+axis*21,_end+axis*27-normal*16])
	draw_colored_polygon(head,shade)
	head.append(head[0])
	draw_polyline(head,Color.WHITE,2,true)
