extends Control
## 只负责卡面、触摸翻页和亮边。可跳过演出，动画不回调交易。

signal turn(direction: int)

const StageSkin := preload("res://frontend/rpg/stage_skin.gd")
const FOIL := {"N": Color("c2d7e8"), "R": Color("6ee5ff"), "SR": Color("bea1ff"), "UR": Color("ffce66"), "SER": Color("ff93bd")}

var _c: Dictionary
var _pull: Dictionary
var _font: Font
var _art: Texture2D
var _pointer := -2
var _start := Vector2.ZERO
var _shine := 1.0


func setup(colors: Dictionary, font: Font, pull: Dictionary, info: Dictionary, animate: bool) -> void:
	_c = colors
	_font = font
	_pull = pull
	clip_contents = true
	size_flags_horizontal = SIZE_EXPAND_FILL
	size_flags_vertical = SIZE_EXPAND_FILL
	if pull.is_empty():
		mouse_filter = MOUSE_FILTER_IGNORE
		return
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	if not info.art_path.is_empty() and FileAccess.file_exists(info.art_path):
		_art = CardTextureCache.get_card_art(pull.code, info.art_path, info.card_type, info.attribute)
	if animate:
		_shine = 0.0
		create_tween().tween_method(_sweep, 0.0, 1.0, 0.36)


func _sweep(amount: float) -> void:
	_shine = amount
	queue_redraw()


func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		_handle(event.index, event.position, event.pressed, event.canceled)
	elif event is InputEventMouseButton and event.device != -1 and event.button_index == MOUSE_BUTTON_LEFT:
		_handle(-1, event.position, event.pressed, event.canceled)


func _handle(pointer: int, pos: Vector2, down: bool, canceled: bool) -> void:
	if down and _pointer == -2:
		_start = pos
		_pointer = pointer
	elif not down and _pointer == pointer:
		_pointer = -2
		if canceled: return
		var delta := pos - _start
		if delta.length() < 15:
			turn.emit(1)
		elif absf(delta.x) > maxf(34, absf(delta.y) * 1.25):
			turn.emit(-1 if delta.x > 0 else 1)
	accept_event()


func _draw() -> void:
	if _c.is_empty() or size.x < 32 or size.y < 32: return
	var foil: Color = FOIL.get(_pull.get("rarity", ""), _c.sky)
	var mid := size * 0.5
	var short_side := minf(size.x, size.y)
	draw_style_box(StageSkin.raised(_c.navy, _c, _c.line), Rect2(Vector2.ZERO, size))
	for stripe in range(-4, 9):
		StageSkin._slash(self, size.x * stripe * 0.18, 0, 1.5, size.y, size.y * 0.54, Color(foil, 0.1))
	for i in 3:
		draw_arc(mid, short_side * (0.36 + i * 0.07), 0, TAU, 96, Color(foil, 0.24), 1.5, true)
	for corner in [Vector2(-1, -1), Vector2(1, 1)]:
		var edge: Vector2 = mid + (mid - Vector2.ONE * 15) * corner
		draw_line(edge, edge - Vector2(corner.x * 36, 0), foil, 3.0)
		draw_line(edge, edge - Vector2(0, corner.y * 16), foil, 3.0)
	var height := minf(size.y * 0.84, size.x * 1.10)
	var frame := Vector2(height * 0.69, height)
	var rect := Rect2(mid - frame * 0.5 + Vector2(0, 8 * (1 - _shine)), frame)
	for glow in 5:
		draw_style_box(StageSkin.box(Color(foil, 0.055), Color.TRANSPARENT, 0, 12), rect.grow(5 + glow * 5))
	draw_style_box(StageSkin.box(_c.navy, foil, 2, 9), rect.grow(4))
	if _art:
		var fit := _art.get_size()
		fit *= minf(frame.x / fit.x, frame.y / fit.y)
		draw_texture_rect(_art, Rect2(rect.get_center() - fit * 0.5, fit), false)
		if frame.y - fit.y > frame.y * 0.22:
			_print_badges(rect, foil)
	else:
		_emblem(rect, foil)
	if _shine < 1:
		var x := lerpf(-frame.x, frame.x, _shine)
		StageSkin._slash(self, rect.position.x + x, rect.position.y, 22, height, height * 0.42, Color(foil, 0.24 * sin(_shine * PI)))


func _print_badges(rect: Rect2, foil: Color) -> void:
	var w := rect.size.x
	var h := rect.size.y
	var y := rect.position.y + h * 0.07
	for side in [0.09, 0.70]:
		draw_line(Vector2(rect.position.x + w * side, y), Vector2(rect.position.x + w * (side + 0.21), y), foil, 1.8)
	draw_string(_font, rect.position + Vector2(0, h * 0.095), _pull.rarity, HORIZONTAL_ALIGNMENT_CENTER, w, maxi(10, roundi(w * 0.11)), foil)
	draw_string(_font, rect.position + Vector2(0, h * 0.95), "# " + str(_pull.code), HORIZONTAL_ALIGNMENT_CENTER, w, maxi(9, roundi(w * 0.065)), Color.WHITE)


func _emblem(rect: Rect2, foil: Color) -> void:
	# 无本地卡图时使用编号与星轨纹章，避免混淆占位图和原卡面。
	var center := rect.get_center()
	var w := rect.size.x
	var h := rect.size.y
	var code: int = _pull.get("code", 0)
	draw_rect(rect.grow(-5), Color(foil, 0.14))
	for i in 5:
		draw_arc(center, w * (0.26 + 0.023 * i), 0, TAU, 8, Color(foil, 0.22 + 0.1 * i), 1.5, true)
	for i in 8:
		var ray := Vector2.from_angle(PI / 4 * i)
		var radius := 0.32 if i % 2 == 0 else 0.16 + 0.04 * ((code >> i) & 1)
		var tip := center + ray * w * radius
		var wing := ray.orthogonal() * w * 0.06
		draw_colored_polygon(PackedVector2Array([center, center + wing, tip]), foil)
		draw_colored_polygon(PackedVector2Array([center, center - wing, tip]), Color(foil, 0.46))
	if code:
		draw_string(_font, rect.position + Vector2(0, h * 0.20), _pull.rarity, HORIZONTAL_ALIGNMENT_CENTER, w, maxi(10, roundi(w * 0.16)), foil)
		draw_string(_font, rect.position + Vector2(0, h * 0.91), str(code), HORIZONTAL_ALIGNMENT_CENTER, w, maxi(9, roundi(w * 0.11)), Color.WHITE)
	else:
		for i in 9:
			for edge in [0.0, 0.94]:
				draw_rect(Rect2(rect.position + Vector2(w * 0.11 * i, h * edge), Vector2(w * 0.10, h * 0.06)), Color(foil, 0.6))
