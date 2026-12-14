extends Button

const Art = preload("res://features/duel/arena/seat_art.gd")
const Skylight = preload("res://generated/egogui/skin.gd")
const Chevron = preload("res://generated/starcity/art/icons/chevron-right.svg")

var item: Dictionary
var _seat := ""
var _action := ""
var _art: Texture2D
var _marked := false

func configure(data: Dictionary, seat: String, action: String, marked := false) -> void:
	_seat = seat
	_action = action
	_marked = marked
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","focus","hover_pressed"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	for event in [focus_entered,focus_exited,mouse_entered,mouse_exited,button_up,button_down]:
		event.connect(queue_redraw)
	select(data)

func select(data: Dictionary) -> void:
	item = data
	_art = Art.texture(data.art if data.has("art") else data.portrait)
	tooltip_text = data.name
	accessibility_name = "  ".join([_seat, _action, data.name])
	queue_redraw()

func _draw() -> void:
	if item.is_empty() or size.x < 1 or size.y < 1: return
	if item.has("art"):
		_deck()
	else:
		_person()
	var ring := Skylight.SUN if has_focus() else Color("50d9ff")
	if has_focus() or is_hovered() or _marked:
		draw_rect(Rect2(Vector2.ZERO,size).grow(-2),ring,false,4)
	if button_pressed:
		draw_rect(Rect2(Vector2.ZERO,size),Color("0a294633"))

func _person() -> void:
	var w := size.x
	var h := size.y
	var team_b := _seat.begins_with("B")
	var tint := Color("efd6dd") if team_b else Color("add8e6")
	var ink := Color("883356") if team_b else Skylight.BLUE
	var start := w * 0.34
	Art.portrait(self, _art, Rect2(start,0,w-start,h), tint)
	draw_colored_polygon([Vector2.ZERO,Vector2(w*0.52,0),Vector2(w*0.37,h),Vector2(0,h)],Color("f4fbfff5"))
	var left := w * 0.047
	if not _seat.is_empty():
		var span := minf(95, w * 0.21)
		var badge := minf(50,h * 0.25)
		draw_colored_polygon([Vector2.ZERO,Vector2(span+13,0),Vector2(span,badge),Vector2(0,badge)], ink)
		_line(_seat,18,badge/2,span-20,roundi(badge*0.59),Color.WHITE)
	_line(item.name,left,h * 0.48,w*0.38,clampi(roundi(h*0.19),24,46),Skylight.INK)
	if not _action.is_empty():
		var y := h*0.77
		_line(_action,left,y,w*0.32,20,ink)
		if not _seat.is_empty():
			draw_texture_rect(Chevron,Rect2(left+50,y-12,24,24),false,ink)

func _deck() -> void:
	var h := size.y
	var w := size.x
	var image_width := minf(w*0.28, h*1.65)
	var left := image_width+16
	draw_rect(Rect2(Vector2.ZERO,size),Color("0d304ef8"))
	Art.cover(self,_art,Rect2(0,0,image_width,h))
	draw_colored_polygon([Vector2(image_width,0),Vector2(image_width,h),Vector2(image_width-20,h)],Color("0d304e"))
	var caption: String = _action if _seat.is_empty() and _marked else item.tag
	var title_y := h*0.5 if caption.is_empty() else h*0.34
	var room := w-left-(20 if _seat.is_empty() else 130)
	_line(item.name,left,title_y,room,24,Color.WHITE)
	if not caption.is_empty():
		_line(caption,left,h*0.72,room,19,Color("afe0fb"))
	if not _seat.is_empty():
		_line(_action,w-111,h*0.5,68,20,Color("afe0fb"))
		draw_texture_rect(Chevron,Rect2(w-43,h*0.5-15,30,30),false,Color.WHITE)

func _line(caption: String, x: float, y: float, width: float, pixels: int, ink: Color) -> void:
	var font := get_theme_default_font()
	while pixels > 17 and font.get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x > width:
		pixels -= 1
	var baseline := y + (font.get_ascent(pixels)-font.get_descent(pixels))*0.5
	draw_string(font,Vector2(x,baseline),caption,HORIZONTAL_ALIGNMENT_LEFT,width,pixels,ink)
