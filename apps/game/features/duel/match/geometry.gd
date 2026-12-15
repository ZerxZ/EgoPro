extends RefCounted
## 棋盘绘制、点选、阶段条与拖放共用投影。光标不能吸附到相邻合法区域。

var rects := {}
var polygons := {}
var phases: Array[Rect2] = []
var origin: Vector2
var _unit: float
var _pitch: float
var _flat: bool

static func key(side: String, zone: String, slot: int) -> String:
	if zone in ["Extra","Deck","Grave","Removed"]:
		return side + ":" + zone
	if zone == "MonsterZone" and slot >= 5:
		return "EM:" + str(slot if side == "A" else 11-slot)
	return "%s:%s:%s" % [side,zone,slot]

func fit(dim: Vector2, flat: bool, offset := Vector2.ZERO) -> void:
	rects.clear()
	polygons.clear()
	phases.clear()
	_flat = flat
	_unit = minf(dim.y / 5.08,dim.x/6.60)
	_pitch = minf(dim.x/7.12,_unit*1.48)
	origin = dim * 0.5+offset
	if _unit <= 0.0: return
	for side in ["A","B"]:
		var direction := 1 if side == "A" else -1
		for i in 5:
			var x := (i-2) * direction
			_cell(key(side,"MonsterZone",i),x,0.98*direction,0.94)
			_cell(key(side,"SpellZone",i),x,1.97*direction,0.94)
		_cell(key(side,"SpellZone",5),-3*direction,0.98*direction,0.94)
		_cell(key(side,"Extra",0),-3*direction,1.97*direction,0.94)
		_cell(key(side,"Deck",0),3*direction,1.97*direction,0.94)
		_cell(key(side,"Grave",0),3*direction,0.98*direction,0.94)
		_cell(key(side,"Removed",0),3*direction,0.0,0.88)
	_cell("EM:5",-1,0,0.91)
	_cell("EM:6",1,0,0.91)
	var badge := Vector2((_point(1,0).x-origin.x)*0.46,clampf(_unit*0.41,38,53))
	for x: float in [-2.25,-1.75,-0.25,0.25,1.75,2.25]:
		phases.append(Rect2(_point(x,0)-badge*0.5,badge))

func _point(x: float, y: float) -> Vector2:
	var scale_at_row := 1.0 if _flat else 1.0 + (y-2.5)*0.044
	var depth := y if _flat else y-absf(y)*(2.5-absf(y))*0.025
	return origin + Vector2(x*_pitch*scale_at_row,depth*_unit)

func _cell(tag: String, x: float, y: float, span: float) -> void:
	var half := span/2
	var tl := _point(x-0.47,y-half)
	var tr := _point(x+0.47,y-half)
	var br := _point(x+0.47,y+half)
	var bl := _point(x-0.47,y+half)
	var cut := Vector2.RIGHT * minf(13.0,(tr.x-tl.x)*0.13)
	var edge := (bl-tl).normalized()*cut.x
	polygons[tag] = PackedVector2Array([tl+cut,tr-cut,tr+edge,br-(br-tr).normalized()*cut.x,
		br-cut,bl+cut,bl-edge,tl+edge])
	var left := (tl.x+bl.x)*0.5
	rects[tag] = Rect2(left,tl.y,(tr.x+br.x)*0.5-left,bl.y-tl.y)

func pick(point: Vector2) -> String:
	for tag: String in polygons:
		var r: Rect2 = rects[tag]
		if point.y >= r.position.y and point.y <= r.end.y and Geometry2D.is_point_in_polygon(point,polygons[tag]):
			return tag
	return ""

# 横屏手牌与两个牌堆重叠在同一高度，手牌的扇面和命中区都要给堆顶留出空间。
func hand_band(band: Rect2) -> Rect2:
	if not rects.has("A:Extra"): return band
	var pile: Rect2 = rects["A:Extra"]
	var inset := pile.get_center().x+pile.size.y*0.28
	return band.grow_individual(-inset,0,-inset,0)
