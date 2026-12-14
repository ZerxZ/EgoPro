extends Control

signal aim(key: String, origin: Vector2, tip: Vector2)
signal released
signal inspect(card: Dictionary)
signal hovered(key: String, rect: Rect2)
signal clear_hover
signal touched(key: String, anchor: Vector2)
signal dropped(key: String, target: String)

const BoardGrid := preload("res://features/duel/match/geometry.gd")
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Labels := preload("field_labels.gd")
const Gem := preload("res://generated/starcity/art/icons/gem.svg")
const Swords := preload("res://generated/starcity/art/icons/swords.svg")
const Spell := preload("res://generated/starcity/art/icons/zap.svg")
const FieldSpell := preload("res://generated/starcity/art/icons/compass.svg")
const Orb := preload("res://generated/egogui/cards/icons/orb.png")
const SKY := Color("78e1ff")
const RED := Color("ffa5b3")
const GOLD := Color("ffe68a")
var words: Dictionary
var sleeve: Texture2D
var grid := BoardGrid.new()
var _areas := grid.rects
var _flat := false
var _cards := {}
var _owners := {}
var _labels := Labels.new()
var _stack := preload("deck_stack.gd").new()
var _faces := {}
var _counts := {}
var _marked := {}
var _selected := {}
var _held := ""
var _start := Vector2.ZERO
var _hovered := ""
var _pointer := -1
var _selecting := false

func _ready() -> void:
	clip_contents = true
	add_child(_labels)
	_labels.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	resized.connect(_layout)
	mouse_exited.connect(func(): _hovered = ""; queue_redraw())
	_layout()

func set_board(state: Dictionary) -> void:
	var previous := _cards
	_cards = {}
	_owners.clear()
	_hovered = ""
	for side in ["A","B"]:
		var data: Dictionary = state[side.to_lower()]
		for pile in ["Deck","Extra","Grave","Removed"]:
			_counts[side+":"+pile] = data[pile]
		for row in ["MonsterZone","SpellZone"]:
			for entry in data[row]:
				var key := BoardGrid.key(side,row,entry.slot)
				_cards[key] = entry
				_owners[key] = side
				if previous.has(key) and previous[key] == entry: continue
				var portrait := _portrait(key,entry,side=="B")
				portrait.rotation = PI*0.5 if entry.defending else 0.0
				if not get_tree().root.get_meta("reduce_motion",false):
					portrait.modulate = Color(1.7,1.9,2.1,0.2)
					create_tween().tween_property(portrait,"modulate",Color.WHITE,0.20)
	for key in _faces.keys():
		if not _cards.has(key):
			_faces[key].hide()
			_faces[key].queue_free()
			_faces.erase(key)
	_layout()

func _portrait(key: String, entry: Dictionary, opposite: bool) -> Control:
	if _faces.has(key) and (_faces[key] is TextureRect) != entry.hidden:
		_faces[key].hide()
		_faces[key].queue_free()
		_faces.erase(key)
	if not _faces.has(key):
		if entry.hidden:
			var back := TextureRect.new()
			back.texture = sleeve
			back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			back.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			back.mouse_filter = MOUSE_FILTER_IGNORE
			_faces[key] = back
		else:
			var front := Face.new()
			front.on_board = true
			_faces[key] = front
		add_child(_faces[key])
	if not entry.hidden:
		# 同一份公开卡面还可能被检视器使用，只在本地投影标注对方的连接箭头朝向。
		var card: Dictionary = entry.card
		if opposite and not card.is_empty() and not card.get("opponent",false):
			card = card.duplicate()
			card["opponent"] = true
		_faces[key].setup(card,true)
	return _faces[key]

func mark(actions: Dictionary, ordered: Dictionary, choosing := false) -> void:
	_marked = actions
	_selected = ordered
	_selecting = choosing
	_labels.present(_areas,_cards,_selected)
	queue_redraw()

func switch_view(flat: bool) -> void:
	_flat = flat
	_hovered = ""
	_layout()

func enemy_at(key: String) -> bool:
	return _owners.get(key) == "B"

func has_card(key: String) -> bool:
	return _cards.has(key)

func _layout() -> void:
	grid.fit(size,_flat)
	for key: String in _faces:
		var face: Control = _faces[key]
		face.visible = _areas.has(key)
		if not face.visible: continue
		var cell: Rect2 = _areas[key]
		var dim := cell.size - Vector2(10,6)
		var vertical := key.contains("MonsterZone") or key.begins_with("EM")
		if vertical and not _cards[key].hidden: dim.y -= 20
		face.size = Vector2(dim.y,dim.x) if _cards[key].defending else dim
		face.pivot_offset = face.size/2
		face.position = cell.get_center()-face.pivot_offset-Vector2(0,10 if vertical and not _cards[key].hidden else 0)
	_labels.present(_areas,_cards,_selected)
	queue_redraw()

func zone_at(point: Vector2) -> String:
	return grid.pick(point)

func target_at(point: Vector2, attacking := false) -> Rect2:
	var key := zone_at(point-position)
	if not _areas.has(key): return Rect2()
	if attacking and not (enemy_at(key) and (key.begins_with("B:MonsterZone") or key.begins_with("EM:"))):
		return Rect2()
	var area: Rect2 = _areas[key]
	area.position += position
	return area

func anchor_of(key: String) -> Vector2:
	var rect: Rect2 = _areas.get(key, Rect2())
	return position + rect.position + Vector2(rect.size.x/2,0)

func cancel_drag() -> bool:
	if _pointer == -1: return false
	_pointer = -1
	_held = ""
	released.emit()
	return true

func _release_zone(point: Vector2, key: String) -> String:
	# 对侧空场向前拖动仍可发起攻击。不能由前端代选目标，牌堆、己方半场和窗外都收回。
	if key and not key.begins_with("B:SpellZone"): return key
	if not Rect2(Vector2.ZERO,size).has_point(point) or point.y >= _start.y: return ""
	if not grid.phases or point.y >= grid.phases[0].get_center().y: return ""
	var actions: Array = _marked.get(_held,[])
	return "forward" if actions.any(func(c): return c.kind == "attack") else ""

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if event is InputEventScreenDrag and event.index != _pointer: return
		var key := zone_at(event.position)
		if not _selecting and _pointer != -1 and _held in _marked and _start.distance_to(event.position)>20:
			aim.emit(_held,position+_start,position+event.position)
		if event is InputEventMouseMotion and _pointer == -1 and _cards.has(key):
			var cell: Rect2 = _areas[key]
			hovered.emit(key,Rect2(position+cell.position,cell.size))
		if key != _hovered:
			_hovered = key
			if _cards.has(key): inspect.emit(_cards[key].card)
			queue_redraw()
	elif event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else -2
		if event.pressed and _pointer == -1:
			clear_hover.emit()
			_pointer = pointer
			_start = event.position
			_held = zone_at(event.position)
		elif not event.pressed and _pointer == pointer:
			_pointer = -1
			released.emit()
			var key := zone_at(event.position)
			if not event.canceled:
				if _selecting and _held in _marked:
					if key in _marked: touched.emit(key,anchor_of(key))
				elif key != _held and _start.distance_to(event.position)>22:
					dropped.emit(_held,_release_zone(event.position,key))
				elif key == _held and not key.is_empty():
					if _cards.has(key): inspect.emit(_cards[key].card)
					touched.emit(key,anchor_of(key))
			_held = ""
		accept_event()

func _draw() -> void:
	for key: String in _areas:
		var r: Rect2 = _areas[key]
		var base := SKY if key.begins_with("A:") else RED
		var is_pile := _counts.has(key)
		var special := key.begins_with("EM")
		if is_pile or special: base = Color("e4c686")
		var active: bool = _marked.has(key) or _selected.has(key)
		var tint := GOLD if active else base
		var lit := key == _hovered or active
		if is_pile:
			_pile(key,r,GOLD if lit else base,lit)
			continue
		var shape: PackedVector2Array = grid.polygons[key]
		draw_colored_polygon(shape, Color("051426aa"))
		draw_colored_polygon(shape,Color(tint,0.31 if lit else 0.098))
		var outline := shape + PackedVector2Array([shape[0]])
		if active: draw_polyline(outline,Color(GOLD,0.2),8,true)
		draw_polyline(outline,Color(tint,1 if lit else 0.58),3 if active else 1.4,true)
		if not _cards.has(key):
			var icon: Texture2D = Gem if special else Swords if key.contains("MonsterZone") else Spell
			if key.ends_with("SpellZone:5"): icon = FieldSpell
			var dim := Vector2.ONE*(31 if active else 23)
			draw_texture_rect(icon,Rect2(r.get_center()-dim/2,dim),false,Color(tint,1.0 if lit else 0.32))
			if key.ends_with("SpellZone:5"): _text(words["table.field"],r,r.end.y-8,16,tint,false)

func _pile(key: String, rect: Rect2, tint: Color, lit: bool) -> void:
	var pile := key.get_slice(":",1)
	var n: int = _counts[key]
	var mid := rect.get_center()
	if pile in ["Grave","Removed"]:
		var color := Color("58bdff") if pile=="Grave" else Color("ea7fff")
		var dim := Vector2.ONE*(minf(rect.size.y,rect.size.x)-9)
		draw_texture_rect(Orb,Rect2(mid-dim/2,dim),false,GOLD if lit else color)
		tint = GOLD if lit else color.lightened(0.53)
	else:
		_stack.paint(self,rect,key,n,sleeve,_flat,lit,tint)
	var font: Font = get_tree().root.get_meta("card_numbers")
	var y := mid.y+3
	draw_string_outline(font,Vector2(rect.position.x,y),str(n),HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,30,7,Color("021229"))
	_text(str(n),rect,y,30,Color.WHITE,true)
	var caption: String = words["zone."+pile]
	y = mid.y+minf(rect.size.y*0.32,31)
	draw_string_outline(get_theme_default_font(),Vector2(rect.position.x,y),caption,HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,17,5,Color("021229"))
	_text(caption,rect,y,17,tint,false)

func _text(value: String, rect: Rect2, y: float, px: int, color: Color, figures: bool) -> void:
	var font: Font = get_tree().root.get_meta("card_numbers") if figures else get_theme_default_font()
	draw_string(font,Vector2(rect.position.x,y),value,HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,px,color)
