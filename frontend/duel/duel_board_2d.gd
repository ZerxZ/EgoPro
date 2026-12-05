@tool
extends Control
class_name DuelBoard2D
## DuelBoard2D — MDPro3 / YGOPro2-inspired crisp 2D tactical OCG duel table (Control root).
## Implements the exact same interface as DuelBoard3D so DuelStage can hot-swap 3D <-> 2D live mid-duel.

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

const ZONE_KEYS_ORDER: Array[String] = [
	"oppo:EX", "oppo:S5", "oppo:S4", "oppo:S3", "oppo:S2", "oppo:S1", "oppo:DECK",
	"oppo:BAN", "oppo:GY", "oppo:M5", "oppo:M4", "oppo:M3", "oppo:M2", "oppo:M1", "oppo:F",
	"shared:EMZ_L", "shared:EMZ_R",
	"self:F", "self:M1", "self:M2", "self:M3", "self:M4", "self:M5", "self:GY", "self:BAN",
	"self:EX", "self:S1", "self:S2", "self:S3", "self:S4", "self:S5", "self:DECK",
]

var _font: Font
var _font_bold: Font
var _zone_rects: Dictionary = {} # zone_key -> Rect2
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
var _last_size: Vector2 = Vector2.ZERO


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_font = _resolve_ui_font(false)
	_font_bold = _resolve_ui_font(true)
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
	var vp := _get_board_size()
	if vp != _last_size:
		_recompute_layout()
		needs_redraw = true

	if not _zone_highlights.is_empty() or _drag_zone_key != "" or _attack_drag_active:
		_pulse_clock += delta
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
	_zone_highlights = highlight_map.duplicate()
	queue_redraw()


func set_hovered_zone(zone_key: String) -> void:
	if _hovered_zone_key != zone_key:
		_hovered_zone_key = zone_key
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
	var use_filter := not filter_keys.is_empty()
	for zk in _zone_rects.keys():
		var zstr := String(zk)
		if use_filter and not filter_keys.has(zstr):
			continue
		var r: Rect2 = _zone_rects[zstr]
		if r.grow(4.0).has_point(screen_pos):
			return zstr
	return ""


func get_zone_card_data(zone_key: String) -> Dictionary:
	if _zone_cards.has(zone_key):
		return _zone_cards[zone_key]
	if _pile_top_cards.has(zone_key):
		return _pile_top_cards[zone_key]
	return {}


func set_drag_hover_zone(zone_key: String, is_set_mode: bool, is_monster_zone: bool, card_data: Dictionary) -> void:
	_drag_zone_key = zone_key
	_drag_is_set = is_set_mode
	_drag_is_monster = is_monster_zone
	_drag_card_data = card_data
	queue_redraw()


func get_zone_screen_pos(zone_key: String) -> Vector2:
	if _zone_rects.is_empty():
		_recompute_layout()
	return (_zone_rects[zone_key] as Rect2).get_center() if _zone_rects.has(zone_key) else _get_board_size() * 0.5


func set_attack_drag(active: bool, attacker_zone: String, cursor_pos: Vector2) -> void:
	_attack_drag_active = active
	_attack_drag_zone = attacker_zone
	_attack_drag_pos = cursor_pos
	queue_redraw()


func clear_transient_effects() -> void:
	_flying_cards.clear()
	_vfx_list.clear()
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
	var from_p: Vector2 = (_zone_rects[deck_key] as Rect2).get_center() if _zone_rects.has(deck_key) else _get_board_size() * 0.5
	var vp := _get_board_size()
	var to_p := Vector2(vp.x * 0.5, vp.y - 46.0) if side == "self" else Vector2(vp.x * 0.5, 34.0)
	var clamped := mini(count, 5)
	for i in range(clamped):
		_flying_cards.append({
			"from": from_p,
			"to": to_p + Vector2((float(i) - float(clamped - 1) * 0.5) * 34.0, 0.0),
			"t": -float(i) * 0.07,
			"dur": 0.30,
			"tex": _get_sleeve_tex_safe(),
			"trail": Color(0.32, 0.86, 1.0, 0.72) if side == "self" else Color(1.0, 0.44, 0.34, 0.72),
			"shrink_end": false,
		})
	queue_redraw()


func _resolve_2d_anchor(zone_key: String, fallback_side: String) -> Vector2:
	if zone_key != "" and _zone_rects.has(zone_key):
		return (_zone_rects[zone_key] as Rect2).get_center()
	var vp := _get_board_size()
	if zone_key == "oppo:HAND" or fallback_side == "oppo":
		return Vector2(vp.x * 0.5, 30.0)
	return Vector2(vp.x * 0.5, vp.y - 44.0)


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
	var code := int(card_data.get("code", 0))
	var tex := _get_sleeve_tex_safe() if (is_face_down or code <= 0) else _get_card_art_safe(
		code, String(card_data.get("art_path", "")), int(card_data.get("type", 0)), int(card_data.get("attribute", 0))
	)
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
	var pos: Vector2 = get_zone_screen_pos(zone_key) if _zone_rects.has(zone_key) else _get_board_size() * 0.5
	_vfx_list.append({
		"kind": "chain",
		"pos": pos,
		"label": "C%d" % chain_index,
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
	var pos: Vector2 = get_zone_screen_pos(zone_key) if (zone_key != "" and _zone_rects.has(zone_key)) else _get_board_size() * 0.5
	_vfx_list.append({
		"kind": "chain",
		"pos": pos,
		"label": "✖ 无效" if negated else "▶ 结算",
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
	var start_pos: Vector2 = _zone_rects[attacker_zone].get_center() if _zone_rects.has(attacker_zone) else _get_board_size() * 0.5
	var vp := _get_board_size()
	var end_pos: Vector2
	if target_zone != "" and _zone_rects.has(target_zone):
		end_pos = (_zone_rects[target_zone] as Rect2).get_center()
	elif is_direct:
		end_pos = Vector2(vp.x * 0.5, 90.0 if side == "self" else vp.y - 110.0)
	else:
		var target_key := "oppo:M3" if side == "self" else "self:M3"
		end_pos = _zone_rects[target_key].get_center() if _zone_rects.has(target_key) else vp * 0.5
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
	var prev_cards := _zone_cards.duplicate(true)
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
		prev_cards,
		int(_pile_counts.get("self:GY", 0)) > prev_gy_self,
		int(_pile_counts.get("self:BAN", 0)) > prev_ban_self,
		int(_pile_counts.get("oppo:GY", 0)) > prev_gy_opp,
		int(_pile_counts.get("oppo:BAN", 0)) > prev_ban_opp
	)
	queue_redraw()


func _diff_and_spawn_transitions(prev_cards: Dictionary, self_gy_up: bool, self_ban_up: bool, opp_gy_up: bool, opp_ban_up: bool) -> void:
	if _zone_rects.is_empty():
		_recompute_layout()
	var vp := size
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
				var is_self := zstr.begins_with("self:")
				var dest_key := ""
				if is_self and self_ban_up: dest_key = "self:BAN"
				elif is_self and self_gy_up: dest_key = "self:GY"
				elif (not is_self) and opp_ban_up: dest_key = "oppo:BAN"
				elif (not is_self) and opp_gy_up: dest_key = "oppo:GY"
				if dest_key != "" and _zone_rects.has(zstr) and _zone_rects.has(dest_key):
					var oc := int(old_c.get("code", 0))
					var tex := _get_sleeve_tex_safe() if oc <= 0 else _get_card_art_safe(oc, String(old_c.get("art_path", "")), int(old_c.get("type", 0)), int(old_c.get("attribute", 0)))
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
		var is_fd := bool(c.get("is_hidden", false)) or pos_str.find("FaceDown") >= 0 or code <= 0
		var is_mon_slot := zstr.contains(":M") or zstr.begins_with("shared:")
		var is_def := is_mon_slot and pos_str.find("Defense") >= 0
		var is_opp := zstr.begins_with("oppo:")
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
				var origin := Vector2(vp.x * 0.5, vp.y - 40.0) if not is_opp else Vector2(vp.x * 0.5, 28.0)
				var ex_key := "oppo:EX" if is_opp else "self:EX"
				if from_extra and _zone_rects.has(ex_key):
					origin = (_zone_rects[ex_key] as Rect2).get_center()
				var tex := _get_sleeve_tex_safe() if is_fd else _get_card_art_safe(code, String(c.get("art_path", "")), ctype, int(c.get("attribute", 0)))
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


func _get_frame_color_safe(ctype: int) -> Color:
	if not Engine.is_editor_hint():
		var cache := get_node_or_null("/root/CardTextureCache")
		if cache != null:
			return cache.call("get_frame_color", ctype)
	if (ctype & 0x2) != 0: return Color(0.16, 0.62, 0.52)
	if (ctype & 0x4) != 0: return Color(0.68, 0.24, 0.52)
	return Color(0.76, 0.56, 0.28)


func _recompute_layout() -> void:
	var vp := _get_board_size()
	_last_size = vp
	_zone_rects.clear()

	# Reserve clean margins for open top center, bottom HandCardFan, and mid-flank Timer / Phase Orb
	var top_pad := 34.0
	var bottom_pad := 136.0
	var avail_h := maxf(360.0, vp.y - top_pad - bottom_pad)
	var avail_w := maxf(540.0, vp.x - 560.0)

	# 5 rows (Opp S/T, Opp M, EMZ, Self M, Self S/T) x 7 columns (F/EX, 5 main cols, GY/DECK) + outer BAN col
	var cell_h := clampf((avail_h - 36.0) / 5.0, 66.0, 128.0)
	var cell_w := clampf(cell_h * 0.86, 60.0, 114.0)
	if cell_w * 8.6 > avail_w:
		cell_w = avail_w / 8.6
		cell_h = cell_w / 0.86

	var gap_x := maxf(8.0, cell_w * 0.12)
	var gap_y := maxf(7.0, cell_h * 0.08)
	var center_x := vp.x * 0.5
	var center_y := top_pad + avail_h * 0.5

	var col_x: Array[float] = []
	for i in range(-2, 3):
		col_x.append(center_x + float(i) * (cell_w + gap_x))

	var left_col_x: float = col_x[0] - (cell_w + gap_x * 1.65)
	var right_col_x: float = col_x[4] + (cell_w + gap_x * 1.65)
	var far_right_x: float = right_col_x + (cell_w * 0.88 + gap_x)
	var far_left_x: float = left_col_x - (cell_w * 0.88 + gap_x)

	var y_emz: float = center_y
	var y_self_m: float = y_emz + (cell_h + gap_y)
	var y_self_s: float = y_self_m + (cell_h + gap_y)
	var y_opp_m: float = y_emz - (cell_h + gap_y)
	var y_opp_s: float = y_opp_m - (cell_h + gap_y)

	var box := func(cx: float, cy: float, w: float = cell_w, h: float = cell_h) -> Rect2:
		return Rect2(cx - w * 0.5, cy - h * 0.5, w, h)

	# Center EMZ (aligned with M2 and M4)
	_zone_rects["shared:EMZ_L"] = box.call(col_x[1], y_emz)
	_zone_rects["shared:EMZ_R"] = box.call(col_x[3], y_emz)

	# Main 5 Monster & Spell/Trap zones (Opponent mirrored right-to-left per OCG rules)
	for seq in range(5):
		_zone_rects["self:M%d" % (seq + 1)] = box.call(col_x[seq], y_self_m)
		_zone_rects["self:S%d" % (seq + 1)] = box.call(col_x[seq], y_self_s)
		_zone_rects["oppo:M%d" % (seq + 1)] = box.call(col_x[4 - seq], y_opp_m)
		_zone_rects["oppo:S%d" % (seq + 1)] = box.call(col_x[4 - seq], y_opp_s)

	# Field, Extra, Deck, Graveyard, Banished (canonical OCG 2D table positions)
	var pile_w := cell_w * 0.86
	var pile_h := cell_h * 0.94
	_zone_rects["self:F"] = box.call(left_col_x, y_self_m)
	_zone_rects["self:EX"] = box.call(left_col_x, y_self_s, pile_w, pile_h)
	_zone_rects["self:GY"] = box.call(right_col_x, y_self_m, pile_w, pile_h)
	_zone_rects["self:DECK"] = box.call(right_col_x, y_self_s, pile_w, pile_h)
	_zone_rects["self:BAN"] = box.call(far_right_x, y_self_m, pile_w * 0.92, pile_h * 0.92)

	_zone_rects["oppo:F"] = box.call(right_col_x, y_opp_m)
	_zone_rects["oppo:EX"] = box.call(right_col_x, y_opp_s, pile_w, pile_h)
	_zone_rects["oppo:GY"] = box.call(left_col_x, y_opp_m, pile_w, pile_h)
	_zone_rects["oppo:DECK"] = box.call(left_col_x, y_opp_s, pile_w, pile_h)
	_zone_rects["oppo:BAN"] = box.call(far_left_x, y_opp_m, pile_w * 0.92, pile_h * 0.92)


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

func _draw() -> void:
	if _zone_rects.is_empty():
		_recompute_layout()

	var vp := _get_board_size()
	var shake := Vector2.ZERO
	if _shake_trauma > 0.001:
		var amt := _shake_trauma * _shake_trauma * 10.0
		shake = Vector2(sin(_shake_clock * 1.7) * amt, cos(_shake_clock * 2.3) * amt * 0.75)

	draw_set_transform(shake, 0.0, Vector2.ONE)

	# 1. Tactical OCG playmat background
	draw_rect(Rect2(Vector2(-24.0, -24.0), vp + Vector2(48.0, 48.0)), Color(0.055, 0.075, 0.115, 1.0), true)
	var mid_y := (_zone_rects["shared:EMZ_L"] as Rect2).get_center().y
	draw_rect(Rect2(0.0, 0.0, vp.x, mid_y), Color(0.14, 0.06, 0.08, 0.24), true)
	draw_rect(Rect2(0.0, mid_y, vp.x, vp.y - mid_y), Color(0.05, 0.13, 0.19, 0.26), true)

	# Playmat outer frame & MDPro3 PlayableGuide active-turn glowing frontier
	var playmat := Rect2(vp.x * 0.08, 66.0, vp.x * 0.84, vp.y - 186.0)
	draw_rect(playmat, Color(0.09, 0.13, 0.20, 0.55), true)
	draw_rect(playmat, Color(0.28, 0.42, 0.62, 0.45), false, 2.0)
	var guide_col := Color(1.0, 0.84, 0.26, 0.82) if _guide_mode == "chain" else (Color(0.28, 0.84, 1.0, 0.68) if _is_self_turn else Color(1.0, 0.36, 0.28, 0.68))
	draw_line(Vector2(playmat.position.x + 12.0, mid_y), Vector2(playmat.end.x - 12.0, mid_y), guide_col, 3.0 if _guide_mode == "chain" else 2.6, true)
	var active_half := Rect2(playmat.position.x, mid_y, playmat.size.x, playmat.end.y - mid_y) if _is_self_turn else Rect2(playmat.position.x, playmat.position.y, playmat.size.x, mid_y - playmat.position.y)
	draw_rect(active_half, Color(guide_col.r, guide_col.g, guide_col.b, 0.34), false, 2.5)

	# 2. Opponent face-down hand across the top edge
	_draw_opponent_hand_2d(vp)

	# 3. All 28 OCG zones
	for zk in ZONE_KEYS_ORDER:
		if not _zone_rects.has(zk):
			continue
		_draw_zone_2d(zk, _zone_rects[zk])

	# 4. Persistent Equip/CardTarget links + Drag-and-drop preview ghost & Battle Phase attack arrow
	_draw_persistent_links_2d()
	if _drag_zone_key != "" and _zone_rects.has(_drag_zone_key):
		_draw_drag_ghost_2d(_zone_rects[_drag_zone_key])
	if _attack_drag_active and _zone_rects.has(_attack_drag_zone):
		_draw_attack_drag_arrow_2d((_zone_rects[_attack_drag_zone] as Rect2).get_center(), _attack_drag_pos)

	# 5. MDPro3 card-flight trails & summon/attack/chain VFX overlays
	_draw_flying_cards_2d()
	_draw_vfx_2d()

	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _draw_opponent_hand_2d(vp: Vector2) -> void:
	var n := mini(_opp_hand_count, 10)
	if n <= 0:
		return
	var cw := 44.0
	var ch := 62.0
	var step := minf(48.0, 340.0 / float(maxi(1, n)))
	var start_x := vp.x * 0.5 - float(n - 1) * step * 0.5
	var sleeve := _get_sleeve_tex_safe(true)
	for i in range(n):
		var r := Rect2(start_x + float(i) * step - cw * 0.5, 4.0, cw, ch)
		if sleeve != null:
			draw_set_transform(r.get_center(), PI, Vector2.ONE)
			draw_texture_rect(sleeve, Rect2(-cw * 0.5, -ch * 0.5, cw, ch), false, Color(0.92, 0.92, 0.96, 0.92))
			draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		else:
			draw_rect(r, Color(0.16, 0.14, 0.28, 0.94), true)
		draw_rect(r, Color(0.86, 0.46, 0.36, 0.55), false, 1.5)


func _draw_zone_2d(zk: String, r: Rect2) -> void:
	var is_self := zk.begins_with("self:")
	var is_emz := zk.begins_with("shared:")
	var is_pile := zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX") or zk.ends_with(":DECK")
	var is_field := zk.ends_with(":F")
	var is_spell := zk.contains(":S")

	var bg := Color(0.11, 0.16, 0.24, 0.84)
	var border := Color(0.28, 0.46, 0.68, 0.72)
	if not is_self and not is_emz:
		bg = Color(0.16, 0.11, 0.14, 0.84)
		border = Color(0.64, 0.32, 0.30, 0.72)
	elif is_emz:
		bg = Color(0.14, 0.16, 0.24, 0.90)
		border = Color(0.86, 0.72, 0.36, 0.82)
	elif is_field:
		border = Color(0.28, 0.76, 0.56, 0.82)
	elif is_spell:
		bg = Color(0.09, 0.15, 0.20, 0.84)
		border = Color(0.24, 0.62, 0.72, 0.72)

	if zk.ends_with(":GY"):
		bg = Color(0.17, 0.10, 0.26, 0.88)
		border = Color(0.64, 0.42, 0.96, 0.88)
	elif zk.ends_with(":BAN"):
		bg = Color(0.22, 0.09, 0.17, 0.88)
		border = Color(0.92, 0.38, 0.64, 0.88)

	draw_rect(r, bg, true)
	draw_rect(r, border, false, 1.8)

	# MDPro3 PlaceSelector soft hover rim
	if zk == _hovered_zone_key:
		draw_rect(r.grow(1.5), Color(1.0, 0.96, 0.78, 0.14), true)
		draw_rect(r.grow(1.5), Color(1.0, 0.92, 0.64, 0.82), false, 2.2)

	# Zone highlight pulse (MDPro3 actionable/target glow)
	var hl := String(_zone_highlights.get(zk, ""))
	if hl != "":
		var pulse := 0.55 + 0.45 * sin(_pulse_clock * 6.5)
		var hcol := Color(0.22, 0.90, 1.0, 0.95) if hl == "action" else (Color(1.0, 0.30, 0.26, 0.95) if hl == "attack" else Color(1.0, 0.84, 0.24, 0.95))
		draw_rect(r.grow(2.5), Color(hcol.r, hcol.g, hcol.b, 0.22 * pulse), true)
		draw_rect(r.grow(2.0), Color(hcol.r, hcol.g, hcol.b, 0.72 + 0.28 * pulse), false, 3.0)

	if is_pile:
		_draw_pile_zone_2d(zk, r)
		return

	if _zone_cards.has(zk) and not (_zone_cards[zk] as Dictionary).is_empty():
		_draw_card_in_zone_2d(zk, r, _zone_cards[zk])
	else:
		var tag := _empty_zone_label(zk)
		if tag != "":
			var bf: Font = _font_bold if _font_bold != null else _font
			draw_string(bf, Vector2(r.position.x + 4.0, r.get_center().y + 6.0), tag, HORIZONTAL_ALIGNMENT_CENTER, r.size.x - 8.0, 15, Color(0.76, 0.84, 0.94, 0.72))


func _draw_pile_zone_2d(zk: String, r: Rect2) -> void:
	var cnt := int(_pile_counts.get(zk, 0))
	var hl := String(_zone_highlights.get(zk, ""))
	var is_lit := hl != ""
	var pulse := 0.55 + 0.45 * sin(_pulse_clock * 6.5)

	if zk.ends_with(":DECK") or zk.ends_with(":EX"):
		if cnt > 0:
			var is_opp_pile := zk.begins_with("oppo:")
			var sleeve := _get_sleeve_tex_safe(is_opp_pile)
			# Fit cover strictly to 59:86 (0.69) portrait card ratio instead of stretching to square zone rect!
			var fit_h := maxf(24.0, r.size.y - 28.0)
			var fit_w := minf(r.size.x - 10.0, fit_h * 0.69)
			fit_h = fit_w / 0.69
			var fit_r := Rect2(r.get_center().x - fit_w * 0.5, r.position.y + 4.0, fit_w, fit_h)
			draw_rect(Rect2(fit_r.position + Vector2(3.0, 3.0), fit_r.size), Color(0.02, 0.03, 0.06, 0.65), true)
			if sleeve != null:
				if is_opp_pile:
					draw_set_transform(fit_r.get_center(), PI, Vector2.ONE)
					draw_texture_rect(sleeve, Rect2(-fit_w * 0.5, -fit_h * 0.5, fit_w, fit_h), false, Color.WHITE)
					draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
				else:
					draw_texture_rect(sleeve, fit_r, false, Color.WHITE)
			else:
				draw_rect(fit_r, Color(0.13, 0.19, 0.34, 0.95), true)
				draw_rect(fit_r.grow(-5.0), Color(0.45, 0.58, 0.84, 0.45), false, 1.2)
			draw_rect(fit_r, Color(0.28, 0.96, 1.0, 0.72 + 0.28 * pulse) if is_lit else Color(0.75, 0.68, 0.45, 0.80), false, 3.0 if is_lit else 1.5)
	else:
		# Master Duel style: sleek circular portal emblem for Graveyard (sapphire) & Banished (magenta), no card pasted on top
		var well_c := Vector2(r.get_center().x, r.position.y + (r.size.y - 24.0) * 0.5)
		var well_rad := minf(r.size.x, r.size.y - 28.0) * 0.36
		var ring_col := Color(0.28, 0.64, 1.0, 0.92 if cnt > 0 else 0.48) if zk.ends_with(":GY") else Color(0.86, 0.34, 0.92, 0.92 if cnt > 0 else 0.48)
		if is_lit:
			draw_arc(well_c, well_rad + 4.5, 0.0, TAU, 32, Color(0.42, 0.98, 1.0, 0.55 + 0.45 * pulse), 3.4, true)
		draw_circle(well_c, well_rad, Color(0.04, 0.06, 0.12, 0.94))
		draw_arc(well_c, well_rad, 0.0, TAU, 28, Color(1.0, 0.90, 0.32, 0.96) if is_lit else ring_col, 3.4 if (cnt > 0 or is_lit) else 2.0, true)
		if cnt > 0 or is_lit:
			draw_arc(well_c, well_rad * 0.62, 0.0, TAU, 24, Color(ring_col.r, ring_col.g, ring_col.b, 0.68 if is_lit else 0.45), 1.8, true)

	var bf: Font = _font_bold if _font_bold != null else _font
	var label_name := "卡组" if zk.ends_with(":DECK") else ("额外" if zk.ends_with(":EX") else ("墓地" if zk.ends_with(":GY") else "除外"))
	var badge := Rect2(r.position.x + 2.0, r.end.y - 25.0, r.size.x - 4.0, 23.0)
	draw_rect(badge, Color(0.04, 0.07, 0.13, 0.92), true)
	draw_rect(badge, Color(0.56, 0.98, 0.42, 0.95) if is_lit else (Color(0.45, 0.58, 0.78, 0.55) if cnt == 0 else Color(0.92, 0.78, 0.38, 0.78)), false, 1.8 if is_lit else 1.2)
	draw_string(bf, Vector2(badge.position.x + 2.0, badge.position.y + 17.5), "%s %d" % [label_name, cnt], HORIZONTAL_ALIGNMENT_CENTER, badge.size.x - 4.0, 15, Color(0.76, 1.0, 0.42, 1.0) if is_lit else (Color(1.0, 0.94, 0.68, 1.0) if cnt > 0 else Color(0.74, 0.80, 0.90, 0.90)))


func _draw_card_in_zone_2d(zk: String, r: Rect2, card: Dictionary) -> void:
	var code := int(card.get("code", 0))
	var pos_str := String(card.get("position", "FaceUpAttack"))
	var is_fd := bool(card.get("is_hidden", false)) or pos_str.find("FaceDown") >= 0 or code <= 0
	var is_opp := zk.begins_with("oppo:")
	var ctype := int(card.get("type", 0))
	var is_mon_slot := zk.contains(":M") or zk.begins_with("shared:")
	var is_monster := (ctype & 0x1) != 0 or is_mon_slot
	var is_def := is_mon_slot and pos_str.find("Defense") >= 0

	var tex: Texture2D = _get_sleeve_tex_safe() if is_fd else _get_card_art_safe(
		code, String(card.get("art_path", "")), ctype, int(card.get("attribute", 0))
	)
	var card_h := r.size.y - 10.0
	var card_w := minf(r.size.x - 8.0, card_h * 0.70)
	if is_def:
		card_w = minf(r.size.y - 10.0, (r.size.x - 6.0) * 0.72)
		card_h = minf(r.size.x - 6.0, card_w / 0.70)

	var center := r.get_center()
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
			center += (st["lunge_vec"] as Vector2) * sin(lt * PI)

	draw_set_transform(center, angle, scale_vec)
	var cr := Rect2(-card_w * 0.5, -card_h * 0.5, card_w, card_h)
	draw_rect(Rect2(cr.position + Vector2(2.0, 3.0), cr.size), Color(0.0, 0.0, 0.0, 0.45), true)
	var fcol := Color(0.45, 0.52, 0.68, 0.90) if is_fd else _get_frame_color_safe(ctype)
	_draw_card_texture_aspect(cr, tex, fcol, 1.0)
	# P1: Own face-down translucent card art peek (strictly self-only!)
	if is_fd and not is_opp and code > 0:
		var peek_tex := _get_card_art_safe(code, String(card.get("art_path", "")), ctype, int(card.get("attribute", 0)))
		if peek_tex != null:
			_draw_card_texture_aspect(cr.grow(-3.0), peek_tex, fcol, 0.54)
	draw_rect(cr, fcol, false, 2.0)
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)

	# YGOPro2 primary vs secondary ATK/DEF color-coded bar (dim inactive stat to muted grey, highlight active battle stat!)
	var bf: Font = _font_bold if _font_bold != null else _font
	if is_monster and not is_fd:
		var atk := int(card.get("attack", 0))
		var def_v := int(card.get("defense", 0))
		var base_atk := int(card.get("base_attack", atk))
		var base_def := int(card.get("base_defense", def_v))
		var is_link := (ctype & 0x4000000) != 0
		var stat_bar := Rect2(r.position.x - 3.0, r.end.y - 24.0, r.size.x + 6.0, 23.0)
		draw_rect(stat_bar, Color(0.03, 0.05, 0.10, 0.94), true)

		var atk_col := Color(0.42, 0.98, 0.56, 1.0) if (atk >= 0 and base_atk >= 0 and atk > base_atk) else (Color(1.0, 0.40, 0.34, 1.0) if (atk >= 0 and base_atk >= 0 and atk < base_atk) else Color(1.0, 0.98, 0.90, 1.0))
		var def_col := Color(0.42, 0.98, 0.56, 1.0) if (def_v >= 0 and base_def >= 0 and def_v > base_def) else (Color(1.0, 0.40, 0.34, 1.0) if (def_v >= 0 and base_def >= 0 and def_v < base_def) else Color(0.76, 0.94, 1.0, 1.0))
		if not is_link and is_def:
			atk_col = Color(0.56, 0.62, 0.72, 0.85)
		elif not is_link:
			def_col = Color(0.56, 0.62, 0.72, 0.85)

		var atk_txt := "?" if atk < 0 else str(atk)
		var def_txt := "?" if def_v < 0 else str(def_v)
		var border_col := def_col if (not is_link and is_def) else atk_col
		draw_rect(stat_bar, Color(border_col.r, border_col.g, border_col.b, 0.78), false, 1.4)
		if is_link:
			draw_string(bf, Vector2(stat_bar.position.x + 2.0, stat_bar.position.y + 17.5), "ATK %s" % atk_txt, HORIZONTAL_ALIGNMENT_CENTER, stat_bar.size.x - 4.0, 15, atk_col)
		else:
			var half_w := (stat_bar.size.x - 8.0) * 0.5
			draw_string(bf, Vector2(stat_bar.position.x + 2.0, stat_bar.position.y + 17.5), atk_txt, HORIZONTAL_ALIGNMENT_RIGHT, half_w - 3.0, 14, atk_col)
			draw_string(bf, Vector2(stat_bar.position.x + 2.0 + half_w - 3.0, stat_bar.position.y + 17.5), "/", HORIZONTAL_ALIGNMENT_CENTER, 10.0, 13, Color(0.62, 0.70, 0.82, 0.85))
			draw_string(bf, Vector2(stat_bar.position.x + 2.0 + half_w + 6.0, stat_bar.position.y + 17.5), def_txt, HORIZONTAL_ALIGNMENT_LEFT, half_w - 3.0, 14, def_col)

		# Xyz Overlay Material count badge
		var ov := int(card.get("overlay_count", 0))
		if ov > 0:
			var ov_rect := Rect2(r.end.x - 36.0, r.position.y + 3.0, 33.0, 21.0)
			draw_rect(ov_rect, Color(0.08, 0.06, 0.14, 0.94), true)
			draw_rect(ov_rect, Color(1.0, 0.84, 0.28, 0.95), false, 1.4)
			draw_string(bf, Vector2(ov_rect.position.x + 2.0, ov_rect.position.y + 15.5), "X%d" % ov, HORIZONTAL_ALIGNMENT_CENTER, ov_rect.size.x - 4.0, 13, Color(1.0, 0.90, 0.36, 1.0))

	# P1: Effect-Disabled crimson X badge & Counter golden badge in 2D view
	if not is_fd and bool(card.get("is_disabled", false)):
		var dis_r := Rect2(r.get_center().x - 24.0, r.get_center().y - 11.0, 48.0, 22.0)
		draw_rect(dis_r, Color(0.38, 0.04, 0.08, 0.92), true)
		draw_rect(dis_r, Color(1.0, 0.30, 0.34, 0.98), false, 1.8)
		draw_string(bf, Vector2(dis_r.position.x, dis_r.position.y + 16.0), "✖ 无效", HORIZONTAL_ALIGNMENT_CENTER, dis_r.size.x, 12, Color(1.0, 0.82, 0.82, 1.0))

	var c_total := int(card.get("counter_total", 0))
	if not is_fd and c_total > 0:
		var cnt_r := Rect2(r.position.x + 3.0, r.end.y - 44.0, 38.0, 19.0)
		draw_rect(cnt_r, Color(0.14, 0.10, 0.02, 0.92), true)
		draw_rect(cnt_r, Color(1.0, 0.84, 0.28, 0.96), false, 1.3)
		draw_string(bf, Vector2(cnt_r.position.x, cnt_r.position.y + 14.0), "◈%d" % c_total, HORIZONTAL_ALIGNMENT_CENTER, cnt_r.size.x, 12, Color(1.0, 0.92, 0.42, 1.0))

	# Chain Link Badge
	var cl := int(_zone_chains.get(zk, 0))
	if cl > 0:
		var cb := Rect2(r.position.x + 4.0, r.position.y + 4.0, 32.0, 20.0)
		draw_rect(cb, Color(0.08, 0.10, 0.18, 0.95), true)
		draw_rect(cb, Color(1.0, 0.84, 0.22, 1.0), false, 1.8)
		draw_string(_font, Vector2(cb.position.x + 2.0, cb.position.y + 15.0), "C%d" % cl, HORIZONTAL_ALIGNMENT_CENTER, cb.size.x - 4.0, 12, Color(1.0, 0.88, 0.28, 1.0))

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
			draw_string(_font, Vector2(pr.position.x + 2.0, pr.position.y + 13.0), "◈%d" % sc, HORIZONTAL_ALIGNMENT_CENTER, pr.size.x - 4.0, 11, pcol)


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


func _draw_drag_ghost_2d(r: Rect2) -> void:
	var col := Color(0.84, 0.56, 1.0, 0.92) if _drag_is_set else Color(0.24, 0.92, 1.0, 0.92)
	draw_rect(r.grow(3.0), Color(col.r, col.g, col.b, 0.26), true)
	draw_rect(r.grow(3.0), col, false, 3.0)
	var txt := "里侧盖放" if _drag_is_set else ("表侧召唤" if _drag_is_monster else "表侧发动")
	draw_string(_font, Vector2(r.position.x, r.position.y - 6.0), txt, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 12, col)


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
			draw_string(_font, pos + Vector2(-20.0, -14.0 - t * 24.0), String(v.get("label", "C1")), HORIZONTAL_ALIGNMENT_CENTER, 40.0, 16, Color(1.0, 0.92, 0.42, alpha))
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
	if zk.begins_with("shared:"): return "EMZ"
	if zk.ends_with(":F"): return "场地"
	if zk.ends_with(":S1") or zk.ends_with(":S5"): return "魔陷/灵摆"
	if zk.contains(":S"): return "魔陷"
	if zk.contains(":M"): return "怪兽"
	return ""
