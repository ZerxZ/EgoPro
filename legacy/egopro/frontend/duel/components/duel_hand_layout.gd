@tool
extends RefCounted
## 手牌在可见窗口中的排布和横移。只记录视觉偏移，不改变协议序号。
const WINDOW := 10
const STRIDE := 72.0
const EDGE_FADE := 0.75
const CARD_W := 120.0
const CARD_H := 172.0
const FLAT_ZOOM := 1.96
var flat := false
var play_rect := Rect2()
var center := Vector2.ZERO
var hover_y := 0.0
var hover_scale := 1.22
var step := 0.0
var scale := 1.0
var offset := 0.0
var limit := 0.0
var _center := 0.0
var _count := 0
var _bottom := 0.0


static func flat_card_height(area: Rect2) -> float:
	return minf(area.size.y * 0.13, area.size.x * 0.115)


static func flat_center(area: Rect2, has_scrollbar: bool = false) -> Vector2:
	var height := flat_card_height(area)
	var inset := maxf(height * 1.1, height * FLAT_ZOOM * 0.5 + (14.0 if has_scrollbar else 4.0))
	return Vector2(area.get_center().x, area.end.y - inset)


func fit(count: int, viewport: Vector2) -> void:
	var visible_count := mini(count, WINDOW)
	var gaps := float(maxi(1, visible_count - 1))
	var first_index := offset / step if step > 0.0 else 0.0
	var was_at_end := _count > 0 and is_equal_approx(offset, limit)
	_bottom = viewport.y
	if flat:
		# 2D 使用中栏的底部手牌区。两端留出放大空间，竖屏按列宽限制牌高。
		var bounds := Rect2(Vector2.ZERO, viewport)
		var area := play_rect.intersection(bounds)
		if not area.has_area():
			area = bounds
		_bottom = area.end.y
		var height := flat_card_height(area)
		scale = height / CARD_H
		hover_scale = scale * FLAT_ZOOM
		step = minf(height * 1.15, (area.size.x * 0.98 - CARD_W * hover_scale) / gaps)
		center = flat_center(area, count > WINDOW)
		hover_y = center.y
	else:
		var span := minf(STRIDE * float(WINDOW - 1), maxf(120.0, viewport.x * 0.55))
		step = minf(114.0, span / gaps)
		scale = clampf(step / 116.0, 0.83, 1.0)
		hover_scale = 1.22
		center = Vector2(viewport.x * 0.5, viewport.y - 60.0)
		hover_y = viewport.y - CARD_H * 0.62 - 14.0
	limit = maxi(0, count - WINDOW) * step
	# 追到末尾时抽牌自动显示新牌，浏览旧牌时保留当前位置。
	offset = limit if was_at_end and count > _count else clampf(first_index * step, 0.0, limit)
	_count = count
	_center = float(visible_count - 1) * 0.5


func scroll_to(value: float) -> void:
	offset = clampf(value, 0.0, limit)


func relative(index: int) -> float:
	return float(index) - _center - offset / step


func opacity(rel: float) -> float:
	if limit <= 0.0:
		return 1.0
	return 1.0 - smoothstep(_center, _center + EDGE_FADE, absf(rel))


func scrollbar() -> Rect2:
	return Rect2(center.x - step * 2.0, _bottom - 11.0, step * 4.0, 6.0)


func thumb(track: Rect2) -> Rect2:
	var width := maxf(16.0, track.size.x * float(WINDOW) / float(_count))
	var start := (track.size.x - width) * offset / limit
	return Rect2(track.position + Vector2(start, 0), Vector2(width, track.size.y))
