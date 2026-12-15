extends Button

const Art = preload("res://features/duel/arena/seat_art.gd")
const Formation := preload("../formation/formation.gd")
const Wing := preload("res://generated/starcity/art/icons/seat_wing.svg")
const Trace := preload("res://generated/starcity/art/icons/light_trace.svg")
const Campus := preload("res://generated/starcity/art/scenes/academy.jpg")
const Palette := preload("res://generated/egogui/palette.gd")
const Chevron = preload("res://generated/starcity/art/icons/chevron-right.svg")
const Stack = preload("res://generated/starcity/art/icons/square-stack.svg")
const Face := preload("res://generated/egogui/cards/card_face.gd")

var item: Dictionary
var _seat := ""
var _action := ""
var _art: Texture2D
var _marked := false
var _cover: Face
var _lift := 0.0
var _ease: Tween
var _pick: Tween
var _glint := 0.0

func configure(data: Dictionary, seat: String, action: String, marked := false) -> void:
	_seat = seat
	_action = action
	_marked = marked
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","focus","hover_pressed"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	for event in [focus_entered,focus_exited,mouse_entered,mouse_exited,button_up,button_down]:
		event.connect(queue_redraw)
	mouse_entered.connect(_hover.bind(1.0))
	mouse_exited.connect(_hover.bind(0.0))
	select(data)

func _hover(value: float) -> void:
	if disabled or get_tree().root.get_meta("reduce_motion",false): return
	if _ease: _ease.kill()
	_ease = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_ease.tween_method(_zoom,_lift,value,0.2)

func _zoom(amount: float) -> void:
	_lift = amount
	queue_redraw()

func _shine(amount: float) -> void:
	_glint = amount
	queue_redraw()

func select(data: Dictionary) -> void:
	if not item.is_empty() and item.get("id","")!=data.id and is_visible_in_tree() and not get_tree().root.get_meta("reduce_motion",false):
		if _pick: _pick.kill()
		_pick = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_pick.tween_method(_shine,1.0,0.0,0.35)
	item = data
	if _cover:
		_cover.hide()
		_cover.queue_free()
		_cover = null
	if data.get("cover") is Callable and data.get("art","")=="" and not data.cover_ids.is_empty():
		_cover = Face.new()
		_cover.thumbnail_caption = false
		add_child(_cover)
		_cover.setup(data.cover.call(data.cover_ids[0]),true)
		_cover.set_anchors_preset(Control.PRESET_CENTER_LEFT)
		_cover.offset_left = 12
		_cover.offset_right = 65
		_cover.offset_top = -37
		_cover.offset_bottom = 37
	_art = Art.texture(data.art if data.has("art") else data.portrait)
	tooltip_text = data.name if data.name.length()>16 else ""
	accessibility_name = "  ".join([_seat, _action, data.name])
	queue_redraw()

func _draw() -> void:
	if item.is_empty() or size.x < 1 or size.y < 1: return
	if item.has("art"):
		_deck()
	else:
		_person()
	var box := Rect2(Vector2.ZERO,size)
	if _glint>0: draw_rect(box,Color(Color.WHITE,_glint*0.34))
	if has_focus() or is_hovered() or _marked:
		var ring := Palette.gold() if has_focus() or _marked else Palette.glow()
		draw_rect(box.grow(-1.75),ring,false,3.5)
	if button_pressed:
		draw_rect(box,Color("0a294633"))

func _person() -> void:
	var w := size.x
	var h := size.y
	var accent := Formation.team(_seat.begins_with("B"))
	var box := Rect2(Vector2.ZERO,size)
	var tall := h>300
	var compact := h<125
	var font := Formation.heavy(self)
	draw_rect(box,accent)
	if not _art or _art.get_width()<_art.get_height():
		Art.cover(self,Campus,box)
		draw_rect(box,Color(accent,0.13))
	if _art: _portrait(box)
	# 队色集中在席位标记和左侧姓名下方，脸部留出原画亮度。
	var edge := w*(0.63 if not compact else 0.68)
	var shade := Color("102b4c")
	draw_polygon([Vector2.ZERO,Vector2(edge,0),Vector2(edge*0.87,h),Vector2(0,h)],
			[Color(shade,0.54),Color(shade,0),Color(shade,0),Color(shade,0.95)])
	var trace_width := minf(w*0.44,h*1.6)
	draw_texture_rect(Trace,Rect2(0,0,trace_width,trace_width*0.62),false,Color(accent.lightened(0.6),0.38))
	var left := clampf(w*0.048,16,36)
	if not _seat.is_empty():
		var tab := clampf(h*0.3,46,74)
		draw_texture_rect(Wing,Rect2(0,11,tab*2.35,tab),false,accent)
		_line(_seat,left,11+tab*0.40,tab*1.28,roundi(tab*0.51),Color.WHITE,font)
	var mid := h*(0.39 if _seat.is_empty() else 0.69 if tall else 0.57)
	if _action.is_empty(): mid = h*0.64
	_line(item.name,left,mid,w*0.50,clampi(roundi(h*0.20),25,50),Color.WHITE,font)
	if not _action.is_empty():
		var y := h*(0.74 if compact else 0.84)
		var width := minf(w*0.42,150)
		var span := minf(width,font.get_string_size(_action,HORIZONTAL_ALIGNMENT_LEFT,-1,19).x)
		_line(_action,left,y,width,19,Color("ddf6ff"))
		draw_texture_rect(Chevron,Rect2(left+span+3+5*_lift,y-11,22,22),false,Palette.gold())

func _portrait(area: Rect2) -> void:
	var source := _art.get_size()
	var wide := source.x > source.y
	var aspect := area.size.aspect()
	var zoom := 1.0+_lift*0.045+_glint*0.055
	var height := source.y*(clampf(1.15/aspect,0.45,0.92) if wide else clampf(0.97/aspect,0.33,0.49))/zoom
	var crop := Vector2(height*aspect,height)
	if crop.x>source.x:
		if wide: crop *= source.x/crop.x
		else:
			var span := area.size.y*source.x/height
			area.position.x += clampf(area.size.x*0.67-span*0.5,0,area.size.x-span)
			area.size.x = span
			crop.x = source.x
	var focus := Vector2(0.71,0.28) if wide else Vector2(0.5,0.18)
	var pos := (source*focus-crop*Vector2(0.68,0.44)).clamp(Vector2.ZERO,source-crop)
	draw_texture_rect_region(_art,area,Rect2(pos,crop))

func _deck() -> void:
	var h := size.y
	var w := size.x
	var image_width := minf(w*0.24,h*1.45) if _art else 69.0
	var left := image_width+13
	var box := Rect2(Vector2.ZERO,size)
	draw_rect(box,Palette.paper().lerp(Palette.primary(),0.13*_lift))
	if _art:
		Art.cover(self,_art,Rect2(0,0,image_width,h))
		draw_colored_polygon([Vector2(image_width,0),Vector2(image_width,h),Vector2(image_width-20,h)],Palette.paper())
	elif not _cover:
		draw_texture_rect(Stack,Rect2(20,h*0.5-18,36,36),false,Palette.accent())
	var caption: String = _action if _seat.is_empty() and _marked else item.tag
	var title_y := h*0.5 if caption.is_empty() else h*0.35
	var room := w-left-(20 if _seat.is_empty() else 136)
	_line(item.name,left,title_y,room,23,Palette.ink(),Formation.heavy(self))
	if not caption.is_empty():
		_line(caption,left,h*0.73,room,18,Palette.accent())
	if not _seat.is_empty() and not disabled:
		_line(_action,w-114,h*0.5,72,19,Palette.accent())
		draw_texture_rect(Chevron,Rect2(w-50+_lift*6,h*0.5-13,26,26),false,Palette.accent())

func _line(caption: String, x: float, y: float, width: float, pixels: int, ink: Color, face: Font = null) -> void:
	if width<1: return
	var font := face if face else get_theme_default_font()
	while pixels > 17 and font.get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,pixels).x > width:
		pixels -= 1
	var baseline := y + (font.get_ascent(pixels)-font.get_descent(pixels))*0.5
	draw_string(font,Vector2(x,baseline),caption,HORIZONTAL_ALIGNMENT_LEFT,width,pixels,ink)
