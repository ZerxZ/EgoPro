extends Node3D
class_name DuelZoneGrid
## DuelZoneGrid — Manages the 28 OCG board slots, card visuals, deck stacks, opp 3D hand, and raycast picking.

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

const COL_X := [-1.72, -0.86, 0.0, 0.86, 1.72]
const ZONE_SHADER := preload("res://frontend/duel/duel_zone.gdshader")
const WELL_PORTAL_SHADER := preload("res://frontend/duel/shaders/duel_well_portal.gdshader")
const ACTIVATE_SHADER := preload("res://frontend/duel/shaders/duel_vfx_activate.gdshader")
const MONSTER_RELIEF_SHADER := preload("res://frontend/duel/shaders/duel_monster_relief.gdshader")

var _shared_zone_mat: ShaderMaterial
var _shared_tile_mesh: PlaneMesh
var _shared_mon_border_mesh: BoxMesh
var _shared_st_border_mesh: BoxMesh
var _shared_mon_card_plane: PlaneMesh
var _shared_st_card_plane: PlaneMesh
var _shared_mon_art_plane: PlaneMesh
var _shared_st_art_plane: PlaneMesh
var _shared_border_mat_up: StandardMaterial3D
var _shared_border_mat_down: StandardMaterial3D
var _shared_opp_hand_quad: QuadMesh
var _shared_opp_hand_mat: StandardMaterial3D
var _shared_link_arrow_mesh: BoxMesh
var _shared_link_arrow_mat: StandardMaterial3D
var _is_mobile: bool = false
var _zone_nodes: Dictionary = {}
var _zone_highlights: Dictionary = {}
var _active_reliefs: Array[Dictionary] = []
var _opp_hand_root: Node3D
var _self_deck_stack: Dictionary = {}
var _opp_deck_stack: Dictionary = {}
var _self_ex_stack: Dictionary = {}
var _opp_ex_stack: Dictionary = {}
var _last_opp_hand_count: int = -1
var _idle_clock: float = 0.0
var _monster_relief_enabled: bool = true
var _spine_3d_enabled: bool = true
var _active_spine_zones: Array[String] = []
var _recent_flight_zones: Dictionary = {} # zone_key -> expiry _idle_clock (suppresses duplicate drop entrance after card_move flight!)


func _ready() -> void:
	_is_mobile = OS.has_feature("mobile") or OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"
	_shared_zone_mat = ShaderMaterial.new()
	_shared_zone_mat.shader = ZONE_SHADER
	_init_shared_geometry()
	_opp_hand_root = Node3D.new()
	_opp_hand_root.name = "OpponentHand3D"
	add_child(_opp_hand_root)
	_build_all_zones()


func _init_shared_geometry() -> void:
	_shared_tile_mesh = PlaneMesh.new()
	_shared_tile_mesh.size = Vector2(0.79, 0.79)

	_shared_mon_border_mesh = BoxMesh.new()
	_shared_mon_border_mesh.size = Vector3(0.59, 0.018, 0.84)
	_shared_st_border_mesh = BoxMesh.new()
	_shared_st_border_mesh.size = Vector3(0.55, 0.018, 0.78)

	_shared_mon_card_plane = PlaneMesh.new()
	_shared_mon_card_plane.size = Vector2(0.56, 0.81)
	_shared_st_card_plane = PlaneMesh.new()
	_shared_st_card_plane.size = Vector2(0.52, 0.75)

	_shared_mon_art_plane = PlaneMesh.new()
	_shared_mon_art_plane.size = Vector2(0.50, 0.50)
	_shared_st_art_plane = PlaneMesh.new()
	_shared_st_art_plane.size = Vector2(0.46, 0.46)

	_shared_border_mat_up = StandardMaterial3D.new()
	_shared_border_mat_up.albedo_color = Color(0.84, 0.72, 0.40)
	_shared_border_mat_up.metallic = 0.42
	_shared_border_mat_up.roughness = 0.38

	_shared_border_mat_down = StandardMaterial3D.new()
	_shared_border_mat_down.albedo_color = Color(0.38, 0.44, 0.58)
	_shared_border_mat_down.metallic = 0.42
	_shared_border_mat_down.roughness = 0.38

	_shared_opp_hand_quad = QuadMesh.new()
	_shared_opp_hand_quad.size = Vector2(0.42, 0.61)
	_shared_opp_hand_mat = StandardMaterial3D.new()
	_shared_opp_hand_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_shared_opp_hand_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	_shared_opp_hand_mat.albedo_texture = CardTextureCache.get_opponent_sleeve_texture()

	_shared_link_arrow_mesh = BoxMesh.new()
	_shared_link_arrow_mesh.size = Vector3(0.085, 0.016, 0.085)
	_shared_link_arrow_mat = StandardMaterial3D.new()
	_shared_link_arrow_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_shared_link_arrow_mat.albedo_color = Color(1.0, 0.32, 0.22, 1.0)


func _process(delta: float) -> void:
	if not is_visible_in_tree():
		return
	_idle_clock += delta
	if not _monster_relief_enabled or _active_reliefs.is_empty():
		return

	var i := _active_reliefs.size() - 1
	while i >= 0:
		var entry: Dictionary = _active_reliefs[i]
		var holo_val: Variant = entry.get("holo", null)
		if not is_instance_valid(holo_val) or not (holo_val is Node3D):
			_active_reliefs.remove_at(i)
			i -= 1
			continue
		var holo := holo_val as Node3D
		var is_entering: bool = bool(holo.get_meta("entering", false))
		if is_entering:
			# 自愈兜底：若入场 Tween 意外中断超过 1.25 秒仍处于 scale≈0，强制恢复全尺寸避免浮雕永久隐身
			var started_at: float = float(holo.get_meta("enter_started_at", _idle_clock))
			if _idle_clock - started_at > 1.25:
				holo.set_meta("entering", false)
				holo.scale = Vector3.ONE
				if holo is MeshInstance3D and (holo as MeshInstance3D).material_override is ShaderMaterial:
					((holo as MeshInstance3D).material_override as ShaderMaterial).set_shader_parameter("reveal", 1.0)
				is_entering = false
		if not is_entering:
			if holo.scale.length_squared() < 0.05:
				holo.scale = Vector3.ONE
			# Authentic MDPro3 Ani_Closeup Loop.anim (5.0s cosine loop: glides smoothly in Y + Z!)
			var breath: float = 0.5 - 0.5 * cos(_idle_clock * 1.256637 + float(entry["phase_seed"]))
			var is_spine_node: bool = bool(entry.get("is_spine", false))
			holo.position.y = float(entry["base_y"]) + breath * (0.022 if is_spine_node else 0.042)
			holo.position.z = float(entry["base_z"]) + breath * (0.020 if is_spine_node else 0.082)
		i -= 1


func _remove_active_relief(zone_key: String) -> void:
	var i := _active_reliefs.size() - 1
	while i >= 0:
		var entry: Dictionary = _active_reliefs[i]
		var holo_val: Variant = entry.get("holo", null)
		if String(entry.get("zone_key", "")) == zone_key or not is_instance_valid(holo_val):
			_active_reliefs.remove_at(i)
		i -= 1
	_remove_active_spine(zone_key)


func _remove_active_spine(zone_key: String) -> void:
	var idx := _active_spine_zones.find(zone_key)
	if idx >= 0:
		_active_spine_zones.remove_at(idx)


func _count_active_spines(exclude_zone: String = "") -> int:
	var cnt := 0
	var i := _active_spine_zones.size() - 1
	while i >= 0:
		var zk: String = _active_spine_zones[i]
		var slot: Dictionary = _zone_nodes.get(zk, {})
		var sp: Variant = slot.get("spine_stage", null)
		if not is_instance_valid(sp):
			_active_spine_zones.remove_at(i)
		elif zk != exclude_zone:
			cnt += 1
		i -= 1
	return cnt


func set_monster_relief_enabled(enabled: bool) -> void:
	_monster_relief_enabled = enabled
	for zk in _zone_nodes.keys():
		var holo_val: Variant = _zone_nodes[zk].get("holo_sprite", null)
		if is_instance_valid(holo_val) and holo_val is Node3D:
			(holo_val as Node3D).visible = enabled
		var sp_val: Variant = _zone_nodes[zk].get("spine_stage", null)
		if is_instance_valid(sp_val) and sp_val is Node3D:
			var is_loaded: bool = bool(sp_val.call("is_loaded")) if sp_val.has_method("is_loaded") else true
			(sp_val as Node3D).visible = enabled and _spine_3d_enabled and is_loaded


func is_monster_relief_enabled() -> bool:
	return _monster_relief_enabled


func set_spine_3d_enabled(enabled: bool) -> void:
	if _spine_3d_enabled == enabled:
		return
	_spine_3d_enabled = enabled
	# Refresh occupied monster zones immediately so toggling in Settings reflects live on the 3D board
	for zk in _zone_nodes.keys():
		var zstr := String(zk)
		var is_mon := zstr.contains(":M") or zstr.begins_with("shared:")
		if not is_mon:
			continue
		var slot: Dictionary = _zone_nodes[zstr]
		var cd: Dictionary = slot.get("card_data", {})
		if cd.is_empty():
			continue
		var is_opp := zstr.begins_with("oppo:") or bool(cd.get("is_opponent", false))
		_sync_zone_card_visual(zstr, cd, true, is_opp, 0, false)


func is_spine_3d_enabled() -> bool:
	return _spine_3d_enabled


func trigger_spine_action(zone_key: String, action_kind: String) -> void:
	if zone_key == "" or not _zone_nodes.has(zone_key):
		return
	var sp_val: Variant = _zone_nodes[zone_key].get("spine_stage", null)
	if is_instance_valid(sp_val) and sp_val.has_method("play_action_pulse"):
		sp_val.call("play_action_pulse", action_kind)


func play_mdpro_summon_landing(
	zone_key: String,
	card_data: Dictionary,
	is_opponent: bool,
	is_heavy: bool = false,
	on_impact: Callable = Callable()
) -> float:
	## Authentic MDPro3 GameCard.SequenceStrongSummon / SequenceNormalSummon + ShowLabel + ResizeCloseup!
	## Stage 2 (right after CutinViewer): Card lifts toward the player, tilts back, pauses briefly, then SLAMS onto the board.
	## Only on exact impact do landing VFX, camera shake, adjacent-card shockwave hop, ATK/DEF badge, and 0->1 Closeup pop-in fire!
	if zone_key == "" or not _zone_nodes.has(zone_key) or card_data.is_empty():
		return 0.0

	var slot: Dictionary = _zone_nodes[zone_key]
	var existing: Dictionary = slot.get("card_data", {})
	var synth := card_data.duplicate()
	if not existing.is_empty() and int(existing.get("code", 0)) == int(synth.get("code", 0)):
		# 若同帧刚通过 deferred_board_payload 同步了权威站位/攻守/素材数，优先继承避免二次重建打断浮雕动画
		for k in ["position", "attack", "defense", "base_attack", "base_defense", "overlay_count", "art_path", "closeup_path"]:
			if existing.has(k) and str(existing.get(k, "")) != "":
				synth[k] = existing[k]
	var pos_str := String(synth.get("position", "")).to_lower()
	if pos_str == "" or pos_str.contains("down"):
		synth["position"] = "FaceUpAttack"
	synth["is_hidden"] = false

	_sync_zone_card_visual(zone_key, synth, true, is_opponent, 0, false)
	slot["sig"] = _make_card_sig(synth, 0)

	# 直接从 slot 取本次新建的节点引用（彻底避免同帧 queue_free 名称冲突误拿到即将销毁的旧 CardHolder！）
	var holder_val: Variant = slot.get("card_holder", null)
	var holder: Node3D = (holder_val as Node3D) if is_instance_valid(holder_val) and holder_val is Node3D else null
	var lbl: Label3D = slot["label_3d"]
	var star_val: Variant = slot.get("star_label", null)
	var star_lbl: Label3D = (star_val as Label3D) if is_instance_valid(star_val) and star_val is Label3D else null
	var relief_val: Variant = slot.get("holo_sprite", null)
	var relief: Node3D = (relief_val as Node3D) if is_instance_valid(relief_val) and relief_val is Node3D else null

	var is_monster_zone := zone_key.contains(":M") or zone_key.begins_with("shared:")
	var is_def := is_monster_zone and String(synth.get("position", "")).to_lower().contains("def")
	var target_yaw: float = (180.0 if is_opponent else 0.0) + (90.0 if is_def else 0.0)

	# Hide ATK/DEF, Level badge, and Closeup relief/Spine until exact board impact (matching MDPro3 MoveStartAction -> MoveEndAction -> ShowLabel)
	lbl.scale = Vector3.ZERO
	if is_instance_valid(star_lbl):
		star_lbl.scale = Vector3.ZERO
	if is_instance_valid(relief):
		relief.set_meta("entering", true)
		relief.set_meta("enter_started_at", _idle_clock)
		relief.scale = Vector3.ZERO
		if relief is MeshInstance3D and (relief as MeshInstance3D).material_override is ShaderMaterial:
			((relief as MeshInstance3D).material_override as ShaderMaterial).set_shader_parameter("reveal", 1.0)

	var rise_s := 0.24 if is_heavy else 0.18
	var hang_s := 0.14 if is_heavy else 0.08
	var slam_s := 0.14
	var total_drop := rise_s + hang_s + slam_s

	if is_instance_valid(holder):
		# Exact MDPro3 SequenceStrongSummon (y=1.45->2.25, pitch=-35°) vs SequenceNormalSummon (y=0.95->1.35, pitch=-15°)
		var start_y := 1.40 if is_heavy else 0.92
		var apex_y := 2.25 if is_heavy else 1.38
		var apex_pitch := -35.0 if is_heavy else -15.0
		var apex_scale := Vector3(1.16, 1.16, 1.16) if is_heavy else Vector3(1.06, 1.06, 1.06)

		holder.position = Vector3(0.0, start_y, 0.28 if not is_opponent else -0.28)
		holder.rotation_degrees = Vector3(0.0, target_yaw, 0.0)
		holder.scale = Vector3(0.92, 0.92, 0.92)

		var tw := create_tween()
		slot["landing_tween"] = tw
		# Phase 1: Lift toward camera & pitch back dramatically
		tw.set_parallel(true)
		tw.tween_property(holder, "position", Vector3(0.0, apex_y, 0.0), rise_s).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN_OUT)
		tw.tween_property(holder, "rotation_degrees", Vector3(apex_pitch, target_yaw, 0.0), rise_s).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN_OUT)
		tw.tween_property(holder, "scale", apex_scale, rise_s).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
		# Phase 2: Dramatic mid-air beat
		tw.chain().tween_interval(hang_s)
		# Phase 3: Violent 0.14s InQuart Slam onto the duel board!
		tw.chain().set_parallel(true)
		tw.tween_property(holder, "position", Vector3(0.0, 0.022, 0.0), slam_s).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
		tw.tween_property(holder, "rotation_degrees", Vector3(0.0, target_yaw, 0.0), slam_s).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
		tw.tween_property(holder, "scale", Vector3.ONE, slam_s).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
		# Phase 4: Exact Landing Impact!
		tw.chain().tween_callback(func() -> void:
			if on_impact.is_valid():
				on_impact.call()
			shake_adjacent_cards(zone_key, 2 if is_heavy else 1)
			# MDPro3 GameCard.ShowLabel() (0.20s InCubic scale 0 -> 1)
			if is_instance_valid(lbl):
				var ltw := lbl.create_tween()
				ltw.tween_property(lbl, "scale", Vector3.ONE, 0.20).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			if is_instance_valid(star_lbl):
				var stw := star_lbl.create_tween()
				stw.tween_property(star_lbl, "scale", Vector3.ONE, 0.20).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			# MDPro3 TextureManager.ResizeCloseup() (0.30s scale 0 -> full size!) + Spine summon pulse!
			if is_instance_valid(relief):
				var rtw := relief.create_tween()
				slot["relief_tween"] = rtw
				rtw.tween_property(relief, "scale", Vector3.ONE, 0.30).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
				rtw.tween_callback(relief.set_meta.bind("entering", false))
			trigger_spine_action(zone_key, "summon")
		)
	else:
		lbl.scale = Vector3.ONE
		if is_instance_valid(star_lbl):
			star_lbl.scale = Vector3.ONE
		if is_instance_valid(relief):
			relief.scale = Vector3.ONE
			relief.set_meta("entering", false)
		if on_impact.is_valid():
			on_impact.call()

	return total_drop + 0.24


func ensure_summon_card_visual(zone_key: String, card_data: Dictionary, is_opponent: bool, is_heavy: bool = false, _hold_duration: float = 1.05) -> void:
	play_mdpro_summon_landing(zone_key, card_data, is_opponent, is_heavy)


func play_summon_hero_showcase(zone_key: String, is_heavy: bool = false, hold_duration: float = 1.05) -> void:
	## Heroic Master Duel monster emergence during camera close-up:
	## The 3D monster relief bursts upward out of the card facing the low-angle close-up camera, holds in glory, then settles to tabletop hover!
	if not _zone_nodes.has(zone_key):
		return
	var slot: Dictionary = _zone_nodes[zone_key]
	var relief_val: Variant = slot.get("holo_sprite", null)
	if not is_instance_valid(relief_val) or not (relief_val is Node3D):
		return
	var relief := relief_val as Node3D
	var is_mesh_relief := relief is MeshInstance3D and (relief as MeshInstance3D).material_override is ShaderMaterial
	if relief.has_meta("hero_tween"):
		var old_tw = relief.get_meta("hero_tween")
		if old_tw is Tween and (old_tw as Tween).is_valid():
			(old_tw as Tween).kill()

	var mat: ShaderMaterial = ((relief as MeshInstance3D).material_override as ShaderMaterial) if is_mesh_relief else null
	var base_y: float = float(slot.get("holo_base_y", 0.38))
	var settle_pitch: float = -48.0 if is_mesh_relief else -28.0
	var hero_y: float = base_y + (0.30 if is_heavy else 0.22)
	var hero_scale: Vector3 = Vector3(1.26, 1.26, 1.26) if is_heavy else Vector3(1.16, 1.16, 1.16)
	var rise_s := 0.34 if is_heavy else 0.28
	var settle_s := 0.30
	var hold_s := clampf(hold_duration - rise_s - settle_s - 0.06, 0.22, 0.95)

	relief.set_meta("entering", true)
	relief.set_meta("enter_started_at", _idle_clock)
	relief.position.y = base_y - (0.24 if is_mesh_relief else 0.08)
	relief.rotation_degrees = Vector3(-12.0, 0.0, 0.0)
	relief.scale = Vector3(0.45, 0.16, 0.45)
	if mat != null:
		mat.set_shader_parameter("reveal", 0.0)
	trigger_spine_action(zone_key, "summon")

	var tw := relief.create_tween()
	relief.set_meta("hero_tween", tw)
	tw.tween_interval(0.06)
	# Phase 1: Dramatic upright emergence facing the close-up camera + holographic scanline reveal!
	tw.set_parallel(true)
	if mat != null:
		tw.tween_method(func(v: float) -> void:
			mat.set_shader_parameter("reveal", v)
		, 0.0, 1.0, rise_s)
	tw.tween_property(relief, "position:y", hero_y, rise_s).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(relief, "scale", hero_scale, rise_s).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(relief, "rotation_degrees:x", -18.0, rise_s).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	# Phase 2: Slow heroic float upward during the close-up & nameplate hold beat
	tw.chain().tween_property(relief, "position:y", hero_y + 0.055, hold_s).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	# Phase 3: Gracefully settle back to tabletop hover pose as the camera glides back to overview
	tw.chain().set_parallel(true)
	tw.tween_property(relief, "position:y", base_y, settle_s).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	tw.tween_property(relief, "scale", Vector3.ONE, settle_s).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	tw.tween_property(relief, "rotation_degrees:x", settle_pitch, settle_s).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	tw.chain().tween_callback(relief.set_meta.bind("entering", false))


func replay_monster_relief_emergence(zone_key: String) -> void:
	play_summon_hero_showcase(zone_key, false, 0.96)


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
	if _zone_nodes.has(zone_key):
		var cd: Variant = _zone_nodes[zone_key].get("card_data", {})
		if cd is Dictionary:
			return cd as Dictionary
	return {}


func play_pos_change_anim(zone_key: String, flipped: bool, is_defense: bool, is_opponent: bool) -> void:
	## Smooth in-place flip & attack/defense rotation tween (eliminates abrupt destroy-recreate snapping!)
	if not _zone_nodes.has(zone_key):
		return
	var slot: Dictionary = _zone_nodes[zone_key]
	var holder_val: Variant = slot.get("card_holder", null)
	if not is_instance_valid(holder_val) or not (holder_val is Node3D):
		return
	var holder := holder_val as Node3D
	var is_monster_zone := zone_key.contains(":M") or zone_key.begins_with("shared:")
	var target_yaw: float = (180.0 if is_opponent else 0.0) + (90.0 if (is_monster_zone and is_defense) else 0.0)

	var sp_val: Variant = slot.get("spine_stage", null)
	if is_instance_valid(sp_val) and sp_val.has_method("set_defense_stance"):
		sp_val.call("set_defense_stance", is_monster_zone and is_defense)

	var tw := holder.create_tween()
	if flipped:
		tw.set_parallel(true)
		tw.tween_property(holder, "position:y", 0.24, 0.11).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		tw.tween_property(holder, "scale:x", 0.06, 0.11).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		tw.chain().set_parallel(true)
		tw.tween_property(holder, "rotation_degrees:y", target_yaw, 0.12).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		tw.tween_property(holder, "scale:x", 1.0, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		tw.tween_property(holder, "position:y", 0.022, 0.12).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	else:
		tw.set_parallel(true)
		tw.tween_property(holder, "position:y", 0.14, 0.09).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		tw.tween_property(holder, "rotation_degrees:y", target_yaw, 0.18).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		tw.chain().tween_property(holder, "position:y", 0.022, 0.09).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)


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

	trigger_spine_action(zone_key, "attack")
	if target_zone != "":
		trigger_spine_action(target_zone, "hit")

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


func mark_zone_flight_arriving(zone_key: String, ttl: float = 0.95) -> void:
	if zone_key != "":
		_recent_flight_zones[zone_key] = _idle_clock + ttl


func _consume_recent_flight(zone_key: String) -> bool:
	if not _recent_flight_zones.has(zone_key):
		return false
	var exp_t: float = float(_recent_flight_zones[zone_key])
	_recent_flight_zones.erase(zone_key)
	return exp_t >= _idle_clock


func apply_snapshot(snapshot: Dictionary) -> void:
	var self_side: Dictionary = snapshot.get("self", {})
	var opp_side: Dictionary = snapshot.get("opponent", {})
	var chains: Array = snapshot.get("chain", [])

	var chain_by_zone: Dictionary = {}
	var chain_by_code: Dictionary = {}
	for item in chains:
		if item is Dictionary:
			var side_prefix := "self" if String(item.get("side", "")) == "self" else "oppo"
			var cidx: int = int(item.get("chain_index", 1))
			var exact_zk: String = String(item.get("zone_key", ""))
			if exact_zk != "":
				chain_by_zone[exact_zk] = cidx
			var loc: String = String(item.get("location", ""))
			if loc != "":
				chain_by_zone["%s:%s" % [side_prefix, loc]] = cidx
				var norm_zk: String = _normalize_chain_zone_key(side_prefix, loc)
				if norm_zk != "":
					chain_by_zone[norm_zk] = cidx
			var ccode: int = int(item.get("card_code", 0))
			if ccode > 0:
				chain_by_code["%s:%d" % [side_prefix, ccode]] = cidx

	var desired_cards: Dictionary = {}
	_collect_side_desired("self", self_side, chain_by_zone, chain_by_code, desired_cards)
	_collect_side_desired("oppo", opp_side, chain_by_zone, chain_by_code, desired_cards)

	for zk in _zone_nodes.keys():
		if zk.ends_with(":DECK") or zk.ends_with(":GY") or zk.ends_with(":BAN") or zk.ends_with(":EX"):
			continue
		var slot: Dictionary = _zone_nodes[zk]
		if desired_cards.has(zk):
			var info: Dictionary = desired_cards[zk]
			var cdata: Dictionary = info["card"]
			var sig: String = _make_card_sig(cdata, int(info["chain_idx"]))
			if String(slot.get("sig", "")) != sig:
				var was_empty: bool = String(slot.get("sig", "")) == ""
				var had_flight: bool = _consume_recent_flight(zk) if was_empty else false
				_sync_zone_card_visual(zk, cdata, bool(info["is_monster"]), bool(info["is_opp"]), int(info["chain_idx"]), was_empty and not had_flight)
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
	# Exact MDPro3 GameCard.cs proportions (scale 0.10): 5 main cols + EMZ + Field + GY/BAN wells + 18° angled corner Deck/Extra
	for seq in range(5):
		var sx: float = COL_X[seq]
		var ox: float = COL_X[4 - seq]
		_create_tile_zone("self:M%d" % (seq + 1), "", Vector3(sx, 0.012, 0.94), Color(0.42, 0.41, 0.34), 0)
		_create_tile_zone("self:S%d" % (seq + 1), "", Vector3(sx, 0.012, 1.78), Color(0.38, 0.40, 0.36), 2 if (seq == 0 or seq == 4) else 1)
		_create_tile_zone("oppo:M%d" % (seq + 1), "", Vector3(ox, 0.012, -0.94), Color(0.38, 0.38, 0.33), 0)
		_create_tile_zone("oppo:S%d" % (seq + 1), "", Vector3(ox, 0.012, -1.78), Color(0.35, 0.36, 0.32), 2 if (seq == 0 or seq == 4) else 1)

	_create_tile_zone("shared:EMZ_L", "", Vector3(-0.86, 0.014, 0.0), Color(0.44, 0.43, 0.36), 3)
	_create_tile_zone("shared:EMZ_R", "", Vector3(0.86, 0.014, 0.0), Color(0.44, 0.43, 0.36), 3)
	_create_tile_zone("self:F", "场地", Vector3(-2.50, 0.014, 0.94), Color(0.32, 0.56, 0.44), 4)
	_create_tile_zone("oppo:F", "场地", Vector3(2.50, 0.014, -0.94), Color(0.28, 0.48, 0.38), 4)

	# Master Duel stepped circular Graveyard (sapphire ring) & Banished (magenta-purple ring) wells leaving Z=0 flanks open for Phase Orb & Timer!
	_create_well_zone("self:BAN", "0", Vector3(2.74, 0.02, 0.72), 0.25, Color(0.68, 0.24, 0.74), Color(0.08, 0.04, 0.12))
	_create_well_zone("self:GY", "0", Vector3(2.58, 0.02, 1.40), 0.28, Color(0.22, 0.52, 0.94), Color(0.04, 0.06, 0.12))
	_create_well_zone("oppo:BAN", "0", Vector3(-2.74, 0.02, -0.72), 0.25, Color(0.62, 0.22, 0.68), Color(0.08, 0.04, 0.12))
	_create_well_zone("oppo:GY", "0", Vector3(-2.58, 0.02, -1.40), 0.28, Color(0.20, 0.48, 0.88), Color(0.04, 0.06, 0.12))

	# True 180° mirrored outer-corner 18° angled Deck & Extra Deck stacks (exact Master Duel symmetry!)
	_create_deck_zone("self:EX", "15", Vector3(-2.74, 0.02, 2.22), -18.0)
	_create_deck_zone("self:DECK", "40", Vector3(2.74, 0.02, 2.22), 18.0)
	_create_deck_zone("oppo:DECK", "40", Vector3(-2.74, 0.02, -2.22), 198.0)
	_create_deck_zone("oppo:EX", "15", Vector3(2.74, 0.02, -2.22), 162.0)

	_self_deck_stack = _build_card_stack(_zone_nodes["self:DECK"]["root"], 0.18, false)
	_opp_deck_stack = _build_card_stack(_zone_nodes["oppo:DECK"]["root"], 0.18, true)
	_self_ex_stack = _build_card_stack(_zone_nodes["self:EX"]["root"], 0.10, false)
	_opp_ex_stack = _build_card_stack(_zone_nodes["oppo:EX"]["root"], 0.10, true)


func _create_tile_zone(zone_key: String, short_tag: String, pos: Vector3, base_tint: Color, emblem_kind: int) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	add_child(zroot)

	var frame_inst := MeshInstance3D.new()
	frame_inst.mesh = _shared_tile_mesh
	frame_inst.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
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
	oc.top_radius = radius; oc.bottom_radius = radius * 1.12; oc.height = 0.08; oc.radial_segments = 24
	rim.mesh = oc; rim.position = Vector3(0, 0.04, 0)
	var rmat := StandardMaterial3D.new()
	rmat.albedo_color = rim_col
	rmat.emission_enabled = true
	rmat.emission = rim_col
	rmat.emission_energy_multiplier = 0.45
	rmat.roughness = 0.42
	rmat.metallic = 0.35
	rim.material_override = rmat; zroot.add_child(rim)

	var core := MeshInstance3D.new()
	var ic := CylinderMesh.new()
	ic.top_radius = radius * 0.78; ic.bottom_radius = radius * 0.78; ic.height = 0.082; ic.radial_segments = 24
	core.mesh = ic; core.position = Vector3(0, 0.041, 0)
	var cmat := StandardMaterial3D.new(); cmat.albedo_color = core_col; cmat.roughness = 0.35
	core.material_override = cmat; zroot.add_child(core)

	# Rotating GPU-shader circular dimensional portal vortex seated cleanly inside the stepped rim
	var portal := MeshInstance3D.new()
	var pplane := PlaneMesh.new()
	pplane.size = Vector2(radius * 1.56, radius * 1.56)
	portal.mesh = pplane
	portal.position = Vector3(0.0, 0.085, 0.0)
	var wmat := ShaderMaterial.new()
	wmat.shader = WELL_PORTAL_SHADER
	wmat.set_shader_parameter("portal_color", rim_col)
	wmat.set_shader_parameter("activity", 0.24)
	portal.material_override = wmat
	zroot.add_child(portal)

	# GPU-shader pulsing actionable glow halo (lights up unmistakably whenever GY / BAN has playable cards!)
	var halo := MeshInstance3D.new()
	var hplane := PlaneMesh.new()
	hplane.size = Vector2(radius * 3.85, radius * 3.85)
	halo.mesh = hplane
	halo.position = Vector3(0.0, 0.094, 0.0)
	var hmat := ShaderMaterial.new()
	hmat.shader = ACTIVATE_SHADER
	hmat.set_shader_parameter("color_primary", rim_col.lightened(0.28))
	hmat.set_shader_parameter("color_accent", Color(1.0, 0.90, 0.30))
	hmat.set_shader_parameter("progress", 0.5)
	hmat.set_shader_parameter("effect_mode", 4)
	halo.material_override = hmat
	halo.visible = false
	zroot.add_child(halo)

	_attach_zone_meta(zroot, zone_key, short_tag, null, wmat, rim_col, rmat, halo, hmat)


func _create_deck_zone(zone_key: String, short_tag: String, pos: Vector3, yaw_deg: float) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	zroot.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	add_child(zroot)

	# GPU-shader actionable glow aura hugging the angled Extra Deck / Main Deck stack!
	var halo := MeshInstance3D.new()
	var hplane := PlaneMesh.new()
	hplane.size = Vector2(1.26, 1.26)
	halo.mesh = hplane
	halo.position = Vector3(0.0, 0.028, 0.0)
	var hmat := ShaderMaterial.new()
	hmat.shader = ACTIVATE_SHADER
	hmat.set_shader_parameter("color_primary", Color(0.24, 0.92, 1.0))
	hmat.set_shader_parameter("color_accent", Color(1.0, 0.88, 0.28))
	hmat.set_shader_parameter("progress", 0.5)
	hmat.set_shader_parameter("effect_mode", 3)
	halo.material_override = hmat
	halo.visible = false
	zroot.add_child(halo)

	_attach_zone_meta(zroot, zone_key, short_tag, null, null, Color(0.24, 0.92, 1.0), null, halo, hmat)


func refresh_sleeve_textures() -> void:
	var self_tex := CardTextureCache.get_sleeve_texture()
	var opp_tex := CardTextureCache.get_opponent_sleeve_texture()
	for st in [_self_deck_stack, _self_ex_stack]:
		var top_m: MeshInstance3D = st.get("top", null)
		if is_instance_valid(top_m) and top_m.material_override is StandardMaterial3D:
			(top_m.material_override as StandardMaterial3D).albedo_texture = self_tex
	for st in [_opp_deck_stack, _opp_ex_stack]:
		var top_m: MeshInstance3D = st.get("top", null)
		if is_instance_valid(top_m) and top_m.material_override is StandardMaterial3D:
			(top_m.material_override as StandardMaterial3D).albedo_texture = opp_tex
	if _shared_opp_hand_mat != null:
		_shared_opp_hand_mat.albedo_texture = opp_tex
	if _last_opp_hand_count > 0:
		_rebuild_opponent_3d_hand(_last_opp_hand_count)


func _build_card_stack(parent: Node3D, thickness: float, is_opponent: bool = false) -> Dictionary:
	# Exact 59:86 (0.691) card proportion matching YGOPro cover.jpg (400x580) & MDPro3 sleeves!
	var tray := MeshInstance3D.new()
	var tmesh := BoxMesh.new(); tmesh.size = Vector3(0.64, 0.020, 0.89)
	tray.mesh = tmesh; tray.position = Vector3(0, 0.010, 0)
	var tmat := StandardMaterial3D.new(); tmat.albedo_color = Color(0.14, 0.17, 0.24); tmat.roughness = 0.62; tmat.metallic = 0.25
	tray.material_override = tmat; parent.add_child(tray)

	# Clean paper-edge stack body (never stretches cover image onto the 4 vertical side walls!)
	var body := MeshInstance3D.new()
	var bmesh := BoxMesh.new(); bmesh.size = Vector3(0.556, thickness, 0.806)
	body.mesh = bmesh; body.position = Vector3(0, 0.020 + thickness * 0.5, 0)
	var bmat := StandardMaterial3D.new()
	bmat.albedo_color = Color(0.84, 0.82, 0.77)
	bmat.roughness = 0.78
	body.material_override = bmat; parent.add_child(body)

	# Dedicated unshaded top PlaneMesh with exact 0.56 x 0.81 portrait UV so cover art renders 100% uncropped & unstretched!
	var top := MeshInstance3D.new()
	var pmesh := PlaneMesh.new(); pmesh.size = Vector2(0.56, 0.81)
	top.mesh = pmesh; top.position = Vector3(0, 0.020 + thickness + 0.002, 0)
	var pmat := StandardMaterial3D.new()
	pmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	pmat.albedo_color = Color(0.96, 0.96, 0.98, 1.0)
	pmat.albedo_texture = CardTextureCache.get_opponent_sleeve_texture() if is_opponent else CardTextureCache.get_sleeve_texture()
	top.material_override = pmat; parent.add_child(top)

	# Dedicated top shader glow outline tracking the stack height so Extra Deck lights up crisply on top too!
	var top_halo := MeshInstance3D.new()
	var thplane := PlaneMesh.new(); thplane.size = Vector2(1.08, 1.08)
	top_halo.mesh = thplane; top_halo.position = Vector3(0, 0.020 + thickness + 0.008, 0)
	var thmat := ShaderMaterial.new()
	thmat.shader = ACTIVATE_SHADER
	thmat.set_shader_parameter("color_primary", Color(0.26, 0.94, 1.0))
	thmat.set_shader_parameter("color_accent", Color(1.0, 0.88, 0.28))
	thmat.set_shader_parameter("progress", 0.5)
	thmat.set_shader_parameter("effect_mode", 3)
	top_halo.material_override = thmat
	top_halo.visible = false
	parent.add_child(top_halo)

	return {"tray_mat": tmat, "body": body, "top": top, "top_halo": top_halo, "top_halo_mat": thmat, "base_thickness": thickness}


func _attach_zone_meta(
	zroot: Node3D,
	zone_key: String,
	short_tag: String,
	frame_inst: MeshInstance3D,
	well_mat: ShaderMaterial = null,
	well_base_color: Color = Color(0.22, 0.56, 1.0),
	well_rim_mat: StandardMaterial3D = null,
	action_halo: MeshInstance3D = null,
	action_halo_mat: ShaderMaterial = null
) -> void:
	# 移动端纯数学 pick_zone() 负责所有区域拾取，跳过 28 个 Area3D / CollisionShape3D 物理节点以彻底省下 Jolt 物理开销
	if not _is_mobile:
		var area := Area3D.new()
		area.monitoring = false
		area.monitorable = false
		area.input_ray_pickable = true
		var col := CollisionShape3D.new()
		var box := BoxShape3D.new(); box.size = Vector3(0.76, 0.42, 0.78)
		col.shape = box; col.position = Vector3(0, 0.16, 0)
		area.add_child(col)
		area.input_event.connect(_on_zone_area_input_event.bind(zone_key))
		area.mouse_entered.connect(_on_zone_area_mouse_entered.bind(zone_key))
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
		"well_base_color": well_base_color, "well_activity": 0.24, "well_rim_mat": well_rim_mat,
		"action_halo": action_halo, "action_halo_mat": action_halo_mat,
		"short_tag": short_tag, "label_3d": lbl, "card_root": card_root,
		"holo_sprite": null, "card_data": {}, "sig": "",
	}


func _normalize_chain_zone_key(side_prefix: String, loc: String) -> String:
	var raw := loc.strip_edges()
	if raw.begins_with("MonsterZone[") and raw.ends_with("]"):
		var seq := int(raw.substr(12, raw.length() - 13))
		return _resolve_monster_zone_key(side_prefix, seq)
	if raw.begins_with("SpellZone[") and raw.ends_with("]"):
		var seq := int(raw.substr(10, raw.length() - 11))
		return ("%s:F" % side_prefix) if seq == 5 else ("%s:S%d" % [side_prefix, clampi(seq + 1, 1, 5)])
	if raw == "FieldZone" or raw == "F" or raw == "S6":
		return "%s:F" % side_prefix
	if raw.begins_with("M") or raw.begins_with("S"):
		return "%s:%s" % [side_prefix, raw]
	return ""


func _collect_side_desired(side_prefix: String, side_data: Dictionary, chain_by_zone: Dictionary, chain_by_code: Dictionary, out_map: Dictionary) -> void:
	for m in side_data.get("monsters", []):
		if m is Dictionary:
			var seq: int = int(m.get("sequence", 0))
			var zk: String = _resolve_monster_zone_key(side_prefix, seq)
			if _zone_nodes.has(zk):
				var cidx: int = int(chain_by_zone.get(zk, chain_by_zone.get("%s:M%d" % [side_prefix, seq + 1], 0)))
				if cidx <= 0:
					cidx = int(chain_by_code.get("%s:%d" % [side_prefix, int(m.get("code", 0))], 0))
				out_map[zk] = {"card": m, "is_monster": true, "is_opp": side_prefix == "oppo", "chain_idx": cidx}
	for s in side_data.get("spells", []):
		if s is Dictionary:
			var seq: int = int(s.get("sequence", 0))
			var zk: String = ("%s:F" % side_prefix) if seq == 5 else ("%s:S%d" % [side_prefix, seq + 1])
			if _zone_nodes.has(zk):
				var cidx: int = int(chain_by_zone.get(zk, chain_by_zone.get("%s:S%d" % [side_prefix, seq + 1], 0)))
				if cidx <= 0:
					cidx = int(chain_by_code.get("%s:%d" % [side_prefix, int(s.get("code", 0))], 0))
				out_map[zk] = {"card": s, "is_monster": false, "is_opp": side_prefix == "oppo", "chain_idx": cidx}


func _resolve_monster_zone_key(side_prefix: String, seq: int) -> String:
	if seq >= 0 and seq <= 4: return "%s:M%d" % [side_prefix, seq + 1]
	if side_prefix == "self": return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
	return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"


func _make_card_sig(c: Dictionary, chain_idx: int) -> String:
	return "%d|%s|%s|%d|%d|%d|%d|%s|%d|%d|%d|%d" % [
		int(c.get("code", 0)), str(bool(c.get("is_hidden", false))), String(c.get("position", "")),
		int(c.get("attack", 0)), int(c.get("defense", 0)), int(c.get("overlay_count", 0)), chain_idx,
		str(bool(c.get("is_disabled", false))), int(c.get("counter_total", 0)),
		int(c.get("level", 0)), int(c.get("l_scale", 0)), int(c.get("link_marker", 0)),
	]


func _kill_slot_tweens(slot: Dictionary) -> void:
	for k in ["landing_tween", "relief_tween"]:
		var tw = slot.get(k, null)
		if tw is Tween and (tw as Tween).is_valid():
			(tw as Tween).kill()
		slot[k] = null


func _on_zone_area_input_event(_cam: Node, ev: InputEvent, _p: Vector3, _n: Vector3, _idx: int, zone_key: String) -> void:
	if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
		zone_clicked.emit(zone_key, get_zone_card_data(zone_key))


func _on_zone_area_mouse_entered(zone_key: String) -> void:
	var cd := get_zone_card_data(zone_key)
	if not cd.is_empty():
		zone_hovered.emit(cd)


func _clear_zone_visual(zone_key: String) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	_kill_slot_tweens(slot)
	_remove_active_relief(zone_key)
	slot["card_data"] = {}; slot["sig"] = ""; slot["holo_sprite"] = null; slot["spine_stage"] = null
	slot["card_holder"] = null; slot["star_label"] = null
	var croot: Node3D = slot["card_root"]
	for ch in croot.get_children():
		croot.remove_child(ch)
		ch.queue_free()
	var lbl: Label3D = slot["label_3d"]
	lbl.scale = Vector3.ONE
	lbl.text = slot["short_tag"]; lbl.modulate = Color(0.85, 0.90, 0.98, 0.72)


func _sync_zone_card_visual(zone_key: String, card_data: Dictionary, is_monster_zone: bool, is_opponent: bool, chain_idx: int, animate_entrance: bool) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	_kill_slot_tweens(slot)
	_remove_active_relief(zone_key)
	slot["card_data"] = card_data; slot["holo_sprite"] = null; slot["spine_stage"] = null
	slot["card_holder"] = null; slot["star_label"] = null
	var croot: Node3D = slot["card_root"]
	# 立即 remove_child 再 queue_free，杜绝同帧二次重建时新旧 CardHolder / StarLabel 名称冲突导致浮雕 Tween 绑定到已销毁节点！
	for ch in croot.get_children():
		croot.remove_child(ch)
		ch.queue_free()

	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) or code <= 0
	var pos_text: String = String(card_data.get("position", "")).to_lower()
	var is_face_down: bool = is_hidden or pos_text.contains("down")
	# 铁律：OCG 中只有怪兽区 (M1-M5 / EMZ) 存在守备横置 90°；魔陷区 (S1-S5) 与场地区 (F) 无论表侧还是里侧盖放均始终竖直摆放！
	var is_defense: bool = is_monster_zone and pos_text.contains("def")
	var card_type: int = int(card_data.get("type", 0))
	var attribute: int = int(card_data.get("attribute", 0))
	var art_path: String = String(card_data.get("art_path", ""))

	var holder := Node3D.new()
	holder.name = "CardHolder"
	croot.add_child(holder)
	slot["card_holder"] = holder
	# 魔陷区/场地区卡片略紧凑 (0.55 x 0.78)，竖直放入 0.79x0.79 格子内严丝合缝，绝不越界挡住怪兽区
	var border_box := MeshInstance3D.new()
	border_box.mesh = _shared_mon_border_mesh if is_monster_zone else _shared_st_border_mesh
	border_box.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if _is_mobile else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	border_box.material_override = _shared_border_mat_down if is_face_down else _shared_border_mat_up
	holder.add_child(border_box)

	var sleeve_tex: Texture2D = CardTextureCache.get_opponent_sleeve_texture() if is_opponent else CardTextureCache.get_sleeve_texture()
	var tex: Texture2D = sleeve_tex if is_face_down else CardTextureCache.get_card_art(code, art_path, card_type, attribute)
	var tex_aspect: float = float(tex.get_width()) / maxf(1.0, float(tex.get_height())) if tex != null else 0.69
	var self_peek_art: Texture2D = CardTextureCache.get_card_art(code, art_path, card_type, attribute) if (is_face_down and not is_opponent and code > 0) else null

	if not is_face_down and tex_aspect >= 0.85:
		# MDPro3 1:1 square artwork: crisp unshaded card frame + unstretched 1:1 artwork (never blows out under directional light!)
		var frame_plane := MeshInstance3D.new()
		frame_plane.mesh = _shared_mon_card_plane if is_monster_zone else _shared_st_card_plane
		frame_plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		frame_plane.position = Vector3(0, 0.010, 0)
		var fmat := StandardMaterial3D.new()
		fmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		fmat.albedo_color = CardTextureCache.get_frame_color(card_type).darkened(0.14)
		frame_plane.material_override = fmat
		holder.add_child(frame_plane)

		var art_plane := MeshInstance3D.new()
		art_plane.mesh = _shared_mon_art_plane if is_monster_zone else _shared_st_art_plane
		art_plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		art_plane.position = Vector3(0, 0.013, -0.04)
		var amat := StandardMaterial3D.new()
		amat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		amat.albedo_color = Color(0.95, 0.95, 0.97, 1.0)
		amat.albedo_texture = tex
		art_plane.material_override = amat
		holder.add_child(art_plane)
	else:
		# Full portrait card scan (59:86 = 0.69) or card sleeve: unshaded true-color presentation
		var card_plane := MeshInstance3D.new()
		card_plane.mesh = _shared_mon_card_plane if is_monster_zone else _shared_st_card_plane
		card_plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		card_plane.position = Vector3(0, 0.011, 0)
		var cmat := StandardMaterial3D.new()
		cmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		cmat.albedo_color = Color(0.62, 0.66, 0.78, 1.0) if self_peek_art != null else Color(0.95, 0.95, 0.97, 1.0)
		cmat.albedo_texture = tex
		card_plane.material_override = cmat; holder.add_child(card_plane)

		# P1: Own face-down translucent card art peek (strictly self-only; opponent face-downs stay 100% hidden!)
		if self_peek_art != null:
			var peek_plane := MeshInstance3D.new()
			peek_plane.mesh = _shared_mon_art_plane if is_monster_zone else _shared_st_art_plane
			peek_plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			peek_plane.position = Vector3(0, 0.014, 0)
			var pmat := StandardMaterial3D.new()
			pmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			pmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			pmat.albedo_color = Color(0.84, 0.90, 1.0, 0.60)
			pmat.albedo_texture = self_peek_art
			peek_plane.material_override = pmat
			holder.add_child(peek_plane)

	holder.position = Vector3(0, 0.022, 0)
	holder.rotation_degrees = Vector3(0, (180.0 if is_opponent else 0.0) + (90.0 if is_defense else 0.0), 0)

	var lbl: Label3D = slot["label_3d"]
	lbl.scale = Vector3.ONE
	if is_monster_zone and not is_face_down:
		# YGOPro2 primary vs secondary stat focus: highlight active battle stat (ATK in Attack, DEF in Defense) with independent buff/debuff arrows!
		var atk: int = int(card_data.get("attack", 0))
		var def_val: int = int(card_data.get("defense", 0))
		var base_atk: int = int(card_data.get("base_attack", atk))
		var base_def: int = int(card_data.get("base_defense", def_val))
		var is_link: bool = (card_type & 0x4000000) != 0
		var is_xyz: bool = (card_type & 0x800000) != 0
		var lvl: int = int(card_data.get("level", 0))
		var ov: int = int(card_data.get("overlay_count", 0))
		var atk_s: String
		if atk < 0:
			atk_s = "?"
		else:
			var atk_arrow := "↑" if (base_atk >= 0 and atk > base_atk) else ("↓" if (base_atk >= 0 and atk < base_atk) else "")
			atk_s = "%d%s" % [atk, atk_arrow]
		var def_s: String
		if def_val < 0:
			def_s = "?"
		else:
			var def_arrow := "↑" if (base_def >= 0 and def_val > base_def) else ("↓" if (base_def >= 0 and def_val < base_def) else "")
			def_s = "%d%s" % [def_val, def_arrow]
		var stat_str: String
		if is_link:
			stat_str = "ATK %s" % atk_s
		elif is_defense:
			stat_str = "%s / [%s]" % [atk_s, def_s]
		else:
			stat_str = "[%s] / %s" % [atk_s, def_s]
		if ov > 0:
			stat_str += " ×%d" % ov
		lbl.text = stat_str
		lbl.position = Vector3(0.0, 0.055, 0.36 if is_opponent else 0.30)
		lbl.font_size = 27
		lbl.outline_size = 12
		# Active battle stat drives primary pill color (ATK when Attack / Link, DEF when Defense)
		var active_val: int = def_val if (is_defense and not is_link) else atk
		var active_base: int = base_def if (is_defense and not is_link) else base_atk
		if active_val >= 0 and active_base >= 0 and active_val > active_base:
			lbl.modulate = Color(0.42, 0.98, 0.56, 1.0) # YGOPro2 green-cyan buff
		elif active_val >= 0 and active_base >= 0 and active_val < active_base:
			lbl.modulate = Color(1.0, 0.38, 0.36, 1.0) # Crimson debuff
		elif is_defense and not is_link:
			lbl.modulate = Color(0.62, 0.90, 1.0, 1.0) # Calm blue DEF stance
		else:
			lbl.modulate = Color(0.98, 0.99, 1.0, 1.0)

		if lvl > 0:
			var star_lbl := Label3D.new()
			star_lbl.name = "StarLabel"
			star_lbl.font = CardTextureCache.get_ui_font(true)
			var base_lvl: int = int(card_data.get("base_level", lvl))
			star_lbl.text = ("L-%d" % lvl) if is_link else (("☆%d" % lvl) if is_xyz else ("★%d" % lvl))
			star_lbl.font_size = 22
			star_lbl.pixel_size = 0.0044
			star_lbl.position = Vector3(-0.21 if is_opponent else 0.21, 0.06, 0.16 if is_opponent else 0.14)
			star_lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
			star_lbl.no_depth_test = true
			star_lbl.outline_size = 10
			star_lbl.outline_modulate = Color(0.02, 0.02, 0.05, 0.98)
			if lvl > base_lvl and base_lvl > 0:
				star_lbl.modulate = Color(0.42, 0.98, 0.56, 1.0)
			elif lvl < base_lvl and base_lvl > 0:
				star_lbl.modulate = Color(1.0, 0.42, 0.38, 1.0)
			else:
				star_lbl.modulate = Color(0.38, 0.84, 1.0, 1.0) if is_link else Color(1.0, 0.84, 0.28, 1.0)
			croot.add_child(star_lbl)
			slot["star_label"] = star_lbl

		# P1: 3D 8-direction Link Arrows around Link Monsters!
		if is_link:
			var lmask: int = int(card_data.get("link_marker", 0))
			if lmask > 0:
				_attach_3d_link_markers(croot, lmask, is_opponent)
	elif not is_face_down:
		lbl.position = Vector3(0.0, 0.055, 0.28)
		lbl.font_size = 21
		lbl.text = String(card_data.get("name", "")).substr(0, 6); lbl.modulate = Color(0.66, 1.0, 0.88, 0.98)
		# P1: 3D Pendulum Scale badge in S1 / S5
		if zone_key.ends_with(":S1") or zone_key.ends_with(":S5"):
			var ls: int = int(card_data.get("l_scale", 0))
			var rs: int = int(card_data.get("r_scale", 0))
			if ls > 0 or rs > 0:
				var sc_val := ls if zone_key.ends_with(":S1") else rs
				var plbl := Label3D.new()
				plbl.font = CardTextureCache.get_ui_font(true)
				plbl.text = ("◁%d" % sc_val) if zone_key.ends_with(":S1") else ("%d▷" % sc_val)
				plbl.font_size = 26
				plbl.pixel_size = 0.0046
				plbl.position = Vector3(0.0, 0.22, 0.0)
				plbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
				plbl.no_depth_test = true
				plbl.outline_size = 10
				plbl.outline_modulate = Color(0.02, 0.03, 0.07, 0.98)
				plbl.modulate = Color(0.28, 0.92, 1.0, 1.0) if zone_key.ends_with(":S1") else Color(1.0, 0.44, 0.52, 1.0)
				croot.add_child(plbl)
	else:
		lbl.position = Vector3(0.0, 0.055, 0.26)
		lbl.font_size = 20
		if not is_opponent and code > 0:
			lbl.text = "盖:" + String(card_data.get("name", "")).substr(0, 4)
			lbl.modulate = Color(0.76, 0.88, 1.0, 0.94)
		else:
			lbl.text = "SET"
			lbl.modulate = Color(0.72, 0.78, 0.92, 0.85)

	# P1: 3D Effect-Disabled crimson X badge & Counter golden badge (always readable above card!)
	if not is_face_down and bool(card_data.get("is_disabled", false)):
		var dis_lbl := Label3D.new()
		dis_lbl.font = CardTextureCache.get_ui_font(true)
		dis_lbl.text = "✖ 无效"
		dis_lbl.font_size = 30
		dis_lbl.pixel_size = 0.0048
		dis_lbl.position = Vector3(0.0, 0.28, 0.0)
		dis_lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		dis_lbl.no_depth_test = true
		dis_lbl.outline_size = 12
		dis_lbl.outline_modulate = Color(0.18, 0.02, 0.04, 0.98)
		dis_lbl.modulate = Color(1.0, 0.30, 0.34, 1.0)
		croot.add_child(dis_lbl)

	var c_total: int = int(card_data.get("counter_total", 0))
	if not is_face_down and c_total > 0:
		var cnt_lbl := Label3D.new()
		cnt_lbl.font = CardTextureCache.get_ui_font(true)
		cnt_lbl.text = "◈×%d" % c_total
		cnt_lbl.font_size = 24
		cnt_lbl.pixel_size = 0.0044
		cnt_lbl.position = Vector3(0.22 if is_opponent else -0.22, 0.14, -0.16 if is_opponent else -0.18)
		cnt_lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		cnt_lbl.no_depth_test = true
		cnt_lbl.outline_size = 10
		cnt_lbl.outline_modulate = Color(0.05, 0.04, 0.01, 0.98)
		cnt_lbl.modulate = Color(1.0, 0.88, 0.28, 1.0)
		croot.add_child(cnt_lbl)

	if animate_entrance:
		var target_yaw: float = (180.0 if is_opponent else 0.0) + (90.0 if is_defense else 0.0)
		var lvl: int = int(card_data.get("level", 0))
		var is_heavy_mon: bool = is_monster_zone and not is_face_down and (lvl >= 7 or (card_type & 0x4000000) != 0 or (card_type & 0x40) != 0 or (card_type & 0x2000) != 0 or (card_type & 0x800000) != 0 or int(card_data.get("attack", 0)) >= 2500)
		if is_monster_zone and not is_face_down:
			# Snappy MDPro3 card slam onto the magic circle so the card lands crisply as the 3D Monster Relief rises above it!
			var hover_y := 0.88 if is_heavy_mon else 0.56
			var tilt_x := -24.0 if is_heavy_mon else -14.0
			holder.position = Vector3(0, hover_y, 0.28 if not is_opponent else -0.28)
			holder.rotation_degrees = Vector3(tilt_x, target_yaw, 0.0)
			holder.scale = Vector3(1.12, 1.12, 1.12) if is_heavy_mon else Vector3(1.04, 1.04, 1.04)
			var tw := holder.create_tween()
			tw.tween_property(holder, "position:z", 0.0, 0.10 if is_heavy_mon else 0.08).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
			tw.tween_interval(0.06 if is_heavy_mon else 0.04)
			tw.set_parallel(true)
			tw.tween_property(holder, "position", Vector3(0, 0.022, 0), 0.11).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.tween_property(holder, "rotation_degrees", Vector3(0.0, target_yaw, 0.0), 0.11).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.tween_property(holder, "scale", Vector3.ONE, 0.11).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_IN)
			tw.chain().tween_callback(func() -> void:
				shake_adjacent_cards(zone_key, 2 if is_heavy_mon else 1)
			)
		else:
			holder.position = Vector3(0, 0.42, 0.25 if not is_opponent else -0.25)
			holder.scale = Vector3(0.45, 0.45, 0.45)
			var tw2 := create_tween(); tw2.set_parallel(true)
			tw2.tween_property(holder, "position", Vector3(0, 0.022, 0), 0.24).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			tw2.tween_property(holder, "scale", Vector3.ONE, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)

	if is_monster_zone and not is_face_down:
		_spawn_monster_relief(zone_key, slot, croot, card_data, tex, tex_aspect, is_opponent, animate_entrance)

	if chain_idx > 0:
		# 1. Persistent rotating Effect Activation / Active Chain Shader Aura enveloping the chaining card
		var col_p := Color(1.0, 0.36, 0.28) if is_opponent else Color(0.24, 0.90, 1.0)
		var col_a := Color(1.0, 0.78, 0.28) if is_opponent else Color(1.0, 0.88, 0.32)
		var aura := MeshInstance3D.new()
		var aplane := PlaneMesh.new()
		aplane.size = Vector2(1.26, 1.26)
		aura.mesh = aplane
		aura.position = Vector3(0.0, 0.038, 0.0)
		var amat := ShaderMaterial.new()
		amat.shader = ACTIVATE_SHADER
		amat.set_shader_parameter("color_primary", col_p)
		amat.set_shader_parameter("color_accent", col_a)
		amat.set_shader_parameter("progress", 0.5)
		amat.set_shader_parameter("effect_mode", 3)
		aura.material_override = amat
		croot.add_child(aura)

		# 2. Master Duel luminous center chain ring emblem + glowing chain link numeral right over the card center
		var medal := MeshInstance3D.new()
		var mplane := PlaneMesh.new()
		mplane.size = Vector2(0.50, 0.50)
		medal.mesh = mplane
		medal.position = Vector3(0.0, 0.052, 0.0)
		var mmat := ShaderMaterial.new()
		mmat.shader = ACTIVATE_SHADER
		mmat.set_shader_parameter("color_primary", col_p)
		mmat.set_shader_parameter("color_accent", Color(1.0, 0.94, 0.52))
		mmat.set_shader_parameter("progress", 0.5)
		mmat.set_shader_parameter("effect_mode", 3)
		medal.material_override = mmat
		croot.add_child(medal)

		var cl := Label3D.new()
		cl.font = CardTextureCache.get_ui_font(true)
		cl.text = "%d" % chain_idx; cl.font_size = 38; cl.pixel_size = 0.0052
		cl.position = Vector3(0.0, 0.26, 0.0); cl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		cl.no_depth_test = true
		cl.modulate = Color(0.86, 0.98, 1.0, 1.0) if not is_opponent else Color(1.0, 0.88, 0.82, 1.0)
		cl.outline_size = 14
		cl.outline_modulate = Color(0.04, 0.18, 0.34, 0.98) if not is_opponent else Color(0.32, 0.06, 0.08, 0.98)
		croot.add_child(cl)


func _spawn_monster_relief(
	zone_key: String,
	slot: Dictionary,
	croot: Node3D,
	card_data: Dictionary,
	card_tex: Texture2D,
	card_tex_aspect: float,
	is_opponent: bool,
	animate_entrance: bool
) -> void:
	## MDPro3 Closeup-style 3D floating monster artwork relief:
	## Uses real transparent PNG cutout when Picture/Closeup exists, or real-time 3D Sobel sculpted relief plaque for YGOPro scans!
	var code: int = int(card_data.get("code", 0))
	var alias: int = int(card_data.get("alias", 0))
	var card_type: int = int(card_data.get("type", 0))
	var attribute: int = int(card_data.get("attribute", 0))
	var lvl: int = int(card_data.get("level", 0))
	var atk: int = int(card_data.get("attack", 0))
	var is_def: bool = String(card_data.get("position", "")).to_lower().contains("def")
	var closeup_path: String = String(card_data.get("closeup_path", ""))
	var is_heavy: bool = (lvl >= 7 or atk >= 2500 or (card_type & 0x4000000) != 0 or (card_type & 0x40) != 0 or (card_type & 0x2000) != 0 or (card_type & 0x800000) != 0)
	var phase_seed: float = float(zone_key.hash() & 255) * 0.05
	var base_z: float = 0.02 if is_opponent else -0.06

	# M5: 3D Voxel Duel Board Spine Monster Projection (strictly bounded: Desktop <= 6, Mobile <= 2; zero-flicker async promotion!)
	var pending_spine: Node3D = null
	var spine_base_y: float = 0.055
	if _spine_3d_enabled and code > 0 and BackendBridge != null and BackendBridge.has_method("has_spine_asset"):
		var max_spines: int = int(BackendBridge.call("get_spine_3d_max_active")) if BackendBridge.has_method("get_spine_3d_max_active") else (2 if _is_mobile else 6)
		if bool(BackendBridge.call("has_spine_asset", code, alias)) and _count_active_spines(zone_key) < max_spines:
			var target_h: float = 1.44 if is_heavy else 1.18
			var sp_raw: Variant = BackendBridge.call("create_spine_stage_3d", code, alias, target_h, is_opponent)
			if sp_raw is Node3D:
				var sp_node := sp_raw as Node3D
				sp_node.position = Vector3(0.0, spine_base_y, base_z)
				sp_node.rotation_degrees = Vector3(-28.0, 0.0, 0.0)
				if is_def and sp_node.has_method("set_defense_stance"):
					sp_node.call("set_defense_stance", true)
				croot.add_child(sp_node)
				slot["spine_stage"] = sp_node
				if not _active_spine_zones.has(zone_key):
					_active_spine_zones.append(zone_key)

				var already_loaded: bool = bool(sp_node.call("is_loaded")) if sp_node.has_method("is_loaded") else false
				if already_loaded:
					sp_node.visible = _monster_relief_enabled
					slot["holo_sprite"] = sp_node
					slot["holo_base_y"] = spine_base_y
					slot["holo_base_z"] = base_z
					_active_reliefs.append({
						"zone_key": zone_key,
						"holo": sp_node,
						"phase_seed": phase_seed,
						"base_y": spine_base_y,
						"base_z": base_z,
						"is_spine": true,
					})
					if animate_entrance:
						sp_node.set_meta("entering", true)
						sp_node.set_meta("enter_started_at", _idle_clock)
						sp_node.scale = Vector3.ZERO
						var s_delay := 0.28 if is_heavy else 0.22
						var stw := sp_node.create_tween()
						slot["relief_tween"] = stw
						stw.tween_interval(s_delay)
						stw.tween_property(sp_node, "scale", Vector3.ONE, 0.30).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
						stw.tween_callback(func() -> void:
							if is_instance_valid(sp_node):
								sp_node.set_meta("entering", false)
								if sp_node.has_method("play_action_pulse"):
									sp_node.call("play_action_pulse", "summon")
						)
					return
				else:
					# Async decode in flight: keep hidden until spine_ready fires, while static relief displays immediately!
					sp_node.visible = false
					pending_spine = sp_node

	var cutout_tex: Texture2D = CardTextureCache.load_closeup_cutout(code, closeup_path)
	var use_cutout := cutout_tex != null
	var src_tex: Texture2D = cutout_tex if use_cutout else card_tex
	if src_tex == null:
		return

	var q_size: Vector2
	var uv_crop: Vector4
	var base_y: float
	if use_cutout:
		var cw := maxf(1.0, float(cutout_tex.get_width()))
		var ch := maxf(1.0, float(cutout_tex.get_height()))
		var asp := clampf(cw / ch, 0.65, 1.45)
		var h := 1.04 if is_heavy else 0.88
		q_size = Vector2(h * asp, h)
		uv_crop = Vector4(0.0, 0.0, 1.0, 1.0)
		base_y = 0.50 if is_heavy else 0.43
	else:
		var s := 0.70 if is_heavy else 0.60
		q_size = Vector2(s, s)
		uv_crop = Vector4(0.115, 0.186, 0.770, 0.528) if card_tex_aspect < 0.85 else Vector4(0.02, 0.02, 0.96, 0.96)
		base_y = 0.40 if is_heavy else 0.35

	var relief := MeshInstance3D.new()
	relief.name = "MonsterRelief"
	relief.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var quad := QuadMesh.new()
	quad.size = q_size
	relief.mesh = quad
	relief.position = Vector3(0.0, base_y, base_z)
	relief.rotation_degrees = Vector3(-48.0, 0.0, 0.0)
	relief.visible = _monster_relief_enabled

	var mat := ShaderMaterial.new()
	mat.shader = MONSTER_RELIEF_SHADER
	mat.render_priority = 4
	mat.set_shader_parameter("albedo_tex", src_tex)
	mat.set_shader_parameter("attribute_color", _attribute_relief_color(attribute))
	mat.set_shader_parameter("uv_crop", uv_crop)
	mat.set_shader_parameter("is_cutout", 1 if use_cutout else 0)
	mat.set_shader_parameter("reveal", 1.0)
	mat.set_shader_parameter("relief_strength", 0.68 if use_cutout else 1.0)
	mat.set_shader_parameter("phase_seed", phase_seed)
	relief.material_override = mat
	croot.add_child(relief)

	slot["holo_sprite"] = relief
	slot["holo_base_y"] = base_y
	slot["holo_base_z"] = base_z
	_active_reliefs.append({
		"zone_key": zone_key,
		"holo": relief,
		"phase_seed": phase_seed,
		"base_y": base_y,
		"base_z": base_z,
	})

	if pending_spine != null and pending_spine.has_signal("SpineReady"):
		pending_spine.connect("SpineReady", func() -> void:
			if not is_instance_valid(pending_spine) or not _zone_nodes.has(zone_key):
				return
			var cur_slot: Dictionary = _zone_nodes[zone_key]
			if cur_slot.get("spine_stage", null) != pending_spine:
				return
			if is_instance_valid(relief):
				relief.visible = false
				relief.queue_free()
			# Replace relief entry with live Spine stage cleanly (preserving _active_spine_zones!)
			var r_idx := _active_reliefs.size() - 1
			while r_idx >= 0:
				if String(_active_reliefs[r_idx].get("zone_key", "")) == zone_key:
					_active_reliefs.remove_at(r_idx)
				r_idx -= 1
			pending_spine.visible = _monster_relief_enabled and _spine_3d_enabled
			pending_spine.scale = Vector3(0.84, 0.84, 0.84)
			cur_slot["holo_sprite"] = pending_spine
			cur_slot["holo_base_y"] = spine_base_y
			cur_slot["holo_base_z"] = base_z
			_active_reliefs.append({
				"zone_key": zone_key,
				"holo": pending_spine,
				"phase_seed": phase_seed,
				"base_y": spine_base_y,
				"base_z": base_z,
				"is_spine": true,
			})
			var ptw := pending_spine.create_tween()
			ptw.tween_property(pending_spine, "scale", Vector3.ONE, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
			if pending_spine.has_method("play_action_pulse"):
				pending_spine.call("play_action_pulse", "summon")
		, CONNECT_ONE_SHOT)

	if animate_entrance:
		# Exact MDPro3 TextureManager.ResizeCloseup: smoothly pops scale 0 -> 1 over 0.30s after landing!
		relief.set_meta("entering", true)
		relief.set_meta("enter_started_at", _idle_clock)
		relief.scale = Vector3.ZERO
		var delay_s := 0.28 if is_heavy else 0.22
		var tw := relief.create_tween()
		slot["relief_tween"] = tw
		tw.tween_interval(delay_s)
		tw.tween_property(relief, "scale", Vector3.ONE, 0.30).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		tw.tween_callback(relief.set_meta.bind("entering", false))


func _attach_3d_link_markers(croot: Node3D, mask: int, flip_for_opp: bool) -> void:
	# OCG LinkMarker bitmask in XZ board coordinates: +Z is toward self, -Z is toward opponent
	var dirs: Array = [
		[0x001, Vector2(-1.0, 1.0)], [0x002, Vector2(0.0, 1.0)], [0x004, Vector2(1.0, 1.0)],
		[0x008, Vector2(-1.0, 0.0)], [0x020, Vector2(1.0, 0.0)],
		[0x040, Vector2(-1.0, -1.0)], [0x080, Vector2(0.0, -1.0)], [0x100, Vector2(1.0, -1.0)],
	]
	for entry in dirs:
		var bit: int = int(entry[0])
		if (mask & bit) == 0:
			continue
		var d: Vector2 = entry[1]
		if flip_for_opp:
			d = -d
		var arrow := MeshInstance3D.new()
		arrow.mesh = _shared_link_arrow_mesh
		arrow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		arrow.material_override = _shared_link_arrow_mat
		arrow.position = Vector3(d.x * 0.34, 0.042, d.y * 0.44)
		arrow.rotation_degrees = Vector3(0.0, 45.0, 0.0)
		croot.add_child(arrow)


func _attribute_relief_color(attr: int) -> Color:
	if (attr & 0x10) != 0: return Color(1.0, 0.90, 0.26) # Light (金耀)
	if (attr & 0x20) != 0: return Color(0.84, 0.28, 1.0) # Dark (紫影)
	if (attr & 0x02) != 0: return Color(0.20, 0.90, 1.0) # Water (碧青)
	if (attr & 0x04) != 0: return Color(1.0, 0.32, 0.18) # Fire (赤焰)
	if (attr & 0x01) != 0: return Color(1.0, 0.56, 0.20) # Earth (琥珀)
	if (attr & 0x08) != 0: return Color(0.26, 0.96, 0.54) # Wind (翠风)
	if (attr & 0x40) != 0: return Color(1.0, 0.94, 0.44) # Divine (神耀)
	return Color(0.40, 0.88, 1.0)


func _update_deck_and_pile_badges(side_prefix: String, side_data: Dictionary) -> void:
	var deck_cnt: int = int(side_data.get("deck_count", 0))
	var gy_cnt: int = int(side_data.get("grave_count", 0))
	var ban_cnt: int = int(side_data.get("banished_count", 0))
	var ex_cnt: int = int(side_data.get("extra_count", 0))

	_set_pile_label("%s:DECK" % side_prefix, "卡组 %d" % deck_cnt, deck_cnt > 0)
	_set_pile_label("%s:GY" % side_prefix, "墓地 %d" % gy_cnt, gy_cnt > 0)
	_set_pile_label("%s:BAN" % side_prefix, "除外 %d" % ban_cnt, ban_cnt > 0)
	_set_pile_label("%s:EX" % side_prefix, "额外 %d" % ex_cnt, ex_cnt > 0)

	_set_well_glow("%s:GY" % side_prefix, gy_cnt > 0, Color(0.22, 0.56, 1.0))
	_set_well_glow("%s:BAN" % side_prefix, ban_cnt > 0, Color(0.82, 0.28, 0.88))

	# Master Duel style: clean glowing circular portal wells with NO card mesh pasted on top (keep metadata for hover/click only)
	_sync_pile_top_card("%s:GY" % side_prefix, side_data.get("graveyard", []))
	_sync_pile_top_card("%s:BAN" % side_prefix, side_data.get("banished", []))

	_sync_card_stack_height(_self_deck_stack if side_prefix == "self" else _opp_deck_stack, deck_cnt, 40.0)
	_sync_card_stack_height(_self_ex_stack if side_prefix == "self" else _opp_ex_stack, ex_cnt, 15.0)


func _sync_card_stack_height(stack: Dictionary, count: int, ref_max: float) -> void:
	var body: MeshInstance3D = stack.get("body", null)
	var top: MeshInstance3D = stack.get("top", null)
	var top_halo: MeshInstance3D = stack.get("top_halo", null)
	var base_h: float = float(stack.get("base_thickness", 0.14))
	var has_cards := count > 0
	if is_instance_valid(body):
		body.visible = has_cards
		if has_cards:
			var ratio := clampf(float(count) / maxf(1.0, ref_max), 0.14, 1.15)
			var cur_h := base_h * ratio
			body.scale = Vector3(1.0, ratio, 1.0)
			body.position.y = 0.020 + cur_h * 0.5
			if is_instance_valid(top):
				top.visible = true
				top.position.y = 0.020 + cur_h + 0.002
			if is_instance_valid(top_halo):
				top_halo.position.y = 0.020 + cur_h + 0.008
		elif is_instance_valid(top):
			top.visible = false
	elif is_instance_valid(top):
		top.visible = has_cards


func _sync_pile_top_card(zone_key: String, cards: Array) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var slot: Dictionary = _zone_nodes[zone_key]
	var croot: Node3D = slot["card_root"]
	for ch in croot.get_children():
		ch.queue_free()
	if cards.is_empty():
		slot["sig"] = ""
		slot["card_data"] = {}
		return

	var last_item: Variant = cards[cards.size() - 1]
	var top_card: Dictionary = {}
	if last_item is Dictionary:
		top_card = last_item as Dictionary
	slot["sig"] = str(cards.size())
	slot["card_data"] = top_card


func _set_well_glow(zone_key: String, has_cards: bool, glow_col: Color) -> void:
	if not _zone_nodes.has(zone_key): return
	var slot: Dictionary = _zone_nodes[zone_key]
	slot["well_base_color"] = glow_col
	slot["well_activity"] = 0.90 if has_cards else 0.24
	var wmat: ShaderMaterial = slot.get("well_mat", null)
	if wmat != null:
		wmat.set_shader_parameter("portal_color", glow_col)
		wmat.set_shader_parameter("activity", float(slot["well_activity"]))


func _set_pile_label(zone_key: String, txt: String, active: bool) -> void:
	if not _zone_nodes.has(zone_key): return
	var lbl: Label3D = _zone_nodes[zone_key]["label_3d"]
	lbl.text = txt
	var is_well: bool = zone_key.ends_with(":GY") or zone_key.ends_with(":BAN")
	lbl.position = Vector3(0.0, 0.20, 0.27) if is_well else Vector3(0.0, 0.28, 0.0)
	lbl.font_size = 26
	lbl.outline_size = 14
	lbl.outline_modulate = Color(0.01, 0.02, 0.06, 1.0)
	lbl.modulate = Color(1.0, 0.96, 0.74, 1.0) if active else Color(0.76, 0.83, 0.94, 0.84)


func _rebuild_opponent_3d_hand(hand_count: int) -> void:
	for ch in _opp_hand_root.get_children(): ch.queue_free()
	var clamped: int = mini(hand_count, 12)
	if clamped <= 0: return
	var spacing: float = minf(0.34, 2.2 / float(maxi(1, clamped)))
	var start_x: float = -float(clamped - 1) * spacing * 0.5
	for i in range(clamped):
		var rel: float = float(i) - float(clamped - 1) * 0.5
		var card_back := MeshInstance3D.new()
		card_back.mesh = _shared_opp_hand_quad
		card_back.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		card_back.position = Vector3(start_x + float(i) * spacing, 0.44, -2.56 - absf(rel) * 0.03)
		card_back.rotation_degrees = Vector3(24.0, 0.0, rel * -3.0)
		card_back.material_override = _shared_opp_hand_mat
		_opp_hand_root.add_child(card_back)


func _get_deck_stack_for_zone(zone_key: String) -> Dictionary:
	match zone_key:
		"self:DECK": return _self_deck_stack
		"oppo:DECK": return _opp_deck_stack
		"self:EX": return _self_ex_stack
		"oppo:EX": return _opp_ex_stack
		_: return {}


func _refresh_zone_frames() -> void:
	for zk in _zone_nodes.keys():
		var zstr := String(zk)
		var slot: Dictionary = _zone_nodes[zstr]
		var hl: String = String(_zone_highlights.get(zstr, ""))
		var inst: MeshInstance3D = slot.get("frame_inst", null)
		if inst != null:
			var mode_val: int = 1 if hl == "action" else (2 if hl == "select" else (3 if hl == "attack" else 0))
			inst.set_instance_shader_parameter("highlight_mode", mode_val)
			continue

		# Actionable / selectable GPU-shader glow for Extra Deck, Graveyard, Banished & Main Deck piles!
		var is_lit := hl != ""
		var is_select := hl == "select"
		var halo: MeshInstance3D = slot.get("action_halo", null)
		var hmat: ShaderMaterial = slot.get("action_halo_mat", null)
		if is_instance_valid(halo):
			halo.visible = is_lit
			if is_lit and hmat != null:
				var pcol := Color(1.0, 0.86, 0.24) if is_select else (
					Color(1.0, 0.42, 0.96) if zstr.ends_with(":BAN") else Color(0.24, 0.94, 1.0)
				)
				hmat.set_shader_parameter("color_primary", pcol)
				hmat.set_shader_parameter("color_accent", Color(1.0, 0.90, 0.28))

		var wmat: ShaderMaterial = slot.get("well_mat", null)
		var rmat: StandardMaterial3D = slot.get("well_rim_mat", null)
		if wmat != null:
			if is_lit:
				var well_hl_col := Color(0.55, 0.98, 1.0) if zstr.ends_with(":GY") else Color(1.0, 0.56, 0.98)
				if is_select:
					well_hl_col = Color(0.76, 0.98, 0.26)
				wmat.set_shader_parameter("portal_color", well_hl_col)
				wmat.set_shader_parameter("activity", 1.0)
				if rmat != null:
					rmat.emission = well_hl_col
					rmat.emission_energy_multiplier = 2.0
			else:
				var base_col: Color = slot.get("well_base_color", Color(0.22, 0.56, 1.0))
				wmat.set_shader_parameter("portal_color", base_col)
				wmat.set_shader_parameter("activity", float(slot.get("well_activity", 0.24)))
				if rmat != null:
					rmat.emission = base_col
					rmat.emission_energy_multiplier = 0.45

		# Deck / Extra Deck stack tray & top card shader border highlight
		var stack := _get_deck_stack_for_zone(zstr)
		if not stack.is_empty():
			var top_halo: MeshInstance3D = stack.get("top_halo", null)
			var thmat: ShaderMaterial = stack.get("top_halo_mat", null)
			var tmat: StandardMaterial3D = stack.get("tray_mat", null)
			if is_instance_valid(top_halo):
				top_halo.visible = is_lit
				if is_lit and thmat != null:
					thmat.set_shader_parameter("color_primary", Color(1.0, 0.86, 0.24) if is_select else Color(0.26, 0.94, 1.0))
					thmat.set_shader_parameter("color_accent", Color(1.0, 0.90, 0.28))
			if tmat != null:
				tmat.emission_enabled = is_lit
				if is_lit:
					tmat.emission = Color(1.0, 0.84, 0.24) if is_select else Color(0.26, 0.90, 1.0)
					tmat.emission_energy_multiplier = 1.85

		var lbl: Label3D = slot.get("label_3d", null)
		if is_instance_valid(lbl) and (zstr.ends_with(":EX") or zstr.ends_with(":GY") or zstr.ends_with(":BAN") or zstr.ends_with(":DECK")):
			if is_lit:
				lbl.modulate = Color(0.74, 1.0, 0.42, 1.0)
			else:
				lbl.modulate = Color(1.0, 0.96, 0.74, 1.0)
