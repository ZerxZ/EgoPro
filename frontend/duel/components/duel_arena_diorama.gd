extends Node3D
class_name DuelArenaDiorama
## DuelArenaDiorama — Spacious Master Duel-proportioned seamless arena floor + glowing Playable Guide rails.
## Supports optional runtime BYOD playmat texture override via apply_skin_mat_texture().

var _idle_clock: float = 0.0
var _frontier_mat: StandardMaterial3D
var _guide_self_mat: StandardMaterial3D
var _guide_opp_mat: StandardMaterial3D
var _mat_surface_mesh: MeshInstance3D
var _mat_base_mat: StandardMaterial3D
var _half_tint_meshes: Array[MeshInstance3D] = []
var _base_skin_tex: Texture2D = null
var _field_override_tex: Texture2D = null
var _guide_mode: String = "self" # "self" | "oppo" | "chain"
var _is_mobile: bool = false
var _pulse_accum: float = 0.0


func _ready() -> void:
	_is_mobile = OS.has_feature("mobile") or OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"
	_build_spacious_arena()
	# 移动端跳过 GPUParticles3D 浮尘粒子，避免 GL Compatibility Transform-Feedback 额外开销
	if not _is_mobile:
		_spawn_ambient_dust()


func set_playable_guide_mode(mode: String) -> void:
	if _guide_mode != mode:
		_guide_mode = mode
		_pulse_accum = 99.0


func apply_skin_mat_texture(tex: Texture2D) -> void:
	_base_skin_tex = tex
	_refresh_mat_surface()


func apply_field_spell_texture(tex: Texture2D) -> void:
	if _field_override_tex == tex:
		return
	_field_override_tex = tex
	_refresh_mat_surface()


func _refresh_mat_surface() -> void:
	if not is_instance_valid(_mat_base_mat):
		return
	var active_tex: Texture2D = _field_override_tex if _field_override_tex != null else _base_skin_tex
	if active_tex != null:
		_mat_base_mat.albedo_texture = active_tex
		_mat_base_mat.albedo_color = Color(0.68, 0.68, 0.72) if _field_override_tex != null else Color(0.56, 0.56, 0.62)
		for m in _half_tint_meshes:
			if is_instance_valid(m):
				m.visible = false
	else:
		_mat_base_mat.albedo_texture = null
		_mat_base_mat.albedo_color = Color(0.25, 0.23, 0.19)
		for m in _half_tint_meshes:
			if is_instance_valid(m):
				m.visible = true


func _process(delta: float) -> void:
	if not is_visible_in_tree():
		return
	_idle_clock += delta
	var step_dt := delta
	if _is_mobile:
		# 移动端导光条呼吸动画按 ~15Hz 更新，视觉平滑且减少 75% 材质 uniform 上传
		_pulse_accum += delta
		if _pulse_accum < 0.066:
			return
		step_dt = minf(_pulse_accum, 0.20)
		_pulse_accum = 0.0
	var lerp_t := minf(1.0, step_dt * 9.0)
	var pulse := 0.78 + 0.22 * sin(_idle_clock * 3.0)

	if is_instance_valid(_frontier_mat):
		var f_col: Color
		var f_energy: float
		match _guide_mode:
			"chain":
				f_col = Color(1.0, 0.84, 0.26)
				f_energy = 1.35 * pulse
			"oppo":
				f_col = Color(0.98, 0.34, 0.42)
				f_energy = 0.78 * pulse
			_:
				f_col = Color(0.24, 0.82, 1.0)
				f_energy = 0.78 * pulse
		_frontier_mat.albedo_color = _frontier_mat.albedo_color.lerp(f_col, lerp_t)
		_frontier_mat.emission = _frontier_mat.emission.lerp(f_col, lerp_t)
		_frontier_mat.emission_energy_multiplier = f_energy

	if is_instance_valid(_guide_self_mat):
		var active_self := (_guide_mode == "self" or _guide_mode == "chain")
		var scol := Color(1.0, 0.84, 0.28) if _guide_mode == "chain" else Color(0.22, 0.82, 1.0)
		_guide_self_mat.albedo_color = _guide_self_mat.albedo_color.lerp(
			Color(scol.r, scol.g, scol.b, 0.88 if active_self else 0.16), lerp_t
		)
		_guide_self_mat.emission = _guide_self_mat.emission.lerp(scol, lerp_t)
		_guide_self_mat.emission_energy_multiplier = (1.65 * pulse) if active_self else 0.18

	if is_instance_valid(_guide_opp_mat):
		var active_opp := (_guide_mode == "oppo")
		var ocol := Color(1.0, 0.26, 0.44)
		_guide_opp_mat.albedo_color = _guide_opp_mat.albedo_color.lerp(
			Color(ocol.r, ocol.g, ocol.b, 0.90 if active_opp else 0.16), lerp_t
		)
		_guide_opp_mat.emission = _guide_opp_mat.emission.lerp(ocol, lerp_t)
		_guide_opp_mat.emission_energy_multiplier = (1.65 * pulse) if active_opp else 0.18


func _build_spacious_arena() -> void:
	# 1. Edge-to-edge seamless atmospheric sanctuary floor (no boxy frame walls or distracting outer blocks!)
	_add_box(Vector3(0.0, -0.26, 0.0), Vector3(32.0, 0.20, 22.0), Color(0.09, 0.11, 0.15), 0.92, 0.05)

	# 2. Wide seamless Master Duel arena playmat surface (subtle warm antique stone / slate base)
	_mat_surface_mesh = MeshInstance3D.new()
	var mat_plane := PlaneMesh.new()
	mat_plane.size = Vector2(11.6, 7.6)
	_mat_surface_mesh.mesh = mat_plane
	_mat_surface_mesh.position = Vector3(0.0, -0.02, 0.0)
	_mat_base_mat = StandardMaterial3D.new()
	_mat_base_mat.albedo_color = Color(0.25, 0.23, 0.19)
	_mat_base_mat.roughness = 0.84
	_mat_base_mat.metallic = 0.08
	_mat_surface_mesh.material_override = _mat_base_mat
	add_child(_mat_surface_mesh)

	# Subtle dual-half tint strips (hidden automatically when a custom BYOD mat or Field Spell texture is active)
	_half_tint_meshes.clear()
	_half_tint_meshes.append(_add_box(Vector3(0.0, -0.015, -1.32), Vector3(6.60, 0.012, 2.52), Color(0.22, 0.21, 0.20), 0.86, 0.06))
	_half_tint_meshes.append(_add_box(Vector3(0.0, -0.015, 1.32), Vector3(6.60, 0.012, 2.52), Color(0.27, 0.25, 0.21), 0.84, 0.06))

	# Subtle dark bronze inlaid field perimeter lines (flush with the stone floor — zero raised clutter!)
	var inlay_col := Color(0.36, 0.31, 0.23)
	_add_box(Vector3(0.0, -0.004, -2.26), Vector3(4.56, 0.008, 0.026), inlay_col, 0.60, 0.25)
	_add_box(Vector3(0.0, -0.004, 2.26), Vector3(4.56, 0.008, 0.026), inlay_col, 0.60, 0.25)

	# 3. Center frontier groove & luminous energy line (stops cleanly outside EMZ_L / EMZ_R!)
	var dmat := StandardMaterial3D.new()
	dmat.albedo_color = Color(0.28, 0.80, 1.0)
	dmat.emission_enabled = true
	dmat.emission = Color(0.24, 0.78, 1.0)
	dmat.emission_energy_multiplier = 0.78
	dmat.roughness = 0.30
	_frontier_mat = dmat
	for seg in [[Vector3(-2.32, 0.006, 0.0), 1.96], [Vector3(0.0, 0.006, 0.0), 0.84], [Vector3(2.32, 0.006, 0.0), 1.96]]:
		var div := MeshInstance3D.new()
		var dmesh := BoxMesh.new()
		dmesh.size = Vector3(float(seg[1]), 0.010, 0.028)
		div.mesh = dmesh
		div.position = seg[0]
		div.material_override = dmat
		add_child(div)

	# 4. Iconic Master Duel Playable Guide light bars (top crimson for opponent turn, bottom cyan for player turn)
	_guide_self_mat = _make_guide_mat(Color(0.22, 0.82, 1.0))
	_guide_opp_mat = _make_guide_mat(Color(1.0, 0.26, 0.44))
	_add_guide_strip(Vector3(0.0, 0.009, 2.29), Vector3(4.42, 0.012, 0.055), _guide_self_mat)
	_add_guide_strip(Vector3(0.0, 0.009, -2.29), Vector3(4.42, 0.012, 0.055), _guide_opp_mat)


func _make_guide_mat(col: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = Color(col.r, col.g, col.b, 0.82)
	m.emission_enabled = true
	m.emission = col
	m.emission_energy_multiplier = 1.4
	return m


func _add_guide_strip(pos: Vector3, sz: Vector3, mat: StandardMaterial3D) -> void:
	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = sz
	inst.mesh = mesh
	inst.position = pos
	inst.material_override = mat
	add_child(inst)


func _spawn_ambient_dust() -> void:
	var particles := GPUParticles3D.new()
	particles.amount = 18
	particles.lifetime = 7.5
	particles.position = Vector3(0.0, 1.3, 0.2)
	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(4.8, 0.6, 3.0)
	pmat.gravity = Vector3(0.03, -0.02, 0.01)
	pmat.initial_velocity_min = 0.01
	pmat.initial_velocity_max = 0.04
	pmat.scale_min = 0.35
	pmat.scale_max = 0.72
	particles.process_material = pmat

	var quad := QuadMesh.new()
	quad.size = Vector2(0.032, 0.024)
	var qmat := StandardMaterial3D.new()
	qmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	qmat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	qmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	qmat.albedo_color = Color(0.86, 0.90, 1.0, 0.32)
	quad.material = qmat
	particles.draw_pass_1 = quad
	add_child(particles)


func _add_box(pos: Vector3, sz: Vector3, col: Color, rough: float, metal: float = 0.10) -> MeshInstance3D:
	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = sz
	inst.mesh = mesh
	inst.position = pos
	var mat := StandardMaterial3D.new()
	mat.albedo_color = col
	mat.roughness = rough
	mat.metallic = metal
	inst.material_override = mat
	add_child(inst)
	return inst
