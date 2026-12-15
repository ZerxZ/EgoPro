extends Button

const Cover := preload("res://features/duel/prep/cover.gd")
const Palette := preload("res://generated/egogui/palette.gd")

var _deck: Dictionary
var _art: Texture2D
var _marked := false

func setup(deck: Dictionary) -> void:
	_deck = deck
	_art = load(deck.art) as Texture2D if ResourceLoader.exists(deck.art) else null
	accessibility_name = deck.name
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","hover_pressed","focus"]:
		add_theme_stylebox_override(state,StyleBoxEmpty.new())
	for event in [focus_entered,focus_exited,mouse_entered,mouse_exited]:
		event.connect(queue_redraw)

func mark(value: bool) -> void:
	_marked = value
	queue_redraw()

func _draw() -> void:
	if _deck.is_empty(): return
	var w := size.x
	var h := size.y
	if w < 1 or h < 80: return
	var edge := Rect2(Vector2.ZERO,size)
	draw_rect(edge,Palette.deep())
	var light := Color.WHITE if _marked or is_hovered() or has_focus() else Color("d2dbe4")
	Cover.paint(self,_art,[Vector2.ZERO,Vector2(w,0),Vector2(w,h-70),Vector2(0,h-70)],light)
	draw_rect(Rect2(0,h-70,6,70),Color.from_string(_deck.accent,Color("53cbec")))
	var font := get_theme_font("font")
	draw_string(font,Vector2(19,h-40),_deck.name,HORIZONTAL_ALIGNMENT_LEFT,w-32,22,Color.WHITE)
	draw_string(font,Vector2(19,h-13),_deck.tag,HORIZONTAL_ALIGNMENT_LEFT,w-32,18,Palette.glow())
	if _marked:
		draw_rect(edge.grow(-2),Palette.glow(),false,4)
		var pin := Vector2(w-33,32)
		draw_circle(pin,21,Palette.gold(),true,-1,true)
		draw_polyline([pin+Vector2(-10,0),pin+Vector2(-3,7),pin+Vector2(10,-6)],Palette.on_gold(),4,true)
	if has_focus():
		draw_rect(edge.grow(-7),Palette.gold(),false,3)
