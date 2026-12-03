extends Node3D
class_name DuelZoneGrid
## DuelZoneGrid — Manages the 28 OCG board slots, card visuals, deck stacks, opp 3D hand, and raycast picking.

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

const COL_X := [-1.68, -0.84, 0.0, 0.84, 1.68]
const ZONE_SHADER := preload("res://frontend/duel/duel_zone.gdshader")

var _shared_zone_mat: ShaderMaterial
var _zone_nodes: Dictionary = {}
var _zone_highlights: Dictionary = {}
var _opp_hand_root: Node3D
var _self_deck_stack: MeshInstance3D
var _opp_deck_stack: MeshInstance3D
var _self_ex_stack: MeshInstance3D
var _opp_ex_stack: MeshInstance3D
var _last_opp_hand_count: int = -1
var _idle_clock: float = 0.0


func _ready() -> void:
	_shared_zone_mat = ShaderMaterial.new()
	_shared_zone_mat.shader = ZONE_SHADER
	_opp_hand_root = Node3D.new()
	_opp_hand_root.name = "OpponentHand3D"
	add_child(_opp_hand_root)
	_build_all_zones()


func _process(delta: float) -> void:
	_idle_clock += delta
	for zk in _zone_nodes.keys():
		var holo: Sprite3D = _zone_nodes[zk].get("holo_sprite", null)
		if is_instance_valid(holo):
			var phase_seed: float = float(String(zk).hash() & 255) * 0.05
			holo.position.y = 0.40 + sin(_idle_clock * 2.4 + phase_seed) * 0.022


func set_highlights(highlight_map: Dictionary) -> void:
	_zone_highlights = highlight_map.duplicate()
	_refresh_zone_frames()


func has_zone(zone_key: String) -> bool:
	return _zone_nodes.has(zone_key)


func get_zone_world_position(zone_key: String) -> Vector3:
	if _zone_nodes.has(zone_key):
		return (_zone_nodes[zone_key]["root"] as Node3D).global_position
	return Vector3.ZERO


func is_zone_empty(zone_key: String) -> bool:
	return _zone_nodes.has(zone_key) and (_zone_nodes[zone_key].get("card_data", {}) as Dictionary).is_empty()


func get_empty_self_zones(prefix: String) -> Array[String]:
	var res: Array[String] = []
	for i in range(1, 6):
		var zk := "self:%s%d" % [prefix, i]
		if is_zone_empty(zk):
			res.append(zk)
	return res


func get_zone_card_data(zone_key: String) -> Dictionary:
	return _zone_nodes[zone_key].get("card_data", {}) if _zone_nodes.has(zone_key) else {}


func lunge_zone_card(zone_key: String, side: String, target_zone: String = "", is_final_blow: bool = false) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var croot: Node3D = _zone_nodes[zone_key]["card_root"]
	if not is_instance_valid(croot):
		return
	var start_pos: Vector3 = (_zone_nodes[zone_key]["root"] as Node3D).global_position
	var delta_vec := Vector3(0.0, 0.0, -0.52 if side == "self" else 0.52)
	if target_zone != "" and _zone_nodes.has(target_zone):
		var target_pos: Vector3 = (_zone_nodes[target_zone]["root"] as Node3D).global_position
		var dir: Vector3 = target_pos - start_pos
		dir.y = 0.0
		if dir.length() > 0.05:
			delta_vec = dir.normalized() * minf(0.82 if is_final_blow else 0.58, dir.length() * 0.42)
	elif is_final_blow:
		delta_vec = Vector3(0.0, 0.0, -0.78 if side == "self" else 0.78)

	# MDPro3 attack lunge: brief coil back -> explosive forward strike -> smooth recoil
	var rear_pos := Vector3(-delta_vec.x * 0.28, 0.14 if is_final_blow else 0.08, -delta_vec.z * 0.28)
	var strike_pos := Vector3(delta_vec.x, 0.22 if is_final_blow else 0.12, delta_vec.z)
	var tw := create_tween()
	tw.tween_property(croot, "position", rear_pos, 0.09).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(croot, "position", strike_pos, 0.13).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_IN)
	tw.tween_property(croot, "position", Vector3.ZERO, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)


func shake_adjacent_cards(origin_zone: String, shake_level: int = 1) -> void:
	## MDPro3 GameCard.AnimationLandShake: nearby cards on the duel board physically hop when a heavy monster slams down!
	if not _zone_nodes.has(origin_zone) or shake_level <= 0:
		return
	var origin_pos: Vector3 = (_zone_nodes[origin_zone]["root"] as Node3D).global_position
	var max_hop := 0.13 if shake_level >= 2 else 0.07
	for zk in _zone_nodes.keys():
		var zstr := String(zk)
		if zstr == origin_zone or zstr.ends_with(":DECK") or zstr.ends_with(":EX") or zstr.ends_with(":GY") or zstr.ends_with(":BAN"):
			continue
		var slot: Dictionary = _zone_nodes[zstr]
		if (slot.get("card_data", {}) as Dictionary).is_empty():
			continue
		var croot: Node3D = slot["card_root"]
		if not is_instance_valid(croot):
			continue
		var dist := origin_pos.distance_to((slot["root"] as Node3D).global_position)
		if dist > 3.6:
			continue
		var hop := max_hop * clampf(1.0 - dist / 4.0, 0.25, 1.0)
		var tw := create_tween()
		tw.tween_interval(clampf(dist * 0.025, 0.0, 0.12))
		tw.tween_property(croot, "position:y", hop, 0.08).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		tw.tween_property(croot, "position:y", 0.0, 0.14).set_trans(Tween.TRANS_BOUNCE).set_ease(Tween.EASE_OUT)


func pick_zone(camera: Camera3D, screen_pos: Vector2, filter_keys: Array[String] = []) -> String:
	if camera == null:
		return ""
	var ray_origin: Vector3 = camera.project_ray_origin(screen_pos)
	var ray_dir: Vector3 = camera.project_ray_normal(screen_pos)
	if absf(ray_dir.y) < 0.0001:
		return ""
	var t: float = (0.02 - ray_origin.y) / ray_dir.y
	if t <= 0.0:
		return ""
	var hit: Vector3 = ray_origin + ray_dir * t

	var best_key := ""
	var best_dist := 0.56
	var use_filter := not filter_keys.is_empty()
	for zk in _zone_nodes.keys():
		var zstr := String(zk)
		if use_filter and not filter_keys.has(zstr):
			continue
		var zp: Vector3 = (_zone_nodes[zstr]["root"] as Node3D).global_position
		var dist: float = Vector2(hit.x - zp.x, hit.z - zp.z).length()
		if dist < best_dist:
			best_dist = dist
			best_key = zstr
	return best_key


func apply_snapshot(snapshot: Dictionary) -> void:
	var self_side: Dictionary = snapshot.get("self", {})
	var opp_side: Dictionary = snapshot.get("opponent", {})
	var chains: Array = snapshot.get("chain", [])

	var chain_by_zone: Dictionary = {}
	for item in chains:
		if item is Dictionary:
			var side_prefix := "self" if String(item.get("side", "")) == "self" else "oppo"
			chain_by_zone["%s:%s" % [side_prefix, String(item.get("location", ""))]] = int(item.get("chain_index", 1))

	var desired_cards: Dictionary = {}
	_collect_side_desired("self", self_side, chain_by_zone, desired_cards)
	_collect_side_desired("oppo", opp_side, chain_by_zone, desired_cards)

	for zk in _zone_nodes.keys():
		if zk.ends_with(":DECK") or zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX"):
			continue
		var slot: Dictionary = _zone_nodes[zk]
		if desired_cards.has(zk):
			var info: Dictionary = desired_cards[zk]
			var cdata: Dictionary = info["card"]
			var sig: String = _make_card_sig(cdata, int(info["chain_idx"]))
			if String(slot.get("sig", "")) != sig:
				_sync_zone_card_visual(zk, cdata, bool(info["is_monster"]), bool(info["is_opp"]), int(info["chain_idx"]), slot.get("sig", "") == "")
				slot["sig"] = sig
		elif String(slot.get("sig", "")) != "":
			_clear_zone_visual(zk)

	_update_deck_and_pile_badges("self", self_side)
	_update_deck_and_pile_badges("oppo", opp_side)

	var opp_hand_cnt: int = int(opp_side.get("hand_count", 0))
	if opp_hand_cnt != _last_opp_hand_count:
		_last_opp_hand_count = opp_hand_cnt
		_rebuild_opponent_3d_hand(opp_hand_cnt)

	_refresh_zone_frames()


func _build_all_zones() -> void:
	for seq in range(5):
		var sx: float = COL_X[seq]
		var ox: float = COL_X[4 - seq]
		_create_tile_zone("self:M%d" % (seq + 1), "", Vector3(sx, 0.012, 0.86), Color(0.68, 0.65, 0.56), 0)
		_create_tile_zone("self:S%d" % (seq + 1), "", Vector3(sx, 0.012, 1.68), Color(0.56, 0.66, 0.72), 2 if (seq == 0 or seq == 4) else 1)
		_create_tile_zone("oppo:M%d" % (seq + 1), "", Vector3(ox, 0.012, -0.86), Color(0.52, 0.55, 0.46), 0)
		_create_tile_zone("oppo:S%d" % (seq + 1), "", Vector3(ox, 0.012, -1.68), Color(0.48, 0.52, 0.44), 2 if (seq == 0 or seq == 4) else 0)

	_create_tile_zone("shared:EMZ_L", "", Vector3(-0.84, 0.016, 0.0), Color(0.58, 0.60, 0.52), 3)
	_create_tile_zone("shared:EMZ_R", "", Vector3(0.84, 0.016, 0.0), Color(0.58, 0.60, 0.52), 3)
	_create_tile_zone("self:F", "场地", Vector3(-2.60, 0.014, 0.86), Color(0.36, 0.78, 0.58), 4)
	_create_tile_zone("oppo:F", "场地", Vector3(2.60, 0.014, -0.86), Color(0.28, 0.64, 0.46), 4)

	# MDPro3-proportioned spacing so BAN / GY / DECK / EX never overlap or clip!
	_create_well_zone("self:BAN", "0", Vector3(2.68, 0.02, 0.64), 0.24, Color(0.54, 0.56, 0.64), Color(0.06, 0.05, 0.10))
	_create_well_zone("self:GY", "0", Vector3(2.62, 0.02, 1.32), 0.27, Color(0.56, 0.58, 0.66), Color(0.05, 0.05, 0.09))
	_create_well_zone("oppo:BAN", "0", Vector3(-2.68, 0.02, -0.64), 0.24, Color(0.46, 0.48, 0.56), Color(0.06, 0.05, 0.10))
	_create_well_zone("oppo:GY", "0", Vector3(-2.62, 0.02, -1.32), 0.27, Color(0.48, 0.50, 0.58), Color(0.05, 0.05, 0.09))

	_create_deck_zone("self:EX", "15", Vector3(-2.62, 0.02, 2.14), -8.0)
	_create_deck_zone("self:DECK", "40", Vector3(2.62, 0.02, 2.14), 8.0)
	_create_deck_zone("oppo:DECK", "40", Vector3(-2.62, 0.02, -2.14), -8.0)
	_create_deck_zone("oppo:EX", "15", Vector3(2.62, 0.02, -2.14), 8.0)

	_self_deck_stack = _build_card_stack(_zone_nodes["self:DECK"]["root"], 0.18)
	_opp_deck_stack = _build_card_stack(_zone_nodes["oppo:DECK"]["root"], 0.18)
	_self_ex_stack = _build_card_stack(_zone_nodes["self:EX"]["root"], 0.10)
	_opp_ex_stack = _build_card_stack(_zone_nodes["oppo:EX"]["root"], 0.10)


func _create_tile_zone(zone_key: String, short_tag: String, pos: Vector3, base_tint: Color, emblem_kind: int) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	add_child(zroot)

	var frame_inst := MeshInstance3D.new()
	var tile_mesh := PlaneMesh.new()
	tile_mesh.size = Vector2(0.76, 0.76)
	frame_inst.mesh = tile_mesh
	frame_inst.material_override = _shared_zone_mat
	frame_inst.set_instance_shader_parameter("zone_tint", base_tint)
	frame_inst.set_instance_shader_parameter("highlight_mode", 0)
	frame_inst.set_instance_shader_parameter("emblem_kind", emblem_kind)
	zroot.add_child(frame_inst)
	_attach_zone_meta(zroot, zone_key, short_tag, frame_inst)


func _create_well_zone(zone_key: String, short_tag: String, pos: Vector3, radius: float, rim_col: Color, core_col: Color) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	add_child(zroot)

	var rim := MeshInstance3D.new()
	var oc := CylinderMesh.new()
	oc.top_radius = radius; oc.bottom_radius = radius * 1.12; oc.height = 0.11; oc.radial_segments = 12
	rim.mesh = oc; rim.position = Vector3(0, 0.055, 0)
	var rmat := StandardMaterial3D.new(); rmat.albedo_color = rim_col; rmat.roughness = 0.55
	rim.material_override = rmat; zroot.add_child(rim)

	var core := MeshInstance3D.new()
	var ic := CylinderMesh.new()
	ic.top_radius = radius * 0.72; ic.bottom_radius = radius * 0.72; ic.height = 0.12; ic.radial_segments = 20
	core.mesh = ic; core.position = Vector3(0, 0.058, 0)
	var cmat := StandardMaterial3D.new(); cmat.albedo_color = core_col; cmat.roughness = 0.25
	core.material_override = cmat; zroot.add_child(core)
	_attach_zone_meta(zroot, zone_key, short_tag, null, cmat)


func _create_deck_zone(zone_key: String, short_tag: String, pos: Vector3, yaw_deg: float) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	zroot.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	add_child(zroot)
	_attach_zone_meta(zroot, zone_key, short_tag, null)


func _build_card_stack(parent: Node3D, thickness: float) -> MeshInstance3D:
	var tray := MeshInstance3D.new()
	var tmesh := BoxMesh.new(); tmesh.size = Vector3(0.62, 0.06, 0.82)
	tray.mesh = tmesh; tray.position = Vector3(0, 0.03, 0)
	var tmat := StandardMaterial3D.new(); tmat.albedo_color = Color(0.54, 0.53, 0.46); tmat.roughness = 0.75
	tray.material_override = tmat; parent.add_child(tray)

	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new(); mesh.size = Vector3(0.50, thickness, 0.70)
	inst.mesh = mesh; inst.position = Vector3(0, 0.06 + thickness * 0.5, 0)
	var mat := StandardMaterial3D.new(); mat.albedo_texture = CardTextureCache.get_sleeve_texture(); mat.roughness = 0.42
	inst.material_override = mat; parent.add_child(inst)
	return inst


func _attach_zone_meta(zroot: Node3D, zone_key: String, short_tag: String, frame_inst: MeshInstance3D, well_mat: StandardMaterial3D = null) -> void:
	var area := Area3D.new()
	area.input_ray_pickable = true
	var col := CollisionShape3D.new()
	var box := BoxShape3D.new(); box.size = Vector3(0.76, 0.42, 0.78)
	col.shape = box; col.position = Vector3(0, 0.16, 0)
	area.add_child(col)
	area.input_event.connect(func(_cam: Node, ev: InputEvent, _p: Vector3, _n: Vector3, _idx: int) -> void:
		if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
			zone_clicked.emit(zone_key, _zone_nodes.get(zone_key, {}).get("card_data", {}))
	)
	area.mouse_entered.connect(func() -> void:
		var cd: Dictionary = _zone_nodes.get(zone_key, {}).get("card_data", {})
		if not cd.is_empty(): zone_hovered.emit(cd)
	)
	zroot.add_child(area)

	var lbl := Label3D.new()
	lbl.font = CardTextureCache.get_ui_font(true)
	lbl.text = short_tag; lbl.font_size = 24; lbl.pixel_size = 0.0044
	lbl.position = Vector3(0, 0.20, 0.34); lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	lbl.no_depth_test = true; lbl.outline_size = 8; lbl.outline_modulate = Color(0.02, 0.03, 0.06, 0.95)
	lbl.modulate = Color(0.95, 0.97, 1.0, 0.92)
	zroot.add_child(lbl)

	var card_root := Node3D.new(); card_root.name = "CardRoot"; zroot.add_child(card_root)
	_zone_nodes[zone_key] = {
		"root": zroot, "frame_inst": frame_inst, "well_mat": well_mat,
		"short_tag": short_tag, "label_3d": lbl, "card_root": card_root,
		"holo_sprite": null, "card_data": {}, "sig": "",
	}


func _collect_side_desired(side_prefix: String, side_data: Dictionary, chain_by_zone: Dictionary, out_map: Dictionary) -> void:
	for m in side_data.get("monsters", []):
		if m is Dictionary:
			var seq: int = int(m.get("sequence", 0))
			var zk: String = _resolve_monster_zone_key(side_prefix, seq)
			if _zone_nodes.has(zk):
				out_map[zk] = {"card": m, "is_monster": true, "is_opp": side_prefix == "oppo", "chain_idx": int(chain_by_zone.get("%s:M%d" % [side_prefix, seq + 1], 0))}
	for s in side_data.get("spells", []):
		if s is Dictionary:
			var seq: int = int(s.get("sequence", 0))
			var zk: String = ("%s:F" % side_prefix) if seq == 5 else ("%s:S%d" % [side_prefix, seq + 1])
			if _zone_nodes.has(zk):
				out_map[zk] = {"card": s, "is_monster": false, "is_opp": side_prefix == "oppo", "chain_idx": int(chain_by_zone.get("%s:S%d" % [side_prefix, seq + 1], 0))}


func _resolve_monster_zone_key(side_prefix: String, seq: int) -> String:
	if seq >= 0 and seq <= 4: return "%s:M%d" % [side_prefix, seq + 1]
	if side_prefix == "self": return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
	return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"


func _make_card_sig(c: Dictionary, chain_idx: int) -> String:
	return "%d|%s|%s|%d|%d|%d|%d" % [
		int(c.get("code", 0)), str(bool(c.get("is_hidden", false))), String(c.get("position", "")),
		int(c.get("attack", 0)), int(c.get("defense", 0)), int(c.get("overlay_count", 0)), chain_idx,
	]


func _clear_zone_visual(zone_key: String) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	slot["card_data"] = {}; slot["sig"] = ""; slot["holo_sprite"] = null
	for ch in (slot["card_root"] as Node3D).get_children(): ch.queue_free()
	var lbl: Label3D = slot["label_3d"]
	lbl.text = slot["short_tag"]; lbl.modulate = Color(0.85, 0.90, 0.98, 0.72)


func _sync_zone_card_visual(zone_key: String, card_data: Dictionary, is_monster_zone: bool, is_opponent: bool, chain_idx: int, animate_entrance: bool) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	slot["card_data"] = card_data; slot["holo_sprite"] = null
	var croot: Node3D = slot["card_root"]
	for ch in croot.get_children(): ch.queue_free()

	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) or code <= 0
	var pos_text: String = String(card_data.get("position", "")).to_lower()
	var is_face_down: bool = is_hidden or pos_text.contains("down")
	var is_defense: bool = pos_text.contains("def")
	var card_type: int = int(card_data.get("type", 0))
	var attribute: int = int(card_data.get("attribute", 0))
	var art_path: String = String(card_data.get("art_path", ""))
	var closeup_path: String = String(card_data.get("closeup_path", ""))

	var holder := Node3D.new(); croot.add_child(holder)
	var border_box := MeshInstance3D.new()
	var bmesh := BoxMesh.new(); bmesh.size = Vector3(0.54, 0.018, 0.74); border_box.mesh = bmesh
	var bmat := StandardMaterial3D.new()
	bmat.albedo_color = Color(0.84, 0.72, 0.40) if not is_face_down else Color(0.38, 0.44, 0.58)
	bmat.metallic = 0.42; bmat.roughness = 0.38; border_box.material_override = bmat; holder.add_child(border_box)

	var tex: Texture2D = CardTextureCache.get_sleeve_texture() if is_face_down else CardTextureCache.get_card_art(code, art_path, card_type, attribute)
	var tex_aspect: float = float(tex.get_width()) / maxf(1.0, float(tex.get_height())) if tex != null else 0.70

	if not is_face_down and tex_aspect >= 0.85:
		# MDPro3 1:1 square artwork: render crisp card-colored frame + unstretched 1:1 square artwork window!
		var frame_plane := MeshInstance3D.new()
		var fmesh := PlaneMesh.new(); fmesh.size = Vector2(0.50, 0.70); frame_plane.mesh = fmesh
		frame_plane.position = Vector3(0, 0.010, 0)
		var fmat := StandardMaterial3D.new()
		fmat.albedo_color = CardTextureCache.get_frame_color(card_type).darkened(0.18)
		fmat.roughness = 0.48
		frame_plane.material_override = fmat
		holder.add_child(frame_plane)

		var art_plane := MeshInstance3D.new()
		var amesh := PlaneMesh.new(); amesh.size = Vector2(0.45, 0.45); art_plane.mesh = amesh
		art_plane.position = Vector3(0, 0.013, -0.04)
		var amat := StandardMaterial3D.new(); amat.roughness = 0.34; amat.albedo_texture = tex
		art_plane.material_override = amat
		holder.add_child(art_plane)
	else:
		# Full portrait card scan (59:86) or card sleeve: preserve natural aspect cleanly
		var card_plane := MeshInstance3D.new()
		var pmesh := PlaneMesh.new(); pmesh.size = Vector2(0.50, 0.70); card_plane.mesh = pmesh
		card_plane.position = Vector3(0, 0.011, 0)
		var cmat := StandardMaterial3D.new(); cmat.roughness = 0.36; cmat.albedo_texture = tex
		card_plane.material_override = cmat; holder.add_child(card_plane)

	holder.position = Vector3(0, 0.022, 0)
	holder.rotation_degrees = Vector3(0, (180.0 if is_opponent else 0.0) + (90.0 if is_defense else 0.0), 0)

	var lbl: Label3D = slot["label_3d"]
	if is_monster_zone and not is_face_down:
		# Only spawn floating HD-2D cutout when a dedicated transparent closeup file exists (never stamp blurry circular blob over crisp card face!)
		if closeup_path != "" and FileAccess.file_exists(closeup_path):
			var holo := Sprite3D.new()
			holo.texture = CardTextureCache.get_closeup_sprite(code, closeup_path, art_path, card_type, attribute)
			holo.pixel_size = 0.62 / maxf(1.0, float(holo.texture.get_height()))
			holo.position = Vector3(0, 0.42, -0.04); holo.billboard = BaseMaterial3D.BILLBOARD_FIXED_Y
			holo.shaded = false; holo.alpha_cut = SpriteBase3D.ALPHA_CUT_DISCARD
			croot.add_child(holo); slot["holo_sprite"] = holo
			if animate_entrance:
				holo.scale = Vector3(0.15, 0.05, 0.15)
				create_tween().tween_property(holo, "scale", Vector3.ONE, 0.34).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		var atk: int = int(card_data.get("attack", 0))
		var def_val: int = int(card_data.get("defense", 0))
		var base_atk: int = int(card_data.get("base_attack", atk))
		var base_def: int = int(card_data.get("base_defense", def_val))
		var is_link: bool = (card_type & 0x4000000) != 0
		var ov: int = int(card_data.get("overlay_count", 0))
		var stat_str: String = ("ATK %d" % atk) if is_link else ("%d / %d" % [atk, def_val])
		if ov > 0:
			stat_str += " [X%d]" % ov
		lbl.text = stat_str
		# MDPro3 CardDescription color coding: cyan=buffed, red=debuffed, gold/cyan=normal
		if atk > base_atk or (not is_link and def_val > base_def):
			lbl.modulate = Color(0.32, 0.94, 1.0, 1.0)
		elif atk < base_atk or (not is_link and def_val < base_def):
			lbl.modulate = Color(1.0, 0.36, 0.32, 1.0)
		else:
			lbl.modulate = Color(0.56, 0.94, 1.0, 1.0) if is_defense else Color(1.0, 0.95, 0.62, 1.0)
	elif not is_face_down:
		lbl.text = String(card_data.get("name", "")).substr(0, 6); lbl.modulate = Color(0.66, 1.0, 0.88, 0.98)
	else:
		lbl.text = "SET"; lbl.modulate = Color(0.72, 0.78, 0.92, 0.85)

	if animate_entrance:
		var target_yaw: float = (180.0 if is_opponent else 0.0) + (90.0 if is_defense else 0.0)
		var lvl: int = int(card_data.get("level", 0))
		var is_heavy_mon: bool = is_monster_zone and not is_face_down and (lvl >= 7 or (card_type & 0x4000000) != 0 or (card_type & 0x40) != 0 or (card_type & 0x2000) != 0 or (card_type & 0x800000) != 0 or int(card_data.get("attack", 0)) >= 2500)
		if is_monster_zone and not is_face_down:
			# MDPro3 SequenceStrongSummon / SequenceNormalSummon: rise + tilt showcase -> beat pause -> dramatic slam!
			var hover_y := 1.25 if is_heavy_mon else 0.72
			var tilt_x := -30.0 if is_heavy_mon else -16.0
			holder.position = Vector3(0, hover_y, 0.35 if not is_opponent else -0.35)
			holder.rotation_degrees = Vector3(tilt_x, target_yaw, 0.0)
			holder.scale = Vector3(1.18, 1.18, 1.18) if is_heavy_mon else Vector3(1.06, 1.06, 1.06)
			var tw := create_tween()
			tw.tween_property(holder, "position:z", 0.0, 0.16 if is_heavy_mon else 0.12).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
			tw.tween_interval(0.14 if is_heavy_mon else 0.08)
			tw.set_parallel(true)
			tw.tween_property(holder, "position", Vector3(0, 0.022, 0), 0.13).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.tween_property(holder, "rotation_degrees", Vector3(0.0, target_yaw, 0.0), 0.13).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.tween_property(holder, "scale", Vector3.ONE, 0.13).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.chain().tween_callback(func() -> void:
				shake_adjacent_cards(zone_key, 2 if is_heavy_mon else 1)
			)
		else:
			holder.position = Vector3(0, 0.42, 0.25 if not is_opponent else -0.25)
			holder.scale = Vector3(0.45, 0.45, 0.45)
			var tw2 := create_tween(); tw2.set_parallel(true)
			tw2.tween_property(holder, "position", Vector3(0, 0.022, 0), 0.24).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			tw2.tween_property(holder, "scale", Vector3.ONE, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)

	if chain_idx > 0:
		var cl := Label3D.new()
		cl.font = CardTextureCache.get_ui_font(true)
		cl.text = "C%d" % chain_idx; cl.font_size = 32; cl.pixel_size = 0.0050
		cl.position = Vector3(0, 0.62, 0); cl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		cl.no_depth_test = true; cl.modulate = Color(1.0, 0.86, 0.24, 1.0); cl.outline_size = 9
		croot.add_child(cl)


func _update_deck_and_pile_badges(side_prefix: String, side_data: Dictionary) -> void:
	var deck_cnt: int = int(side_data.get("deck_count", 0))
	var gy_cnt: int = int(side_data.get("grave_count", 0))
	var ban_cnt: int = int(side_data.get("banished_count", 0))
	var ex_cnt: int = int(side_data.get("extra_count", 0))

	_set_pile_label("%s:DECK" % side_prefix, "卡组 %d" % deck_cnt, deck_cnt > 0)
	_set_pile_label("%s:GY" % side_prefix, "墓地 %d" % gy_cnt, gy_cnt > 0)
	_set_pile_label("%s:BAN" % side_prefix, "除外 %d" % ban_cnt, ban_cnt > 0)
	_set_pile_label("%s:EX" % side_prefix, "额外 %d" % ex_cnt, ex_cnt > 0)

	_set_well_glow("%s:GY" % side_prefix, gy_cnt > 0, Color(0.56, 0.34, 0.95))
	_set_well_glow("%s:BAN" % side_prefix, ban_cnt > 0, Color(0.92, 0.34, 0.62))

	# MDPro3 / YGOPro2 style: render top card of Graveyard and Banished right on top of the 3D well!
	_sync_pile_top_card("%s:GY" % side_prefix, side_data.get("graveyard", []))
	_sync_pile_top_card("%s:BAN" % side_prefix, side_data.get("banished", []))

	var stack_mesh: MeshInstance3D = _self_deck_stack if side_prefix == "self" else _opp_deck_stack
	if is_instance_valid(stack_mesh):
		stack_mesh.visible = deck_cnt > 0
		stack_mesh.scale = Vector3(1.0, clampf(float(deck_cnt) / 40.0, 0.15, 1.15), 1.0)
	var ex_mesh: MeshInstance3D = _self_ex_stack if side_prefix == "self" else _opp_ex_stack
	if is_instance_valid(ex_mesh):
		ex_mesh.visible = ex_cnt > 0


func _sync_pile_top_card(zone_key: String, cards: Array) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var slot: Dictionary = _zone_nodes[zone_key]
	var croot: Node3D = slot["card_root"]
	if cards.is_empty():
		if String(slot.get("sig", "")) != "":
			for ch in croot.get_children():
				ch.queue_free()
			slot["sig"] = ""
			slot["card_data"] = {}
		return

	var top_card: Dictionary = cards[cards.size() - 1] if cards[cards.size() - 1] is Dictionary else {}
	var code: int = int(top_card.get("code", 0))
	var is_hidden: bool = bool(top_card.get("is_hidden", false)) or code <= 0
	var sig := "%d:%d:%s" % [cards.size(), code, str(is_hidden)]
	if String(slot.get("sig", "")) == sig:
		slot["card_data"] = top_card
		return

	slot["sig"] = sig
	slot["card_data"] = top_card
	for ch in croot.get_children():
		ch.queue_free()

	var tex: Texture2D = CardTextureCache.get_sleeve_texture() if is_hidden else CardTextureCache.get_card_art(
		code, String(top_card.get("art_path", "")), int(top_card.get("type", 0)), int(top_card.get("attribute", 0))
	)
	var aspect: float = float(tex.get_width()) / maxf(1.0, float(tex.get_height())) if tex != null else 0.70
	var card_mesh := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(0.36, 0.012, 0.36) if aspect >= 0.85 else Vector3(0.34, 0.012, 0.48)
	card_mesh.mesh = box
	card_mesh.position = Vector3(0.0, 0.125, 0.0)
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = tex
	mat.roughness = 0.35
	card_mesh.material_override = mat
	croot.add_child(card_mesh)


func _set_well_glow(zone_key: String, has_cards: bool, glow_col: Color) -> void:
	if not _zone_nodes.has(zone_key): return
	var wmat: StandardMaterial3D = _zone_nodes[zone_key].get("well_mat", null)
	if wmat != null:
		wmat.emission_enabled = has_cards
		if has_cards: wmat.emission = glow_col; wmat.emission_energy_multiplier = 0.85


func _set_pile_label(zone_key: String, txt: String, active: bool) -> void:
	if not _zone_nodes.has(zone_key): return
	var lbl: Label3D = _zone_nodes[zone_key]["label_3d"]
	lbl.text = txt
	lbl.position = Vector3(0.0, 0.30, 0.0)
	lbl.modulate = Color(1.0, 0.94, 0.72, 0.98) if active else Color(0.75, 0.80, 0.90, 0.72)


func _rebuild_opponent_3d_hand(hand_count: int) -> void:
	for ch in _opp_hand_root.get_children(): ch.queue_free()
	var clamped: int = mini(hand_count, 12)
	if clamped <= 0: return
	var spacing: float = minf(0.34, 2.2 / float(maxi(1, clamped)))
	var start_x: float = -float(clamped - 1) * spacing * 0.5
	for i in range(clamped):
		var rel: float = float(i) - float(clamped - 1) * 0.5
		var card_back := MeshInstance3D.new()
		var q := BoxMesh.new(); q.size = Vector3(0.42, 0.60, 0.012); card_back.mesh = q
		card_back.position = Vector3(start_x + float(i) * spacing, 0.44, -2.46 - absf(rel) * 0.03)
		card_back.rotation_degrees = Vector3(24.0, 0.0, rel * -3.0)
		var mat := StandardMaterial3D.new(); mat.albedo_texture = CardTextureCache.get_sleeve_texture()
		card_back.material_override = mat; _opp_hand_root.add_child(card_back)


func _refresh_zone_frames() -> void:
	for zk in _zone_nodes.keys():
		var slot: Dictionary = _zone_nodes[zk]
		var hl: String = String(_zone_highlights.get(zk, ""))
		var inst: MeshInstance3D = slot.get("frame_inst", null)
		if inst != null:
			var mode_val: int = 1 if hl == "action" else (2 if hl == "select" else (3 if hl == "attack" else 0))
			inst.set_instance_shader_parameter("highlight_mode", mode_val)
		else:
			var wmat: StandardMaterial3D = slot.get("well_mat", null)
			if wmat != null and hl != "":
				wmat.emission_enabled = true; wmat.emission = Color(0.76, 0.98, 0.22); wmat.emission_energy_multiplier = 1.6
