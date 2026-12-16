extends Control

signal aim(key: String, origin: Vector2, tip: Vector2)
signal released
signal reprojected
signal camera_moved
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
var spatial := false
var _table: TextureRect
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
const BattleMotion := preload("battle_motion.gd")
var _swing := BattleMotion.new()
var _recoil := BattleMotion.new()
var _lens := preload("battle_camera.gd").new()
var _lane := preload("attack_lane.gd").new()
var _attacker := ""
var tempo := preload("duel_tempo.gd").new()

func _ready() -> void:
	clip_contents = true
	add_child(_labels)
	add_child(_lane)
	_labels.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	resized.connect(_layout)
	mouse_exited.connect(func(): _hovered = ""; _lane.hide(); queue_redraw())
	_layout()

func clear_board() -> void:
	settle_attack()
	if is_instance_valid(_entrance): _entrance.finish()
	cancel_drag()
	for face: Control in _faces.values():
		face.hide()
		face.queue_free()
	_faces.clear()
	_counts.clear()
	_cards.clear()
	_owners.clear()
	_sync_models()
	mark({},{})

## 返回是否有新的怪兽亮相。只用已公开的场格做表现，不推断召唤规则。
func set_board(state: Dictionary, entrance: Control = null, animated := true) -> bool:
	if is_instance_valid(_entrance): _entrance.finish()
	var reduced: bool = get_tree().root.get_meta("reduce_motion",false)
	var arrival := false
	var previous := _cards
	var controllers := _owners
	_cards = {}
	_owners = {}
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
				if previous.has(key) and previous[key] == entry and controllers.get(key)==side: continue
				var portrait := _portrait(key,entry,side=="B")
				portrait.rotation = PI*0.5 if entry.defending else 0.0
				if previous.has(key) and previous[key].hidden==entry.hidden and previous[key].defending==entry.defending and \
						previous[key].card.get("id")==entry.card.get("id"):
					continue
				if animated and _areas.has(key):
					if Transfer.arrived(state,side,row,entry): continue
					var reveal: bool = not previous.has(key) or previous[key].hidden
					if reveal and not entry.hidden and entrance and row=="MonsterZone" and entrance.can_present(entry.card):
						arrival = true
						if not reduced: _pending[key] = {"target":portrait, "card":entry.card, "opposite":side=="B"}
						continue
					if reduced: continue
					if reveal and not entry.hidden:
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
	return arrival

func _land(pulse: bool) -> void:
	_entrance = null
	for key in _pending:
		var target: Control = _pending[key].target
		target.visible = _areas.has(key)
		if pulse and target.visible: Arrival.flash(target,_pending[key].opposite,true,tempo)
	_pending.clear()
	_sync_models()
	_present_labels()
	queue_redraw()

func _sync_models() -> void:
	if spatial: _table.present(_cards,_owners,_pending,_counts,sleeve)

func _present_labels() -> void:
	var areas := _areas
	if not _pending.is_empty():
		areas = _areas.duplicate()
		for key in _pending: areas.erase(key)
	_labels.present(areas,_cards,_selected,_marked,_attacker)

func _portrait(key: String, entry: Dictionary, opposite: bool) -> Control:
	# 稳定的落点保留选中光效和未结束的登场动画。只为当前视角请求卡图。
	if not _faces.has(key):
		var anchor := Control.new()
		anchor.mouse_filter = MOUSE_FILTER_IGNORE
		add_child(anchor)
		_faces[key] = anchor
	var holder: Control = _faces[key]
	var ink := holder.get_node_or_null("Ink") as Control
	if ink and (spatial or (ink is TextureRect)!=entry.hidden):
		holder.remove_child(ink)
		ink.queue_free()
		ink = null
	if spatial: return holder
	if not ink:
		if entry.hidden:
			var back := TextureRect.new()
			back.texture = sleeve
			back.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			back.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			ink = back
		else:
			var front := Face.new()
			front.on_board = true
			ink = front
		ink.name = "Ink"
		ink.mouse_filter = MOUSE_FILTER_IGNORE
		holder.add_child(ink)
		ink.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	if not entry.hidden:
		var card: Dictionary = entry.card.duplicate()
		card["opponent"] = opposite
		ink.setup(card,true)
	return holder

func mark(actions: Dictionary, ordered: Dictionary, choosing := false) -> void:
	_attacker = ""
	_lane.hide()
	_marked = actions
	_selected = ordered
	_selecting = choosing
	for key: String in _faces:
		ActionLight.show_for(_faces[key],actions.get(key,[]),ordered.has(key))
	_present_labels()
	queue_redraw()

func aim_attack(key: String) -> void:
	if not key and not _attacker: return
	_attacker = key if not _marked.is_empty() else ""
	_present_labels()
	_aim_at_hover()

func _aim_at_hover() -> void:
	if _attacker and _areas.has(_attacker) and _hovered in _marked and _areas.has(_hovered):
		var source: Rect2 = _areas[_attacker]
		_lane.point(source.get_center(),_areas[_hovered].get_center(),source.size.y)
	else: _lane.hide()

func battle_framed() -> bool:
	return _lens.active

func _reset_actors() -> void:
	_swing.reset()
	_recoil.reset()

func frame_battle(key: String, target: String, direct: bool, t: float, closing: bool) -> void:
	_reset_actors()
	_lens.frame(grid,_table if spatial else null,size,_flat,key,target,direct,t,closing)
	if _lens.active:
		_position_faces()
		reprojected.emit()

func strike(key: String, cue: Dictionary, path: Vector2, t: float) -> void:
	# 仅推动当前场格的可见实体，守方里侧继续使用原有卡套。
	if cue.target_slot>=0 and t>.445 and t<.93:
		var target := BoardGrid.key(cue.destination_side,"MonsterZone",cue.target_slot)
		if _faces.has(target) and _areas.has(target) and target!=key and _owners.get(target)==cue.destination_side:
			_recoil.recoil(_faces[target],_table if spatial else null,target,path.normalized(),_areas[target].size.y,t)
	if not _faces.has(key) or _owners.get(key)!=cue.side or _cards[key].hidden: return
	if not cue.card or _cards[key].card.get("id")!=cue.card.id: return
	_labels.in_flight = key if t>.11 and t<.95 else ""
	_swing.sample(_faces[key],_table if spatial else null,key,path,_areas[key].size.y,t)

func settle_attack() -> void:
	_labels.in_flight = ""
	_reset_actors()
	if _lens.active:
		_lens.restore(grid,_table if spatial else null,size,_flat)
		_position_faces()
		reprojected.emit()

func switch_view(flat: bool, use_3d := false) -> void:
	settle_attack()
	var changed := spatial!=use_3d
	cancel_drag()
	clear_hover.emit()
	_flat = flat
	spatial = use_3d
	if spatial and not _table:
		_table = preload("../spatial/board_3d.tscn").instantiate()
		add_child(_table)
		move_child(_table,0)
		_table.reprojected.connect(_camera_moved)
	if _table:
		_table.visible = spatial
		if changed and not spatial: _table.present({}, {}, {}, {}, sleeve)
	if changed:
		for key in _cards: _portrait(key,_cards[key],enemy_at(key))
	_hovered = ""
	_layout()

func _camera_moved() -> void:
	if not spatial: return
	_position_faces()
	reprojected.emit()
	camera_moved.emit()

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
	_sync_models()
	_present_labels()
	queue_redraw()

func _layout() -> void:
	settle_attack()
	if not is_node_ready() or size.x<2 or size.y<2: return
	if spatial:
		_table.fit(size,grid)
		_sync_models()
	else: grid.fit(size,_flat)
	_position_faces()

func _position_faces() -> void:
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
	_aim_at_hover()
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
			_aim_at_hover()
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
		if spatial:
			if active or key==_hovered: _outline(key,active)
			if _counts.has(key): _pile(key,r,active)
			continue
		if _counts.has(key):
			_pile(key,r,key == _hovered or active)
			continue
		var occupied := _cards.has(key) and not _pending.has(key)
		_tiles.zone(self,key,r,grid.polygons[key],occupied,active and not _pending.has(key),key == _hovered)
		if not _cards.has(key) and key.ends_with("SpellZone:5"):
			_text(words["table.field"],r,r.end.y-13,16,Tiles.GOLD if active else Color("def8ee"),false)

func _outline(key: String, active: bool) -> void:
	var shape: PackedVector2Array = grid.polygons[key].duplicate()
	shape.append(shape[0])
	var options: Array = _marked.get(key,[])
	var activation := options.any(func(item): return item.kind=="activate")
	var accent := Tiles.GOLD if activation else Color("57eeff")
	if _selected.has(key): accent = ActionLight.PICKED
	if active:
		draw_colored_polygon(grid.polygons[key],Color(accent,.08))
		draw_polyline(shape,Color(accent,.21),10,true)
		draw_polyline(shape,Color(accent,.4),5,true)
	draw_polyline(shape,accent if active else Color.WHITE,2,true)

func _pile(key: String, rect: Rect2, lit: bool) -> void:
	var pile := key.get_slice(":",1)
	var n: int = _counts[key]
	var mid := rect.get_center()
	var tint := Tiles.GOLD
	if spatial:
		if pile=="Removed": tint = Color("ebb3ff")
		elif pile=="Grave": tint = Color("a6eaff")
	elif pile in ["Grave","Removed"]:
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
