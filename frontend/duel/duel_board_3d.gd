extends Node3D
class_name DuelBoard3D
## DuelBoard3D — 对称俯视箱庭决斗场：上森苔古石 / 下樱绽星辉双半场、八角石板格位、圆形墓地/除外深井、斜置卡组与伙伴台座

signal zone_clicked(zone_key: String, card_data: Dictionary)
signal zone_hovered(card_data: Dictionary)

const COL_X := [-1.68, -0.84, 0.0, 0.84, 1.68]
const ZONE_SHADER := preload("res://frontend/duel/duel_zone.gdshader")

var _camera_pivot: Node3D
var _camera: Camera3D
# 完全居中对称高俯视角（完美对齐参考图：顶边对手扇牌、底边我方扇牌、四角斜卡堆与两侧伙伴台座全入镜！）
var _base_cam_pos := Vector3(0.0, 6.38, 3.92)
var _base_cam_rot_deg := Vector3(-58.5, 0.0, 0.0)
var _shake_trauma: float = 0.0
var _shake_time: float = 0.0
var _idle_clock: float = 0.0

var _shared_zone_mat: ShaderMaterial
var _zone_nodes: Dictionary = {}       # zone_key -> Dictionary
var _zone_highlights: Dictionary = {}  # zone_key -> String ("action" | "select" | "attack" | "")
var _opp_hand_root: Node3D
var _vfx_root: Node3D
var _self_deck_stack: MeshInstance3D
var _opp_deck_stack: MeshInstance3D
var _self_ex_stack: MeshInstance3D
var _opp_ex_stack: MeshInstance3D
var _self_mate_sprite: Sprite3D
var _opp_mate_sprite: Sprite3D
var _last_opp_hand_count: int = -1


func _ready() -> void:
	_shared_zone_mat = ShaderMaterial.new()
	_shared_zone_mat.shader = ZONE_SHADER

	_setup_environment_and_lighting()
	_setup_camera()
	_build_voxel_diorama_stage()
	_build_all_zones()
	_build_companion_pedestals()
	_spawn_ambient_petals_and_motes()

	_opp_hand_root = Node3D.new()
	_opp_hand_root.name = "OpponentHand3D"
	add_child(_opp_hand_root)

	_vfx_root = Node3D.new()
	_vfx_root.name = "VfxRoot"
	add_child(_vfx_root)


func _process(delta: float) -> void:
	_idle_clock += delta
	_shake_time += delta * 28.0

	if _shake_trauma > 0.001:
		_shake_trauma = maxf(0.0, _shake_trauma - delta * 1.9)
		var amt: float = _shake_trauma * _shake_trauma
		var ox: float = sin(_shake_time * 1.7) * 0.16 * amt
		var oy: float = cos(_shake_time * 2.3) * 0.11 * amt
		_camera.position = _base_cam_pos + Vector3(ox, oy, 0.0)
	else:
		_camera.position = _camera.position.lerp(_base_cam_pos, minf(1.0, delta * 9.0))

	# 伙伴台座精灵轻微呼吸律动
	if is_instance_valid(_self_mate_sprite):
		_self_mate_sprite.position.y = 0.56 + sin(_idle_clock * 2.6) * 0.03
	if is_instance_valid(_opp_mate_sprite):
		_opp_mate_sprite.position.y = 0.56 + cos(_idle_clock * 2.3) * 0.03

	# HD-2D 场上怪兽全息立绘轻微呼吸悬浮
	for zk in _zone_nodes.keys():
		var slot: Dictionary = _zone_nodes[zk]
		var holo: Sprite3D = slot.get("holo_sprite", null)
		if is_instance_valid(holo):
			var phase_seed: float = float(zk.hash() & 255) * 0.05
			holo.position.y = 0.40 + sin(_idle_clock * 2.4 + phase_seed) * 0.022


func add_camera_trauma(amount: float) -> void:
	_shake_trauma = clampf(_shake_trauma + amount, 0.0, 1.0)


func set_zone_highlights(highlight_map: Dictionary) -> void:
	_zone_highlights = highlight_map.duplicate()
	_refresh_zone_frames()


func get_zone_world_position(zone_key: String) -> Vector3:
	if _zone_nodes.has(zone_key):
		var zroot: Node3D = _zone_nodes[zone_key]["root"]
		return zroot.global_position
	return Vector3.ZERO


func play_summon_vfx(zone_key: String, is_special: bool = false) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var pos: Vector3 = get_zone_world_position(zone_key)
	var col: Color = Color(1.0, 0.84, 0.26) if is_special else Color(0.24, 0.88, 1.0)

	var ring := MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = 0.34
	torus.outer_radius = 0.45
	ring.mesh = torus
	ring.position = pos + Vector3(0, 0.05, 0)
	ring.scale = Vector3(0.25, 1.0, 0.25)
	var rmat := StandardMaterial3D.new()
	rmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat.albedo_color = Color(col.r, col.g, col.b, 0.92)
	ring.material_override = rmat
	_vfx_root.add_child(ring)

	var pillar := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.28
	cyl.bottom_radius = 0.36
	cyl.height = 1.65
	pillar.mesh = cyl
	pillar.position = pos + Vector3(0, 0.82, 0)
	pillar.scale = Vector3(0.2, 1.0, 0.2)
	var pmat := StandardMaterial3D.new()
	pmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	pmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	pmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	pmat.albedo_color = Color(col.r, col.g, col.b, 0.55)
	pillar.material_override = pmat
	_vfx_root.add_child(pillar)

	add_camera_trauma(0.42 if is_special else 0.24)

	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_property(ring, "scale", Vector3(1.55, 1.0, 1.55), 0.48).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(rmat, "albedo_color:a", 0.0, 0.48)
	tw.tween_property(pillar, "scale", Vector3(1.15, 1.25, 1.15), 0.38).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(pmat, "albedo_color:a", 0.0, 0.44)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(ring):
			ring.queue_free()
		if is_instance_valid(pillar):
			pillar.queue_free()
	)


func play_attack_vfx(attacker_zone: String, side: String, is_direct: bool) -> void:
	var start_pos: Vector3 = get_zone_world_position(attacker_zone) + Vector3(0, 0.32, 0)
	var end_pos: Vector3 = Vector3(0.0, 0.38, -2.15 if side == "self" else 2.15)
	if not is_direct:
		end_pos = Vector3(0.0, 0.32, -0.88 if side == "self" else 0.88)

	var spear := MeshInstance3D.new()
	var smesh := SphereMesh.new()
	smesh.radius = 0.15
	smesh.height = 0.44
	spear.mesh = smesh
	spear.position = start_pos
	var smat := StandardMaterial3D.new()
	smat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	smat.albedo_color = Color(1.0, 0.38, 0.24)
	spear.material_override = smat
	_vfx_root.add_child(spear)

	var tw := create_tween()
	tw.tween_property(spear, "position", end_pos, 0.26).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_IN)
	tw.tween_callback(func() -> void:
		add_camera_trauma(0.50)
		if is_instance_valid(spear):
			spear.queue_free()
	)


func apply_board_snapshot(snapshot: Dictionary) -> void:
	var self_side: Dictionary = snapshot.get("self", {})
	var opp_side: Dictionary = snapshot.get("opponent", {})
	var chains: Array = snapshot.get("chain", [])

	var chain_by_zone: Dictionary = {}
	for item in chains:
		if item is Dictionary:
			var side_prefix: String = "self" if String(item.get("side", "")) == "self" else "oppo"
			var loc: String = String(item.get("location", ""))
			chain_by_zone["%s:%s" % [side_prefix, loc]] = int(item.get("chain_index", 1))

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
		else:
			if String(slot.get("sig", "")) != "":
				_clear_zone_visual(zk)

	_update_deck_and_pile_badges("self", self_side)
	_update_deck_and_pile_badges("oppo", opp_side)

	var opp_hand_cnt: int = int(opp_side.get("hand_count", 0))
	if opp_hand_cnt != _last_opp_hand_count:
		_last_opp_hand_count = opp_hand_cnt
		_rebuild_opponent_3d_hand(opp_hand_cnt)

	_refresh_zone_frames()


# ---------------- 内部构建：明亮自然遗迹庭院光照 + 上森苔 / 下樱花体素箱庭决斗场 ----------------

func _setup_environment_and_lighting() -> void:
	var world_env := WorldEnvironment.new()
	var env := Environment.new()
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.24, 0.36, 0.52)
	sky_mat.sky_horizon_color = Color(0.56, 0.64, 0.68)
	sky_mat.ground_bottom_color = Color(0.14, 0.18, 0.14)
	sky_mat.ground_horizon_color = Color(0.32, 0.38, 0.32)
	sky.sky_material = sky_mat
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.92
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.glow_enabled = true
	env.glow_intensity = 0.42
	env.glow_bloom = 0.08
	world_env.environment = env

	var cam_attr := CameraAttributesPractical.new()
	cam_attr.dof_blur_far_enabled = true
	cam_attr.dof_blur_far_distance = 10.5
	cam_attr.dof_blur_far_transition = 5.0
	cam_attr.dof_blur_amount = 0.03
	world_env.camera_attributes = cam_attr
	add_child(world_env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-58.0, -22.0, 0.0)
	sun.light_color = Color(1.0, 0.97, 0.90)
	sun.light_energy = 1.28
	sun.shadow_enabled = true
	add_child(sun)

	# 我方后场冷青色护盾补光 + 对手林地暖绿补光
	var self_fill := OmniLight3D.new()
	self_fill.position = Vector3(0.0, 0.85, 2.05)
	self_fill.light_color = Color(0.35, 0.78, 1.0)
	self_fill.light_energy = 0.65
	self_fill.omni_range = 4.8
	add_child(self_fill)


func _setup_camera() -> void:
	_camera_pivot = Node3D.new()
	_camera_pivot.name = "CameraPivot"
	add_child(_camera_pivot)

	_camera = Camera3D.new()
	_camera.fov = 35.0
	_camera.position = _base_cam_pos
	_camera.rotation_degrees = _base_cam_rot_deg
	_camera.current = true
	_camera_pivot.add_child(_camera)


func _build_voxel_diorama_stage() -> void:
	var stage_root := Node3D.new()
	stage_root.name = "VoxelDioramaStage"
	add_child(stage_root)

	# 1. 外围远景草坪与花毯底板（对齐截图：上半森绿苔原、下半暖樱花草甸）
	_add_box(stage_root, Vector3(0.0, -0.26, -2.55), Vector3(13.0, 0.24, 5.1), Color(0.26, 0.36, 0.16), false, 0.88)
	_add_box(stage_root, Vector3(0.0, -0.26, 2.55), Vector3(13.0, 0.24, 5.1), Color(0.58, 0.44, 0.44), false, 0.86)

	# 两侧体素樱花树冠簇（左下方与右下方粉白樱色层叠体素团块）
	var sakura_clusters := [
		Vector3(-4.15, 0.15, 1.65),
		Vector3(-3.95, 0.08, 2.55),
		Vector3(4.15, 0.15, 1.65),
		Vector3(3.95, 0.08, 2.55),
		Vector3(4.25, 0.20, 0.55),
	]
	for sp in sakura_clusters:
		_add_box(stage_root, sp, Vector3(1.25, 0.42, 1.25), Color(0.92, 0.62, 0.74), false, 0.82)
		_add_box(stage_root, sp + Vector3(0.12, 0.22, -0.10), Vector3(0.85, 0.30, 0.85), Color(0.97, 0.74, 0.84), false, 0.80)

	# 上半场两侧体素翠绿林冠簇
	var forest_clusters := [
		Vector3(-4.20, 0.24, -1.85),
		Vector3(-3.90, 0.14, -0.85),
		Vector3(4.20, 0.24, -1.95),
		Vector3(3.95, 0.14, -2.55),
	]
	for fp in forest_clusters:
		_add_box(stage_root, fp, Vector3(1.30, 0.52, 1.30), Color(0.16, 0.34, 0.14), false, 0.85)
		_add_box(stage_root, fp + Vector3(-0.10, 0.26, 0.10), Vector3(0.88, 0.34, 0.88), Color(0.24, 0.44, 0.18), false, 0.82)

	# 2. 中央古石板决斗主台面（上半古苔石色、下半樱落暖石色）
	_add_box(stage_root, Vector3(0.0, -0.07, -1.16), Vector3(6.25, 0.14, 2.32), Color(0.42, 0.44, 0.33), false, 0.78)
	_add_box(stage_root, Vector3(0.0, -0.07, 1.16), Vector3(6.25, 0.14, 2.32), Color(0.62, 0.56, 0.46), false, 0.75)

	# 四周残垣石砖护栏边墙
	_add_box(stage_root, Vector3(-3.16, 0.05, 0.0), Vector3(0.24, 0.18, 4.56), Color(0.52, 0.52, 0.46), false, 0.80)
	_add_box(stage_root, Vector3(3.16, 0.05, 0.0), Vector3(0.24, 0.18, 4.56), Color(0.52, 0.52, 0.46), false, 0.80)
	_add_box(stage_root, Vector3(0.0, 0.02, 0.0), Vector3(6.10, 0.03, 0.08), Color(0.46, 0.45, 0.40), false, 0.75)

	# 3. 我方后场前缘标志性湛蓝光栅能量护盾条（对齐截图底部的蓝色发光光幕！）
	var barrier := MeshInstance3D.new()
	var bmesh := BoxMesh.new()
	bmesh.size = Vector3(4.35, 0.16, 0.04)
	barrier.mesh = bmesh
	barrier.position = Vector3(0.0, 0.09, 2.16)
	var bmat := StandardMaterial3D.new()
	bmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	bmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	bmat.albedo_color = Color(0.22, 0.74, 1.0, 0.58)
	barrier.material_override = bmat
	stage_root.add_child(barrier)


func _build_companion_pedestals() -> void:
	# 左中下：我方伙伴【艾莉娅】八角石台座；右中上：对手伙伴石台座（严格对应参考图左右两侧伙伴站台位置！）
	var self_ped := _build_stone_pedestal(Vector3(-3.55, 0.02, 0.62), 0.58, Color(0.66, 0.62, 0.54))
	_self_mate_sprite = Sprite3D.new()
	_self_mate_sprite.texture = CardTextureCache.get_closeup_sprite(90000001, "", "", 0x21, 0x10)
	_self_mate_sprite.pixel_size = 0.0062
	_self_mate_sprite.position = Vector3(0, 0.56, 0)
	_self_mate_sprite.billboard = BaseMaterial3D.BILLBOARD_FIXED_Y
	_self_mate_sprite.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	self_ped.add_child(_self_mate_sprite)

	var opp_ped := _build_stone_pedestal(Vector3(3.55, 0.02, -0.78), 0.58, Color(0.48, 0.52, 0.42))
	_opp_mate_sprite = Sprite3D.new()
	_opp_mate_sprite.texture = CardTextureCache.get_closeup_sprite(90000008, "", "", 0x21, 0x20)
	_opp_mate_sprite.pixel_size = 0.0062
	_opp_mate_sprite.position = Vector3(0, 0.56, 0)
	_opp_mate_sprite.billboard = BaseMaterial3D.BILLBOARD_FIXED_Y
	_opp_mate_sprite.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	opp_ped.add_child(_opp_mate_sprite)


func _build_stone_pedestal(pos: Vector3, radius: float, col: Color) -> Node3D:
	var root := Node3D.new()
	root.position = pos
	add_child(root)

	var cyl := CylinderMesh.new()
	cyl.top_radius = radius
	cyl.bottom_radius = radius * 1.12
	cyl.height = 0.18
	cyl.radial_segments = 8
	var inst := MeshInstance3D.new()
	inst.mesh = cyl
	inst.position = Vector3(0, 0.09, 0)
	var mat := StandardMaterial3D.new()
	mat.albedo_color = col
	mat.roughness = 0.78
	inst.material_override = mat
	root.add_child(inst)
	return root


func _spawn_ambient_petals_and_motes() -> void:
	var particles := GPUParticles3D.new()
	particles.amount = 32
	particles.lifetime = 6.0
	particles.position = Vector3(0.0, 1.3, 0.6)
	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(3.8, 0.8, 2.6)
	pmat.gravity = Vector3(0.06, -0.05, 0.03)
	pmat.initial_velocity_min = 0.02
	pmat.initial_velocity_max = 0.08
	pmat.scale_min = 0.45
	pmat.scale_max = 1.0
	particles.process_material = pmat

	var quad := QuadMesh.new()
	quad.size = Vector2(0.042, 0.032)
	var qmat := StandardMaterial3D.new()
	qmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	qmat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	qmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	qmat.albedo_color = Color(1.0, 0.82, 0.88, 0.68)
	quad.material = qmat
	particles.draw_pass_1 = quad
	add_child(particles)


func _build_all_zones() -> void:
	# 1. 中央 5 列主怪兽区 + 魔陷区（严格对齐截图中的 5x4 石板网格）
	for seq in range(5):
		var self_x: float = COL_X[seq]
		var opp_x: float = COL_X[4 - seq]
		var self_s_emblem: int = 2 if (seq == 0 or seq == 4) else 1
		var opp_s_emblem: int = 2 if (seq == 0 or seq == 4) else 0
		_create_zone("self:M%d" % (seq + 1), "", Vector3(self_x, 0.012, 0.86), Color(0.68, 0.65, 0.56), 0)
		_create_zone("self:S%d" % (seq + 1), "", Vector3(self_x, 0.012, 1.68), Color(0.56, 0.66, 0.72), self_s_emblem)
		_create_zone("oppo:M%d" % (seq + 1), "", Vector3(opp_x, 0.012, -0.86), Color(0.52, 0.55, 0.46), 0)
		_create_zone("oppo:S%d" % (seq + 1), "", Vector3(opp_x, 0.012, -1.68), Color(0.48, 0.52, 0.44), opp_s_emblem)

	# 2. 中线额外怪兽区 EMZ（对齐第 2 列与第 4 列）
	_create_zone("shared:EMZ_L", "", Vector3(-0.84, 0.016, 0.0), Color(0.58, 0.60, 0.52), 3)
	_create_zone("shared:EMZ_R", "", Vector3(0.84, 0.016, 0.0), Color(0.58, 0.60, 0.52), 3)

	# 3. 场地魔法圆盘（左中线处鎏金黑曜圆盘，对应截图左侧圆盘徽记！）
	_create_circular_well_zone("self:F", "", Vector3(-2.16, 0.02, 0.14), 0.36, Color(0.84, 0.68, 0.28), Color(0.06, 0.14, 0.28))
	_create_circular_well_zone("oppo:F", "", Vector3(2.16, 0.02, -0.14), 0.36, Color(0.56, 0.58, 0.48), Color(0.08, 0.12, 0.10))

	# 4. 墓地与除外区双圆石井（对应截图右侧下方的双圆黑井与左上方的对手双圆黑井！）
	_create_circular_well_zone("self:BAN", "0", Vector3(2.48, 0.02, 0.76), 0.30, Color(0.64, 0.62, 0.54), Color(0.06, 0.05, 0.09))
	_create_circular_well_zone("self:GY", "0", Vector3(2.38, 0.02, 1.42), 0.34, Color(0.66, 0.64, 0.56), Color(0.05, 0.05, 0.08))
	_create_circular_well_zone("oppo:BAN", "0", Vector3(-2.48, 0.02, -0.76), 0.30, Color(0.50, 0.52, 0.44), Color(0.06, 0.05, 0.09))
	_create_circular_well_zone("oppo:GY", "0", Vector3(-2.38, 0.02, -1.42), 0.34, Color(0.52, 0.54, 0.46), Color(0.05, 0.05, 0.08))

	# 5. 四角微倾立体卡组与额外卡组叠堆（左下我方额外、右下我方主卡组、左上对手主卡组、右上对手额外！）
	_create_deck_pedestal_zone("self:EX", "15", Vector3(-2.48, 0.02, 2.02), -16.0)
	_create_deck_pedestal_zone("self:DECK", "40", Vector3(2.48, 0.02, 2.02), 16.0)
	_create_deck_pedestal_zone("oppo:DECK", "40", Vector3(-2.48, 0.02, -2.02), -16.0)
	_create_deck_pedestal_zone("oppo:EX", "15", Vector3(2.48, 0.02, -2.02), 16.0)

	_self_deck_stack = _build_card_stack(_zone_nodes["self:DECK"]["root"])
	_opp_deck_stack = _build_card_stack(_zone_nodes["oppo:DECK"]["root"])
	_self_ex_stack = _build_card_stack(_zone_nodes["self:EX"]["root"], 0.10)
	_opp_ex_stack = _build_card_stack(_zone_nodes["oppo:EX"]["root"], 0.10)


func _build_card_stack(parent: Node3D, thickness: float = 0.18) -> MeshInstance3D:
	# 石质卡槽托盘
	var tray := MeshInstance3D.new()
	var tmesh := BoxMesh.new()
	tmesh.size = Vector3(0.62, 0.06, 0.82)
	tray.mesh = tmesh
	tray.position = Vector3(0, 0.03, 0)
	var tmat := StandardMaterial3D.new()
	tmat.albedo_color = Color(0.54, 0.53, 0.46)
	tmat.roughness = 0.75
	tray.material_override = tmat
	parent.add_child(tray)

	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = Vector3(0.50, thickness, 0.70)
	inst.mesh = mesh
	inst.position = Vector3(0, 0.06 + thickness * 0.5, 0)
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = CardTextureCache.get_sleeve_texture()
	mat.roughness = 0.42
	inst.material_override = mat
	parent.add_child(inst)
	return inst


func _create_zone(zone_key: String, short_tag: String, pos: Vector3, base_tint: Color, emblem_kind: int) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	add_child(zroot)

	var tile_mesh := PlaneMesh.new()
	tile_mesh.size = Vector2(0.76, 0.76)
	var frame_inst := MeshInstance3D.new()
	frame_inst.mesh = tile_mesh
	frame_inst.material_override = _shared_zone_mat
	frame_inst.set_instance_shader_parameter("zone_tint", base_tint)
	frame_inst.set_instance_shader_parameter("highlight_mode", 0)
	frame_inst.set_instance_shader_parameter("emblem_kind", emblem_kind)
	zroot.add_child(frame_inst)

	_attach_zone_pick_and_label(zroot, zone_key, short_tag, frame_inst)


func _create_circular_well_zone(zone_key: String, short_tag: String, pos: Vector3, radius: float, rim_col: Color, core_col: Color) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	add_child(zroot)

	var outer_cyl := CylinderMesh.new()
	outer_cyl.top_radius = radius
	outer_cyl.bottom_radius = radius * 1.12
	outer_cyl.height = 0.11
	outer_cyl.radial_segments = 12
	var rim_inst := MeshInstance3D.new()
	rim_inst.mesh = outer_cyl
	rim_inst.position = Vector3(0, 0.055, 0)
	var rmat := StandardMaterial3D.new()
	rmat.albedo_color = rim_col
	rmat.roughness = 0.55
	rim_inst.material_override = rmat
	zroot.add_child(rim_inst)

	var inner_cyl := CylinderMesh.new()
	inner_cyl.top_radius = radius * 0.72
	inner_cyl.bottom_radius = radius * 0.72
	inner_cyl.height = 0.12
	inner_cyl.radial_segments = 20
	var core_inst := MeshInstance3D.new()
	core_inst.mesh = inner_cyl
	core_inst.position = Vector3(0, 0.058, 0)
	var cmat := StandardMaterial3D.new()
	cmat.albedo_color = core_col
	cmat.roughness = 0.25
	core_inst.material_override = cmat
	zroot.add_child(core_inst)

	_attach_zone_pick_and_label(zroot, zone_key, short_tag, null, cmat)


func _create_deck_pedestal_zone(zone_key: String, short_tag: String, pos: Vector3, yaw_deg: float) -> void:
	var zroot := Node3D.new()
	zroot.name = zone_key.replace(":", "_")
	zroot.position = pos
	zroot.rotation_degrees = Vector3(0.0, yaw_deg, 0.0)
	add_child(zroot)

	_attach_zone_pick_and_label(zroot, zone_key, short_tag, null)


func _attach_zone_pick_and_label(
	zroot: Node3D,
	zone_key: String,
	short_tag: String,
	frame_inst: MeshInstance3D,
	well_mat: StandardMaterial3D = null
) -> void:
	var area := Area3D.new()
	area.input_ray_pickable = true
	var col_shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(0.76, 0.42, 0.78)
	col_shape.shape = box
	col_shape.position = Vector3(0, 0.16, 0)
	area.add_child(col_shape)
	area.input_event.connect(func(_cam: Node, event: InputEvent, _p: Vector3, _n: Vector3, _idx: int) -> void:
		if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
			var slot_info: Dictionary = _zone_nodes.get(zone_key, {})
			zone_clicked.emit(zone_key, slot_info.get("card_data", {}))
	)
	area.mouse_entered.connect(func() -> void:
		var slot_info: Dictionary = _zone_nodes.get(zone_key, {})
		var cdata: Dictionary = slot_info.get("card_data", {})
		if not cdata.is_empty():
			zone_hovered.emit(cdata)
	)
	zroot.add_child(area)

	var lbl := Label3D.new()
	lbl.text = short_tag
	lbl.font_size = 22
	lbl.pixel_size = 0.0040
	lbl.position = Vector3(0, 0.22, 0.30)
	lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	lbl.no_depth_test = true
	lbl.outline_size = 7
	lbl.outline_modulate = Color(0.02, 0.03, 0.06, 0.92)
	lbl.modulate = Color(0.92, 0.95, 1.0, 0.85)
	zroot.add_child(lbl)

	var card_root := Node3D.new()
	card_root.name = "CardRoot"
	zroot.add_child(card_root)

	_zone_nodes[zone_key] = {
		"root": zroot,
		"frame_inst": frame_inst,
		"well_mat": well_mat,
		"short_tag": short_tag,
		"label_3d": lbl,
		"card_root": card_root,
		"holo_sprite": null,
		"card_data": {},
		"sig": "",
	}


func _collect_side_desired(side_prefix: String, side_data: Dictionary, chain_by_zone: Dictionary, out_map: Dictionary) -> void:
	var monsters: Array = side_data.get("monsters", [])
	for m in monsters:
		if m is Dictionary:
			var seq: int = int(m.get("sequence", 0))
			var zk: String = _resolve_monster_zone_key(side_prefix, seq)
			if _zone_nodes.has(zk):
				var ch_idx: int = int(chain_by_zone.get("%s:M%d" % [side_prefix, seq + 1], 0))
				out_map[zk] = {"card": m, "is_monster": true, "is_opp": side_prefix == "oppo", "chain_idx": ch_idx}

	var spells: Array = side_data.get("spells", [])
	for s in spells:
		if s is Dictionary:
			var seq: int = int(s.get("sequence", 0))
			var zk: String = ("%s:F" % side_prefix) if seq == 5 else ("%s:S%d" % [side_prefix, seq + 1])
			if _zone_nodes.has(zk):
				var ch_idx: int = int(chain_by_zone.get("%s:S%d" % [side_prefix, seq + 1], 0))
				out_map[zk] = {"card": s, "is_monster": false, "is_opp": side_prefix == "oppo", "chain_idx": ch_idx}


func _resolve_monster_zone_key(side_prefix: String, seq: int) -> String:
	if seq >= 0 and seq <= 4:
		return "%s:M%d" % [side_prefix, seq + 1]
	if side_prefix == "self":
		return "shared:EMZ_L" if seq == 5 else "shared:EMZ_R"
	return "shared:EMZ_R" if seq == 5 else "shared:EMZ_L"


func _make_card_sig(c: Dictionary, chain_idx: int) -> String:
	return "%d|%s|%s|%d|%d|%d|%d" % [
		int(c.get("code", 0)),
		str(bool(c.get("is_hidden", false))),
		String(c.get("position", "")),
		int(c.get("attack", 0)),
		int(c.get("defense", 0)),
		int(c.get("overlay_count", 0)),
		chain_idx,
	]


func _clear_zone_visual(zone_key: String) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	slot["card_data"] = {}
	slot["sig"] = ""
	slot["holo_sprite"] = null
	var croot: Node3D = slot["card_root"]
	for ch in croot.get_children():
		ch.queue_free()
	var lbl: Label3D = slot["label_3d"]
	lbl.text = slot["short_tag"]
	lbl.modulate = Color(0.85, 0.90, 0.98, 0.72)


func _sync_zone_card_visual(
	zone_key: String,
	card_data: Dictionary,
	is_monster_zone: bool,
	is_opponent: bool,
	chain_idx: int,
	animate_entrance: bool
) -> void:
	var slot: Dictionary = _zone_nodes[zone_key]
	slot["card_data"] = card_data
	slot["holo_sprite"] = null
	var croot: Node3D = slot["card_root"]
	for ch in croot.get_children():
		ch.queue_free()

	var code: int = int(card_data.get("code", 0))
	var is_hidden: bool = bool(card_data.get("is_hidden", false)) or code <= 0
	var pos_text: String = String(card_data.get("position", "")).to_lower()
	var is_defense: bool = pos_text.contains("def")
	var card_type: int = int(card_data.get("type", 0))
	var attribute: int = int(card_data.get("attribute", 0))
	var art_path: String = String(card_data.get("art_path", ""))
	var closeup_path: String = String(card_data.get("closeup_path", ""))

	var card_holder_3d := Node3D.new()
	croot.add_child(card_holder_3d)

	var border_box := MeshInstance3D.new()
	var bmesh := BoxMesh.new()
	bmesh.size = Vector3(0.52, 0.018, 0.72)
	border_box.mesh = bmesh
	var bmat := StandardMaterial3D.new()
	bmat.albedo_color = Color(0.86, 0.72, 0.36) if not is_hidden else Color(0.46, 0.40, 0.28)
	bmat.metallic = 0.50
	bmat.roughness = 0.36
	border_box.material_override = bmat
	card_holder_3d.add_child(border_box)

	var card_plane := MeshInstance3D.new()
	var pmesh := PlaneMesh.new()
	pmesh.size = Vector2(0.47, 0.67)
	card_plane.mesh = pmesh
	card_plane.position = Vector3(0, 0.010, 0)
	var cmat := StandardMaterial3D.new()
	cmat.roughness = 0.42
	cmat.albedo_texture = CardTextureCache.get_sleeve_texture() if is_hidden else CardTextureCache.get_card_art(code, art_path, card_type, attribute)
	card_plane.material_override = cmat
	card_holder_3d.add_child(card_plane)

	var yaw: float = 180.0 if is_opponent else 0.0
	if is_defense:
		yaw += 90.0
	card_holder_3d.position = Vector3(0, 0.022, 0)
	card_holder_3d.rotation_degrees = Vector3(0, yaw, 0)

	var lbl: Label3D = slot["label_3d"]
	if is_monster_zone and not is_hidden:
		var holo := Sprite3D.new()
		holo.texture = CardTextureCache.get_closeup_sprite(code, closeup_path, art_path, card_type, attribute)
		var tex_h: float = maxf(1.0, float(holo.texture.get_height()))
		holo.pixel_size = 0.54 / tex_h
		holo.position = Vector3(0, 0.40, -0.03)
		holo.billboard = BaseMaterial3D.BILLBOARD_FIXED_Y
		holo.shaded = false
		holo.alpha_cut = SpriteBase3D.ALPHA_CUT_DISCARD
		if closeup_path == "" and art_path == "":
			holo.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
		croot.add_child(holo)
		slot["holo_sprite"] = holo

		if animate_entrance:
			holo.scale = Vector3(0.15, 0.05, 0.15)
			var htw := create_tween()
			htw.tween_property(holo, "scale", Vector3.ONE, 0.34).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)

		var atk: int = int(card_data.get("attack", 0))
		var def_val: int = int(card_data.get("defense", 0))
		var ov: int = int(card_data.get("overlay_count", 0))
		var stat_str: String = "%d / %d" % [atk, def_val]
		if (card_type & 0x4000000) != 0:
			stat_str = "ATK %d" % atk
		if ov > 0:
			stat_str += " ★%d" % ov
		lbl.text = stat_str
		lbl.modulate = Color(0.56, 0.94, 1.0, 1.0) if is_defense else Color(1.0, 0.95, 0.62, 1.0)
	elif not is_hidden:
		lbl.text = String(card_data.get("name", "")).substr(0, 6)
		lbl.modulate = Color(0.66, 1.0, 0.88, 0.98)
	else:
		lbl.text = ""

	if animate_entrance:
		card_holder_3d.position = Vector3(0, 0.48, 0.25 if not is_opponent else -0.25)
		card_holder_3d.scale = Vector3(0.35, 0.35, 0.35)
		var tw := create_tween()
		tw.set_parallel(true)
		tw.tween_property(card_holder_3d, "position", Vector3(0, 0.022, 0), 0.30).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		tw.tween_property(card_holder_3d, "scale", Vector3.ONE, 0.30).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)

	if chain_idx > 0:
		var cl_lbl := Label3D.new()
		cl_lbl.text = "⛓ %d" % chain_idx
		cl_lbl.font_size = 30
		cl_lbl.pixel_size = 0.0048
		cl_lbl.position = Vector3(0, 0.82, 0)
		cl_lbl.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		cl_lbl.no_depth_test = true
		cl_lbl.modulate = Color(1.0, 0.84, 0.22, 1.0)
		cl_lbl.outline_size = 8
		croot.add_child(cl_lbl)


func _update_deck_and_pile_badges(side_prefix: String, side_data: Dictionary) -> void:
	var deck_cnt: int = int(side_data.get("deck_count", 0))
	var gy_cnt: int = int(side_data.get("grave_count", 0))
	var ban_cnt: int = int(side_data.get("banished_count", 0))
	var ex_cnt: int = int(side_data.get("extra_count", 0))

	_set_pile_label("%s:DECK" % side_prefix, "%d" % deck_cnt if deck_cnt > 0 else "", deck_cnt > 0)
	_set_pile_label("%s:GY" % side_prefix, "%d" % gy_cnt if gy_cnt > 0 else "", gy_cnt > 0)
	_set_pile_label("%s:BAN" % side_prefix, "%d" % ban_cnt if ban_cnt > 0 else "", ban_cnt > 0)
	_set_pile_label("%s:EX" % side_prefix, "%d" % ex_cnt if ex_cnt > 0 else "", ex_cnt > 0)

	# 墓地/除外井有卡时亮起幽紫/绯红微光
	_set_well_glow("%s:GY" % side_prefix, gy_cnt > 0, Color(0.56, 0.34, 0.95))
	_set_well_glow("%s:BAN" % side_prefix, ban_cnt > 0, Color(0.92, 0.34, 0.62))

	var stack_mesh: MeshInstance3D = _self_deck_stack if side_prefix == "self" else _opp_deck_stack
	if is_instance_valid(stack_mesh):
		stack_mesh.visible = deck_cnt > 0
		var h_ratio: float = clampf(float(deck_cnt) / 40.0, 0.15, 1.15)
		stack_mesh.scale = Vector3(1.0, h_ratio, 1.0)

	var ex_mesh: MeshInstance3D = _self_ex_stack if side_prefix == "self" else _opp_ex_stack
	if is_instance_valid(ex_mesh):
		ex_mesh.visible = ex_cnt > 0


func _set_well_glow(zone_key: String, has_cards: bool, glow_col: Color) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var wmat: StandardMaterial3D = _zone_nodes[zone_key].get("well_mat", null)
	if wmat != null:
		wmat.emission_enabled = has_cards
		if has_cards:
			wmat.emission = glow_col
			wmat.emission_energy_multiplier = 0.85


func _set_pile_label(zone_key: String, txt: String, active: bool) -> void:
	if not _zone_nodes.has(zone_key):
		return
	var lbl: Label3D = _zone_nodes[zone_key]["label_3d"]
	lbl.text = txt
	lbl.modulate = Color(1.0, 0.94, 0.72, 0.96) if active else Color(0.68, 0.74, 0.84, 0.0)


func _rebuild_opponent_3d_hand(hand_count: int) -> void:
	for ch in _opp_hand_root.get_children():
		ch.queue_free()

	var clamped: int = mini(hand_count, 12)
	if clamped <= 0:
		return

	# 对齐参考图顶端正中央扇形卡背排布！
	var spacing: float = minf(0.34, 2.2 / float(maxi(1, clamped)))
	var start_x: float = -float(clamped - 1) * spacing * 0.5
	for i in range(clamped):
		var rel: float = float(i) - float(clamped - 1) * 0.5
		var card_back := MeshInstance3D.new()
		var q := BoxMesh.new()
		q.size = Vector3(0.42, 0.60, 0.012)
		card_back.mesh = q
		card_back.position = Vector3(start_x + float(i) * spacing, 0.52, -2.28 - absf(rel) * 0.03)
		card_back.rotation_degrees = Vector3(32.0, 0.0, rel * -3.2)
		var mat := StandardMaterial3D.new()
		mat.albedo_texture = CardTextureCache.get_sleeve_texture()
		card_back.material_override = mat
		_opp_hand_root.add_child(card_back)


func _refresh_zone_frames() -> void:
	for zk in _zone_nodes.keys():
		var slot: Dictionary = _zone_nodes[zk]
		var hl: String = String(_zone_highlights.get(zk, ""))
		var inst: MeshInstance3D = slot.get("frame_inst", null)
		if inst != null:
			var mode_val: int = 0
			match hl:
				"action": mode_val = 1
				"select": mode_val = 2
				"attack": mode_val = 3
			inst.set_instance_shader_parameter("highlight_mode", mode_val)
		else:
			var wmat: StandardMaterial3D = slot.get("well_mat", null)
			if wmat != null and hl != "":
				wmat.emission_enabled = true
				wmat.emission = Color(0.76, 0.98, 0.22)
				wmat.emission_energy_multiplier = 1.6


func _add_box(
	parent: Node3D,
	pos: Vector3,
	sz: Vector3,
	col: Color,
	emissive: bool = false,
	rough: float = 0.72,
	metal: float = 0.08
) -> MeshInstance3D:
	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = sz
	inst.mesh = mesh
	inst.position = pos
	var mat := StandardMaterial3D.new()
	mat.albedo_color = col
	mat.roughness = rough
	mat.metallic = metal
	if emissive:
		mat.emission_enabled = true
		mat.emission = col
		mat.emission_energy_multiplier = 1.65
	inst.material_override = mat
	parent.add_child(inst)
	return inst
