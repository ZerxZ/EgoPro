extends Button

const Palette := preload("res://generated/egogui/palette.gd")

const Portrait := preload("res://features/lobby/cast/portrait.gd")

var member_id: String
var _art: Portrait
var _title: String
var _role: String
var _order := -1


func configure(person: Dictionary) -> void:
	member_id = person.id
	_title = person.name
	_role = person.role
	_art = Portrait.new(person.portrait)
	tooltip_text = _title + "  ·  " + _role
	clip_contents = true
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	custom_minimum_size = Vector2(0, 175)
	size_flags_horizontal = SIZE_EXPAND_FILL
	for key in ["normal", "hover", "pressed", "focus"]:
		add_theme_stylebox_override(key, StyleBoxEmpty.new())
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)


func mark(index: int) -> void:
	_order = index
	queue_redraw()


func _draw() -> void:
	if _art == null:
		return
	var w := size.x
	var h := size.y
	var area := Rect2(Vector2.ZERO, size)
	var selected := _order >= 0
	var base := Palette.primary() if selected else Palette.paper().lerp(Palette.primary(),0.3)
	draw_rect(area, base.lightened(0.13) if is_hovered() else base)
	draw_circle(Vector2(w * 0.22, h * 0.52), h * 0.44, Color("f5fcff96"))
	if _art.texture:
		var crop := _art.bounds(w * 0.235, 8, minf(w * 0.82, h * 1.62))
		draw_texture_rect(_art.texture, crop, false)
	var bg := Color(Palette.deep(),0.95) if selected else Color(Palette.paper(),0.96)
	draw_colored_polygon(PackedVector2Array([
		Vector2(w * 0.49, 0), Vector2(w, 0), size, Vector2(w * 0.40, h)
	]), bg)
	var ink := Color.WHITE if selected else Palette.ink()
	var sub := Palette.glow() if selected else Palette.muted()
	var font := get_theme_font("font")
	var x := w * 0.51
	var room := w - x - 10
	var title_size := 27
	while title_size > 18 and font.get_string_size(_title, HORIZONTAL_ALIGNMENT_LEFT, -1, title_size).x > room:
		title_size -= 1
	draw_string(font, Vector2(x, h * 0.52), _title, HORIZONTAL_ALIGNMENT_LEFT, room, title_size, ink)
	draw_string(font, Vector2(x, h * 0.52 + 33), _role, HORIZONTAL_ALIGNMENT_LEFT, room, 20, sub)
	if selected:
		draw_colored_polygon(PackedVector2Array([
			Vector2(w - 67, 0), Vector2(w, 0), Vector2(w, 38), Vector2(w - 77, 38)
		]), Palette.gold())
		draw_string(font, Vector2(w - 49, 27), "%02d" % (_order + 1), HORIZONTAL_ALIGNMENT_LEFT, -1, 21, Palette.on_gold())
	draw_rect(area.grow(-1.5), Palette.accent() if selected else Color("8eb5cb"), false, 3.0)
	if has_focus():
		draw_rect(area.grow(-7), Palette.gold(), false, 3.0)
