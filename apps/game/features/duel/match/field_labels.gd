extends Control
## 数据使用场上的实时攻守。数字和选择顺序在旋转的牌面上方保持正向。

const Used := preload("choice_mark.svg")
const SWORDS := preload("res://generated/starcity/art/icons/swords.svg")
var in_flight := "":
	set(value):
		if value==in_flight: return
		in_flight = value
		queue_redraw()
var _attacks := {}
var _areas: Dictionary
var _cards: Dictionary
var _selected: Dictionary
var _badge := preload("res://generated/egogui/skin.gd").panel(Color("ffe68a"),16)

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	z_index = 1
	_badge.set_border_width_all(2)
	_badge.border_color = Color("102941")

func present(areas: Dictionary, cards: Dictionary, selected: Dictionary, options: Dictionary, source: String) -> void:
	_attacks.clear()
	if source: _attacks[source] = true
	else:
		for key in options:
			if options[key].any(func(choice): return choice.kind=="attack"): _attacks[key] = false
	_areas = areas
	_cards = cards
	_selected = selected
	queue_redraw()

func _draw() -> void:
	var font: Font = get_tree().root.get_meta("card_numbers")
	for key: String in _cards:
		if key==in_flight or not _areas.has(key): continue
		var cell: Dictionary = _cards[key]
		if cell.hidden: continue
		var r: Rect2 = _areas[key]
		if _attacks.has(key):
			var badge := Rect2(r.position+Vector2(3,2),Vector2(30,30))
			var tint := Color("ffdc73") if _attacks[key] else Color("79ebff")
			draw_circle(badge.get_center(),16,Color("031a36ef"))
			draw_circle(badge.get_center(),16,tint,false,1.5,true)
			draw_texture_rect(SWORDS,badge.grow(-5.),false,tint)
		if cell.card.has("effect_key"):
			draw_texture_rect(Used,Rect2(r.end.x-31,r.position.y+2,29,29),false)
		if not (key.contains("MonsterZone") or key.begins_with("EM:")): continue
		var stats := str(cell.atk) + " / " + str(cell.def)
		if cell.card.get("frame") == "link": stats = str(cell.atk)+" / L"+str(cell.card.level)
		var px := 19
		while px>12 and font.get_string_size(stats,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x > r.size.x-6:
			px -= 1
		var at := Vector2(r.position.x,r.end.y-5)
		draw_string_outline(font,at,stats,HORIZONTAL_ALIGNMENT_CENTER,r.size.x,px,4,Color("03142b"))
		draw_string(font,at,stats,HORIZONTAL_ALIGNMENT_CENTER,r.size.x,px,Color("ffe68a") if cell.defending else Color.WHITE)
	for key: String in _selected:
		if not _areas.has(key): continue
		var token := str(_selected[key])
		var cell: Rect2 = _areas[key]
		var px := 18
		while px>11 and font.get_string_size(token,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x > cell.size.x-16:
			px -= 1
		var span := maxf(32,font.get_string_size(token,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x+14)
		var left := cell.position+Vector2.ONE
		draw_style_box(_badge,Rect2(left,Vector2(span,32)))
		draw_string(font,left+Vector2(0,16+px*0.33),token,HORIZONTAL_ALIGNMENT_CENTER,span,px,Color("102941"))
