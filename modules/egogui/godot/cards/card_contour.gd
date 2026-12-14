extends RefCounted
## 圆角沿同一条轮廓绘制纸张、纹理和细线，不为每张卡创建遮罩视口。

static func outline(box: Rect2, radius: float) -> PackedVector2Array:
	var r := minf(radius,minf(box.size.x,box.size.y)*0.5)
	var corner := box.grow(-r)
	var centers := [Vector2(corner.end.x,corner.position.y),corner.end,
		Vector2(corner.position.x,corner.end.y),corner.position]
	var points := PackedVector2Array()
	for i in 4:
		for j in 9:
			points.append(centers[i] + Vector2.UP.rotated((i+j/8.0)*PI/2)*r)
	return points

static func stroke(canvas: Control, points: PackedVector2Array, color: Color, width: float) -> void:
	canvas.draw_polyline(points + PackedVector2Array([points[0]]),color,width,true)

static func fill(canvas: Control, box: Rect2, radius: float, color: Color) -> void:
	canvas.draw_colored_polygon(outline(box,radius),color)

static func textured(canvas: Control, box: Rect2, radius: float, texture: Texture2D, tint := Color.WHITE) -> void:
	var points := outline(box,radius)
	var uv := PackedVector2Array()
	for p in points: uv.append((p-box.position)/box.size)
	canvas.draw_colored_polygon(points,tint,uv,texture)

static func side(path: PackedVector2Array, index: int) -> PackedVector2Array:
	var arc := PackedVector2Array()
	var steps := path.size() >> 2
	var last := steps*index+(steps >> 1)
	for i in steps+1: arc.append(path[last-i])
	return arc
