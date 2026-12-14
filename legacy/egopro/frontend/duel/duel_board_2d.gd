@tool
extends Control
class_name DuelBoard2D
## DuelBoard2D — MDPro3 / YGOPro2-inspired crisp 2D tactical OCG duel table (Control root).
## Implements the exact same interface as DuelBoard3D so DuelStage can hot-swap 3D <-> 2D live mid-duel.

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

const TacticalSurface := preload("res://frontend/duel/components/duel_tactical_surface.gd")
const TacticalStatus := preload("res://frontend/duel/components/duel_tactical_status.gd")
const TacticalCards := preload("res://frontend/duel/components/duel_tactical_cards.gd")
const TacticalLayout := preload("res://frontend/duel/components/duel_tactical_layout.gd")

var _table := TacticalLayout.new()
var _surface := TacticalSurface.new()
var _play_rect := Rect2()
var _phase := ""
var _shared_opponent: Dictionary = {}

const ZONE_KEYS_ORDER: Array[String] = [
	"oppo:EX", "oppo:S5", "oppo:S4", "oppo:S3", "oppo:S2", "oppo:S1", "oppo:DECK",
	"oppo:BAN", "oppo:GY", "oppo:M5", "oppo:M4", "oppo:M3", "oppo:M2", "oppo:M1", "oppo:F",
	"shared:EMZ_L", "shared:EMZ_R",
	"self:F", "self:M1", "self:M2", "self:M3", "self:M4", "self:M5", "self:GY", "self:BAN",
	"self:EX", "self:S1", "self:S2", "self:S3", "self:S4", "self:S5", "self:DECK",
]

var _font: Font
var _font_bold: Font
var _zone_rects: Dictionary = _table.rects # 文字和演出锚点，拾取使用 _table.polygons
var _zone_cards: Dictionary = {} # zone_key -> Dictionary (card_data)
var _zone_chains: Dictionary = {} # zone_key -> int
var _zone_highlights: Dictionary = {} # zone_key -> String ("action" | "select" | "attack")
var _pile_counts: Dictionary = {
	"self:DECK": 40, "self:EX": 15, "self:GY": 0, "self:BAN": 0,
	"oppo:DECK": 40, "oppo:EX": 15, "oppo:GY": 0, "oppo:BAN": 0,
}
var _pile_top_cards: Dictionary = {} # "self:GY" / "self:BAN" / "oppo:GY" / "oppo:BAN" -> Dictionary
var _opp_hand_count: int = 0

var _drag_zone_key: String = ""
var _drag_is_set: bool = false
var _drag_is_monster: bool = false
var _drag_card_data: Dictionary = {}
var _hovered_zone_key: String = ""
var _is_self_turn: bool = true
var _guide_mode: String = "self" # "self" | "oppo" | "chain"

var _vfx_list: Array[Dictionary] = []
var _flying_cards: Array[Dictionary] = [] # Parabolic MDPro3 card-flight trails (draw / play / grave / banish)
var _recent_moved_zones: Dictionary = {} # zone_key -> expiry _pulse_clock (prevents duplicate snapshot-diff flights after play_card_move!)
var _persistent_links: Array = [] # Equip & continuous CardTarget links from backend
var _zone_anim: Dictionary = {} # zone_key -> {cur_angle, target_angle, flip_t, enter_t, lunge_t, lunge_vec, was_fd, last_code}
var _attack_drag_active: bool = false
var _attack_drag_zone: String = ""
var _attack_drag_pos: Vector2 = Vector2.ZERO
var _shake_trauma: float = 0.0
var _shake_clock: float = 0.0
var _pulse_clock: float = 0.0


const BoardText := preload("res://frontend/duel/duel_board_text.gd")
var _text := BoardText.new()


func _ready() -> void:
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_text.bind_view(self)
	_text.changed.connect(queue_redraw)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_font = _resolve_ui_font(false)
	_font_bold = _resolve_ui_font(true)
	resized.connect(_recompute_layout)
	_recompute_layout()
	if Engine.is_editor_hint():
		_opp_hand_count = 5
		queue_redraw()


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


func _process(delta: float) -> void:
	if not visible:
		return

	var needs_redraw := false
	_pulse_clock += delta
	if not _zone_highlights.is_empty() or _drag_zone_key != "" or _attack_drag_active:
		needs_redraw = true

	if _shake_trauma > 0.001:
		_shake_clock += delta * 34.0
		_shake_trauma = maxf(0.0, _shake_trauma - delta * 2.2)
		needs_redraw = true

	if not _vfx_list.is_empty():
		for i in range(_vfx_list.size() - 1, -1, -1):
			_vfx_list[i]["t"] = float(_vfx_list[i]["t"]) + delta
			if float(_vfx_list[i]["t"]) >= float(_vfx_list[i]["dur"]):
				_vfx_list.remove_at(i)
		needs_redraw = true

	if not _flying_cards.is_empty():
		for i in range(_flying_cards.size() - 1, -1, -1):
			var fc: Dictionary = _flying_cards[i]
			fc["t"] = float(fc["t"]) + delta
			if float(fc["t"]) >= float(fc["dur"]):
				_flying_cards.remove_at(i)
		needs_redraw = true

	for zk in _zone_anim.keys():
		var st: Dictionary = _zone_anim[zk]
		var ca := float(st["cur_angle"])
		var ta := float(st["target_angle"])
		if absf(ca - ta) > 0.005:
			st["cur_angle"] = lerpf(ca, ta, minf(1.0, delta * 14.0))
			needs_redraw = true
		var ft := float(st["flip_t"])
		if ft < 1.0:
			st["flip_t"] = minf(1.0, ft + delta * 4.2)
			needs_redraw = true
		var et := float(st["enter_t"])
		if et < 1.0:
			st["enter_t"] = minf(1.0, et + delta * 3.4)
			needs_redraw = true
		var lt := float(st["lunge_t"])
		if lt < 1.0:
			st["lunge_t"] = minf(1.0, lt + delta * 3.2)
			needs_redraw = true

	if needs_redraw:
		queue_redraw()


# ==================== Public Facade (1:1 Parity with DuelBoard3D) ====================

func add_camera_trauma(amount: float) -> void:
	_shake_trauma = clampf(_shake_trauma + amount, 0.0, 1.0)
	queue_redraw()


func set_zone_highlights(highlight_map: Dictionary) -> void:
	if _zone_highlights == highlight_map:
		return
	_zone_highlights = highlight_map.duplicate()
	queue_redraw()


func set_hovered_zone(zone_key: String) -> void:
	if _hovered_zone_key != zone_key:
		_hovered_zone_key = zone_key
		var card := get_zone_card_data(zone_key)
		if not card.is_empty():
			zone_hovered.emit(card)
		queue_redraw()


func is_zone_empty(zone_key: String) -> bool:
	return not _zone_cards.has(zone_key) or (_zone_cards[zone_key] as Dictionary).is_empty()


func get_empty_self_monster_zones() -> Array[String]:
	var res: Array[String] = []
	for i in range(1, 6):
		var zk := "self:M%d" % i
		if is_zone_empty(zk):
			res.append(zk)
	return res


func get_empty_self_spell_zones() -> Array[String]:
	var res: Array[String] = []
	for i in range(1, 6):
		var zk := "self:S%d" % i
		if is_zone_empty(zk):
			res.append(zk)
	return res


func pick_zone_at_screen_pos(screen_pos: Vector2, filter_keys: Array[String] = []) -> String:
	if _zone_rects.is_empty():
		_recompute_layout()
	return _table.pick(screen_pos - _shake_offset(), filter_keys)


func get_zone_card_data(zone_key: String) -> Dictionary:
	if _zone_cards.has(zone_key):
		return _zone_cards[zone_key]
	if _pile_top_cards.has(zone_key):
		return _pile_top_cards[zone_key]
	return {}


func set_drag_hover_zone(zone_key: String, is_set_mode: bool, is_monster_zone: bool, card_data: Dictionary) -> void:
	set_hovered_zone(zone_key)
	_drag_zone_key = zone_key
	_drag_is_set = is_set_mode
	_drag_is_monster = is_monster_zone
	_drag_card_data = card_data
	queue_redraw()


func get_zone_screen_pos(zone_key: String) -> Vector2:
	if _zone_rects.is_empty():
		_recompute_layout()
	return (_zone_rects[zone_key] as Rect2).get_center() + _shake_offset() if _zone_rects.has(zone_key) else _table.field.get_center()


func set_attack_drag(active: bool, attacker_zone: String, cursor_pos: Vector2) -> void:
	set_hovered_zone(pick_zone_at_screen_pos(cursor_pos) if active else "")
	_attack_drag_active = active
	_attack_drag_zone = attacker_zone
	_attack_drag_pos = cursor_pos
	queue_redraw()


func clear_transient_effects() -> void:
	set_drag_hover_zone("", false, false, {})
	set_attack_drag(false, "", Vector2.ZERO)
	_flying_cards.clear()
	_vfx_list.clear()
	_recent_moved_zones.clear()
	_shake_trauma = 0.0
	for zk in _zone_anim.keys():
		var st: Dictionary = _zone_anim[zk]
		st["cur_angle"] = st["target_angle"]
		st["flip_t"] = 1.0
		st["enter_t"] = 1.0
		st["lunge_t"] = 1.0
		st["lunge_vec"] = Vector2.ZERO
	queue_redraw()


func play_draw_flight(side: String, count: int = 1) -> void:
	if not visible:
		return
	if _zone_rects.is_empty():
		_recompute_layout()
	var deck_key := "%s:DECK" % side
	var from_p: Vector2 = (_zone_rects[deck_key] as Rect2).get_center() if _zone_rects.has(deck_key) else _table.field.get_center()
	var to_p := _table.hand_anchor(side == "oppo")
	var clamped := mini(count, 5)
	for i in range(clamped):
		_flying_cards.append({
			"from": from_p,
			"to": to_p + Vector2((float(i) - float(clamped - 1) * 0.5) * 34.0, 0.0),
			"t": -float(i) * 0.07,
			"dur": 0.30,
			"tex": _get_sleeve_tex_safe(side == "oppo"),
			"trail": Color(0.32, 0.86, 1.0, 0.72) if side == "self" else Color(1.0, 0.44, 0.34, 0.72),
			"shrink_end": false,
		})
	queue_redraw()


func _resolve_2d_anchor(zone_key: String, fallback_side: String) -> Vector2:
	if zone_key != "" and _zone_rects.has(zone_key):
		return (_zone_rects[zone_key] as Rect2).get_center()
	return _table.hand_anchor(zone_key == "oppo:HAND" or (zone_key != "self:HAND" and fallback_side == "oppo"))


func play_card_move(
	from_zone: String,
	to_zone: String,
	card_data: Dictionary,
	is_face_down: bool,
	_is_defense: bool,
	is_to_center: bool,
	from_side: String,
	to_side: String
) -> void:
	if not visible or (from_zone == "" and to_zone == "") or from_zone == to_zone:
		return
	if _zone_rects.is_empty():
		_recompute_layout()
	var tex := _texture_for(card_data, from_side == "oppo", is_face_down)
	if from_zone != "":
		_recent_moved_zones[from_zone] = _pulse_clock + 1.0
	if to_zone != "":
		_recent_moved_zones[to_zone] = _pulse_clock + 1.0
	_flying_cards.append({
		"from": _resolve_2d_anchor(from_zone, from_side),
		"to": _resolve_2d_anchor(to_zone, to_side),
		"t": 0.0,
		"dur": 0.24 if is_to_center else 0.28,
		"tex": tex,
		"trail": Color(0.92, 0.36, 0.62, 0.85) if to_zone.ends_with(":BAN") else (Color(0.28, 0.88, 1.0, 0.82) if is_to_center else Color(0.62, 0.44, 0.96, 0.82)),
		"shrink_end": to_zone.ends_with(":GY") or to_zone.ends_with(":BAN") or to_zone.ends_with(":DECK"),
	})
	queue_redraw()


func mark_zone_flight_arriving(zone_key: String, ttl: float = 0.95) -> void:
	if zone_key != "":
		_recent_moved_zones[zone_key] = _pulse_clock + ttl


func _is_zone_recently_moved(zone_key: String) -> bool:
	if not _recent_moved_zones.has(zone_key):
		return false
	return float(_recent_moved_zones[zone_key]) >= _pulse_clock


func play_pos_change(zone_key: String, flipped: bool, is_defense: bool, is_opponent: bool) -> void:
	if not visible or not _zone_anim.has(zone_key):
		return
	var st: Dictionary = _zone_anim[zone_key]
	var is_mon := zone_key.contains(":M") or zone_key.begins_with("shared:")
	st["target_angle"] = PI * 0.5 if (is_mon and is_defense) else (PI if is_opponent else 0.0)
	if flipped:
		st["flip_t"] = 0.0
	queue_redraw()


func play_target_select(source_zone: String, target_zones: Array, side: String, link_kind: String = "") -> void:
	if not visible:
		return
	if _zone_rects.is_empty():
		_recompute_layout()
	var has_src := source_zone != "" and _zone_rects.has(source_zone)
	var src_p := (_zone_rects[source_zone] as Rect2).get_center() if has_src else Vector2.INF
	var col := Color(0.24, 0.90, 1.0) if link_kind == "equip" else (Color(1.0, 0.78, 0.28) if side == "self" else Color(1.0, 0.40, 0.30))
	for tz in target_zones:
		var zstr := String(tz)
		if zstr != "" and _zone_rects.has(zstr):
			_vfx_list.append({
				"kind": "target_arc",
				"from": src_p,
				"to": (_zone_rects[zstr] as Rect2).get_center(),
				"color": col,
				"t": 0.0,
				"dur": 0.46,
			})
	queue_redraw()


func play_chain_vfx(zone_key: String, side: String, chain_index: int = 1) -> void:
	if not visible:
		return
	var pos: Vector2 = get_zone_screen_pos(zone_key) if _zone_rects.has(zone_key) else _table.field.get_center()
	_vfx_list.append({
		"kind": "chain",
		"pos": pos,
		"label": _text.format_ui_text("duel.board.chain", {"index": chain_index}),
		"color": Color(0.28, 0.90, 1.0) if side == "self" else Color(1.0, 0.44, 0.32),
		"t": 0.0,
		"dur": 0.62,
	})
	queue_redraw()


func play_summon_vfx(zone_key: String, summon_category: Variant = "normal", is_ace: bool = false) -> void:
	if not visible or not _zone_rects.has(zone_key):
		return
	var cat: String = ("special" if bool(summon_category) else "normal") if summon_category is bool else String(summon_category)
	var col: Color
	match cat:
		"fusion": col = Color(0.76, 0.42, 1.0)
		"synchro": col = Color(0.32, 0.96, 0.72)
		"xyz": col = Color(1.0, 0.82, 0.26)
		"link": col = Color(0.18, 0.80, 1.0)
		"ritual": col = Color(0.32, 0.58, 1.0)
		"pendulum": col = Color(0.24, 0.92, 0.80)
		"tribute_high", "tribute_mid": col = Color(1.0, 0.74, 0.24)
		"flip": col = Color(1.0, 0.94, 0.62)
		"special", "special_high": col = Color(0.28, 0.88, 1.0)
		_: col = Color(1.0, 0.86, 0.36)

	var heavy := is_ace or cat in ["fusion", "synchro", "xyz", "link", "ritual", "pendulum", "tribute_high", "special_high"]
	var r: Rect2 = _zone_rects[zone_key]
	_vfx_list.append({
		"kind": "summon",
		"pos": r.get_center(),
		"color": col,
		"heavy": heavy,
		"t": 0.0,
		"dur": 0.68 if heavy else 0.48,
	})
	add_camera_trauma(0.42 if heavy else (0.26 if cat != "normal" else 0.14))
	queue_redraw()


func set_playable_guide_mode(mode: String) -> void:
	if _guide_mode != mode:
		_guide_mode = mode
		queue_redraw()


func play_chain_solve_vfx(zone_key: String, side: String, negated: bool = false) -> void:
	if not visible:
		return
	var pos: Vector2 = get_zone_screen_pos(zone_key) if (zone_key != "" and _zone_rects.has(zone_key)) else _table.field.get_center()
	_vfx_list.append({
		"kind": "chain",
		"pos": pos,
		"label": _text.ui_text("duel.board.negated") if negated else _text.ui_text("duel.board.resolve"),
		"color": Color(1.0, 0.24, 0.30) if negated else (Color(1.0, 0.88, 0.26) if side == "self" else Color(1.0, 0.56, 0.28)),
		"t": 0.0,
		"dur": 0.58,
	})
	if negated:
		add_camera_trauma(0.36)
	queue_redraw()


func play_attack_vfx(attacker_zone: String, side: String, is_direct: bool, target_zone: String = "", is_final_blow: bool = false) -> void:
	if not visible:
		return
	var start_pos: Vector2 = _zone_rects[attacker_zone].get_center() if _zone_rects.has(attacker_zone) else _table.field.get_center()
	var end_pos: Vector2
	if target_zone != "" and _zone_rects.has(target_zone):
		end_pos = (_zone_rects[target_zone] as Rect2).get_center()
	elif is_direct:
		end_pos = _table.hand_anchor(side == "self")
	else:
		var target_key := "oppo:M3" if side == "self" else "self:M3"
		end_pos = _zone_rects[target_key].get_center() if _zone_rects.has(target_key) else _table.field.get_center()
	if _zone_anim.has(attacker_zone):
		var st: Dictionary = _zone_anim[attacker_zone]
		st["lunge_t"] = 0.0
		st["lunge_vec"] = (end_pos - start_pos).normalized() * (46.0 if is_final_blow else 34.0)
	_vfx_list.append({
		"kind": "attack",
		"from": start_pos,
		"to": end_pos,
		"final_blow": is_final_blow,
		"color": Color(1.0, 0.84, 0.22) if is_final_blow else (Color(1.0, 0.36, 0.24) if is_direct else Color(1.0, 0.72, 0.26)),
		"t": 0.0,
		"dur": 0.62 if is_final_blow else 0.48,
	})
	add_camera_trauma(0.75 if is_final_blow else (0.42 if is_direct else 0.24))
	queue_redraw()


func apply_board_snapshot(snapshot: Dictionary) -> void:
	if _zone_rects.is_empty():
		_recompute_layout()
	var prev_cards := _zone_cards.duplicate(true)
	var prev_shared := _shared_opponent.duplicate()
	_shared_opponent.clear()
	_phase = String(snapshot.get("phase", ""))
	var prev_gy_self := int(_pile_counts.get("self:GY", 0))
	var prev_ban_self := int(_pile_counts.get("self:BAN", 0))
	var prev_gy_opp := int(_pile_counts.get("oppo:GY", 0))
	var prev_ban_opp := int(_pile_counts.get("oppo:BAN", 0))

	_zone_cards.clear()
	_zone_chains.clear()
	_pile_top_cards.clear()

	var self_side: Dictionary = snapshot.get("self", {})
	var opp_side: Dictionary = snapshot.get("opponent", {})
	var chains: Array = snapshot.get("chain", [])

	for item in chains:
		if item is Dictionary:
			var cidx := int(item.get("chain_index", 1))
			var exact_zk := String(item.get("zone_key", ""))
			if exact_zk != "":
				_zone_chains[exact_zk] = cidx
			else:
				var sp := "self" if String(item.get("side", "")) == "self" else "oppo"
				_zone_chains["%s:%s" % [sp, String(item.get("location", ""))]] = cidx

	_persistent_links = snapshot.get("links", [])

	_ingest_side("self", self_side)
	_ingest_side("oppo", opp_side)
	_opp_hand_count = int(opp_side.get("hand_count", 0))
	var to_str := String(snapshot.get("turn_owner", ""))
	if to_str != "":
		_is_self_turn = (to_str == "self")

	_diff_and_spawn_transitions(
		prev_cards, prev_shared,
		int(_pile_counts.get("self:GY", 0)) > prev_gy_self,
		int(_pile_counts.get("self:BAN", 0)) > prev_ban_self,
		int(_pile_counts.get("oppo:GY", 0)) > prev_gy_opp,
		int(_pile_counts.get("oppo:BAN", 0)) > prev_ban_opp
	)
	queue_redraw()


func _diff_and_spawn_transitions(prev_cards: Dictionary, prev_shared: Dictionary, self_gy_up: bool, self_ban_up: bool, opp_gy_up: bool, opp_ban_up: bool) -> void:
	if _zone_rects.is_empty():
		_recompute_layout()
	var animate_now: bool = visible
	if not animate_now:
		_flying_cards.clear()
		_vfx_list.clear()

	# 1. Leaving cards -> fly smoothly into GY or BAN well (only when 2D view is visible!)
	for zk in prev_cards.keys():
		var zstr := String(zk)
		var old_c: Dictionary = prev_cards[zstr]
		var new_c: Dictionary = _zone_cards.get(zstr, {})
		if old_c.is_empty(): continue
		if new_c.is_empty() or int(new_c.get("code", 0)) != int(old_c.get("code", 0)):
			if animate_now and not _is_zone_recently_moved(zstr):
				var is_self := zstr.begins_with("self:") or (zstr.begins_with("shared:") and not bool(prev_shared.get(zstr, false)))
				var dest_key := ""
				if is_self and self_ban_up: dest_key = "self:BAN"
				elif is_self and self_gy_up: dest_key = "self:GY"
				elif (not is_self) and opp_ban_up: dest_key = "oppo:BAN"
				elif (not is_self) and opp_gy_up: dest_key = "oppo:GY"
				if dest_key != "" and _zone_rects.has(zstr) and _zone_rects.has(dest_key):
					var tex := _texture_for(old_c, not is_self)
					_flying_cards.append({
						"from": (_zone_rects[zstr] as Rect2).get_center(),
						"to": (_zone_rects[dest_key] as Rect2).get_center(),
						"t": 0.0,
						"dur": 0.34,
						"tex": tex,
						"trail": Color(0.92, 0.36, 0.62, 0.85) if dest_key.ends_with(":BAN") else Color(0.62, 0.38, 0.96, 0.85),
						"shrink_end": true,
					})
			if new_c.is_empty():
				_zone_anim.erase(zstr)

	# 2. Entering or position/flip changing cards
	for zk in _zone_cards.keys():
		var zstr := String(zk)
		var c: Dictionary = _zone_cards[zstr]
		var code := int(c.get("code", 0))
		var pos_str := String(c.get("position", "FaceUpAttack"))
		var is_fd := _is_concealed(c)
		var is_mon_slot := zstr.contains(":M") or zstr.begins_with("shared:")
		var is_def := is_mon_slot and _defending(pos_str)
		var is_opp := _belongs_to_opponent(zstr)
		var target_angle := PI * 0.5 if is_def else (PI if is_opp else 0.0)

		if not _zone_anim.has(zstr) or int(_zone_anim[zstr].get("last_code", -1)) != code:
			var already_flew := _is_zone_recently_moved(zstr)
			_zone_anim[zstr] = {
				"cur_angle": target_angle,
				"target_angle": target_angle,
				"flip_t": 1.0,
				"enter_t": 1.0 if (not animate_now or already_flew) else 0.0,
				"lunge_t": 1.0,
				"lunge_vec": Vector2.ZERO,
				"was_fd": is_fd,
				"last_code": code,
			}
			# Spawn entry flight from Hand or Extra Deck -> Target Zone (only when no authoritative play_card_move already flew!)
			if animate_now and not already_flew and not prev_cards.is_empty() and _zone_rects.has(zstr):
				var ctype := int(c.get("type", 0))
				var from_extra := (ctype & (0x40 | 0x2000 | 0x800000 | 0x4000000)) != 0
				var origin := _table.hand_anchor(is_opp)
				var ex_key := "oppo:EX" if is_opp else "self:EX"
				if from_extra and _zone_rects.has(ex_key):
					origin = (_zone_rects[ex_key] as Rect2).get_center()
				var tex := _texture_for(c, is_opp)
				_flying_cards.append({
					"from": origin,
					"to": (_zone_rects[zstr] as Rect2).get_center(),
					"t": 0.0,
					"dur": 0.28,
					"tex": tex,
					"trail": Color(1.0, 0.84, 0.30, 0.82) if from_extra else Color(0.28, 0.88, 1.0, 0.78),
					"shrink_end": false,
				})
		else:
			var st: Dictionary = _zone_anim[zstr]
			st["target_angle"] = target_angle
			if not animate_now:
				st["cur_angle"] = target_angle
				st["flip_t"] = 1.0
				st["enter_t"] = 1.0
				st["lunge_t"] = 1.0
				st["was_fd"] = is_fd
			elif bool(st["was_fd"]) != is_fd:
				st["was_fd"] = is_fd
				st["flip_t"] = 0.0


# ==================== Internal Layout & Data ====================

func _get_board_size() -> Vector2:
	if size.x > 32.0 and size.y > 32.0:
		return size
	if not Engine.is_editor_hint():
		var vp := get_viewport_rect().size
		if vp.x > 32.0 and vp.y > 32.0:
			return vp
	var pw := float(ProjectSettings.get_setting("display/window/size/viewport_width", 1600))
	var ph := float(ProjectSettings.get_setting("display/window/size/viewport_height", 900))
	return Vector2(maxf(320.0, pw), maxf(240.0, ph))


func _get_sleeve_tex_safe(is_opponent: bool = false) -> Texture2D:
	if Engine.is_editor_hint():
		return null
	var cache := get_node_or_null("/root/CardTextureCache")
	if cache == null:
		return null
	return cache.call("get_opponent_sleeve_texture") if is_opponent else cache.call("get_sleeve_texture")


func _get_card_art_safe(code: int, art_path: String, ctype: int, attr: int) -> Texture2D:
	if Engine.is_editor_hint():
		return null
	var cache := get_node_or_null("/root/CardTextureCache")
	return cache.call("get_card_art", code, art_path, ctype, attr) if cache != null else null


static func _defending(position_tag: String) -> bool:
	# 上游协议用 Defence，旧项目快照也可能使用 Defense。
	return position_tag.ends_with("Defence") or position_tag.ends_with("Defense")


func _is_concealed(card: Dictionary) -> bool:
	return int(card.get("code", 0)) <= 0 or bool(card.get("is_hidden", false)) or String(card.get("position", "")).contains("FaceDown")


func _texture_for(card: Dictionary, opponent: bool, face_down := false) -> Texture2D:
	if face_down or _is_concealed(card):
		return _get_sleeve_tex_safe(opponent)
	return _get_card_art_safe(int(card["code"]), String(card.get("art_path", "")),
			int(card.get("type", 0)), int(card.get("attribute", 0)))


func _get_frame_color_safe(ctype: int) -> Color:
	if not Engine.is_editor_hint():
		var cache := get_node_or_null("/root/CardTextureCache")
		if cache != null:
			return cache.call("get_frame_color", ctype)
	if (ctype & 0x2) != 0: return Color(0.16, 0.62, 0.52)
	if (ctype & 0x4) != 0: return Color(0.68, 0.24, 0.52)
	return Color(0.76, 0.56, 0.28)


func apply_skin_mat_texture(tex: Texture2D) -> void:
	_surface.mat = tex
	queue_redraw()


func set_play_rect(play_rect: Rect2) -> void:
	if _play_rect.is_equal_approx(play_rect):
		return
	_play_rect = play_rect
	_recompute_layout()


func _recompute_layout() -> void:
	var vp := _get_board_size()
	var available := _play_rect.intersection(Rect2(Vector2.ZERO, vp))
	if not available.has_area():
		available = Rect2(Vector2.ZERO, vp)
	_table.fit(available)
	queue_redraw()


func _belongs_to_opponent(key: String) -> bool:
	return key.begins_with("oppo:") or bool(_shared_opponent.get(key, false))


func _ingest_side(sp: String, side_data: Dictionary) -> void:
	_pile_counts["%s:DECK" % sp] = int(side_data.get("deck_count", 0))
	_pile_counts["%s:EX" % sp] = int(side_data.get("extra_count", 0))
	_pile_counts["%s:GY" % sp] = int(side_data.get("grave_count", 0))
	_pile_counts["%s:BAN" % sp] = int(side_data.get("banished_count", 0))

	for m in side_data.get("monsters", []):
		if m is Dictionary:
			var seq := int(m.get("sequence", 0))
			var zk := _resolve_monster_zone_key(sp, seq)
			if _zone_rects.has(zk):
				_zone_cards[zk] = m
				if zk.begins_with("shared:"):
					_shared_opponent[zk] = sp == "oppo"
	for s in side_data.get("spells", []):
		if s is Dictionary:
			var seq := int(s.get("sequence", 0))
			var zk := ("%s:F" % sp) if seq == 5 else ("%s:S%d" % [sp, seq + 1])
			if _zone_rects.has(zk):
				_zone_cards[zk] = s

	var gy: Array = side_data.get("graveyard", [])
	if not gy.is_empty() and gy[gy.size() - 1] is Dictionary:
		_pile_top_cards["%s:GY" % sp] = gy[gy.size() - 1]
	var ban: Array = side_data.get("banished", [])
	if not ban.is_empty() and ban[ban.size() - 1] is Dictionary:
		_pile_top_cards["%s:BAN" % sp] = ban[ban.size() - 1]


func _resolve_monster_zone_key(sp: String, seq: int) -> String:
	if seq >= 0 and seq <= 4:
		return "%s:M%d" % [sp, seq + 1]
	if sp == "self":
		return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
	return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"


# ==================== 2D Tactical Rendering ====================

func _shake_offset() -> Vector2:
	if _shake_trauma <= 0.001:
		return Vector2.ZERO
	return Vector2(sin(_shake_clock * 1.7), cos(_shake_clock * 2.3) * 0.75) * _shake_trauma * _shake_trauma * 10.0


func _draw() -> void:
	if _zone_rects.is_empty():
		_recompute_layout()
	_surface.draw_sky(self, _get_board_size(), _table.play_rect)
	_draw_opponent_hand_2d()
	var shake := _shake_offset()
	draw_set_transform(shake, 0.0, Vector2.ONE)
	TacticalSurface.draw_phase(self, _table, _phase, _is_self_turn, _guide_mode == "chain", _text, _font_bold)
	for key in ZONE_KEYS_ORDER:
		_draw_zone_2d(key, _zone_rects[key])

	_draw_persistent_links_2d()
	if _zone_rects.has(_drag_zone_key):
		_draw_drag_ghost_2d()
	if _attack_drag_active and _zone_rects.has(_attack_drag_zone):
		_draw_attack_drag_arrow_2d((_zone_rects[_attack_drag_zone] as Rect2).get_center(), _attack_drag_pos - shake)
	_draw_flying_cards_2d()
	_draw_vfx_2d()
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _opponent_hand_rects() -> Array[Rect2]:
	var result: Array[Rect2] = []
	var n := mini(_opp_hand_count, 20)
	if n <= 0:
		return result
	var area := _table.play_rect
	var hand := _table.hand_anchor(true)
	var height := minf(area.size.y * 0.083, area.size.x * 0.13)
	var width := height * 0.69
	var step := minf(width * 1.31, (area.size.x * 0.92 - width) / float(maxi(1, n - 1)))
	for i in n:
		var x := hand.x + (float(i) - float(n - 1) * 0.5) * step
		result.append(Rect2(x - width * 0.5, hand.y - height * 0.5, width, height))
	return result


func _draw_opponent_hand_2d() -> void:
	if _opp_hand_count <= 0:
		return
	var sleeve := _get_sleeve_tex_safe(true)
	for r in _opponent_hand_rects():
		draw_set_transform(r.get_center(), PI, Vector2.ONE)
		var card := Rect2(-r.size * 0.5, r.size)
		if sleeve != null:
			draw_texture_rect(sleeve, card, false, Color(0.94, 0.94, 1.0, 0.96))
		else:
			draw_rect(card, Color("#293757"))
		draw_rect(card, Color(0.95, 0.55, 0.47, 0.74), false, 1.4)
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _draw_zone_2d(zk: String, r: Rect2) -> void:
	var quad := _table.polygons[zk]
	var empty := is_zone_empty(zk)
	var hovered := _hovered_zone_key == zk
	var kind := String(_zone_highlights.get(zk, ""))
	TacticalSurface.draw_cell(self, quad, zk, empty)
	if _pile_counts.has(zk):
		_draw_pile_zone_2d(zk, r)
	elif not empty:
		_draw_card_in_zone_2d(zk, r, _zone_cards[zk])
	elif hovered and zk != _drag_zone_key:
		_draw_caption(zk, _empty_zone_label(zk), Color.WHITE, false)
	TacticalSurface.draw_highlight(self, quad, kind, hovered, _pulse_clock)


func _draw_caption(key: String, label: String, color: Color, bottom: bool) -> void:
	var r := _table.rects[key]
	var quad := _table.polygons[key]
	var length := _font_bold.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1.0, 15).x
	var px := clampi(floori(15.0 * (r.size.x - 8.0) / maxf(1.0, length)), 8, 16)
	var height := minf(_font_bold.get_height(px) + 2.0, r.size.y * 0.6)
	var inset := minf(3.0, r.size.y * 0.08)
	var y := r.end.y - height - inset if bottom else r.get_center().y - height * 0.5
	# 牌堆最下方的横截面偏向外侧。沿左右斜边取点，文字按色带中心对齐。
	var top := (y - r.position.y) / r.size.y
	var low := top + height / r.size.y
	var dx := Vector2(inset, 0)
	var ribbon := PackedVector2Array([quad[0].lerp(quad[3], top) + dx, quad[1].lerp(quad[2], top) - dx,
			quad[1].lerp(quad[2], low) - dx, quad[0].lerp(quad[3], low) + dx])
	draw_colored_polygon(ribbon, Color(0.025, 0.065, 0.13, 0.93))
	var x := (ribbon[0].x + ribbon[3].x) * 0.5
	var width := (ribbon[1].x + ribbon[2].x) * 0.5 - x
	var baseline := y + (height + _font_bold.get_ascent(px) - _font_bold.get_descent(px)) * 0.5
	draw_string(_font_bold, Vector2(x, baseline), label, HORIZONTAL_ALIGNMENT_CENTER, width, px, color)


func _draw_pile_zone_2d(zk: String, r: Rect2) -> void:
	var count := int(_pile_counts.get(zk, 0))
	var opponent := zk.begins_with("oppo:")
	var top: Dictionary = _pile_top_cards.get(zk, {})
	var hidden := _is_concealed(top)
	var color := TacticalSurface.OPPONENT if opponent else TacticalSurface.SELF
	if count > 0:
		var card_type := int(top.get("type", 0))
		var tex := _texture_for(top, opponent)
		var layers := mini(4, ceili(float(count - 1) / 9.0))
		var quad := TacticalCards.points(_table.polygons[zk], Vector2(0.73, 0.83), PI if opponent else 0.0,
				Vector2(0.0, -minf(float(layers) * 1.65, r.size.y * 0.08)))
		TacticalCards.draw(self, quad, tex, color if hidden else _get_frame_color_safe(card_type), 1.0, layers)
	var label: String
	if zk.ends_with(":DECK"): label = _text.format_ui_text("duel.board.deck", {"count": count})
	elif zk.ends_with(":EX"): label = _text.format_ui_text("duel.board.extra", {"count": count})
	elif zk.ends_with(":GY"): label = _text.format_ui_text("duel.board.grave", {"count": count})
	else: label = _text.format_ui_text("duel.board.banished", {"count": count})
	_draw_caption(zk, label, Color.WHITE if count > 0 else Color("#abbfd1"), count > 0)


func _draw_card_in_zone_2d(zk: String, r: Rect2, card: Dictionary) -> void:
	var code := int(card.get("code", 0))
	var pos_str := String(card.get("position", "FaceUpAttack"))
	var is_fd := _is_concealed(card)
	var is_opp := _belongs_to_opponent(zk)
	var ctype := int(card.get("type", 0))
	var is_mon_slot := zk.contains(":M") or zk.begins_with("shared:")
	var is_monster := (ctype & 0x1) != 0 or is_mon_slot
	var is_def := is_mon_slot and _defending(pos_str)

	var tex := _texture_for(card, is_opp)
	var shift := Vector2.ZERO
	var angle := PI * 0.5 if is_def else (PI if is_opp else 0.0)
	var scale_vec := Vector2.ONE
	if _zone_anim.has(zk):
		var st: Dictionary = _zone_anim[zk]
		angle = float(st["cur_angle"])
		var ft := float(st["flip_t"])
		if ft < 1.0:
			scale_vec.x = maxf(0.06, absf(cos(ft * PI)))
		var et := float(st["enter_t"])
		if et < 1.0:
			# Subtle MDPro3 landing overshoot pop
			var pop := 1.0 + sin(et * PI) * 0.14
			scale_vec *= pop
		var lt := float(st["lunge_t"])
		if lt < 1.0:
			shift += (st["lunge_vec"] as Vector2) * sin(lt * PI)

	var quad := TacticalCards.points(_table.polygons[zk], Vector2(0.70, 0.93) * scale_vec, angle, shift)
	var fcol := Color("#8297b2") if is_fd else _get_frame_color_safe(ctype)
	TacticalCards.draw(self, quad, tex, fcol)
	if is_fd and not is_opp and code > 0 and not bool(card.get("is_hidden", false)):
		var peek_tex := _get_card_art_safe(code, String(card.get("art_path", "")), ctype, int(card.get("attribute", 0)))
		if peek_tex != null:
			TacticalCards.draw(self, TacticalCards.points(quad, Vector2(0.9, 0.9), 0.0, Vector2.ZERO), peek_tex, fcol, 0.54)

	var bf: Font = _font_bold if _font_bold != null else _font
	if is_monster and not is_fd:
		TacticalStatus.draw_stats(self, r, bf, _text, card, is_def)
		# Xyz Overlay Material count badge
		var ov := int(card.get("overlay_count", 0))
		if ov > 0:
			var ov_rect := Rect2(r.end.x - 36.0, r.position.y + 3.0, 33.0, 21.0)
			draw_rect(ov_rect, Color(0.08, 0.06, 0.14, 0.94), true)
			draw_rect(ov_rect, Color(1.0, 0.84, 0.28, 0.95), false, 1.4)
			draw_string(bf, Vector2(ov_rect.position.x + 2.0, ov_rect.position.y + 15.5), _text.format_ui_text("duel.board.overlay", {"count": ov}), HORIZONTAL_ALIGNMENT_CENTER, ov_rect.size.x - 4.0, 13, Color(1.0, 0.90, 0.36, 1.0))

	# P1: Effect-Disabled crimson X badge & Counter golden badge in 2D view
	if not is_fd and bool(card.get("is_disabled", false)):
		var dis_r := Rect2(r.get_center().x - 24.0, r.get_center().y - 11.0, 48.0, 22.0)
		draw_rect(dis_r, Color(0.38, 0.04, 0.08, 0.92), true)
		draw_rect(dis_r, Color(1.0, 0.30, 0.34, 0.98), false, 1.8)
		draw_string(bf, Vector2(dis_r.position.x, dis_r.position.y + 16.0), _text.ui_text("duel.board.negated"), HORIZONTAL_ALIGNMENT_CENTER, dis_r.size.x, 12, Color(1.0, 0.82, 0.82, 1.0))

	var c_total := int(card.get("counter_total", 0))
	if not is_fd and c_total > 0:
		var cnt_r := Rect2(r.position.x + 3.0, r.end.y - 44.0, 38.0, 19.0)
		draw_rect(cnt_r, Color(0.14, 0.10, 0.02, 0.92), true)
		draw_rect(cnt_r, Color(1.0, 0.84, 0.28, 0.96), false, 1.3)
		draw_string(bf, Vector2(cnt_r.position.x, cnt_r.position.y + 14.0), _text.format_ui_text("duel.board.counter", {"count": c_total}), HORIZONTAL_ALIGNMENT_CENTER, cnt_r.size.x, 12, Color(1.0, 0.92, 0.42, 1.0))

	# Chain Link Badge
	var cl := int(_zone_chains.get(zk, 0))
	if cl > 0:
		var cb := Rect2(r.position.x + 4.0, r.position.y + 4.0, 32.0, 20.0)
		draw_rect(cb, Color(0.08, 0.10, 0.18, 0.95), true)
		draw_rect(cb, Color(1.0, 0.84, 0.22, 1.0), false, 1.8)
		draw_string(_font, Vector2(cb.position.x + 2.0, cb.position.y + 15.0), _text.format_ui_text("duel.board.chain", {"index": cl}), HORIZONTAL_ALIGNMENT_CENTER, cb.size.x - 4.0, 12, Color(1.0, 0.88, 0.28, 1.0))

	# MDPro3 8-direction Link Markers on Link monsters
	if is_monster and not is_fd and (ctype & 0x4000000) != 0:
		var lm := int(card.get("link_marker", 0))
		if lm > 0:
			_draw_link_markers_2d(r, lm, is_opp)

	# MDPro3 Pendulum Scale Badge in S1 / S5
	if not is_fd and (zk.ends_with(":S1") or zk.ends_with(":S5")):
		var lscale := int(card.get("l_scale", 0))
		var rscale := int(card.get("r_scale", 0))
		if lscale > 0 or rscale > 0:
			var sc := lscale if zk.ends_with(":S1") else rscale
			var pcol := Color(0.24, 0.82, 0.88, 0.95) if zk.ends_with(":S1") else Color(0.94, 0.36, 0.44, 0.95)
			var pr := Rect2(r.position.x + 3.0, r.position.y + 3.0, 32.0, 18.0)
			draw_rect(pr, Color(0.06, 0.10, 0.18, 0.92), true)
			draw_rect(pr, pcol, false, 1.4)
			draw_string(_font, Vector2(pr.position.x + 2.0, pr.position.y + 13.0), _text.format_ui_text("duel.board.scale", {"value": sc}), HORIZONTAL_ALIGNMENT_CENTER, pr.size.x - 4.0, 11, pcol)


func _draw_link_markers_2d(r: Rect2, mask: int, flip_for_opp: bool) -> void:
	# OCG LinkMarker bitmask: 0x001=BL, 0x002=B, 0x004=BR, 0x008=L, 0x020=R, 0x040=TL, 0x080=T, 0x100=TR
	var dirs: Array = [
		[0x001, Vector2(-1, 1)], [0x002, Vector2(0, 1)], [0x004, Vector2(1, 1)],
		[0x008, Vector2(-1, 0)], [0x020, Vector2(1, 0)],
		[0x040, Vector2(-1, -1)], [0x080, Vector2(0, -1)], [0x100, Vector2(1, -1)],
	]
	var c := r.get_center()
	var hx := r.size.x * 0.48
	var hy := r.size.y * 0.48
	var col := Color(1.0, 0.36, 0.24, 0.96)
	for entry in dirs:
		var bit: int = entry[0]
		if (mask & bit) == 0:
			continue
		var d: Vector2 = entry[1]
		if flip_for_opp:
			d = -d
		var tip := c + Vector2(d.x * hx, d.y * hy)
		var n := d.normalized()
		var perp := Vector2(-n.y, n.x)
		var base := tip - n * 9.0
		var tri := PackedVector2Array([tip, base + perp * 5.5, base - perp * 5.5])
		draw_colored_polygon(tri, col)


func _draw_drag_ghost_2d() -> void:
	var col := Color(0.84, 0.56, 1.0, 0.92) if _drag_is_set else Color(0.24, 0.92, 1.0, 0.92)
	TacticalSurface.draw_highlight(self, _table.polygons[_drag_zone_key], "set" if _drag_is_set else "action", true, _pulse_clock)
	var txt: String = _text.ui_text("duel.board.set") if _drag_is_set else (_text.ui_text("duel.board.summon") if _drag_is_monster else _text.ui_text("duel.board.activate"))
	_draw_caption(_drag_zone_key, txt, col, false)


func _draw_flying_cards_2d() -> void:
	for fc in _flying_cards:
		var t_raw := float(fc["t"])
		if t_raw < 0.0:
			continue
		var t := clampf(t_raw / maxf(0.01, float(fc["dur"])), 0.0, 1.0)
		var ease_t := 1.0 - pow(1.0 - t, 3.0)
		var from_p: Vector2 = fc["from"]
		var to_p: Vector2 = fc["to"]
		var pos := from_p.lerp(to_p, ease_t)
		pos.y -= sin(t * PI) * 46.0 # Parabolic arc lift

		var trail_col: Color = fc["trail"]
		var prev_pos := from_p.lerp(to_p, maxf(0.0, ease_t - 0.18))
		prev_pos.y -= sin(maxf(0.0, t - 0.14) * PI) * 46.0
		draw_line(prev_pos, pos, Color(trail_col.r, trail_col.g, trail_col.b, (1.0 - t) * 0.65), 8.0, true)

		var scl := lerpf(1.05, 0.35, ease_t) if bool(fc["shrink_end"]) else (0.78 + sin(t * PI) * 0.28)
		var cw := 64.0 * scl
		var ch := 92.0 * scl
		var rot := (1.0 - ease_t) * 0.32 if not bool(fc["shrink_end"]) else ease_t * 1.4
		draw_set_transform(pos, rot, Vector2.ONE)
		var cr := Rect2(-cw * 0.5, -ch * 0.5, cw, ch)
		var tex: Texture2D = fc["tex"]
		var alpha := (1.0 - t * 0.7) if bool(fc["shrink_end"]) else 0.96
		_draw_card_texture_aspect(cr, tex, Color(0.20, 0.26, 0.40, 1.0), alpha)
		draw_rect(cr, Color(trail_col.r, trail_col.g, trail_col.b, alpha), false, 2.0)
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _draw_card_texture_aspect(cr: Rect2, tex: Texture2D, frame_col: Color, alpha: float) -> void:
	if tex == null:
		draw_rect(cr, Color(frame_col.darkened(0.35), alpha), true)
		return
	var tw := float(tex.get_width())
	var th := float(tex.get_height())
	var aspect := tw / maxf(1.0, th)
	if aspect >= 0.85:
		# 1:1 square MDPro3 artwork: draw crisp card frame + unstretched square artwork inside!
		draw_rect(cr, Color(frame_col.darkened(0.25), alpha), true)
		var pad := minf(cr.size.x, cr.size.y) * 0.07
		var side := minf(cr.size.x - pad * 2.0, cr.size.y - pad * 2.0)
		var art_r := Rect2(cr.position.x + (cr.size.x - side) * 0.5, cr.position.y + pad + (cr.size.y - pad * 2.0 - side) * 0.35, side, side)
		draw_texture_rect(tex, art_r, false, Color(1.0, 1.0, 1.0, alpha))
		draw_rect(art_r, Color(0.86, 0.76, 0.48, 0.55 * alpha), false, 1.0)
	else:
		draw_texture_rect(tex, cr, false, Color(1.0, 1.0, 1.0, alpha))


func _draw_attack_drag_arrow_2d(from_p: Vector2, to_p: Vector2) -> void:
	var dir := to_p - from_p
	var dist := dir.length()
	if dist < 12.0:
		return
	var mid := (from_p + to_p) * 0.5 + Vector2(0.0, -minf(70.0, dist * 0.22))
	var pts := PackedVector2Array()
	const STEPS := 18
	for i in range(STEPS + 1):
		var u := float(i) / float(STEPS)
		var p := from_p.lerp(mid, u).lerp(mid.lerp(to_p, u), u)
		pts.append(p)
	draw_polyline(pts, Color(1.0, 0.26, 0.22, 0.88), 5.5, true)
	draw_polyline(pts, Color(1.0, 0.84, 0.36, 0.92), 2.0, true)

	# Arrowhead + spinning MDPro3 target reticle
	var tangent := (pts[STEPS] - pts[STEPS - 1]).normalized()
	var perp := Vector2(-tangent.y, tangent.x)
	var head := PackedVector2Array([to_p, to_p - tangent * 18.0 + perp * 11.0, to_p - tangent * 18.0 - perp * 11.0])
	draw_colored_polygon(head, Color(1.0, 0.30, 0.24, 0.96))
	draw_arc(to_p, 22.0 + sin(_pulse_clock * 9.0) * 3.0, _pulse_clock * 3.0, _pulse_clock * 3.0 + PI * 1.4, 20, Color(1.0, 0.84, 0.28, 0.92), 2.5, true)


func _draw_persistent_links_2d() -> void:
	for item in _persistent_links:
		if not (item is Dictionary):
			continue
		var s_zk := String(item.get("source_zone", ""))
		var d_zk := String(item.get("target_zone", ""))
		if not _zone_rects.has(s_zk) or not _zone_rects.has(d_zk) or s_zk == d_zk:
			continue
		var p0 := (_zone_rects[s_zk] as Rect2).get_center()
		var p1 := (_zone_rects[d_zk] as Rect2).get_center()
		var is_equip := String(item.get("kind", "")) == "equip"
		var col := Color(0.24, 0.90, 1.0, 0.82) if is_equip else Color(1.0, 0.74, 0.24, 0.82)
		draw_dashed_line(p0, p1, col, 3.0, 8.0, true, true)
		draw_circle(p1, 6.0, col)


func _draw_vfx_2d() -> void:
	for v in _vfx_list:
		var t := clampf(float(v["t"]) / maxf(0.01, float(v["dur"])), 0.0, 1.0)
		var alpha := 1.0 - t
		var col: Color = v["color"]
		var kind := String(v["kind"])
		if kind == "target_arc":
			var to_p: Vector2 = v["to"]
			var from_p: Vector2 = v["from"]
			if from_p != Vector2.INF:
				var cur_p := from_p.lerp(to_p, minf(1.0, t * 2.0))
				draw_line(from_p, cur_p, Color(col.r, col.g, col.b, alpha * 0.90), 4.0, true)
			draw_arc(to_p, 16.0 + t * 44.0, 0.0, TAU, 28, Color(col.r, col.g, col.b, alpha * 0.95), 3.4, true)
		elif kind == "summon":
			var pos: Vector2 = v["pos"]
			var heavy := bool(v.get("heavy", false))
			draw_arc(pos, 18.0 + t * (96.0 if heavy else 68.0), 0.0, TAU, 36, Color(col.r, col.g, col.b, alpha * 0.95), (5.5 if heavy else 4.0) * (1.0 - t * 0.5), true)
			if heavy:
				draw_arc(pos, 32.0 + t * 52.0, 0.0, TAU, 28, Color(1.0, 0.94, 0.72, alpha * 0.85), 3.0, true)
			draw_circle(pos, (36.0 if heavy else 26.0) * (1.0 - t), Color(col.r, col.g, col.b, alpha * 0.42))
		elif kind == "chain":
			var pos: Vector2 = v["pos"]
			draw_arc(pos, 14.0 + t * 56.0, 0.0, TAU, 28, Color(col.r, col.g, col.b, alpha * 0.95), 3.5, true)
			draw_arc(pos, 8.0 + t * 34.0, 0.0, TAU, 24, Color(1.0, 0.86, 0.30, alpha * 0.9), 2.2, true)
			draw_string(_font, pos + Vector2(-20.0, -14.0 - t * 24.0), String(v.get("label", _text.format_ui_text("duel.board.chain", {"index": 1}))), HORIZONTAL_ALIGNMENT_CENTER, 40.0, 16, Color(1.0, 0.92, 0.42, alpha))
		elif kind == "attack":
			var from_p: Vector2 = v["from"]
			var to_p: Vector2 = v["to"]
			var is_fb := bool(v.get("final_blow", false))
			var head := from_p.lerp(to_p, minf(1.0, t * 1.6))
			draw_line(from_p, head, Color(col.r, col.g, col.b, alpha), 10.0 if is_fb else 6.0, true)
			if is_fb:
				draw_line(from_p, head, Color(1.0, 0.98, 0.72, alpha), 4.0, true)
				draw_arc(head, 24.0 + t * 88.0, 0.0, TAU, 36, Color(1.0, 0.86, 0.28, alpha * 0.92), 5.0, true)
			draw_circle(head, (22.0 if is_fb else 12.0) + t * (44.0 if is_fb else 24.0), Color(1.0, 0.92, 0.65, alpha * 0.85))


func _empty_zone_label(zk: String) -> String:
	if zk.begins_with("shared:"): return _text.ui_text("duel.board.extra_zone")
	if zk.ends_with(":F"): return _text.ui_text("duel.board.field")
	if zk.ends_with(":S1") or zk.ends_with(":S5"): return _text.ui_text("duel.board.pendulum")
	if zk.contains(":S"): return _text.ui_text("duel.board.spell")
	if zk.contains(":M"): return _text.ui_text("duel.board.monster")
	return ""
