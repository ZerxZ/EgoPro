@tool
extends RefCounted
## 二维盘面使用同一份透视投影做绘制与拾取。坐标均属于 DuelBoard2D 所在的舞台。
## 棋盘宽七列，纵深五行。额外怪兽区两旁留出三个空隙，供阶段条使用。

const HandLayout := preload("res://frontend/duel/components/duel_hand_layout.gd")
const FAR_SCALE := 0.665
const TOP_HAND := 0.14
const BOTTOM_HAND := 0.21
const PITCH := 7.0

var play_rect := Rect2()
var field := Rect2()
var polygons: Dictionary[String, PackedVector2Array] = {}
var rects: Dictionary[String, Rect2] = {}
var phases: Array[Rect2] = []


func fit(available: Rect2) -> void:
	play_rect = available
	var free_height := available.size.y * (1.0 - TOP_HAND - BOTTOM_HAND)
	var width := minf(available.size.x * 0.96, free_height * 1.66)
	var height := minf(free_height, width * 0.85)
	var start_y := available.position.y + available.size.y * TOP_HAND + (free_height - height) * 0.5
	field = Rect2(available.get_center().x - width * 0.5, start_y, width, height)
	polygons.clear()
	rects.clear()
	phases.clear()

	for n in 5:
		var col := float(n - 2)
		_place("oppo:S%d" % (5 - n), col, 0.16, 0.995)
		_place("oppo:M%d" % (5 - n), col, 1.04, 1.91)
		_place("self:M%d" % (n + 1), col, 3.09, 3.96)
		_place("self:S%d" % (n + 1), col, 4.005, 4.84)
	_place("shared:EMZ_L", -1.0, 2.08, 2.92)
	_place("shared:EMZ_R", 1.0, 2.08, 2.92)
	# 除外区沿同列叠入中线两侧，避免在侧栏下再挤一列。
	_place("oppo:DECK", -3.0, 0.02, 0.81, 0.86)
	_place("oppo:EX", 3.0, 0.02, 0.81, 0.86)
	_place("oppo:GY", -3.0, 0.88, 1.67, 0.86)
	_place("oppo:F", 3.0, 0.88, 1.67, 0.86)
	_place("oppo:BAN", -3.0, 1.74, 2.45, 0.86)
	_place("self:BAN", 3.0, 2.55, 3.26, 0.86)
	_place("self:F", -3.0, 3.33, 4.12, 0.86)
	_place("self:GY", 3.0, 3.33, 4.12, 0.86)
	_place("self:EX", -3.0, 4.19, 4.98, 0.86)
	_place("self:DECK", 3.0, 4.19, 4.98, 0.86)

	var unit := project(1.0, 2.5).x - project(0.0, 2.5).x
	var badge_size := Vector2(unit * 0.44, minf(unit * 0.31, 31.0))
	for x: float in [-2.235, -1.755, -0.24, 0.24, 1.755, 2.235]:
		phases.append(Rect2(project(x, 2.5) - badge_size * 0.5, badge_size))


func project(col: float, row: float) -> Vector2:
	var depth := row / 5.0
	var scale := FAR_SCALE / (1.0 - depth * (1.0 - FAR_SCALE))
	return Vector2(field.get_center().x + field.size.x * col * scale / PITCH,
			field.position.y + field.size.y * depth * scale)


func _place(key: String, col: float, top: float, bottom: float, span := 0.956) -> void:
	var left := col - span * 0.5
	var right := col + span * 0.5
	var points := PackedVector2Array([project(left, top), project(right, top),
			project(right, bottom), project(left, bottom)])
	polygons[key] = points
	# 文字、动画锚点使用中线宽度，卡位和命中始终使用四个真实顶点。
	var x := (points[0].x + points[3].x) * 0.5
	var end_x := (points[1].x + points[2].x) * 0.5
	rects[key] = Rect2(x, points[0].y, end_x - x, points[2].y - points[0].y)


func pick(point: Vector2, allowed: Array[String]) -> String:
	if not field.has_point(point):
		return ""
	for zone in polygons:
		if not allowed.is_empty() and not allowed.has(zone):
			continue
		var cell := rects[zone]
		if point.y >= cell.position.y and point.y <= cell.end.y and Geometry2D.is_point_in_polygon(point, polygons[zone]):
			return zone
	return ""


func hand_anchor(opponent: bool) -> Vector2:
	if not opponent:
		return HandLayout.flat_center(play_rect)
	return Vector2(play_rect.get_center().x, play_rect.position.y + play_rect.size.y * TOP_HAND * 0.52)
