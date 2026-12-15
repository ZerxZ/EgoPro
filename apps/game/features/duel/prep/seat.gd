extends Button

const Cover := preload("res://features/duel/prep/cover.gd")
const Ink := Color("102d49")
const Muted := Color("375b75")
const Navy := Color("103555")
const Focus := Color("ffe07c")
const Chevron := preload("res://generated/starcity/art/icons/chevron-right.svg")

var _words: Dictionary
var _opponent: bool
var _name_text: String
var _role: String
var _stripe: Color
var _deck: Dictionary
var _count: String
var _art: Texture2D
var _flash: Tween
var _glint := 0.0

func setup(words: Dictionary, duelist: String, opponent: bool) -> void:
	_words = words
	_name_text = duelist
	_opponent = opponent
	_role = words["prep.rival" if opponent else "prep.mine"]
	_stripe = Color("ac3f59") if opponent else Color("006a9f")
	for state in ["normal", "hover", "pressed", "focus", "hover_pressed"]:
		add_theme_stylebox_override(state, StyleBoxEmpty.new())
	for event in [focus_entered, focus_exited, mouse_entered, mouse_exited, button_down, button_up]:
		event.connect(queue_redraw)

func show_deck(deck: Dictionary) -> void:
	if _deck.get("id", "") == deck.id: return
	if not _deck.is_empty() and not get_tree().root.get_meta("reduce_motion", false):
		if _flash: _flash.kill()
		_flash = create_tween()
		_flash.tween_method(_shine, 0.32, 0.0, 0.22)
	_deck = deck
	_art = load(deck.art) as Texture2D if ResourceLoader.exists(deck.art) else null
	_count = _words["draft.count"].format({"main":deck.main_count, "extra":deck.extra_count})
	tooltip_text = deck.description
	rename_duelist(_name_text)

func rename_duelist(duelist: String) -> void:
	_name_text = duelist
	accessibility_name = _role + "  " + _name_text + "  " + _deck.name + "  " + _words["prep.change"]
	queue_redraw()

func _shine(value: float) -> void:
	_glint = value
	queue_redraw()

func _draw() -> void:
	if _deck.is_empty() or size.x < 1 or size.y < 1: return
	var w := size.x
	var h := size.y
	var shape := PackedVector2Array([Vector2(22,0), Vector2(w,0), Vector2(w,h-22),
			Vector2(w-22,h), Vector2(0,h), Vector2(0,22)])
	var hot := is_hovered() or has_focus()
	draw_colored_polygon(shape, Color("d2ecf6") if button_pressed else (Color.WHITE if hot else Color("eef8fdfb")))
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
	_information(left, right, inset)
	shape.append(shape[0])
	draw_polyline(shape, Focus if has_focus() else (Color("55e4ff") if hot else Color("c2efff")), 4 if hot else 2, true)

func _artwork(points: PackedVector2Array, a: int, b: int) -> void:
	Cover.paint(self, _art, points, Color.WHITE)
	if _glint > 0.0: draw_colored_polygon(points, Color(Color.WHITE,_glint))
	draw_line(points[a], points[b], Color.from_string(_deck.accent,Color("53cbec")), 7, true)

func _information(left: float, right: float, top: float) -> void:
	var font := get_theme_font("font")
	var height := size.y - top
	var width := right - left
	var badge := Vector2(left, top + height*0.10)
	_plate(Rect2(badge, Vector2(92,38)), _stripe)
	draw_string(font,badge+Vector2(0,26),_role,HORIZONTAL_ALIGNMENT_CENTER,92,20,Color.WHITE)
	draw_string(font,badge+Vector2(106,27),_name_text,HORIZONTAL_ALIGNMENT_LEFT,width-106,23,Ink)
	var title_size := 38
	while title_size > 23 and font.get_string_size(_deck.name,HORIZONTAL_ALIGNMENT_LEFT,-1,title_size).x > width:
		title_size -= 1
	draw_string(font, Vector2(left,top+height*0.47),_deck.name,HORIZONTAL_ALIGNMENT_LEFT,width,title_size,Ink)
	draw_string(font, Vector2(left,top+height*0.63),_deck.tag,HORIZONTAL_ALIGNMENT_LEFT,width,23,Muted)
	var line := top + height*0.81
	draw_string(font,Vector2(left,line+8),_count,HORIZONTAL_ALIGNMENT_LEFT,width-200,21,Muted)
	var button := Rect2(right-176,line-26,176,52)
	_plate(button, Navy if has_focus() or is_hovered() else Color("bde7f5"))
	var ink := Color.WHITE if has_focus() or is_hovered() else Navy
	draw_string(font, button.position+Vector2(8,33),_words["prep.change"],HORIZONTAL_ALIGNMENT_CENTER,130,21,ink)
	draw_texture_rect(Chevron,Rect2(right-47,line-12,24,24),false,ink)

func _plate(box: Rect2, color: Color) -> void:
	var a := box.position
	var b := box.end
	draw_colored_polygon([a+Vector2(10,0),Vector2(b.x,a.y),b-Vector2(10,0),Vector2(a.x,b.y)],color)
