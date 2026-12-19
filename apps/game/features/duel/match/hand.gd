extends Control

signal inspect(card: Dictionary)
signal tapped(key: String, anchor: Vector2)
signal drop(key: String, point: Vector2, as_set: bool)
signal hovered(key: String, rect: Rect2)
signal clear_hover
signal aim(key: String, origin: Vector2, tip: Vector2)
signal released
const Motion := preload("hand_motion.gd")
const Tempo := preload("duel_tempo.gd")
const Style := preload("res://generated/egogui/skin.gd")
const ActionLight := preload("action_light.gd")
const WINDOW := 10
const MAX_TILT := 0.235
const EDGE_PAD := 14.0
const MAX_SAG := 0.175
enum Gesture { PENDING, BROWSE, PLAY }
var tempo: Tempo
var _as_set := false
var sleeve: Texture2D
var words: Dictionary
var _cover: TextureRect
var _cards := []
var _tiles: Array[Motion] = []
var _deck_origin := Vector2.INF
var _marks := {}
var _selected := {}
var _lift := -1
var _pinned := false
var _held := -1
var _origin := Vector2.ZERO
var _pointer := -1
var _delta := Vector2.ZERO
var _scroll := 0.0
var _flat := false
var _stride := 1.0
var _gesture := Gesture.PENDING
var _folded := false
var _rise: Tween
var _progress := 1.0
var _raised_edge := Vector2.ZERO
var _shade := Style.panel(Color("020b18d9"), 6)

func _ready() -> void:
	set_process(false)
	_shade.shadow_color = Color("000711a6")
	_shade.shadow_offset = Vector2(0, 5)
	_shade.shadow_size = 8
	resized.connect(func():
		_settle()
		_layout())
	mouse_exited.connect(func():
		if _held == -1: _raise(-1))

func set_deck_origin(origin: Vector2) -> void:
	_deck_origin = origin

func dealing_time() -> float:
	var remaining := 0.0
	for tile in _tiles:
		remaining = maxf(remaining,tile.remaining())
	return remaining/tempo.rate

func _settle() -> void:
	if not is_processing(): return
	set_process(false)
	for tile in _tiles: tile.finish()
	queue_redraw()

func _process(delta: float) -> void:
	if not is_visible_in_tree() or get_tree().root.get_meta("reduce_motion",false):
		_settle()
		return
	for tile in _tiles: tile.advance(delta*tempo.rate)
	set_process(dealing_time() > 0.0)
	queue_redraw()

## 返回这一批的手牌提示，由牌桌和回合、登场提示择一播放。
func present(cards: Array, handoff := false) -> StringName:
	if _cards == cards: return &""
	released.emit()
	var follow := _cards.size() >= WINDOW and is_equal_approx(_scroll,_cards.size()-WINDOW)
	_reset()
	# 同名卡按旧手牌顺序逐个匹配。新帧的槽位始终是唯一的操作目标。
	var previous := {}
	for i in _tiles.size():
		var code: int = _cards[i].get("id",0)
		if not previous.has(code): previous[code] = []
		previous[code].append(i)
		_tiles[i].remember()
	var old_cards := _cards
	var old_tiles := _tiles
	var incoming := 0
	_cards = cards
	_tiles = []
	if follow: _scroll = maxi(0,cards.size()-WINDOW)
	for card in _cards:
		var pool: Array = previous.get(card.get("id",0),[])
		var tile: Motion
		if pool.is_empty():
			incoming += 1
			tile = Motion.new()
			add_child(tile)
			tile.setup(card)
		else:
			# 有连续位置证据时优先复用该张牌。标记变化本身不触发重新抽牌。
			var at := pool.find_custom(func(i): return old_cards[i].get("effect_key")==card.get("effect_key"))
			var index: int = pool.pop_at(maxi(at,0))
			tile = old_tiles[index]
			if old_cards[index] != card: tile.face.setup(card,true)
			move_child(tile,-1)
		tile.set_used(card.has("effect_key"))
		_tiles.append(tile)
	for pool in previous.values():
		for i in pool:
			old_tiles[i].hide()
			old_tiles[i].queue_free()
	_layout()
	queue_redraw()
	var sound := &""
	if not handoff and incoming>0: sound = &"deal" if incoming>1 else &"draw"
	if _folded or not _deck_origin.is_finite():
		_settle()
		return &""
	if get_tree().root.get_meta("reduce_motion",false):
		_settle()
		return sound
	var delay := 0.0
	for tile in _tiles:
		if handoff: tile.pass_hand(size.x*.5)
		delay = tile.arrange(_deck_origin,sleeve,_flat,delay)
	set_process(dealing_time() > 0.0)
	# 只配合从牌堆飞入的画面。整扇换手、顺序调整、同张牌刷新均静默。
	return sound if delay>0.0 else &""

func mark(actions: Dictionary, selected: Dictionary, fold := false) -> void:
	_marks = actions
	_selected = selected
	if _folded != fold:
		_settle()
		_folded = fold
		mouse_filter = MOUSE_FILTER_IGNORE if fold else MOUSE_FILTER_STOP
		_reset()
	for i in _tiles.size():
		var key := _key(i)
		var options: Array = actions.get(key,[]) if not fold else []
		ActionLight.show_for(_tiles[i].face,options,selected.has(key))
		var captions := PackedStringArray()
		for item in options:
			var title: String = words.get("play."+item.kind,"")
			if title and not captions.has(title): captions.append(title)
		_tiles[i].accessibility_description = " / ".join(captions)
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
		_tiles[_held].face.add_child(_cover)
		_tiles[_held].face.self_modulate.a = 0.0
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
	_pinned = false
	_end_rise()
	_gesture = Gesture.PENDING
	_clear_cover()
	_lift = -1
	_held = -1
	_pointer = -1
	_delta = Vector2.ZERO

func switch_view(flat: bool) -> void:
	_settle()
	cancel_drag()
	_end_rise()
	_pinned = false
	_lift = -1
	_flat = flat
	_layout()

func _layout() -> void:
	if _tiles.is_empty() or size.x <= 0 or size.y <= EDGE_PAD + 12: return
	var browsing := _tiles.size()>WINDOW
	var available := size.y-12 if browsing else size.y
	# 两侧牌堆之间先留出抬牌宽度。常规起手尽量铺开，超量手牌保留可点击的下限。
	var h := minf(198,available*0.84 if _flat else (available-EDGE_PAD)/1.25)
	var zoom := 1.74 if _flat else 1.33
	var shown := mini(_tiles.size(),WINDOW)
	if not _flat and shown > 1:
		# 全画幅卡名和攻守在 90 宽处启用，保持 5:7 画心宽度大于该阈值。
		var ideal := size.x/(0.12+zoom*0.72+0.84*(shown-1))
		h = minf(h,maxf(128,ideal))
	var reserved := h*(zoom*0.73 if _flat else zoom*0.72+0.12)
	_stride = clampf((size.x-reserved)/maxi(1,shown-1),46,h*(0.77 if _flat else 0.84))
	var half_span := _stride*(shown-1)*0.5
	# 横坐标等距，便于横滑和选牌。各牌中心在同一圆弧上，牌顶与圆弧相切。
	var radius := maxf(h*6.6,half_span/sin(MAX_TILT))
	var sag_limit := h*MAX_SAG
	radius = maxf(radius,(half_span*half_span+sag_limit*sag_limit)/(2.0*sag_limit))
	var edge := 0.0 if _flat else asin(half_span/radius)
	var lower := h*(0.36*sin(edge)+0.5*cos(edge))
	var center_y := available-EDGE_PAD-lower-half_span*tan(edge*0.5)
	_scroll = clampf(_scroll,0,maxi(0,_tiles.size()-WINDOW))
	# 抬牌增加的宽度由两侧分别让出。以实际边界为限，手牌多时保持最外侧可点。
	var spread := 0.0
	if not _flat and not _folded and _lift >= 0 and not dragging():
		var margin := maxf(0.0,size.x*0.5-half_span-h*0.42)
		spread = minf(margin,h*0.36*(zoom-1.0))*_progress
	for i in _tiles.size():
		var tile := _tiles[i]
		var shift := _stride*(i-_scroll)-half_span
		tile.visible = absf(shift) <= minf((size.x-h*0.72)/2,half_span+_stride*0.5)
		if not tile.visible: continue
		tile.size = Vector2(h*0.72,h)
		tile.pivot_offset = tile.size/2
		tile.rotation = 0.0 if _flat else asin(shift/radius)
		var sag := shift*tan(tile.rotation*0.5)
		tile.position = Vector2(size.x/2+shift,center_y+sag)-tile.pivot_offset
		tile.position.x += signi(i-_lift)*spread
		tile.z_index = 0
		tile.scale = Vector2.ONE
		tile.modulate = Color.WHITE
		if _folded:
			tile.position.y += h*0.17
			tile.scale = Vector2.ONE*0.68
			tile.modulate.a = 0.62
			continue
		if i == _lift:
			# 悬停捷径始终锚定最终位置，补间不挤动操作区。
			_raised_edge = Vector2(size.x/2+shift, available-h*zoom-12)
			var target_y := _raised_edge.y + tile.pivot_offset.y * (zoom-1.0)
			tile.position.y = lerpf(tile.position.y, target_y, _progress)
			tile.scale = Vector2.ONE*lerpf(1.0, zoom, _progress)
			tile.rotation *= 1.0 - _progress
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
	_settle()
	var index := _hit(point-position)
	return _key(index) if index >= 0 else ""

func pin(key: String, anchor: Vector2) -> Vector2:
	for i in _tiles.size():
		if _tiles[i].visible and _key(i)==key:
			_raise(i)
			_pinned = true
			return _anchor(i)
	return anchor

func unpin() -> void:
	if not _pinned: return
	_pinned = false
	_raise(-1)

func _raise(i: int) -> void:
	if _pinned: return
	if _lift == i: return
	if i >= 0: _settle()
	_end_rise()
	_lift = i
	if i >= 0 and _pointer == -1 and not get_tree().root.get_meta("reduce_motion", false):
		_progress = 0.0
		_rise = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_rise.tween_method(_lift_to, 0.0, 1.0, 0.115)
	_layout()
	if i >= 0: inspect.emit(_cards[i])

func _lift_to(amount: float) -> void:
	_progress = amount
	_layout()

func _end_rise() -> void:
	if _rise: _rise.kill()
	_rise = null
	_progress = 1.0

func _key(i: int) -> String: return "A:Hand:"+str(i)

func _anchor(i: int) -> Vector2:
	if i == _lift: return position + _raised_edge
	var tile := _tiles[i]
	return position+tile.position+tile.pivot_offset-Vector2(0,tile.pivot_offset.y*tile.scale.y)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch or event is InputEventMouseButton: _settle()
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
			if is_processing() and event.relative.is_zero_approx(): return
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
		_held = _hit(event.position)
		if _progress < 1.0:
			_end_rise()
			_layout()
		_gesture = Gesture.PENDING
		_origin = event.position
		_pointer = pointer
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
		if not face.visible or not face.visual.visible: continue
		var pose := face.get_transform()*face.visual.get_transform()
		draw_set_transform_matrix(pose.translated_local(face.pivot_offset))
		var bounds := Rect2(-face.pivot_offset,face.size)
		if not _folded: draw_style_box(_shade, bounds)
		if not _folded and _selected.has(_key(i)):
			var tint := ActionLight.PICKED
			var spot := Vector2(0,-face.pivot_offset.y-17)
			draw_circle(spot,14,tint)
			draw_string(get_theme_default_font(),spot+Vector2(-12,6),str(_selected[_key(i)]),HORIZONTAL_ALIGNMENT_CENTER,24,17,Color("142b46"))
	draw_set_transform(Vector2.ZERO)
	if _tiles.size()>WINDOW:
		var width := minf(360,size.x*0.45)
		var left := (size.x-width)/2
		draw_rect(Rect2(left,size.y-9,width,5),Color("284660"))
		draw_rect(Rect2(left+width*_scroll/_tiles.size(),size.y-9,width*WINDOW/_tiles.size(),5),Color("9cdfef"))
