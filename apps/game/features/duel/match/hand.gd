extends Control

signal inspect(card: Dictionary)
signal tapped(key: String, anchor: Vector2)
signal drop(key: String, point: Vector2, as_set: bool)
signal hovered(key: String, rect: Rect2)
signal clear_hover
signal aim(key: String, origin: Vector2, tip: Vector2)
signal released
const Face := preload("res://generated/egogui/cards/card_face.gd")
const Style := preload("res://generated/egogui/skin.gd")
const WINDOW := 10
enum Gesture { PENDING, BROWSE, PLAY }
var _as_set := false
var sleeve: Texture2D
var words: Dictionary
var _cover: TextureRect
var _cards := []
var _tiles: Array[Control] = []
var _badges: Array[Label] = []
var _marks := {}
var _selected := {}
var _lift := -1
var _held := -1
var _origin := Vector2.ZERO
var _pointer := -1
var _delta := Vector2.ZERO
var _scroll := 0.0
var _flat := false
var _stride := 1.0
var _gesture := Gesture.PENDING
var _folded := false

func _ready() -> void:
	resized.connect(_layout)
	mouse_exited.connect(func():
		if _held == -1: _raise(-1))

func present(cards: Array) -> void:
	if _cards == cards: return
	released.emit()
	var follow := _cards.size() >= WINDOW and is_equal_approx(_scroll,_cards.size()-WINDOW)
	_cards = cards
	for item in _tiles:
		item.hide()
		item.queue_free()
	_tiles.clear()
	_badges.clear()
	if follow: _scroll = maxi(0,cards.size()-WINDOW)
	_reset()
	for card in _cards:
		var tile := Face.new()
		add_child(tile)
		tile.setup(card,true)
		_tiles.append(tile)
		_badges.append(_badge(tile))
	_layout()

func _badge(tile: Control) -> Label:
	var badge := Style.label("",16,Color("fff1aa"))
	badge.hide()
	badge.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	badge.clip_text = true
	var tag := Style.panel(Color("053056ee"),6)
	tag.border_width_bottom = 2
	tag.border_color = Color("ffe477")
	badge.add_theme_stylebox_override("normal",tag)
	tile.add_child(badge)
	return badge

func mark(actions: Dictionary, selected: Dictionary, fold := false) -> void:
	_marks = actions
	_selected = selected
	if _folded != fold:
		_folded = fold
		mouse_filter = MOUSE_FILTER_IGNORE if fold else MOUSE_FILTER_STOP
		_reset()
	for i in _tiles.size():
		var options: Array = actions.get(_key(i),[])
		var captions := PackedStringArray()
		for item in options:
			if item.kind in ["summon","spsummon","activate","set_monster","set_spell"]:
				captions.append(words["play."+item.kind])
		var message := " / ".join(captions)
		if message.length()>7: message = words["table.actions_count"].format({"n":captions.size()})
		_badges[i].text = message
	_layout()

func dragging() -> bool:
	return _held >= 0 and _gesture == Gesture.PLAY

func pointer() -> int:
	return _pointer

func toggle_set() -> void:
	if not dragging(): return
	var options: Array = _marks.get(_key(_held),[])
	if not options.any(func(c): return c.kind in ["set_monster","set_spell"]): return
	_as_set = not _as_set
	if _as_set:
		_cover = TextureRect.new()
		_cover.texture = sleeve
		_cover.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		_cover.mouse_filter = MOUSE_FILTER_IGNORE
		_tiles[_held].add_child(_cover)
		_tiles[_held].self_modulate.a = 0.0
		_cover.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	else: _clear_cover()

func _clear_cover() -> void:
	if is_instance_valid(_cover):
		_cover.get_parent().self_modulate.a = 1.0
		_cover.hide()
		_cover.queue_free()
		_cover = null
	_as_set = false

func cancel_drag() -> bool:
	if _pointer == -1: return false
	_reset()
	released.emit()
	_layout()
	return true

func _reset() -> void:
	_gesture = Gesture.PENDING
	_clear_cover()
	_lift = -1
	_held = -1
	_pointer = -1
	_delta = Vector2.ZERO

func switch_view(flat: bool) -> void:
	cancel_drag()
	_lift = -1
	_flat = flat
	_layout()

func _layout() -> void:
	if _tiles.is_empty(): return
	var browsing := _tiles.size()>WINDOW
	var available := size.y-12 if browsing else size.y
	var h := minf(206,available*0.88)
	var zoom := 1.74 if _flat else 1.33
	var shown := mini(_tiles.size(),WINDOW)
	_stride = clampf((size.x-zoom*h*0.73)/maxi(1,shown-1),46,h*0.77)
	var span := _stride*(shown-1)
	_scroll = clampf(_scroll,0,maxi(0,_tiles.size()-WINDOW))
	for i in _tiles.size():
		var tile := _tiles[i]
		var shift := _stride*(i-_scroll)-span/2
		var fraction := clampf(shift/(size.x/2),-1,1)
		tile.size = Vector2(h*0.72,h)
		tile.pivot_offset = tile.size/2
		var arc := 0.0 if _flat else fraction*fraction*6
		tile.position = Vector2(size.x/2+shift, available-h*0.53-7+arc)-tile.pivot_offset
		tile.rotation = 0.0 if _flat else fraction*0.20
		tile.visible = absf(shift) <= (size.x-tile.size.x)/2
		tile.z_index = 0
		tile.scale = Vector2.ONE
		tile.modulate = Color.WHITE
		var badge := _badges[i]
		badge.visible = not _folded and i != _lift and not badge.text.is_empty() and _stride>=84
		badge.size = Vector2(minf(tile.size.x-12,_stride-6),26)
		badge.position = Vector2(5,tile.size.y*0.82-27)
		badge.add_theme_font_size_override("font_size",14 if badge.size.x<102 else 16)
		if _folded:
			tile.position.y += h*0.17
			tile.scale = Vector2.ONE*0.68
			tile.modulate.a = 0.62
			continue
		if i == _lift:
			tile.position.y = available-h*(0.5*zoom)-7-tile.pivot_offset.y
			tile.scale = Vector2.ONE*zoom
			tile.rotation = 0
			tile.z_index = 2
			if _held == i and dragging():
				tile.scale = Vector2.ONE
				tile.position = _origin + _delta - tile.pivot_offset
				tile.modulate.a = 0.67
	queue_redraw()

func _hit(point: Vector2) -> int:
	if _lift != -1 and _contains(_tiles[_lift],point):
		var closest := roundi((point.x-size.x*0.5)/_stride+_scroll+(mini(WINDOW,_tiles.size())-1)*0.5)
		if closest >= 0 and closest < _tiles.size() and _contains(_tiles[closest],point): return closest
		return _lift
	for i in range(_tiles.size()-1,-1,-1):
		if _contains(_tiles[i],point): return i
	return -1

func _contains(tile: Control, point: Vector2) -> bool:
	return tile.visible and Rect2(Vector2.ZERO,tile.size).has_point(tile.get_transform().affine_inverse()*point)

func _has_point(point: Vector2) -> bool:
	if _folded: return false
	if point.y > 44 and Rect2(Vector2.ZERO,size).has_point(point): return true
	return _hit(point) != -1

func card_at(point: Vector2) -> String:
	var index := _hit(point-position)
	return _key(index) if index >= 0 else ""

func _raise(i: int) -> void:
	if _lift == i: return
	_lift = i
	_layout()
	if i >= 0: inspect.emit(_cards[i])

func _key(i: int) -> String: return "A:Hand:"+str(i)

func _anchor(i: int) -> Vector2:
	var tile := _tiles[i]
	return position+tile.position+tile.pivot_offset-Vector2(0,tile.pivot_offset.y*tile.scale.y)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
		if event.pressed and _pointer == -1:
			clear_hover.emit()
			_scroll += -1 if event.button_index == MOUSE_BUTTON_WHEEL_UP else 1
			_raise(-1)
			_layout()
			released.emit()
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		if _held >= 0:
			if event is InputEventScreenDrag and event.index != _pointer: return
			_delta = event.position - _origin
			if _gesture == Gesture.PENDING:
				if _tiles.size()>WINDOW and absf(_delta.x)>15 and absf(_delta.x)>absf(_delta.y):
					_gesture = Gesture.BROWSE
					_lift = -1
				elif _delta.y < -38: _gesture = Gesture.PLAY
			if _gesture == Gesture.BROWSE:
				_scroll -= event.relative.x/_stride
			if dragging(): aim.emit(_key(_held),position+_origin,position+event.position)
			else: released.emit()
			_layout()
		elif event is InputEventMouseMotion:
			var i := _hit(event.position)
			if _lift != i:
				_raise(i)
			if i >= 0:
				var a := _anchor(i)
				hovered.emit(_key(i),Rect2(a.x-66,a.y,132,260))
		return
	if not (event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT)): return
	var pointer: int = event.index if event is InputEventScreenTouch else -2
	if event.pressed and _pointer == -1:
		clear_hover.emit()
		_gesture = Gesture.PENDING
		_origin = event.position
		_pointer = pointer
		_held = _hit(event.position)
		_raise(_held)
	elif not event.pressed and _pointer == pointer:
		released.emit()
		var i := _held
		var gesture := _gesture
		var setting := _as_set
		_clear_cover()
		var delta: Vector2 = event.position - _origin
		_pointer = -1
		_held = -1
		_delta = Vector2.ZERO
		_layout()
		if i >= 0 and not event.canceled:
			if gesture == Gesture.PENDING and delta.length() < 18:
				tapped.emit(_key(i),_anchor(i))
			elif gesture != Gesture.BROWSE and delta.y < -60:
				drop.emit(_key(i),position+event.position,setting)
		_raise(-1)
	accept_event()

func _draw() -> void:
	for i in _tiles.size():
		var face := _tiles[i]
		if not face.visible: continue
		var tint := Color("ffd963") if _selected.has(_key(i)) else Color("50e2ff")
		if not _marks.has(_key(i)) and i != _lift: continue
		draw_set_transform(face.position+face.pivot_offset,face.rotation,face.scale)
		draw_rect(Rect2(-face.pivot_offset,face.size).grow(4),Color(tint,0.18),false,9,true)
		draw_rect(Rect2(-face.pivot_offset,face.size).grow(2),tint,false,3,true)
		if _selected.has(_key(i)):
			var spot := Vector2(0,-face.pivot_offset.y-17)
			draw_circle(spot,14,tint)
			draw_string(get_theme_default_font(),spot+Vector2(-12,6),str(_selected[_key(i)]),HORIZONTAL_ALIGNMENT_CENTER,24,17,Color("142b46"))
	draw_set_transform(Vector2.ZERO)
	if _tiles.size()>WINDOW:
		var width := minf(360,size.x*0.45)
		var left := (size.x-width)/2
		draw_rect(Rect2(left,size.y-9,width,5),Color("284660"))
		draw_rect(Rect2(left+width*_scroll/_tiles.size(),size.y-9,width*WINDOW/_tiles.size(),5),Color("9cdfef"))
