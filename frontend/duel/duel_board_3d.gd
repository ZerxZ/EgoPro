extends Node3D
class_name DuelBoard3D
## DuelBoard3D — Clean composition facade over DuelCameraRig, DuelArenaEnv, DuelZoneGrid, DuelVfxDirector, and DuelDragGhost.
## Reduced from 1,007 lines of procedural monolith to a lean ~75-line scene coordinator!

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

@onready var _camera_rig: DuelCameraRig = $DuelCameraRig
@onready var _arena_diorama: Node = $DuelArenaEnv/VoxelDiorama
@onready var _zone_grid: DuelZoneGrid = $DuelZoneGrid
@onready var _vfx: DuelVfxDirector = $DuelVfxDirector
@onready var _drag_ghost: DuelDragGhost = $DuelDragGhost


func _ready() -> void:
	_zone_grid.zone_clicked.connect(func(zk: String, data: Dictionary) -> void: zone_clicked.emit(zk, data))
	_zone_grid.zone_hovered.connect(func(data: Dictionary) -> void: zone_hovered.emit(data))
	_vfx.camera_trauma_requested.connect(_camera_rig.add_trauma)
	if OS.has_feature("mobile") or OS.get_name() == "Android" or OS.get_name() == "iOS":
		_apply_mobile_quality_tier()


func _apply_mobile_quality_tier() -> void:
	## 移动端（Android/iOS）性能与降温优化：
	## - 关闭高开销全屏多 Pass Bloom/Glow、远景景深、实时阴影贴图、动态天空与 Omni 点光源，
	##   大幅降低 OpenGL ES 3.0 瓦片 GPU 带宽与发热，同时保持明亮清晰的决斗盘光照；
	## - 3D 视口按 0.72x 渲染缩放（2D HUD / 手牌 / 卡图仍保持 100% 原生清晰度）。
	var vp := get_viewport()
	if vp != null:
		vp.scaling_3d_scale = 0.72
		vp.msaa_3d = Viewport.MSAA_DISABLED
		vp.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED

	var env_node := get_node_or_null("DuelArenaEnv/WorldEnvironment") as WorldEnvironment
	if env_node != null:
		if env_node.camera_attributes is CameraAttributesPractical:
			var ca := env_node.camera_attributes as CameraAttributesPractical
			ca.dof_blur_far_enabled = false
			ca.dof_blur_near_enabled = false
		if env_node.environment != null:
			var env := env_node.environment
			env.glow_enabled = false
			env.background_mode = Environment.BG_COLOR
			env.background_color = Color(0.07, 0.09, 0.13, 1.0)
			env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
			env.ambient_light_color = Color(0.76, 0.80, 0.88, 1.0)
			env.ambient_light_energy = 0.78

	var sun := get_node_or_null("DuelArenaEnv/SunLight") as DirectionalLight3D
	if sun != null:
		sun.shadow_enabled = false
		sun.light_energy = 1.18

	var fill := get_node_or_null("DuelArenaEnv/SelfFillLight") as OmniLight3D
	if fill != null:
		fill.visible = false

	# 移动端棋盘点击全部使用纯数学射线求交 pick_zone()，关闭无用的 3D 物理步进释放 CPU
	PhysicsServer3D.set_active(false)


func set_playable_guide_mode(mode: String) -> void:
	if _arena_diorama != null and _arena_diorama.has_method("set_playable_guide_mode"):
		_arena_diorama.call("set_playable_guide_mode", mode)


func apply_skin_mat_texture(tex: Texture2D) -> void:
	if _arena_diorama != null and _arena_diorama.has_method("apply_skin_mat_texture"):
		_arena_diorama.call("apply_skin_mat_texture", tex)


func apply_field_spell_texture(tex: Texture2D) -> void:
	if _arena_diorama != null and _arena_diorama.has_method("apply_field_spell_texture"):
		_arena_diorama.call("apply_field_spell_texture", tex)


func refresh_sleeve_textures() -> void:
	_zone_grid.refresh_sleeve_textures()


func set_monster_relief_enabled(enabled: bool) -> void:
	_zone_grid.set_monster_relief_enabled(enabled)


func is_monster_relief_enabled() -> bool:
	return _zone_grid.is_monster_relief_enabled()


func set_spine_3d_enabled(enabled: bool) -> void:
	_zone_grid.set_spine_3d_enabled(enabled)


func is_spine_3d_enabled() -> bool:
	return _zone_grid.is_spine_3d_enabled()


func add_camera_trauma(amount: float) -> void:
	_camera_rig.add_trauma(amount)


func set_zone_highlights(highlight_map: Dictionary) -> void:
	_zone_grid.set_highlights(highlight_map)


func set_hovered_zone(_zone_key: String) -> void:
	pass


func get_zone_screen_pos(zone_key: String) -> Vector2:
	if _camera_rig.camera == null or not _zone_grid.has_zone(zone_key):
		return get_viewport().get_visible_rect().size * 0.5
	return _camera_rig.camera.unproject_position(_zone_grid.get_zone_world_position(zone_key))


func set_attack_drag(_active: bool, _attacker_zone: String, _cursor_pos: Vector2) -> void:
	pass


func _resolve_flight_anchor(zone_key: String, fallback_side: String) -> Vector3:
	if zone_key != "" and _zone_grid.has_zone(zone_key):
		return _zone_grid.get_zone_world_position(zone_key)
	if zone_key == "self:HAND":
		return Vector3(0.0, 0.36, 2.62)
	if zone_key == "oppo:HAND":
		return Vector3(0.0, 0.44, -2.56)
	if fallback_side == "oppo":
		return Vector3(0.0, 0.44, -2.56)
	return Vector3(0.0, 0.36, 2.62)


func play_draw_flight(side: String, count: int = 1) -> void:
	if not visible:
		return
	var deck_key := "%s:DECK" % side
	var from_p := _resolve_flight_anchor(deck_key, side)
	var hand_center := Vector3(0.0, 0.36, 2.62) if side == "self" else Vector3(0.0, 0.44, -2.56)
	var tex := CardTextureCache.get_opponent_sleeve_texture() if side == "oppo" else CardTextureCache.get_sleeve_texture()
	var n := mini(count, 5)
	for i in range(n):
		var spread_x := (float(i) - float(n - 1) * 0.5) * 0.38
		_vfx.play_card_flight(from_p, hand_center + Vector3(spread_x, 0.0, 0.0), tex, false, false, side == "oppo", float(i) * 0.055)


func play_card_move(
	from_zone: String,
	to_zone: String,
	card_data: Dictionary,
	is_face_down: bool,
	is_defense: bool,
	is_to_center: bool,
	from_side: String,
	to_side: String
) -> void:
	if not visible or (from_zone == "" and to_zone == "") or from_zone == to_zone:
		return
	var p0 := _resolve_flight_anchor(from_zone, from_side)
	var p1 := _resolve_flight_anchor(to_zone, to_side)
	var code := int(card_data.get("code", 0))
	var sleeve := CardTextureCache.get_opponent_sleeve_texture() if to_side == "oppo" else CardTextureCache.get_sleeve_texture()
	var tex: Texture2D = sleeve if (is_face_down or code <= 0) else CardTextureCache.get_card_art(
		code, String(card_data.get("art_path", "")), int(card_data.get("type", 0)), int(card_data.get("attribute", 0))
	)
	if is_to_center and to_zone != "":
		_zone_grid.mark_zone_flight_arriving(to_zone, 0.95)
	_vfx.play_card_flight(p0, p1, tex, is_to_center, is_defense, to_side == "oppo", 0.0)


func mark_zone_flight_arriving(zone_key: String, ttl: float = 0.95) -> void:
	_zone_grid.mark_zone_flight_arriving(zone_key, ttl)


func play_pos_change(zone_key: String, flipped: bool, is_defense: bool, is_opponent: bool) -> void:
	if not visible or zone_key == "":
		return
	_zone_grid.play_pos_change_anim(zone_key, flipped, is_defense, is_opponent)


func play_target_select(source_zone: String, target_zones: Array, side: String, link_kind: String = "") -> void:
	if not visible:
		return
	var src_pos := _zone_grid.get_zone_world_position(source_zone) if (source_zone != "" and _zone_grid.has_zone(source_zone)) else Vector3.INF
	var col := Color(0.24, 0.90, 1.0) if link_kind == "equip" else (Color(1.0, 0.76, 0.26) if side == "self" else Color(1.0, 0.42, 0.30))
	for tz in target_zones:
		var zstr := String(tz)
		if zstr != "" and _zone_grid.has_zone(zstr):
			_vfx.play_target_arc(src_pos, _zone_grid.get_zone_world_position(zstr), col, 0.48)


func play_chain_vfx(zone_key: String, side: String, _chain_index: int = 1) -> void:
	var fallback := Vector3(0.0, 0.16, 2.25 if side == "self" else -2.25)
	var pos := _zone_grid.get_zone_world_position(zone_key) if (zone_key != "" and _zone_grid.has_zone(zone_key)) else fallback
	if zone_key != "":
		_zone_grid.trigger_spine_action(zone_key, "effect")
	_vfx.play_chain(pos, side)


func get_zone_world_position(zone_key: String) -> Vector3:
	return _zone_grid.get_zone_world_position(zone_key)


func is_zone_empty(zone_key: String) -> bool:
	return _zone_grid.is_zone_empty(zone_key)


func get_empty_self_monster_zones() -> Array[String]:
	return _zone_grid.get_empty_self_zones("M")


func get_empty_self_spell_zones() -> Array[String]:
	return _zone_grid.get_empty_self_zones("S")


func pick_zone_at_screen_pos(screen_pos: Vector2, filter_keys: Array[String] = []) -> String:
	return _zone_grid.pick_zone(_camera_rig.camera, screen_pos, filter_keys)


func get_zone_card_data(zone_key: String) -> Dictionary:
	return _zone_grid.get_zone_card_data(zone_key)


func set_drag_hover_zone(zone_key: String, is_set_mode: bool, is_monster_zone: bool, card_data: Dictionary) -> void:
	if zone_key == "" or not _zone_grid.has_zone(zone_key):
		_drag_ghost.hide_preview()
		return
	_drag_ghost.update_preview(_zone_grid.get_zone_world_position(zone_key), is_set_mode, is_monster_zone, card_data)


func is_closeup_active() -> bool:
	return _camera_rig.is_closeup_active()


func play_summon_closeup(zone_key: String, is_heavy: bool = false, duration: float = 0.96) -> void:
	if zone_key != "" and _zone_grid.has_zone(zone_key):
		_camera_rig.play_summon_closeup(_zone_grid.get_zone_world_position(zone_key), is_heavy, duration)


func ensure_summon_card_visual(zone_key: String, card_data: Dictionary, is_opponent: bool, is_heavy: bool = false, hold_duration: float = 1.05) -> void:
	_zone_grid.ensure_summon_card_visual(zone_key, card_data, is_opponent, is_heavy, hold_duration)


func play_mdpro_summon_landing(
	zone_key: String,
	card_data: Dictionary,
	is_opponent: bool,
	summon_category: String = "normal",
	is_heavy: bool = false,
	is_ace: bool = false
) -> float:
	## Authentic MDPro3 Stage 2 board slam: card lifts, tilts, slams down -> impact VFX + camera shake + neighboring card hop + 0->1 Closeup!
	if zone_key == "" or not _zone_grid.has_zone(zone_key):
		return 0.0
	var world_pos := _zone_grid.get_zone_world_position(zone_key)
	var impact_cb := func() -> void:
		_vfx.play_summon(world_pos, summon_category, is_ace)
		_camera_rig.pulse_landing_impact(is_heavy)
	return _zone_grid.play_mdpro_summon_landing(zone_key, card_data, is_opponent, is_heavy, impact_cb)


func play_summon_vfx(zone_key: String, summon_category: Variant = "normal", is_ace: bool = false) -> void:
	var cat: String = ("special" if bool(summon_category) else "normal") if summon_category is bool else String(summon_category)
	if _zone_grid.has_zone(zone_key):
		_vfx.play_summon(_zone_grid.get_zone_world_position(zone_key), cat, is_ace)
		_zone_grid.shake_adjacent_cards(zone_key, 2 if is_ace else 1)


func play_attack_vfx(attacker_zone: String, side: String, is_direct: bool, target_zone: String = "", is_final_blow: bool = false) -> void:
	_zone_grid.lunge_zone_card(attacker_zone, side, target_zone, is_final_blow)
	var target_pos: Vector3 = _zone_grid.get_zone_world_position(target_zone) if (target_zone != "" and _zone_grid.has_zone(target_zone)) else Vector3.INF
	_vfx.play_attack(_zone_grid.get_zone_world_position(attacker_zone), side, is_direct, target_pos, is_final_blow)


func play_chain_solve_vfx(zone_key: String, side: String, negated: bool = false) -> void:
	var fallback := Vector3(0.0, 0.16, 2.25 if side == "self" else -2.25)
	var pos := _zone_grid.get_zone_world_position(zone_key) if (zone_key != "" and _zone_grid.has_zone(zone_key)) else fallback
	_vfx.play_chain_solve(pos, side, negated)


func apply_board_snapshot(snapshot: Dictionary) -> void:
	_zone_grid.apply_snapshot(snapshot)
	var links: Array = snapshot.get("links", [])
	_vfx.sync_persistent_links(links, func(zk: String) -> Vector3:
		return _zone_grid.get_zone_world_position(zk) if _zone_grid.has_zone(zk) else Vector3.INF
	)
