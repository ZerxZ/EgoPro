@tool
extends Control
class_name HandCardFan
## 共用卡面、拖牌与触摸手势，2D 平铺于棋盘中栏，3D 沿弧形展开。

signal hand_card_clicked(hand_seq: int, card_data: Dictionary, global_anchor: Vector2)
signal hand_card_hovered(card_data: Dictionary)
signal hand_scrolled
signal hand_drag_started(hand_seq: int, card_data: Dictionary)
signal hand_drag_moved(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool)
signal hand_drag_dropped(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool)
signal hand_drag_cancelled(hand_seq: int)

const HandLayout := preload("res://frontend/duel/components/duel_hand_layout.gd")
const CARD_W := HandLayout.CARD_W
const CARD_H := HandLayout.CARD_H
const DRAG_THRESHOLD_PX := 10.0
const MOBILE_DRAG_THRESHOLD_PX := 26.0

@export var editor_preview_cards: int = 5:
	set(value):
		editor_preview_cards = clampi(value, 0, 8)
		if Engine.is_editor_hint():
			_build_editor_preview()

var _slots: Array[Dictionary] = []
var _hovered_idx: int = -1
var _action_hover_idx := -1
var _actionable_seqs: Dictionary = {}
var _hand_caps: Dictionary = {}
var _last_hand_sig: String = ""
var _font: Font
var _font_bold: Font
var _mouse_pos: Vector2 = Vector2(-9999.0, -9999.0)
var _input_blocked: bool = false
var _targeting := false
var _layout := HandLayout.new()
var _scrolling := false
var _press_offset := 0.0

# 拖拽状态机
var _touch_index := -1
var _press_active: bool = false
var _press_slot_idx: int = -1
var _press_hand_seq: int = -1
var _press_card_data: Dictionary = {}
var _press_start_pos: Vector2 = Vector2.ZERO
var _is_dragging: bool = false
var _drag_is_set_mode: bool = false
var _drag_visual_pos: Vector2 = Vector2.ZERO
var _drag_visual_rot: float = 0.0

# MDPro3 Battle Phase attack targeting arrow overlay (works in both 3D & 2D views)
var _atk_arrow_active: bool = false
var _atk_arrow_from: Vector2 = Vector2.ZERO
var _atk_arrow_to: Vector2 = Vector2.ZERO


const BoardText := preload("res://frontend/duel/duel_board_text.gd")
var _text := BoardText.new()


func _ready() -> void:
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_text.bind_view(self)
	_text.changed.connect(queue_redraw)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_font = _resolve_ui_font(false)
	_font_bold = _resolve_ui_font(true)
	if Engine.is_editor_hint():
		_build_editor_preview()


func _resolve_ui_font(bold: bool = false) -> Font:
	if not Engine.is_editor_hint():
		var cache := get_node_or_null("/root/CardTextureCache")
		if cache != null and cache.has_method("get_ui_font"):
			return cache.call("get_ui_font", bold) as Font
	var sf := SystemFont.new()
	sf.font_names = PackedStringArray(["Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei"])
	sf.font_weight = 700 if bold else 400
	sf.antialiasing = TextServer.FONT_ANTIALIASING_GRAY
	sf.hinting = TextServer.HINTING_LIGHT
	return sf


func _build_editor_preview() -> void:
	_slots.clear()
	var vp := _resolve_fan_viewport()
	var center := Vector2(vp.x * 0.5, vp.y - 38.0)
	var n := editor_preview_cards
	var step_x: float = minf(92.0, minf(vp.x * 0.44, 540.0) / float(maxi(1, n)))
	var palette := [
		Color(0.76, 0.56, 0.28), Color(0.18, 0.62, 0.52), Color(0.68, 0.24, 0.52),
		Color(0.56, 0.36, 0.72), Color(0.78, 0.62, 0.24),
	]
	var types := [0x21, 0x2, 0x4, 0x21, 0x21]
	for i in range(n):
		var rel: float = float(i) - float(n - 1) * 0.5
		_slots.append({
			"hand_seq": i,
			"card_data": {"name": "#%02d" % (i + 1), "type": types[i % types.size()], "level": 4 + (i % 4), "attack": 1800 + i * 200, "defense": 1400},
			"tex": null,
			"frame_col": palette[i % palette.size()],
			"pos": Vector2(center.x + rel * step_x, center.y + absf(rel) * absf(rel) * 2.4),
			"scl": Vector2.ONE,
			"rot": clampf(rel * 2.4, -12.0, 12.0),
		})
	queue_redraw()


func _resolve_fan_viewport() -> Vector2:
	if size.x > 32.0 and size.y > 32.0:
		return size
	if not Engine.is_editor_hint():
		var vp := get_viewport_rect().size
		if vp.x > 32.0 and vp.y > 32.0:
			return vp
	var pw := float(ProjectSettings.get_setting("display/window/size/viewport_width", 1600))
	var ph := float(ProjectSettings.get_setting("display/window/size/viewport_height", 900))
	return Vector2(maxf(320.0, pw), maxf(240.0, ph))


func set_flat_layout(enabled: bool, play_rect: Rect2) -> void:
	if _layout.flat == enabled and _layout.play_rect.is_equal_approx(play_rect):
		return
	if _layout.flat != enabled:
		cancel_active_drag()
		_action_hover_idx = -1
		_hovered_idx = -1
	_layout.flat = enabled
	_layout.play_rect = play_rect
	_layout.fit(_slots.size(), _resolve_fan_viewport())
	queue_redraw()


func _index_of_sequence(hand_seq: int) -> int:
	if hand_seq < 0:
		return -1
	for i in _slots.size():
		if _slots[i].hand_seq == hand_seq and float(_slots[i].get("opacity", 1.0)) >= 0.5:
			return i
	return -1


func get_hand_sequence_at(point: Vector2) -> int:
	if not is_visible_in_tree() or _scrolling or _is_dragging or _over_hud(point):
		return -1
	var i := _pick_card_index(point)
	return int(_slots[i].hand_seq) if i >= 0 else -1


func get_card_action_anchor(hand_seq: int) -> Vector2:
	var i := _index_of_sequence(hand_seq)
	if i < 0:
		return Vector2.ZERO
	# 取悬停动画终点，菜单在放大过程中不会追着卡边抖动。
	var x := _layout.center.x + _layout.relative(i) * _layout.step
	var top := _layout.hover_y - CARD_H * _layout.hover_scale * 0.5
	return get_global_transform_with_canvas() * Vector2(x, top)


func set_action_hover(hand_seq: int) -> void:
	# 鼠标移入菜单后 HUD 接管输入，独立保留菜单所属的手牌。
	var i := -1 if _targeting or _scrolling or _is_dragging else _index_of_sequence(hand_seq)
	if i != _action_hover_idx:
		_action_hover_idx = i
		queue_redraw()


func _visual_hover() -> int:
	if _targeting or _scrolling or _is_dragging:
		return -1
	return _action_hover_idx if _action_hover_idx >= 0 and not _press_active else _hovered_idx


func set_input_blocked(blocked: bool) -> void:
	_input_blocked = blocked
	if blocked: cancel_active_drag()
	if blocked and _hovered_idx >= 0:
		_hovered_idx = -1
		queue_redraw()


func set_targeting(active: bool) -> void:
	# 场上选格时收起手牌，不与演出使用的节点位移、HUD 阻断互相覆盖。
	if _targeting == active:
		return
	_targeting = active
	if active:
		cancel_active_drag()
		_hovered_idx = -1
		_action_hover_idx = -1
	queue_redraw()


func is_dragging() -> bool:
	return _is_dragging


func is_pointer_over_hand(pt: Vector2) -> bool:
	return _press_active or _pick_card_index(pt) >= 0


func set_attack_arrow(active: bool, from_screen: Vector2, to_screen: Vector2) -> void:
	_atk_arrow_active = active
	_atk_arrow_from = from_screen
	_atk_arrow_to = to_screen
	queue_redraw()


func set_actionable_hand_sequences(seq_map: Dictionary, caps_map: Dictionary = {}) -> void:
	_actionable_seqs = seq_map.duplicate()
	_hand_caps = caps_map.duplicate(true)
	if _is_dragging and not _actionable_seqs.has(_press_hand_seq):
		cancel_active_drag()
	queue_redraw()


func cancel_active_drag() -> void:
	if _press_active or _is_dragging:
		var seq: int = _press_hand_seq
		var was_dragging := _is_dragging
		_reset_drag_state()
		if was_dragging:
			hand_drag_cancelled.emit(seq)


func rebuild_hand(hand_cards: Array) -> void:
	var parts := PackedStringArray()
	for i in range(hand_cards.size()):
		var c: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		parts.append("%d:%d:%s:%d:%d" % [int(c.get("sequence", i)), int(c.get("code", 0)), String(c.get("art_path", "")), int(c.get("type", 0)), int(c.get("attribute", 0))])
	var new_sig: String = "|".join(parts)

	if new_sig == _last_hand_sig and _slots.size() == hand_cards.size():
		for i in range(hand_cards.size()):
			var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
			_slots[i]["hand_seq"] = int(cdata.get("sequence", i))
			_slots[i]["card_data"] = cdata
		queue_redraw()
		return

	cancel_active_drag()
	_last_hand_sig = new_sig
	_hovered_idx = -1
	_action_hover_idx = -1
	# 同名卡依次复用原位。抽牌或出牌时，保留其余手牌的连续运动。
	var previous := {}
	for slot in _slots:
		var old_code := int(slot.card_data.get("code", 0))
		if not previous.has(old_code):
			previous[old_code] = []
		previous[old_code].append(slot)
	_slots.clear()

	var vp := _resolve_fan_viewport()
	_layout.fit(hand_cards.size(), vp)
	var spawn_pos := Vector2(_layout.center.x, vp.y + 80.0)
	for i in range(hand_cards.size()):
		var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		var code: int = int(cdata.get("code", 0))
		var ctype: int = int(cdata.get("type", 0))
		var attr: int = int(cdata.get("attribute", 0))
		var art_path: String = String(cdata.get("art_path", ""))
		var tex: Texture2D = CardTextureCache.get_card_art(code, art_path, ctype, attr)
		var fcol: Color = CardTextureCache.get_frame_color(ctype)
		var old: Dictionary = {}
		if previous.has(code) and not previous[code].is_empty():
			old = previous[code].pop_front()
		_slots.append({
			"hand_seq": int(cdata.get("sequence", i)),
			"card_data": cdata,
			"tex": tex,
			"frame_col": fcol,
			"pos": old.get("pos", spawn_pos),
			"scl": old.get("scl", Vector2(0.7, 0.7)),
			"rot": old.get("rot", 0.0),
			"opacity": _layout.opacity(_layout.relative(i)),
		})
	queue_redraw()


func _process(delta: float) -> void:
	if Engine.is_editor_hint():
		return
	var vp: Vector2 = _resolve_fan_viewport()
	var n: int = _slots.size()
	var moved: bool = false
	if n > 0:
		_layout.fit(n, vp)
		var center := _layout.center
		var hover := _visual_hover()
		var response := 1.0 if _scrolling else minf(1.0, delta * (21.0 if _targeting else 16.0))

		for i in range(n):
			var slot: Dictionary = _slots[i]
			var rel := _layout.relative(i)
			var tx := center.x + rel * _layout.step
			var ty := center.y
			var tangle := 0.0
			var tscale := Vector2.ONE * _layout.scale
			slot.opacity = _layout.opacity(rel)

			if i == hover:
				ty = _layout.hover_y
				tscale = Vector2.ONE * _layout.hover_scale
			elif not _layout.flat:
				ty += minf(36.0, rel * rel * 1.5)
				tangle = clampf(rel * 2.4, -12.0, 12.0)
				if _targeting:
					ty = vp.y + CARD_H * _layout.scale * 0.5 - 15.0
				elif hover >= 0:
					var dist: float = absf(float(hover - i))
					var push: float = lerpf(38.0, 0.0, minf(1.0, dist / 4.0))
					tx -= signf(float(hover - i)) * push

			var cur_pos: Vector2 = slot["pos"]
			var cur_scl: Vector2 = slot["scl"]
			var cur_rot: float = float(slot["rot"])
			var next_pos := cur_pos.lerp(Vector2(tx, ty), response)
			var next_scl := cur_scl.lerp(tscale, response)
			var next_rot := lerpf(cur_rot, tangle, response)
			if cur_pos.distance_squared_to(next_pos) > 0.04 or cur_scl.distance_squared_to(next_scl) > 0.0001 or absf(cur_rot - next_rot) > 0.02:
				moved = true
			slot["pos"] = next_pos
			slot["scl"] = next_scl
			slot["rot"] = next_rot

	if _is_dragging:
		_drag_visual_pos = get_global_transform_with_canvas().affine_inverse() * _mouse_pos
		var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
		var is_monster: bool = bool(caps.get("is_monster", true))
		var target_rot: float = 90.0 if (_drag_is_set_mode and is_monster) else 0.0
		_drag_visual_rot = lerpf(_drag_visual_rot, target_rot, minf(1.0, delta * 18.0))
		moved = true

	if moved:
		queue_redraw()


func _input(event: InputEvent) -> void:
	if Engine.is_editor_hint() or _input_blocked or _targeting or not is_visible_in_tree():
		return
	if event is InputEventScreenTouch:
		if event.pressed:
			if not _press_active:
				_press_pointer(event.position, event.index)
			elif _is_dragging and event.index != _touch_index and not _over_hud(event.position):
				_toggle_drag_set_mode()
				get_viewport().set_input_as_handled()
		elif event.index == _touch_index:
			_release_pointer(event.position, event.canceled)
	elif event is InputEventScreenDrag:
		if event.index == _touch_index:
			_move_pointer(event.position)
	elif event is InputEventMouse:
		# 触屏已用原生事件处理，忽略系统模拟的鼠标副本。
		if event.device == -1 or _touch_index != -1: return
		if event is InputEventMouseMotion:
			_move_pointer(event.position)
		elif event is InputEventMouseButton:
			if event.pressed and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN, MOUSE_BUTTON_WHEEL_LEFT, MOUSE_BUTTON_WHEEL_RIGHT]:
				if not _press_active and _layout.limit > 0 and not _over_hud(event.position) and _pick_card_index(event.position) >= 0:
					var direction := -1.0 if event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_LEFT] else 1.0
					_scroll_to(_layout.offset + direction * _layout.step * maxf(event.factor, 0.1))
					get_viewport().set_input_as_handled()
			elif event.button_index == MOUSE_BUTTON_RIGHT and event.pressed and _is_dragging:
				_toggle_drag_set_mode()
				get_viewport().set_input_as_handled()
			elif event.button_index == MOUSE_BUTTON_LEFT:
				if event.pressed and not _press_active:
					_press_pointer(event.position, -1)
				elif not event.pressed and _press_active:
					_release_pointer(event.position, event.canceled)
	elif event is InputEventKey and event.pressed and not event.echo and _press_active:
		if _is_dragging and event.keycode in [KEY_SPACE, KEY_SHIFT]:
			_toggle_drag_set_mode()
			get_viewport().set_input_as_handled()
		elif event.keycode == KEY_ESCAPE:
			cancel_active_drag()
			get_viewport().set_input_as_handled()


func _over_hud(point: Vector2) -> bool:
	var hud := get_parent().get_node_or_null("DuelHudEgoUiHost")
	return hud != null and hud.has_method("is_point_over_hud") and bool(hud.call("is_point_over_hud", point))


func _press_pointer(point: Vector2, index: int) -> void:
	if _over_hud(point): return
	_mouse_pos = point
	var hit := _pick_card_index(point)
	if hit < 0 or hit >= _slots.size():
		if index >= 0 and _hovered_idx >= 0:
			_hovered_idx = -1
			queue_redraw()
		return
	var slot: Dictionary = _slots[hit]
	_press_slot_idx = hit
	_press_hand_seq = int(slot["hand_seq"])
	_press_card_data = slot["card_data"]
	_press_start_pos = point
	_press_offset = _layout.offset
	_press_active = true
	_touch_index = index
	if _hovered_idx != hit:
		_hovered_idx = hit
		hand_card_hovered.emit(_press_card_data)
		queue_redraw()
	get_viewport().set_input_as_handled()


func _move_pointer(point: Vector2) -> void:
	_mouse_pos = point
	if _press_active:
		var threshold := MOBILE_DRAG_THRESHOLD_PX if _touch_index >= 0 else DRAG_THRESHOLD_PX
		var travel := point - _press_start_pos
		get_viewport().set_input_as_handled()
		if not _is_dragging and not _scrolling and travel.length() >= threshold:
			if _layout.limit > 0.0 and absf(travel.x) > absf(travel.y) and absf(travel.y) < CARD_H * 0.5:
				_scrolling = true
				_hovered_idx = -1
			elif not _actionable_seqs.has(_press_hand_seq):
				cancel_active_drag()
				return
			else:
				_begin_drag(point)
		if _scrolling:
			_scroll_to(_press_offset - travel.x)
		elif _is_dragging:
			hand_drag_moved.emit(_press_hand_seq, _press_card_data, point, _drag_is_set_mode)
		return
	var hover := -1 if _over_hud(point) else _pick_card_index(point)
	if hover != _hovered_idx:
		_hovered_idx = hover
		if hover >= 0 and hover < _slots.size():
			hand_card_hovered.emit(_slots[hover]["card_data"])


func _scroll_to(offset: float) -> void:
	# 同帧松开并再次点按也要命中新的位置，不能等下一次 _process。
	_hovered_idx = -1
	_action_hover_idx = -1
	var previous := _layout.offset
	_layout.scroll_to(offset)
	if not is_equal_approx(previous, _layout.offset):
		hand_scrolled.emit()
	for i in _slots.size():
		var rel := _layout.relative(i)
		_slots[i].pos.x = _layout.center.x + rel * _layout.step
		if _layout.flat:
			_slots[i].scl = Vector2.ONE * _layout.scale
		_slots[i].opacity = _layout.opacity(rel)
	queue_redraw()


func _release_pointer(point: Vector2, canceled: bool) -> void:
	if not _press_active: return
	get_viewport().set_input_as_handled()
	if canceled or _over_hud(point):
		cancel_active_drag()
		return
	if not _is_dragging:
		_move_pointer(point)
		if not _press_active or _scrolling:
			_reset_drag_state()
			return
	var dragged := _is_dragging
	var seq := _press_hand_seq
	var card := _press_card_data
	var slot := _press_slot_idx
	var face_down := _drag_is_set_mode
	_reset_drag_state()
	if dragged:
		hand_drag_dropped.emit(seq, card, point, face_down)
	elif slot >= 0 and slot < _slots.size():
		var anchor: Vector2
		if _layout.flat:
			anchor = get_card_action_anchor(seq)
		else:
			anchor = get_global_transform_with_canvas() * ((_slots[slot]["pos"] as Vector2) + Vector2(0, -CARD_H * 0.65))
		hand_card_clicked.emit(seq, card, anchor)


func _draw() -> void:
	# 先画非悬停卡牌，再画悬停卡牌置顶
	var hover := _visual_hover()
	for i in range(_slots.size()):
		if i == hover:
			continue
		var alpha: float = 0.22 if (_is_dragging and i == _press_slot_idx) else 1.0
		alpha *= float(_slots[i].get("opacity", 1.0))
		if alpha > 0.0:
			_draw_hand_card(_slots[i], alpha)

	if hover >= 0 and hover < _slots.size():
		_draw_hand_card(_slots[hover], 1.0)

	# 拖牌浮动预览卡与操作提示胶囊
	if _is_dragging:
		_draw_drag_preview()

	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	if _layout.limit > 0.0 and not _targeting:
		var track := _layout.scrollbar()
		draw_rect(track.grow(2.0), Color(0.03, 0.06, 0.12, 0.86))
		draw_rect(_layout.thumb(track), Color(0.81, 0.96, 1.0) if _scrolling else Color(0.30, 0.81, 0.98))
	if _atk_arrow_active:
		_draw_attack_arrow_overlay()


func _draw_attack_arrow_overlay() -> void:
	var p0 := _atk_arrow_from
	var p2 := _atk_arrow_to
	var dist := p0.distance_to(p2)
	if dist < 12.0:
		return
	var mid := (p0 + p2) * 0.5 + Vector2(0.0, -minf(95.0, dist * 0.30))
	var pts := PackedVector2Array()
	for i in range(21):
		var u := float(i) / 20.0
		var inv := 1.0 - u
		pts.append(inv * inv * p0 + 2.0 * inv * u * mid + u * u * p2)
	draw_polyline(pts, Color(1.0, 0.22, 0.16, 0.34), 13.0, true)
	draw_polyline(pts, Color(1.0, 0.48, 0.24, 0.94), 4.2, true)
	var dir := (p2 - mid).normalized()
	var perp := Vector2(-dir.y, dir.x)
	var head := PackedVector2Array([p2 + dir * 10.0, p2 - dir * 16.0 + perp * 11.0, p2 - dir * 16.0 - perp * 11.0])
	draw_colored_polygon(head, Color(1.0, 0.85, 0.32, 0.96))
	draw_arc(p2, 22.0, 0.0, TAU, 24, Color(1.0, 0.32, 0.22, 0.85), 2.5, true)
	draw_arc(p2, 12.0, 0.0, TAU, 16, Color(1.0, 0.86, 0.36, 0.9), 2.0, true)


func _draw_hand_card(slot: Dictionary, alpha: float) -> void:
	var cpos: Vector2 = slot["pos"]
	var cscl: Vector2 = slot["scl"]
	var crot: float = float(slot["rot"])
	var seq: int = int(slot["hand_seq"])
	var cdata: Dictionary = slot["card_data"]
	var fcol: Color = slot["frame_col"]
	var tex: Texture2D = slot["tex"]

	draw_set_transform(cpos, deg_to_rad(crot), cscl)

	var card_rect := Rect2(-CARD_W * 0.5, -CARD_H * 0.5, CARD_W, CARD_H)

	# 可操作发光外框
	if _actionable_seqs.has(seq):
		var kind: String = String(_actionable_seqs[seq])
		var glow_col := Color(0.20, 0.92, 1.0, 0.95 * alpha)
		if kind == "activate":
			glow_col = Color(1.0, 0.84, 0.20, 0.95 * alpha)
		elif kind == "set":
			glow_col = Color(0.84, 0.64, 1.0, 0.95 * alpha)
		draw_rect(card_rect.grow(5.0), Color(glow_col.r, glow_col.g, glow_col.b, 0.30 * alpha), true)
		draw_rect(card_rect.grow(3.0), glow_col, false, 3.0)

	# 卡背阴影
	draw_rect(Rect2(card_rect.position + Vector2(2.0, 4.0), card_rect.size), Color(0.0, 0.0, 0.0, 0.45 * alpha), true)

	# 真实 YGOPro 完整卡面图（约 400x580，aspect < 0.85，已自带卡框/星级/攻守）：全幅无损渲染，绝不出现“画中画双卡框”！
	var is_full_portrait_scan := false
	if tex != null:
		var tw := float(tex.get_width())
		var th := float(tex.get_height())
		if tw > 0.0 and th > 0.0 and (tw / th) < 0.85:
			is_full_portrait_scan = true

	if is_full_portrait_scan:
		draw_texture_rect(tex, card_rect, false, Color(1.0, 1.0, 1.0, alpha))
		draw_rect(card_rect, Color(0.84, 0.76, 0.56, 0.88 * alpha), false, 1.6)
		return

	# 1:1 方形卡图（MDPro3 Picture/Art 或内置原创几何卡图）：绘制高对比卡框 + 标题栏 + 星级 + 攻守条
	draw_rect(card_rect, Color(fcol.darkened(0.22), alpha), true)
	draw_rect(card_rect, Color(0.80, 0.72, 0.50, 0.92 * alpha), false, 2.0)

	# 卡名栏（Master Duel 高对比粗体字）
	var bf: Font = _font_bold if _font_bold != null else _font
	var name_rect := Rect2(card_rect.position.x + 5.0, card_rect.position.y + 4.0, CARD_W - 10.0, 22.0)
	draw_rect(name_rect, Color(fcol.darkened(0.48), alpha), true)
	var cname: String = String(cdata.get("name", ""))
	draw_string(bf, Vector2(name_rect.position.x + 3.0, name_rect.position.y + 16.5), cname, HORIZONTAL_ALIGNMENT_LEFT, name_rect.size.x - 6.0, 13, Color(1.0, 0.98, 0.94, alpha))

	# 星级
	var ctype: int = int(cdata.get("type", 0))
	var lvl: int = int(cdata.get("level", 0))
	if (ctype & 0x1) != 0 and lvl > 0:
		draw_string(bf, Vector2(card_rect.position.x + 6.0, card_rect.position.y + 38.0), "★".repeat(mini(lvl, 8)), HORIZONTAL_ALIGNMENT_RIGHT, CARD_W - 12.0, 11, Color(1.0, 0.86, 0.24, alpha))

	# 1:1 方形卡图
	var art_slot := Rect2(card_rect.position.x + 9.0, card_rect.position.y + 39.0, CARD_W - 18.0, CARD_W - 18.0)
	if tex != null:
		draw_texture_rect(tex, art_slot, false, Color(1.0, 1.0, 1.0, alpha))

	# 底部攻守/类型条（大号高对比粗体字）
	var foot_rect := Rect2(card_rect.position.x + 4.0, card_rect.end.y - 28.0, CARD_W - 8.0, 24.0)
	draw_rect(foot_rect, Color(0.94, 0.91, 0.85, 0.96 * alpha), true)
	var foot_txt: String = _text.ui_text("duel.hand.trap")
	if (ctype & 0x1) != 0:
		var a_val: int = int(cdata.get("attack", 0))
		var d_val: int = int(cdata.get("defense", 0))
		var a_txt: String = "?" if a_val < 0 else str(a_val)
		var d_txt: String = "?" if d_val < 0 else str(d_val)
		if (ctype & 0x4000000) != 0:
			foot_txt = _text.format_ui_text("duel.hand.link", {"attack": a_txt, "link": lvl})
		else:
			foot_txt = _text.format_ui_text("duel.hand.stats", {"attack": a_txt, "defense": d_txt})
	elif (ctype & 0x2) != 0:
		foot_txt = _text.ui_text("duel.hand.spell")
	draw_string(bf, Vector2(foot_rect.position.x + 2.0, foot_rect.position.y + 17.5), foot_txt, HORIZONTAL_ALIGNMENT_CENTER, foot_rect.size.x - 4.0, 13, Color(0.06, 0.06, 0.10, alpha))


func _draw_drag_preview() -> void:
	var border_col := Color(0.84, 0.54, 1.0, 0.98) if _drag_is_set_mode else Color(0.22, 0.92, 1.0, 0.98)
	var vp := _resolve_fan_viewport()
	var preview := _drag_visual_pos
	# 触屏提起缩略卡，留出指尖下的真实落点和场格预览。
	var touch := _touch_index >= 0
	if touch:
		preview.y = clampf(preview.y - 100.0, 64.0, vp.y - 64.0)
		preview.x = clampf(preview.x, 64.0, vp.x - 64.0)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		draw_arc(_drag_visual_pos, 18.0, 0, TAU, 28, border_col, 3.0, true)
	draw_set_transform(preview, deg_to_rad(_drag_visual_rot), Vector2.ONE * (0.66 if touch else 0.86))
	var pr := Rect2(-CARD_W * 0.5, -CARD_H * 0.5, CARD_W, CARD_H)
	draw_rect(pr.grow(3.0), border_col, false, 3.0)

	var ctype: int = int(_press_card_data.get("type", 0))
	var tex: Texture2D = CardTextureCache.get_sleeve_texture() if _drag_is_set_mode else _slots[_press_slot_idx].tex
	if tex != null:
		var aspect := float(tex.get_width()) / maxf(1.0, float(tex.get_height()))
		if not _drag_is_set_mode and aspect >= 0.85:
			draw_rect(pr, Color(CardTextureCache.get_frame_color(ctype).darkened(0.24), 0.96), true)
			var sq := Rect2(pr.position.x + 9.0, pr.position.y + 28.0, CARD_W - 18.0, CARD_W - 18.0)
			draw_texture_rect(tex, sq, false, Color(1.0, 1.0, 1.0, 0.96))
		else:
			draw_texture_rect(tex, pr, false, Color(1.0, 1.0, 1.0, 0.94))

	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	var hint_txt := _drag_hint()
	var hint_width := clampf(_font.get_string_size(hint_txt, HORIZONTAL_ALIGNMENT_LEFT, -1, 15).x + 24.0, 120.0, vp.x - 16.0)
	var hint_y := preview.y - (100.0 if touch else 118.0)
	if hint_y < 6.0:
		hint_y = preview.y + (70.0 if touch else 84.0)
	var hint_rect := Rect2(clampf(preview.x - hint_width * 0.5, 8.0, vp.x - hint_width - 8.0), hint_y, hint_width, 32.0)
	draw_rect(hint_rect, Color(0.03, 0.06, 0.12, 0.92), true)
	draw_rect(hint_rect, border_col, false, 1.4)
	draw_string(_font, hint_rect.position + Vector2(4.0, 21.0), hint_txt, HORIZONTAL_ALIGNMENT_CENTER, hint_rect.size.x - 8.0, 15, Color.WHITE)


func _pick_card_index(screen_pt: Vector2) -> int:
	if _targeting or _input_blocked:
		return -1
	var local_pt := get_global_transform_with_canvas().affine_inverse() * screen_pt
	# 优先检测当前悬停卡片（置顶）
	var hover := _visual_hover()
	if hover >= 0 and hover < _slots.size():
		if _hit_card_slot(_slots[hover], local_pt):
			return hover
	for i in range(_slots.size() - 1, -1, -1):
		if _hit_card_slot(_slots[i], local_pt):
			return i
	return -1


func _hit_card_slot(slot: Dictionary, screen_pt: Vector2) -> bool:
	if float(slot.get("opacity", 1.0)) < 0.5:
		return false
	var cpos: Vector2 = slot["pos"]
	var cscl: Vector2 = slot["scl"]
	var crot: float = deg_to_rad(float(slot["rot"]))
	var local: Vector2 = (screen_pt - cpos).rotated(-crot)
	var half_w: float = CARD_W * 0.5 * cscl.x
	var half_h: float = CARD_H * 0.5 * cscl.y
	return absf(local.x) <= half_w and absf(local.y) <= half_h


func _begin_drag(start_pos: Vector2) -> void:
	_is_dragging = true
	_action_hover_idx = -1
	_drag_visual_pos = start_pos
	var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
	var can_faceup: bool = bool(caps.get("can_faceup", true))
	var can_set: bool = bool(caps.get("can_set", false))
	_drag_is_set_mode = (not can_faceup) and can_set
	_drag_visual_rot = 0.0
	hand_drag_started.emit(_press_hand_seq, _press_card_data)


func _can_toggle_drag_mode() -> bool:
	var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
	return bool(caps.get("can_faceup", true)) and bool(caps.get("can_set", false))


func _drag_hint() -> String:
	if not _can_toggle_drag_mode():
		return _text.ui_text("duel.hand.fixed_set" if _drag_is_set_mode else "duel.hand.fixed_faceup")
	if _touch_index >= 0:
		return _text.ui_text("duel.hand.touch_set" if _drag_is_set_mode else "duel.hand.touch_faceup")
	return _text.ui_text("duel.hand.set_help" if _drag_is_set_mode else "duel.hand.faceup_help")


func _toggle_drag_set_mode() -> void:
	if _can_toggle_drag_mode():
		_drag_is_set_mode = not _drag_is_set_mode
		hand_drag_moved.emit(_press_hand_seq, _press_card_data, _mouse_pos, _drag_is_set_mode)


func _reset_drag_state() -> void:
	if _touch_index >= 0 or _is_dragging or _scrolling:
		_hovered_idx = -1
	_scrolling = false
	_press_active = false
	_touch_index = -1
	_is_dragging = false
	_press_slot_idx = -1
	_press_hand_seq = -1
	_press_card_data = {}
	_drag_is_set_mode = false
	queue_redraw()
