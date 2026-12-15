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
const Tiles := preload("tide_tiles.gd")
const Arrival := preload("arrival.gd")
const Transfer := preload("control_shift.gd")
const ActionLight := preload("action_light.gd")
var words: Dictionary
var sleeve: Texture2D
var grid := BoardGrid.new()
var _areas := grid.rects
var _flat := false
var _cards := {}
var _owners := {}
var _labels := Labels.new()
var _tiles := Tiles.new()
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
var _entrance: Control
var _pending := {}
var tempo := preload("duel_tempo.gd").new()

func _ready() -> void:
	clip_contents = true
	add_child(_labels)
	_labels.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	resized.connect(_layout)
	mouse_exited.connect(func(): _hovered = ""; queue_redraw())
	_layout()

func set_board(state: Dictionary, entrance: Control = null, animated := true) -> void:
	if is_instance_valid(_entrance): _entrance.finish()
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
				if previous.has(key) and previous[key].hidden==entry.hidden and previous[key].defending==entry.defending and \
						previous[key].card.get("id")==entry.card.get("id"):
					continue
				if animated and not get_tree().root.get_meta("reduce_motion",false) and _areas.has(key):
					if Transfer.arrived(state,side,row,entry): continue
					var reveal: bool = not previous.has(key) or previous[key].hidden
					if reveal and not entry.hidden:
						if entrance and row == "MonsterZone" and entrance.can_present(entry.card):
							_pending[key] = {"target":portrait, "card":entry.card, "opposite":side=="B"}
							continue
						Arrival.flash(portrait,side == "B",row == "MonsterZone",tempo)
					portrait.modulate = Color(1.45,1.63,1.78,0.4)
					tempo.tween(portrait).tween_property(portrait,"modulate",Color.WHITE,0.20)
	for key in _faces.keys():
		if not _cards.has(key):
			_faces[key].hide()
			_faces[key].queue_free()
			_faces.erase(key)
	_layout()
	if not _pending.is_empty():
		_entrance = entrance
		_entrance.begin(_pending.values(),_land)

func _land(pulse: bool) -> void:
	_entrance = null
	for key in _pending:
		var target: Control = _pending[key].target
		target.visible = _areas.has(key)
		if pulse and target.visible: Arrival.flash(target,_pending[key].opposite,true,tempo)
	_pending.clear()
	_present_labels()
	queue_redraw()

func _present_labels() -> void:
	var areas := _areas
	if not _pending.is_empty():
		areas = _areas.duplicate()
		for key in _pending: areas.erase(key)
	_labels.present(areas,_cards,_selected)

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
	for key: String in _faces:
		ActionLight.show_for(_faces[key],actions.get(key,[]),ordered.has(key))
	_present_labels()
	queue_redraw()

func switch_view(flat: bool) -> void:
	if is_instance_valid(_entrance): _entrance.finish()
	_flat = flat
	_hovered = ""
	_layout()

func enemy_at(key: String) -> bool:
	return _owners.get(key) == "B"

func has_card(key: String) -> bool:
	return _cards.has(key)

func conceal_departure(key: String, card: Dictionary) -> void:
	if not _faces.has(key) or not _cards.has(key): return
	var cell: Dictionary = _cards[key]
	if cell.hidden != card.is_empty() or not cell.hidden and cell.card.get("id") != card.id: return
	lift_card(key)

# 转移事件给出了确切原格。即使换边时变成里侧，也要移走上一帧的正面图。
func lift_card(key: String) -> void:
	if not _faces.has(key): return
	_faces[key].hide()
	_faces[key].queue_free()
	_faces.erase(key)
	_cards.erase(key)
	_owners.erase(key)
	_present_labels()
	queue_redraw()

func flash_source(key: String) -> void:
	if not _faces.has(key) or not _cards.has(key): return
	var face: Control = _faces[key]
	face.modulate = Color(2.5,1.9,1.25)
	tempo.tween(face).tween_property(face,"modulate",Color.WHITE,0.42)

func _layout() -> void:
	grid.fit(size,_flat)
	for key: String in _faces:
		var face: Control = _faces[key]
		face.visible = _areas.has(key) and not _pending.has(key)
		if not _areas.has(key): continue
		var cell: Rect2 = _areas[key]
		var dim := cell.size - Vector2(10,6)
		var vertical := key.contains("MonsterZone") or key.begins_with("EM")
		if vertical and not _cards[key].hidden: dim.y -= 20
		face.size = Vector2(dim.y,dim.x) if _cards[key].defending else dim
		face.pivot_offset = face.size/2
		face.position = cell.get_center()-face.pivot_offset-Vector2(0,10 if vertical and not _cards[key].hidden else 0)
	_present_labels()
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
	if is_instance_valid(_entrance):
		if (event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)) and event.pressed:
			_entrance.finish()
			accept_event()
		return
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
		var active: bool = _marked.has(key) or _selected.has(key)
		if _counts.has(key):
			_pile(key,r,key == _hovered or active)
			continue
		var occupied := _cards.has(key) and not _pending.has(key)
		_tiles.zone(self,key,r,grid.polygons[key],occupied,active and not _pending.has(key),key == _hovered)
		if not _cards.has(key) and key.ends_with("SpellZone:5"):
			_text(words["table.field"],r,r.end.y-13,16,Tiles.GOLD if active else Color("def8ee"),false)

func _pile(key: String, rect: Rect2, lit: bool) -> void:
	var pile := key.get_slice(":",1)
	var n: int = _counts[key]
	var mid := rect.get_center()
	var tint := Tiles.GOLD
	if pile in ["Grave","Removed"]:
		tint = _tiles.well(self,rect,pile=="Grave",lit)
	else:
		_stack.paint(self,rect,key,1 if n < 0 else n,sleeve,_flat,lit,tint)
	var font: Font = get_tree().root.get_meta("card_numbers")
	var y := mid.y+3
	var count_text := "?" if n < 0 else str(n)
	draw_string_outline(font,Vector2(rect.position.x,y),count_text,HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,30,7,Color("021229"))
	_text(count_text,rect,y,30,Color.WHITE,true)
	var caption: String = words["zone."+pile]
	y = mid.y+minf(rect.size.y*0.26,26)
	draw_string_outline(get_theme_default_font(),Vector2(rect.position.x,y),caption,HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,17,5,Color("021229"))
	_text(caption,rect,y,17,tint,false)

func _text(value: String, rect: Rect2, y: float, px: int, color: Color, figures: bool) -> void:
	var font: Font = get_tree().root.get_meta("card_numbers") if figures else get_theme_default_font()
	draw_string(font,Vector2(rect.position.x,y),value,HORIZONTAL_ALIGNMENT_CENTER,rect.size.x,px,color)
