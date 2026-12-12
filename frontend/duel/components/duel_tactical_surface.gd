@tool
extends RefCounted
## 二维对战的桌面、分区与阶段指示。只读取舞台几何和快照，不接收输入。

const TacticalSky := preload("res://frontend/duel/components/duel_tactical_sky.gd")
const Geometry := preload("res://frontend/duel/components/duel_tactical_layout.gd")
const BoardText := preload("res://frontend/duel/duel_board_text.gd")
const SELF := Color("#63cbff")
const OPPONENT := Color("#ff8891")
const CHAIN := Color("#ffda68")
const PHASE_KEYS := ["duel.board.phase_draw", "duel.board.phase_standby", "duel.board.phase_main_one",
		"duel.board.phase_battle", "duel.board.phase_main_two", "duel.board.phase_end"]
var _sky := TacticalSky.new()
var mat: Texture2D


static func phase_index(phase: String) -> int:
	match phase:
		"Draw": return 0
		"Standby": return 1
		"Main1": return 2
		"Battle", "BattleStart", "BattleStep", "Damage", "DamageCal": return 3
		"Main2": return 4
		"End": return 5
		_: return -1


func draw_sky(view: Control, size: Vector2, play: Rect2) -> void:
	_sky.draw(view, size, play, mat)


static func draw_phase(view: Control, layout: Geometry, phase: String, own_turn: bool,
		chaining: bool, text: BoardText, font: Font) -> void:
	var active := phase_index(phase)
	if active < 0:
		return
	var color := CHAIN if chaining else (SELF if own_turn else OPPONENT)
	for i in layout.phases.size():
		var rect := layout.phases[i]
		var current := i == active
		var tint := color if current else Color("#0b1b2e")
		var points := PackedVector2Array([rect.position + Vector2(3.0, 0.0), Vector2(rect.end.x, rect.position.y),
				rect.end - Vector2(3.0, 0.0), Vector2(rect.position.x, rect.end.y)])
		view.draw_colored_polygon(points, Color(tint, 1.0 if current else 0.92))
		if i <= active:
			view.draw_line(points[3], points[2], Color(color, 0.86), 2.0, true)
		var font_size := clampi(roundi(rect.size.y * 0.59), 8, 16)
		var label := text.ui_text(PHASE_KEYS[i])
		var pos := Vector2(rect.position.x, rect.get_center().y + (font.get_ascent(font_size) - font.get_descent(font_size)) * 0.5)
		view.draw_string(font, pos, label, HORIZONTAL_ALIGNMENT_CENTER, rect.size.x, font_size,
				Color("#091a30") if current else (Color("#eaf5ff") if i < active else Color("#a3bad3")))


static func frame(view: Control, quad: PackedVector2Array, tint: Color, width: float) -> void:
	view.draw_polyline(PackedVector2Array([quad[0], quad[1], quad[2], quad[3], quad[0]]), tint, width, true)


static func draw_cell(view: Control, quad: PackedVector2Array, key: String, empty: bool) -> void:
	var shared := key.begins_with("shared:")
	var team := SELF if key.begins_with("self:") else OPPONENT
	var color := Color("#b6d6ef") if shared else team
	var pendulum := key.ends_with(":S1") or key.ends_with(":S5")
	if pendulum:
		color = SELF if key.ends_with(":S1") else OPPONENT
	if key.ends_with(":F"):
		color = Color("#82d8c7")
	view.draw_colored_polygon(quad, Color(0.043, 0.12, 0.216, 0.44))
	view.draw_colored_polygon(quad, Color(color, 0.21 if pendulum else 0.105))
	frame(view, quad, Color(color, 0.78 if shared or pendulum else 0.60), 1.6)
	if not empty:
		return
	var center := (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25
	var size := minf(quad[1].x - quad[0].x, quad[2].y - quad[1].y)
	var dx := Vector2(size * 0.21, 0.0)
	var dy := Vector2(0.0, size * 0.26)
	if pendulum or key.ends_with(":F"):
		var diamond := PackedVector2Array([center - dy, center + dx, center + dy, center - dx])
		view.draw_colored_polygon(diamond, Color(color, 0.17))
		frame(view, diamond, Color(color, 0.82), 1.6)
		view.draw_line(center - dx, center + dx, color, 1.5, true)
		if key.ends_with(":F"):
			view.draw_arc(center, size * 0.31, 0.0, TAU, 28, Color(color, 0.6), 1.5, true)
	elif shared:
		view.draw_line(center - dx, center + dx, Color(color, 0.4), 1.4, true)
		view.draw_line(center - dy, center + dy, Color(color, 0.4), 1.4, true)


static func draw_highlight(view: Control, quad: PackedVector2Array, kind: String, hovered: bool,
		clock: float) -> void:
	if kind.is_empty() and not hovered:
		return
	var tint := Color("#8deafa")
	match kind:
		"attack": tint = Color("#ff7166")
		"select": tint = CHAIN
		"set": tint = Color("#dea6ff")
		"action": tint = Color("#57e5fc")
		"": tint = Color.WHITE
	var pulse := 0.5 + 0.5 * sin(clock * 5.2)
	if not kind.is_empty():
		view.draw_colored_polygon(quad, Color(tint, 0.09 + pulse * 0.10))
		frame(view, quad, Color(tint, 0.18 + pulse * 0.10), 6.0)
	frame(view, quad, Color(tint, 0.91), 2.1 if hovered else 2.7)
	for i in 4:
		var start := quad[i]
		for step: int in [-1, 1]:
			var end := start.lerp(quad[(i + step + 4) % 4], 0.19)
			view.draw_line(start, end, Color.WHITE if hovered else tint, 4.0, true)

