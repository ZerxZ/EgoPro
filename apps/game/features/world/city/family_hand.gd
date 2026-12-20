extends Control

## 将她正在说的那张放到最前。换牌建议只翻动桌面上的样牌。
const Face := preload("res://generated/egogui/cards/card_face.gd")
var _cards: Array[Control] = []

func setup(entry: Dictionary) -> void:
	name = "FirstHand"
	mouse_filter = MOUSE_FILTER_IGNORE
	var picked: Dictionary
	for card: Dictionary in entry.hand:
		if card.id == entry.code:
			picked = card
		else:
			_add_face(card)
	_add_face(picked)
	resized.connect(_arrange)
	_arrange()

func _add_face(card: Dictionary) -> void:
	var face := Face.new()
	face.name = "Card_"+str(card.id)
	add_child(face)
	face.style_override = Face.showcase_style(get_tree().root)
	face.setup(card)
	_cards.append(face)

func turn_to(card: Dictionary) -> void:
	var face := _cards.front() as Face
	face.name = "Card_"+str(card.id)
	face.setup(card)
	if not get_tree().root.get_meta("reduce_motion",false):
		var motion := create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		motion.tween_property(face,"modulate:a",1.0,.18).from(.35)
		motion.tween_property(face,"rotation",0.0,.23).from(-.12)

func _arrange() -> void:
	var solo := _cards.size() == 1
	var width := minf(size.y / 1.4,size.x) if solo else minf(size.y * .64,size.x * .60)
	for i in _cards.size():
		var face := _cards[i]
		var front := i == _cards.size()-1
		var side := 1.0 if i%2 else -1.0
		var offset := 0.0 if front else side * (.36 if i < 2 else .20)
		face.size = Vector2(width,width*1.4) * (1.0 if front else .86)
		face.pivot_offset = face.size*.5
		face.position = size*.5 - face.pivot_offset + Vector2(offset*width,0.0 if front else width*.12)
		face.rotation = offset * .72
		face.modulate = Color.WHITE if front else Color(.66,.72,.83)
