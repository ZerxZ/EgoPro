extends RefCounted
## 九宫格按左下到右上排列，中心位留空。只有实战牌位随对方席位旋转。
const Sheet := preload("card_sheet.gd")
const BORDER := Color("041224")
const RED := Color("ff1737")

static func paint(s: Sheet, box: Rect2, small := false) -> void:
	if s.frame != "link": return
	_markers(s.canvas,box.grow(-5),s.data.link_markers,false,small,2.1 if small else 1.0)

static func field(canvas: Control, zone: Rect2, mask: int, opposite: bool) -> void:
	# 场上按格子边沿定位，给中央的插画和下方的实时攻守让位。
	var scale := clampf(minf(zone.size.x,zone.size.y)/164.0,0.19,0.49)
	_markers(canvas,zone.grow(-6*scale),mask,opposite,true,scale)

static func _markers(canvas: Control, box: Rect2, mask: int, opposite: bool, active_only: bool, scale: float) -> void:
	for i in 9:
		if i == 4: continue
		var active := (mask & (1<<i)) != 0
		if active_only and not active: continue
		var step := Vector2(i%3-1,1-floori(i/3.0))
		if opposite: step = -step
		var corner := step.length_squared()>1
		var tip := box.get_center()+step*box.size*0.5
		var axis := step.normalized()
		if active:
			_lit(canvas,tip,axis,corner,scale)
		else:
			_slot(canvas,tip,axis,corner)

static func _slot(canvas: Control, tip: Vector2, axis: Vector2, corner: bool) -> void:
	var base := tip-axis*(24 if corner else 16)
	var wing := axis.orthogonal()*(24 if corner else 29)
	var edge := PackedVector2Array([base-wing,tip,base+wing])
	canvas.draw_polygon(edge,[Color("0514299a"),BORDER,Color("0514299a")])
	canvas.draw_polyline(edge,BORDER,7,true)
	canvas.draw_polyline(edge,Color("cbe4f3d9"),3,true)
	canvas.draw_line(base-wing,base+wing,Color("d6ecffad"),1.5,true)

static func _lit(canvas: Control, tip: Vector2, axis: Vector2, corner: bool, scale: float) -> void:
	var length := (42.0 if corner else 29.0)*scale
	var wing := axis.orthogonal()*(42.0 if corner else 40.0)*scale
	var base := tip-axis*length
	# 底边后方的色光逐渐透明，三角形本身始终保留三条实边。
	var clear := Color(RED,0)
	var glow := Color(RED,0.44)
	canvas.draw_polygon([base-wing,base+wing,base+wing*0.35-axis*length,base-wing*0.35-axis*length],
		[glow,glow,clear,clear])
	var triangle := PackedVector2Array([tip,base+wing,base-wing])
	canvas.draw_colored_polygon(triangle,BORDER)
	triangle.append(tip)
	canvas.draw_polyline(triangle,BORDER,9*scale,true)
	canvas.draw_polyline(triangle,Color("fff6df"),4*scale,true)
	var point := tip-axis*5.2*scale
	var tail := base+axis*4.2*scale
	canvas.draw_polygon([point,tail+wing*0.74,tail],[Color("ffb49a"),RED,Color("ef0427")])
	canvas.draw_polygon([point,tail,tail-wing*0.74],[Color("ffb49a"),RED,Color("af001e")])
