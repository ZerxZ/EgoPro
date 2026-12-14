@tool
extends RefCounted
## 二维桌面上的卡面使用与卡位相同的四角插值。背面与正面的选择由视图依据可见信息决定。

const Surface := preload("res://frontend/duel/components/duel_tactical_surface.gd")
const UV := [Vector2.ZERO, Vector2.RIGHT, Vector2.ONE, Vector2.DOWN]


static func points(zone: PackedVector2Array, extent: Vector2, angle: float, shift: Vector2) -> PackedVector2Array:
	var result := PackedVector2Array()
	for uv: Vector2 in UV:
		var offset := ((uv - Vector2(0.5, 0.5)) * extent).rotated(angle) + Vector2(0.5, 0.5)
		var upper := zone[0].lerp(zone[1], offset.x)
		var lower := zone[3].lerp(zone[2], offset.x)
		result.append(upper.lerp(lower, offset.y) + shift)
	return result


static func draw(view: Control, quad: PackedVector2Array, texture: Texture2D,
		frame: Color, opacity := 1.0, layers := 0) -> void:
	if opacity >= 1.0:
		view.draw_colored_polygon(Transform2D(0.0, Vector2(1, 3)) * quad, Color(0.0, 0.03, 0.09, 0.52))
	for i in range(layers, 0, -1):
		var layer := points(quad, Vector2.ONE, 0.0, Vector2(0, i * 1.65))
		view.draw_colored_polygon(layer, frame.darkened(0.62))
		Surface.frame(view, layer, Color(frame, 0.68), 1.0)
	var square := texture != null and texture.get_width() >= texture.get_height() * 0.85
	if square or texture == null:
		view.draw_colored_polygon(quad, Color(frame.darkened(0.56), opacity))
	if texture != null:
		# 方形原画放入自绘卡框，已有长方形全卡图保持整幅显示。
		var art := points(quad, Vector2(0.86, 0.61), 0.0, Vector2.ZERO) if square else quad
		view.draw_colored_polygon(art, Color(Color.WHITE, opacity), PackedVector2Array(UV), texture)
	Surface.frame(view, quad, Color(frame, opacity), 1.4)
