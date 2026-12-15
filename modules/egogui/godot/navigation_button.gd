extends Button

const Palette := preload("res://generated/egogui/palette.gd")
## Single label or title + hint, with a transparent cut at the opposite corners.
var _label: String
var _hint: String
var _icon: Texture2D
var _tone: String
var _stack: bool
var _large: bool

func configure(id: String, caption: String, icon: Texture2D, tone: String, hint := "", stack := false) -> void:
	name = id
	_label = caption
	_hint = hint
	_tone = tone
	_stack = stack
	_large = tone == "primary"
	_icon = icon
	flat = true
	tooltip_text = caption if not hint else caption + "   " + hint
	accessibility_name = caption
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","disabled","focus","hover_pressed"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	for changed in [focus_entered,focus_exited,mouse_entered,mouse_exited,button_up,button_down]:
		changed.connect(queue_redraw)

func _draw() -> void:
	var w := size.x
	var h := size.y
	var dark := _tone == "navy"
	var fill := Palette.paper().lerp(Palette.primary(),0.17)
	match _tone:
		"navy": fill = Color(Palette.deep(),0.94)
		"primary": fill = Palette.primary()
		"sun": fill = Palette.gold()
		"white": fill = Color(Palette.paper(),0.96)
	if is_hovered() and not disabled: fill = fill.lightened(0.13)
	if button_pressed: fill = fill.darkened(0.08)
	var c := 14.0 if _large else 8.0
	var shape := PackedVector2Array([Vector2(c,0),Vector2(w,0),Vector2(w,h-c),Vector2(w-c,h),Vector2(0,h),Vector2(0,c)])
	draw_set_transform(Vector2(0,4))
	draw_colored_polygon(shape, Color("08284629"))
	draw_set_transform(Vector2.ZERO)
	draw_colored_polygon(shape,fill)
	shape.append(shape[0])
	if has_focus() or _large:
		draw_polyline(shape, Palette.gold() if has_focus() else Color.WHITE, 2.5, true)
	var ink := Color.WHITE if dark else Palette.ink()
	if _large: ink = Palette.on_primary()
	if _tone == "sun": ink = Palette.on_gold()
	var detail := Palette.glow() if dark else ink
	var font := get_theme_font("font")
	var pt := 34 if _large else (19 if _stack else 21)
	var iw := 42 if _large else (30 if _stack else 23)
	var span := minf(w-30-iw,font.get_string_size(_label,HORIZONTAL_ALIGNMENT_LEFT,-1,pt).x)
	var left := (w-span-iw-10)/2 if _hint.is_empty() else 22.0
	var y := (h-iw)*0.5
	if _stack:
		left = (w-iw)/2
		y = (h-iw-30)/2
	if _icon:
		draw_texture_rect(_icon,Rect2(left,y,iw,iw),false,ink)
	if _stack:
		draw_string(font, Vector2(0,y+iw+24),_label,HORIZONTAL_ALIGNMENT_CENTER,w,pt,ink)
		return
	var x := left+iw+11
	var baseline := h*0.5 + pt*0.35
	if _hint:
		baseline -= 12
		draw_string(font,Vector2(x,h*0.5+23),_hint,HORIZONTAL_ALIGNMENT_LEFT,w-x-12,16,detail)
	draw_string(font,Vector2(x,baseline),_label,HORIZONTAL_ALIGNMENT_LEFT,w-x-12,pt,ink)
	if _large:
		var head := Vector2(w-32,h/2)
		draw_polyline([head-Vector2(8,8),head,head+Vector2(-8,8)],ink,3,true)
