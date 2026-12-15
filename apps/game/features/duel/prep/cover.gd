extends RefCounted

const Print := preload("res://generated/egogui/cards/local_print.gd")

## 按凸多边形裁切封面。席位图和选牌缩略图共用同一取景规则。
static func paint(target: Control, art: Texture2D, points: PackedVector2Array, tint: Color,
		portrait_cover := false, zoom := 1.0) -> void:
	if not art:
		target.draw_colored_polygon(points, Color("174068"))
		return
	var box := Rect2(points[0], Vector2.ZERO)
	for point in points:
		box = box.expand(point)
	var dimensions := art.get_size()
	var scale := maxf(box.size.x / dimensions.x, box.size.y / dimensions.y)
	var crop := dimensions * scale * zoom
	# 宽幅取景优先保留人物眼睛和怪兽头部。
	var focal_y := 0.6 if portrait_cover else (0.39 if dimensions.y>dimensions.x*1.25 else 0.17)
	var offset := (crop - box.size) * Vector2(0.5, focal_y)
	var uv := PackedVector2Array()
	for point in points:
		uv.append((point - box.position + offset) / crop)
	if art is Print:
		uv = art.uv * uv
		art = art.atlas
	target.draw_colored_polygon(points, tint, uv, art)
