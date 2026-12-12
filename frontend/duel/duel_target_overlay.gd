extends Control
## 可操作区域仍由盘面拾取。这里只画贴着牌位的选择顺序与攻击落点。
var _board: Node
var _order: Array[String] = []
var _aim := ""
var _points := PackedVector2Array()
var _colors: Dictionary


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	set_process(false)
	refresh_colors()


func refresh_colors() -> void:
	_colors = BackendBridge.get_duel_stage_colors()
	queue_redraw()


func show_targets(board: Node, order: Array, aim := "") -> void:
	_board = board
	_aim = aim
	_order.assign(order)
	visible = not _order.is_empty() or not _aim.is_empty()
	set_process(visible)
	if visible:
		_refresh_positions()
		queue_redraw()


func _process(_delta: float) -> void:
	# 3D 镜头回正、画面缩放或旋转时，标记跟随投影位置。
	_refresh_positions()


func _refresh_positions() -> void:
	var points := PackedVector2Array()
	for zone in _order:
		points.append(_board.get_zone_screen_pos(zone))
	if not _aim.is_empty():
		points.append(_board.get_zone_screen_pos(_aim))
	if points != _points:
		_points = points
		queue_redraw()


func _draw() -> void:
	var font := get_theme_default_font()
	var scale_factor := clampf(minf(size.x / 1600.0, size.y / 900.0), 0.85, 1.4)
	var fs := roundi(19 * scale_factor)
	for i in _order.size():
		var at := _points[i] + Vector2(0, -14) * scale_factor
		var text := str(i + 1)
		var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		draw_circle(at + Vector2(0, 3), 20 * scale_factor, Color(_colors.shade, 0.55), true, -1, true)
		draw_circle(at, 19 * scale_factor, _colors.navy, true, -1, true)
		draw_circle(at, 16 * scale_factor, _colors.highlight, true, -1, true)
		draw_string(font, at + Vector2(-width * 0.5, (font.get_ascent(fs) - font.get_descent(fs)) * 0.5),
				text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, _colors.navy)
	if not _aim.is_empty():
		var at := _points[_order.size()]
		for n in 4:
			var a := PI * 0.5 * n
			draw_arc(at, 32 * scale_factor, a - 0.50, a + 0.50, 16, _colors.navy, 8, true)
			draw_arc(at, 32 * scale_factor, a - 0.50, a + 0.50, 16, _colors.highlight, 4, true)
