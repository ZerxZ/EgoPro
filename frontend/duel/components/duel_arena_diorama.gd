extends Node3D
class_name DuelArenaDiorama
## DuelArenaDiorama — Symmetrical Master Duel / HD-2D terraced stone sanctuary arena framing the 30° telephoto board cleanly.

var _idle_clock: float = 0.0
var _lantern_mats: Array[StandardMaterial3D] = []
var _frontier_mat: StandardMaterial3D
var _guide_mode: String = "self" # "self" | "oppo" | "chain"


func _ready() -> void:
	_build_sanctuary_arena()
	_spawn_ambient_petals()


func set_playable_guide_mode(mode: String) -> void:
	_guide_mode = mode


func _process(delta: float) -> void:
	_idle_clock += delta
	var pulse := 1.15 + sin(_idle_clock * 2.1) * 0.25
	for m in _lantern_mats:
		if is_instance_valid(m):
			m.emission_energy_multiplier = pulse
	if is_instance_valid(_frontier_mat):
		var target_col: Color
		var energy: float
		match _guide_mode:
			"chain":
				target_col = Color(1.0, 0.84, 0.24)
				energy = 1.15 + absf(sin(_idle_clock * 5.2)) * 0.65
			"oppo":
				target_col = Color(0.98, 0.34, 0.28)
				energy = 0.72 + absf(sin(_idle_clock * 3.0)) * 0.42
			_:
				target_col = Color(0.26, 0.80, 1.0)
				energy = 0.72 + absf(sin(_idle_clock * 2.6)) * 0.42
		_frontier_mat.albedo_color = _frontier_mat.albedo_color.lerp(target_col, minf(1.0, delta * 9.0))
		_frontier_mat.emission = _frontier_mat.emission.lerp(target_col, minf(1.0, delta * 9.0))
		_frontier_mat.emission_energy_multiplier = energy


func _build_sanctuary_arena() -> void:
	# Wide seamless outer courtyard plane (covers full 16:9 / 21:9 telephoto view with zero exposed slab edges)
	_add_box(Vector3(0.0, -0.34, 0.0), Vector3(26.0, 0.24, 18.0), Color(0.11, 0.15, 0.21), 0.90)

	# Symmetrical terraced stone promenade around the duel field
	_add_box(Vector3(0.0, -0.20, 0.0), Vector3(9.4, 0.16, 6.9), Color(0.18, 0.22, 0.29), 0.84)
	_add_box(Vector3(0.0, -0.14, 0.0), Vector3(7.45, 0.12, 5.55), Color(0.24, 0.27, 0.34), 0.80)

	# Dual-tone Master Duel mat slabs (cool twilight slate opponent half vs warm sandstone self half)
	_add_box(Vector3(0.0, -0.07, -1.28), Vector3(6.88, 0.14, 2.52), Color(0.23, 0.28, 0.36), 0.76)
	_add_box(Vector3(0.0, -0.07, 1.28), Vector3(6.88, 0.14, 2.52), Color(0.30, 0.33, 0.40), 0.74)

	# Crisp metallic gold-bronze perimeter border framing the duel mat symmetrically
	var trim_col := Color(0.56, 0.48, 0.34)
	_add_box(Vector3(-3.50, 0.03, 0.0), Vector3(0.14, 0.14, 5.18), trim_col, 0.55)
	_add_box(Vector3(3.50, 0.03, 0.0), Vector3(0.14, 0.14, 5.18), trim_col, 0.55)
	_add_box(Vector3(0.0, 0.03, -2.59), Vector3(7.14, 0.14, 0.14), trim_col, 0.55)
	_add_box(Vector3(0.0, 0.03, 2.59), Vector3(7.14, 0.14, 0.14), trim_col, 0.55)

	# Center frontier divider line (3 clean segments stopping neatly outside EMZ_L / EMZ_R tiles — MDPro3 PlayableGuide)
	var dmat := StandardMaterial3D.new()
	dmat.albedo_color = Color(0.32, 0.74, 0.96)
	dmat.emission_enabled = true
	dmat.emission = Color(0.24, 0.68, 0.96)
	dmat.emission_energy_multiplier = 0.72
	dmat.roughness = 0.35
	_frontier_mat = dmat
	for seg in [[Vector3(-2.34, 0.008, 0.0), 2.16], [Vector3(0.0, 0.008, 0.0), 0.84], [Vector3(2.34, 0.008, 0.0), 2.16]]:
		var div := MeshInstance3D.new()
		var dmesh := BoxMesh.new()
		dmesh.size = Vector3(float(seg[1]), 0.014, 0.042)
		div.mesh = dmesh
		div.position = seg[0]
		div.material_override = dmat
		add_child(div)

	# Symmetrical HD-2D stone corner lanterns & voxel courtyard pillars well outside play zones (|x| >= 4.05)
	var corner_lanterns := [
		Vector3(-4.15, 0.0, -2.25), Vector3(4.15, 0.0, -2.25),
		Vector3(-4.15, 0.0, 2.25), Vector3(4.15, 0.0, 2.25),
	]
	for p in corner_lanterns:
		_build_stone_lantern(p, p.z > 0.0)

	# Subtle symmetrical outer cedar/stone terrace blocks framing left & right edges identically
	for side_x in [-5.15, 5.15]:
		_add_box(Vector3(side_x, 0.02, -1.10), Vector3(1.15, 0.32, 1.35), Color(0.17, 0.24, 0.28), 0.86)
		_add_box(Vector3(side_x, 0.02, 1.10), Vector3(1.15, 0.32, 1.35), Color(0.20, 0.24, 0.31), 0.86)
		_add_box(Vector3(side_x * 0.96, 0.22, -1.10), Vector3(0.76, 0.22, 0.86), Color(0.16, 0.30, 0.26), 0.84)
		_add_box(Vector3(side_x * 0.96, 0.22, 1.10), Vector3(0.76, 0.22, 0.86), Color(0.24, 0.28, 0.38), 0.84)


func _build_stone_lantern(pos: Vector3, is_self_side: bool) -> void:
	var root := Node3D.new()
	root.position = pos
	add_child(root)

	var base_m := MeshInstance3D.new()
	var bmesh := BoxMesh.new()
	bmesh.size = Vector3(0.46, 0.20, 0.46)
	base_m.mesh = bmesh
	base_m.position = Vector3(0.0, 0.10, 0.0)
	var smat := StandardMaterial3D.new()
	smat.albedo_color = Color(0.32, 0.35, 0.42)
	smat.roughness = 0.78
	base_m.material_override = smat
	root.add_child(base_m)

	var core := MeshInstance3D.new()
	var cmesh := BoxMesh.new()
	cmesh.size = Vector3(0.26, 0.24, 0.26)
	core.mesh = cmesh
	core.position = Vector3(0.0, 0.32, 0.0)
	var lmat := StandardMaterial3D.new()
	var glow := Color(0.34, 0.84, 1.0) if is_self_side else Color(0.96, 0.62, 0.34)
	lmat.albedo_color = glow
	lmat.emission_enabled = true
	lmat.emission = glow
	lmat.emission_energy_multiplier = 1.25
	lmat.roughness = 0.25
	core.material_override = lmat
	_lantern_mats.append(lmat)
	root.add_child(core)

	var cap := MeshInstance3D.new()
	var cap_mesh := BoxMesh.new()
	cap_mesh.size = Vector3(0.42, 0.10, 0.42)
	cap.mesh = cap_mesh
	cap.position = Vector3(0.0, 0.49, 0.0)
	cap.material_override = smat
	root.add_child(cap)


func _spawn_ambient_petals() -> void:
	var particles := GPUParticles3D.new()
	particles.amount = 24
	particles.lifetime = 6.5
	particles.position = Vector3(0.0, 1.5, 0.4)
	var pmat := ParticleProcessMaterial.new()
	pmat.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pmat.emission_box_extents = Vector3(4.5, 0.8, 3.0)
	pmat.gravity = Vector3(0.04, -0.04, 0.02)
	pmat.initial_velocity_min = 0.02
	pmat.initial_velocity_max = 0.06
	pmat.scale_min = 0.40
	pmat.scale_max = 0.85
	particles.process_material = pmat

	var quad := QuadMesh.new()
	quad.size = Vector2(0.040, 0.030)
	var qmat := StandardMaterial3D.new()
	qmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	qmat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	qmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	qmat.albedo_color = Color(0.74, 0.88, 1.0, 0.48)
	quad.material = qmat
	particles.draw_pass_1 = quad
	add_child(particles)


func _add_box(pos: Vector3, sz: Vector3, col: Color, rough: float) -> void:
	var inst := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = sz
	inst.mesh = mesh
	inst.position = pos
	var mat := StandardMaterial3D.new()
	mat.albedo_color = col
	mat.roughness = rough
	mat.metallic = 0.10
	inst.material_override = mat
	add_child(inst)
