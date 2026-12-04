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
	## 移动端（Android/iOS）自动关闭高开销远景景深并收敛辉光，保持 60fps 与低温低功耗
	var env_node := get_node_or_null("DuelArenaEnv/WorldEnvironment") as WorldEnvironment
	if env_node != null:
		if env_node.camera_attributes is CameraAttributesPractical:
			var ca := env_node.camera_attributes as CameraAttributesPractical
			ca.dof_blur_far_enabled = false
		if env_node.environment != null:
			env_node.environment.glow_intensity = 0.18
			env_node.environment.glow_bloom = 0.02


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


func play_draw_flight(_side: String, _count: int = 1) -> void:
	pass


func play_chain_vfx(zone_key: String, side: String, _chain_index: int = 1) -> void:
	var fallback := Vector3(0.0, 0.16, 2.25 if side == "self" else -2.25)
	var pos := _zone_grid.get_zone_world_position(zone_key) if (zone_key != "" and _zone_grid.has_zone(zone_key)) else fallback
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
