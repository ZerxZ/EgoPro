@tool
extends Control
class_name HandCardFan
## HandCardFan — @tool 原生 Control 扇形手牌渲染与拖牌器（编辑器实时可见预览 + 全屏锚点 + 脏标记按需重绘）。

signal hand_card_clicked(hand_seq: int, card_data: Dictionary, global_anchor: Vector2)
signal hand_card_hovered(card_data: Dictionary)
signal hand_drag_started(hand_seq: int, card_data: Dictionary)
signal hand_drag_moved(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool)
signal hand_drag_dropped(hand_seq: int, card_data: Dictionary, screen_pos: Vector2, is_set_mode: bool)
signal hand_drag_cancelled(hand_seq: int)

const CARD_W := 120.0
const CARD_H := 172.0
const DRAG_THRESHOLD_PX := 10.0
const MOBILE_DRAG_THRESHOLD_PX := 26.0

@export var editor_preview_cards: int = 5:
	set(value):
		editor_preview_cards = clampi(value, 0, 8)
		if Engine.is_editor_hint():
			_build_editor_preview()

var _slots: Array[Dictionary] = []
var _hovered_idx: int = -1
var _actionable_seqs: Dictionary = {}
var _hand_caps: Dictionary = {}
var _last_hand_sig: String = ""
var _font: Font
var _font_bold: Font
var _mouse_pos: Vector2 = Vector2(-9999.0, -9999.0)
var _input_blocked: bool = false

# 拖拽状态机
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


func _ready() -> void:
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
	var titles := ["星光见习生", "星辉融合", "星芒反击", "星海龙骑", "星光咏叹"]
	var types := [0x21, 0x2, 0x4, 0x21, 0x21]
	for i in range(n):
		var rel: float = float(i) - float(n - 1) * 0.5
		_slots.append({
			"hand_seq": i,
			"card_data": {"name": titles[i % titles.size()], "type": types[i % types.size()], "level": 4 + (i % 4), "attack": 1800 + i * 200, "defense": 1400},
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


func set_input_blocked(blocked: bool) -> void:
	_input_blocked = blocked
	if blocked and _hovered_idx >= 0:
		_hovered_idx = -1


func is_dragging() -> bool:
	return _is_dragging


func is_pointer_over_hand(pt: Vector2) -> bool:
	return _is_dragging or _pick_card_index(pt) >= 0


func set_attack_arrow(active: bool, from_screen: Vector2, to_screen: Vector2) -> void:
	_atk_arrow_active = active
	_atk_arrow_from = from_screen
	_atk_arrow_to = to_screen
	queue_redraw()


func set_actionable_hand_sequences(seq_map: Dictionary, caps_map: Dictionary = {}) -> void:
	_actionable_seqs = seq_map.duplicate()
	_hand_caps = caps_map.duplicate(true)
	queue_redraw()


func cancel_active_drag() -> void:
	if _press_active or _is_dragging:
		var seq: int = _press_hand_seq
		_reset_drag_state()
		hand_drag_cancelled.emit(seq)


func rebuild_hand(hand_cards: Array) -> void:
	var parts := PackedStringArray()
	for i in range(hand_cards.size()):
		var c: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		parts.append("%d:%d" % [int(c.get("sequence", i)), int(c.get("code", 0))])
	var new_sig: String = "|".join(parts)

	if new_sig == _last_hand_sig and _slots.size() == hand_cards.size():
		for i in range(hand_cards.size()):
			var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
			_slots[i]["hand_seq"] = int(cdata.get("sequence", i))
			_slots[i]["card_data"] = cdata
		queue_redraw()
		return

	_reset_drag_state()
	_last_hand_sig = new_sig
	_hovered_idx = -1
	_slots.clear()

	var vp: Vector2 = get_viewport_rect().size
	var spawn_pos := Vector2(vp.x * 0.5, vp.y + 80.0)
	for i in range(hand_cards.size()):
		var cdata: Dictionary = hand_cards[i] if hand_cards[i] is Dictionary else {}
		var code: int = int(cdata.get("code", 0))
		var ctype: int = int(cdata.get("type", 0))
		var attr: int = int(cdata.get("attribute", 0))
		var art_path: String = String(cdata.get("art_path", ""))
		var tex: Texture2D = CardTextureCache.get_card_art(code, art_path, ctype, attr)
		var fcol: Color = CardTextureCache.get_frame_color(ctype)
		_slots.append({
			"hand_seq": int(cdata.get("sequence", i)),
			"card_data": cdata,
			"tex": tex,
			"frame_col": fcol,
			"pos": spawn_pos,
			"scl": Vector2(0.7, 0.7),
			"rot": 0.0,
		})
	queue_redraw()


func _process(delta: float) -> void:
	if Engine.is_editor_hint():
		return
	var vp: Vector2 = _resolve_fan_viewport()
	var n: int = _slots.size()
	var moved: bool = false
	if n > 0:
		var center := Vector2(vp.x * 0.5, vp.y - 60.0)
		var max_spread: float = minf(vp.x * 0.50, 620.0)
		var step_x: float = minf(114.0, max_spread / float(maxi(1, n)))
		var base_scale: float = 1.0 if n <= 6 else clampf(6.8 / float(n), 0.74, 0.96)

		for i in range(n):
			var slot: Dictionary = _slots[i]
			var rel: float = float(i) - float(n - 1) * 0.5
			var tx: float = center.x + rel * step_x
			var ty: float = center.y + absf(rel) * absf(rel) * 2.4
			var tangle: float = clampf(rel * 2.4, -12.0, 12.0)
			var tscale := Vector2(base_scale, base_scale)

			if not _is_dragging and _hovered_idx >= 0:
				if i == _hovered_idx:
					ty = vp.y - CARD_H * 0.62 - 14.0
					tangle = 0.0
					tscale = Vector2(1.22, 1.22)
				else:
					var dist: float = absf(float(_hovered_idx - i))
					var push: float = lerpf(38.0, 0.0, minf(1.0, dist / 4.0))
					tx -= signf(float(_hovered_idx - i)) * push

			var cur_pos: Vector2 = slot["pos"]
			var cur_scl: Vector2 = slot["scl"]
			var cur_rot: float = float(slot["rot"])
			var next_pos: Vector2 = cur_pos.lerp(Vector2(tx, ty), minf(1.0, delta * 12.0))
			var next_scl: Vector2 = cur_scl.lerp(tscale, minf(1.0, delta * 12.0))
			var next_rot: float = lerpf(cur_rot, tangle, minf(1.0, delta * 14.0))
			if cur_pos.distance_squared_to(next_pos) > 0.04 or cur_scl.distance_squared_to(next_scl) > 0.0001 or absf(cur_rot - next_rot) > 0.02:
				moved = true
			slot["pos"] = next_pos
			slot["scl"] = next_scl
			slot["rot"] = next_rot

	if _is_dragging:
		_drag_visual_pos = _drag_visual_pos.lerp(_mouse_pos, minf(1.0, delta * 24.0))
		var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
		var is_monster: bool = bool(caps.get("is_monster", true))
		var target_rot: float = 90.0 if (_drag_is_set_mode and is_monster) else 0.0
		_drag_visual_rot = lerpf(_drag_visual_rot, target_rot, minf(1.0, delta * 18.0))
		moved = true

	if moved:
		queue_redraw()


func _input(event: InputEvent) -> void:
	if Engine.is_editor_hint():
		return
	if _input_blocked and not _is_dragging:
		return

	if event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		_mouse_pos = mm.position
		if _press_active:
			var drag_thresh: float = MOBILE_DRAG_THRESHOLD_PX if (OS.has_feature("android") or OS.has_feature("ios") or OS.get_name() == "Android" or OS.get_name() == "iOS") else DRAG_THRESHOLD_PX
			if not _is_dragging and _mouse_pos.distance_to(_press_start_pos) >= drag_thresh:
				_begin_drag(_mouse_pos)
			if _is_dragging:
				hand_drag_moved.emit(_press_hand_seq, _press_card_data, _mouse_pos, _drag_is_set_mode)
				get_viewport().set_input_as_handled()
		else:
			var new_hover: int = _pick_card_index(_mouse_pos)
			if new_hover != _hovered_idx:
				_hovered_idx = new_hover
				if _hovered_idx >= 0 and _hovered_idx < _slots.size():
					var cdata: Dictionary = _slots[_hovered_idx]["card_data"]
					hand_card_hovered.emit(cdata)

	elif event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		_mouse_pos = mb.position
		var hud_node := get_parent().get_node_or_null("DuelHudEgoUiHost") if get_parent() != null else null
		if mb.pressed and hud_node != null and hud_node.has_method("is_point_over_hud") and bool(hud_node.call("is_point_over_hud", mb.position)):
			return
		if mb.button_index == MOUSE_BUTTON_RIGHT and mb.pressed and _is_dragging:
			_toggle_drag_set_mode()
			get_viewport().set_input_as_handled()
		elif mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed and not _press_active:
			var hit_idx: int = _pick_card_index(mb.position)
			if hit_idx >= 0 and hit_idx < _slots.size():
				var slot: Dictionary = _slots[hit_idx]
				var seq_now: int = int(slot["hand_seq"])
				var cd_now: Dictionary = slot["card_data"]
				if _hovered_idx != hit_idx:
					_hovered_idx = hit_idx
					hand_card_hovered.emit(cd_now)
					queue_redraw()
				if _actionable_seqs.has(seq_now):
					_press_active = true
					_press_slot_idx = hit_idx
					_press_hand_seq = seq_now
					_press_card_data = cd_now
					_press_start_pos = mb.position
					_is_dragging = false
				else:
					var anchor: Vector2 = (slot["pos"] as Vector2) + Vector2(0.0, -CARD_H * 0.65)
					hand_card_clicked.emit(seq_now, cd_now, anchor)
				get_viewport().set_input_as_handled()
			elif OS.has_feature("mobile") or OS.get_name() == "Android":
				if _hovered_idx >= 0:
					_hovered_idx = -1
					queue_redraw()
		elif mb.button_index == MOUSE_BUTTON_LEFT and not mb.pressed and _press_active:
			var release_pos: Vector2 = mb.position
			var was_dragging: bool = _is_dragging
			var seq: int = _press_hand_seq
			var cdata: Dictionary = _press_card_data
			var slot_idx: int = _press_slot_idx
			var is_set: bool = _drag_is_set_mode
			_reset_drag_state()

			if was_dragging:
				hand_drag_dropped.emit(seq, cdata, release_pos, is_set)
			else:
				var anchor: Vector2 = release_pos
				if slot_idx >= 0 and slot_idx < _slots.size():
					anchor = (_slots[slot_idx]["pos"] as Vector2) + Vector2(0.0, -CARD_H * 0.65)
				hand_card_clicked.emit(seq, cdata, anchor)
			get_viewport().set_input_as_handled()

	elif event is InputEventKey and event.pressed and not event.echo and _is_dragging:
		var k := event as InputEventKey
		if k.keycode == KEY_SPACE or k.keycode == KEY_SHIFT:
			_toggle_drag_set_mode()
			get_viewport().set_input_as_handled()
		elif k.keycode == KEY_ESCAPE:
			cancel_active_drag()
			get_viewport().set_input_as_handled()


func _draw() -> void:
	# 先画非悬停卡牌，再画悬停卡牌置顶
	for i in range(_slots.size()):
		if i == _hovered_idx:
			continue
		var alpha: float = 0.22 if (_is_dragging and i == _press_slot_idx) else 1.0
		_draw_hand_card(_slots[i], alpha)

	if _hovered_idx >= 0 and _hovered_idx < _slots.size():
		var h_alpha: float = 0.22 if (_is_dragging and _hovered_idx == _press_slot_idx) else 1.0
		_draw_hand_card(_slots[_hovered_idx], h_alpha)

	# 拖牌浮动预览卡与操作提示胶囊
	if _is_dragging:
		_draw_drag_preview()

	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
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
	var foot_txt: String = "【陷阱卡】"
	if (ctype & 0x1) != 0:
		var a_val: int = int(cdata.get("attack", 0))
		var d_val: int = int(cdata.get("defense", 0))
		var a_txt: String = "?" if a_val < 0 else str(a_val)
		var d_txt: String = "?" if d_val < 0 else str(d_val)
		if (ctype & 0x4000000) != 0:
			foot_txt = "ATK %s / L-%d" % [a_txt, lvl]
		else:
			foot_txt = "%s / %s" % [a_txt, d_txt]
	elif (ctype & 0x2) != 0:
		foot_txt = "【魔法卡】"
	draw_string(bf, Vector2(foot_rect.position.x + 2.0, foot_rect.position.y + 17.5), foot_txt, HORIZONTAL_ALIGNMENT_CENTER, foot_rect.size.x - 4.0, 13, Color(0.06, 0.06, 0.10, alpha))


func _draw_drag_preview() -> void:
	draw_set_transform(_drag_visual_pos, deg_to_rad(_drag_visual_rot), Vector2(0.86, 0.86))
	var pr := Rect2(-CARD_W * 0.5, -CARD_H * 0.5, CARD_W, CARD_H)
	var border_col := Color(0.84, 0.54, 1.0, 0.98) if _drag_is_set_mode else Color(0.22, 0.92, 1.0, 0.98)
	draw_rect(pr.grow(3.0), border_col, false, 3.0)

	var code: int = int(_press_card_data.get("code", 0))
	var ctype: int = int(_press_card_data.get("type", 0))
	var attr: int = int(_press_card_data.get("attribute", 0))
	var art_path: String = String(_press_card_data.get("art_path", ""))
	var tex: Texture2D = CardTextureCache.get_sleeve_texture() if _drag_is_set_mode else CardTextureCache.get_card_art(code, art_path, ctype, attr)
	if tex != null:
		var aspect := float(tex.get_width()) / maxf(1.0, float(tex.get_height()))
		if not _drag_is_set_mode and aspect >= 0.85:
			draw_rect(pr, Color(CardTextureCache.get_frame_color(ctype).darkened(0.24), 0.96), true)
			var sq := Rect2(pr.position.x + 9.0, pr.position.y + 28.0, CARD_W - 18.0, CARD_W - 18.0)
			draw_texture_rect(tex, sq, false, Color(1.0, 1.0, 1.0, 0.96))
		else:
			draw_texture_rect(tex, pr, false, Color(1.0, 1.0, 1.0, 0.94))

	draw_set_transform(_drag_visual_pos, 0.0, Vector2.ONE)
	var hint_rect := Rect2(-130.0, -CARD_H * 0.5 - 38.0, 260.0, 28.0)
	draw_rect(hint_rect, Color(0.03, 0.06, 0.12, 0.92), true)
	draw_rect(hint_rect, border_col, false, 1.4)
	var hint_txt: String = "▼ 里侧盖放（右键/空格翻回表侧）" if _drag_is_set_mode else "✦ 表侧上场（右键/空格翻面盖放）"
	draw_string(_font, Vector2(hint_rect.position.x + 4.0, hint_rect.position.y + 19.0), hint_txt, HORIZONTAL_ALIGNMENT_CENTER, hint_rect.size.x - 8.0, 13, Color.WHITE)


func _pick_card_index(screen_pt: Vector2) -> int:
	# 优先检测当前悬停卡片（置顶）
	if _hovered_idx >= 0 and _hovered_idx < _slots.size():
		if _hit_card_slot(_slots[_hovered_idx], screen_pt):
			return _hovered_idx
	for i in range(_slots.size() - 1, -1, -1):
		if _hit_card_slot(_slots[i], screen_pt):
			return i
	return -1


func _hit_card_slot(slot: Dictionary, screen_pt: Vector2) -> bool:
	var cpos: Vector2 = slot["pos"]
	var cscl: Vector2 = slot["scl"]
	var crot: float = deg_to_rad(float(slot["rot"]))
	var local: Vector2 = (screen_pt - cpos).rotated(-crot)
	var half_w: float = CARD_W * 0.5 * cscl.x
	var half_h: float = CARD_H * 0.5 * cscl.y
	return absf(local.x) <= half_w and absf(local.y) <= half_h


func _begin_drag(start_pos: Vector2) -> void:
	_is_dragging = true
	_drag_visual_pos = start_pos
	var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
	var can_faceup: bool = bool(caps.get("can_faceup", true))
	var can_set: bool = bool(caps.get("can_set", false))
	_drag_is_set_mode = (not can_faceup) and can_set
	_drag_visual_rot = 0.0
	hand_drag_started.emit(_press_hand_seq, _press_card_data)


func _toggle_drag_set_mode() -> void:
	var caps: Dictionary = _hand_caps.get(_press_hand_seq, {})
	var can_faceup: bool = bool(caps.get("can_faceup", true))
	var can_set: bool = bool(caps.get("can_set", false))
	if can_faceup and can_set:
		_drag_is_set_mode = not _drag_is_set_mode
		hand_drag_moved.emit(_press_hand_seq, _press_card_data, _mouse_pos, _drag_is_set_mode)


func _reset_drag_state() -> void:
	_press_active = false
	_is_dragging = false
	_press_slot_idx = -1
	_press_hand_seq = -1
	_press_card_data = {}
	_drag_is_set_mode = false
