extends Button

const Formation := preload("../formation/formation.gd")
const Trace := preload("res://generated/starcity/art/icons/light_trace.svg")
const Cover := preload("res://features/duel/prep/cover.gd")
const Print := preload("res://generated/egogui/cards/local_print.gd")
const CardTexture := preload("res://generated/egogui/cards/card_texture.gd")
const Palette := preload("res://generated/egogui/palette.gd")
const Chevron := preload("res://generated/starcity/art/icons/chevron-right.svg")

var _words: Dictionary
var _opponent: bool
var _name_text: String
var _role: String
var _stripe: Color
var _deck: Dictionary
var _count: String
var _art: Texture2D
var _request: CardTexture.Request
var _flash: Tween
var _glint := 0.0
var _lift := 0.0
var _hover_tween: Tween

func setup(words: Dictionary, duelist: String, opponent: bool) -> void:
	_words = words
	_name_text = duelist
	_opponent = opponent
	_role = words["prep.rival" if opponent else "prep.mine"]
	_stripe = Formation.team(opponent)
	for state in ["normal", "hover", "pressed", "focus", "hover_pressed"]:
		add_theme_stylebox_override(state, StyleBoxEmpty.new())
	for event in [focus_entered, focus_exited, mouse_entered, mouse_exited, button_down, button_up]:
		event.connect(queue_redraw)
	mouse_entered.connect(_hover.bind(1.0))
	mouse_exited.connect(_hover.bind(0.0))

func _hover(value: float) -> void:
	if get_tree().root.get_meta("reduce_motion",false): return
	if _hover_tween: _hover_tween.kill()
	_hover_tween = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_hover_tween.tween_method(_zoom,_lift,value,0.22)

func _zoom(value: float) -> void:
	_lift = value
	queue_redraw()

func show_deck(deck: Dictionary) -> void:
	if _deck.get("id", "") == deck.id: return
	if not _deck.is_empty() and not get_tree().root.get_meta("reduce_motion", false):
		if _flash: _flash.kill()
		_flash = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_flash.tween_method(_shine, 1.0, 0.0, 0.39)
	_deck = deck
	_request = null
	_art = load(deck.art) as Texture2D if deck.art and ResourceLoader.exists(deck.art) else null
	if not _art and deck.get("cover") is Callable and not deck.cover_ids.is_empty():
		var data: Dictionary = deck.cover.call(deck.cover_ids[0])
		if data.has("read_art"):
			_request = data.read_art.call(false)
			if _request.pending: _request.finished.connect(_art_ready.bind(deck.id,data),CONNECT_ONE_SHOT)
			else: _art_ready(deck.id,data)
	_count = _words["draft.count"].format({"main":deck.main_count, "extra":deck.extra_count})
	tooltip_text = deck.description
	rename_duelist(_name_text)

func _art_ready(id: String, data: Dictionary) -> void:
	if not _request or id!=_deck.id: return
	_art = Print.illustration(_request.texture,data)
	queue_redraw()

func rename_duelist(duelist: String) -> void:
	_name_text = duelist
	accessibility_name = _role + "  " + _name_text + "  " + _deck.name + "  " + _words["prep.change"]
	queue_redraw()

func _shine(value: float) -> void:
	_glint = value
	queue_redraw()

func _draw() -> void:
	# 容器首帧尚未分配宽度，斜切边在此时会交叉。
	if _deck.is_empty() or size.x < 300 or size.y < 48: return
	var w := size.x
	var h := size.y
	var shape := PackedVector2Array([Vector2(22,0), Vector2(w,0), Vector2(w,h-22),
			Vector2(w-22,h), Vector2(0,h), Vector2(0,22)])
	var hot := is_hovered() or has_focus()
	var tint := 0.13 if button_pressed else 0.06 if hot else 0.0
	draw_set_transform(Vector2(0,5))
	draw_colored_polygon(shape, Color(Palette.deep(),0.13))
	draw_set_transform(Vector2.ZERO)
	draw_colored_polygon(shape, Palette.paper().lerp(Palette.primary(),tint))
	var portrait := h > 410
	var left := 42.0
	var right := w - 42.0
	var inset := 0.0
	if portrait:
		inset = h * 0.54
		_artwork([shape[0], shape[1], Vector2(w,inset), Vector2(0,inset), shape[5]],2,3)
	elif _opponent:
		left = w * 0.52
		_artwork([shape[0], Vector2(left-36,0), Vector2(left-116,h), shape[4], shape[5]],1,2)
	else:
		right = w * 0.455
		_artwork([Vector2(right+151,0), shape[1], shape[2], shape[3], Vector2(right+71,h)],4,0)
	var trace_w := minf(w*0.36,(h-inset)*1.48)
	var end := right+30 if _opponent or portrait else right+56
	draw_texture_rect(Trace,Rect2(end-trace_w,inset,trace_w,trace_w*0.62),false,Color(_stripe,0.22))
	_information(left, right, inset)
	shape.append(shape[0])
	draw_polyline(shape, Palette.gold() if has_focus() else (Palette.glow() if hot else Palette.primary()), 4 if hot else 2, true)

func _artwork(points: PackedVector2Array, a: int, b: int) -> void:
	Cover.paint(self, _art, points, Color.WHITE, _deck.get("portrait_cover",false),1.0+0.036*_lift+0.065*_glint)
	if _glint > 0.0: draw_colored_polygon(points, Color(Color.WHITE,_glint*0.18))
	draw_line(points[a], points[b], Color.from_string(_deck.accent,Color("53cbec")), 7, true)

func _information(left: float, right: float, top: float) -> void:
	var font := get_theme_font("font")
	var height := size.y - top
	var width := right - left
	var badge := Vector2(left, top + height*0.10)
	_plate(Rect2(badge, Vector2(92,38)), _stripe)
	draw_string(font,badge+Vector2(0,26),_role,HORIZONTAL_ALIGNMENT_CENTER,92,20,Color.WHITE)
	draw_string(font,badge+Vector2(106,27),_name_text,HORIZONTAL_ALIGNMENT_LEFT,width-106,23,Palette.ink())
	var emphasis := Formation.heavy(self)
	var title_size := 38
	while title_size > 21 and emphasis.get_string_size(_deck.name,HORIZONTAL_ALIGNMENT_LEFT,-1,title_size).x > width:
		title_size -= 1
	draw_string(emphasis, Vector2(left,top+height*0.47),_deck.name,HORIZONTAL_ALIGNMENT_LEFT,width,title_size,Palette.ink())
	draw_string(font, Vector2(left,top+height*0.63),_deck.tag,HORIZONTAL_ALIGNMENT_LEFT,width,22,Palette.accent())
	var line := top + height*0.81
	draw_string(font,Vector2(left,line+8),_count,HORIZONTAL_ALIGNMENT_LEFT,width-200,21,Palette.muted())
	var button := Rect2(right-176,line-26,176,52)
	var hot := has_focus() or is_hovered()
	_plate(button, Palette.gold() if hot else Palette.primary())
	var ink := Palette.on_gold() if hot else Palette.on_primary()
	draw_string(font, button.position+Vector2(8,33),_words["prep.change"],HORIZONTAL_ALIGNMENT_CENTER,130,21,ink)
	draw_texture_rect(Chevron,Rect2(right-49+_lift*6,line-12,24,24),false,ink)

func _plate(box: Rect2, color: Color) -> void:
	var a := box.position
	var b := box.end
	draw_colored_polygon([a+Vector2(10,0),Vector2(b.x,a.y),b-Vector2(10,0),Vector2(a.x,b.y)],color)
