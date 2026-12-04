extends Node3D
class_name DuelVfxDirector
## DuelVfxDirector — 100% GPU-shader 3D VFX director (summon circles, plasma pillars, energy beams, effect activation bursts).

signal camera_trauma_requested(amount: float)
signal summon_focus_requested(world_pos: Vector3)

const SUMMON_CIRCLE_SHADER := preload("res://frontend/duel/shaders/duel_vfx_summon_circle.gdshader")
const PILLAR_BEAM_SHADER := preload("res://frontend/duel/shaders/duel_vfx_pillar_beam.gdshader")
const ACTIVATE_SHADER := preload("res://frontend/duel/shaders/duel_vfx_activate.gdshader")


func play_summon(world_pos: Vector3, summon_category: String = "normal", is_ace: bool = false) -> void:
	var palette := _summon_palette(summon_category)
	var col_a: Color = palette[0]
	var col_b: Color = palette[1]
	var is_heavy := is_ace or summon_category in ["fusion", "synchro", "xyz", "link", "ritual", "pendulum", "tribute_high", "special_high"]
	var style_kind := _summon_style_kind(summon_category)
	var dur := 0.78 if is_heavy else 0.56

	# 1. Ground Summoning Magic Circle Shader (Fusion vortex / Synchro tuning / Xyz orbit / Link hex / Arcane seal)
	var circle_sz := 2.45 if is_heavy else 1.75
	var circle_mesh := MeshInstance3D.new()
	var cplane := PlaneMesh.new()
	cplane.size = Vector2(circle_sz, circle_sz)
	circle_mesh.mesh = cplane
	circle_mesh.position = world_pos + Vector3(0.0, 0.048, 0.0)
	var cmat := ShaderMaterial.new()
	cmat.shader = SUMMON_CIRCLE_SHADER
	cmat.set_shader_parameter("color_primary", col_a)
	cmat.set_shader_parameter("color_secondary", col_b)
	cmat.set_shader_parameter("progress", 0.0)
	cmat.set_shader_parameter("style_kind", style_kind)
	circle_mesh.material_override = cmat
	add_child(circle_mesh)

	# 2. Rising Hollow Perimeter Plasma Light-Cage Shader (frames the emerging 3D monster cleanly without blocking its center!)
	var pillar := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.68 if is_heavy else 0.52
	cyl.bottom_radius = 0.82 if is_heavy else 0.62
	cyl.height = 2.65 if is_heavy else 1.85
	cyl.radial_segments = 32
	cyl.cap_top = false
	cyl.cap_bottom = false
	pillar.mesh = cyl
	pillar.position = world_pos + Vector3(0.0, cyl.height * 0.44, 0.0)
	pillar.scale = Vector3(0.70, 0.40, 0.70)
	var pmat := ShaderMaterial.new()
	pmat.shader = PILLAR_BEAM_SHADER
	pmat.set_shader_parameter("color_primary", col_a)
	pmat.set_shader_parameter("color_secondary", col_b)
	pmat.set_shader_parameter("progress", 0.0)
	pmat.set_shader_parameter("scroll_speed", 4.6 if is_heavy else 3.2)
	pillar.material_override = pmat
	add_child(pillar)

	# 3. Optional Secondary Low Counter-Rotating Outer Halo for Heavy / Extra Deck / Ace Summons (stays near the base, never cuts across the monster face!)
	var upper_seal: MeshInstance3D = null
	var umat: ShaderMaterial = null
	if is_heavy:
		upper_seal = MeshInstance3D.new()
		var uplane := PlaneMesh.new()
		uplane.size = Vector2(2.85, 2.85)
		upper_seal.mesh = uplane
		upper_seal.position = world_pos + Vector3(0.0, 0.08, 0.0)
		umat = ShaderMaterial.new()
		umat.shader = SUMMON_CIRCLE_SHADER
		umat.set_shader_parameter("color_primary", col_b)
		umat.set_shader_parameter("color_secondary", col_a)
		umat.set_shader_parameter("progress", 0.0)
		umat.set_shader_parameter("style_kind", style_kind)
		upper_seal.material_override = umat
		add_child(upper_seal)

	camera_trauma_requested.emit(0.46 if is_heavy else (0.28 if summon_category != "normal" else 0.14))
	if is_heavy:
		summon_focus_requested.emit(world_pos)

	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_method(func(v: float) -> void:
		cmat.set_shader_parameter("progress", v)
		pmat.set_shader_parameter("progress", v)
		if umat != null:
			umat.set_shader_parameter("progress", v)
	, 0.0, 1.0, dur)
	tw.tween_property(circle_mesh, "rotation_degrees:y", 110.0 if is_heavy else 65.0, dur)
	tw.tween_property(pillar, "scale", Vector3(1.16 if is_heavy else 1.02, 1.06, 1.16 if is_heavy else 1.02), dur * 0.68).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	if upper_seal != null:
		tw.tween_property(upper_seal, "position:y", world_pos.y + 0.22, dur).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		tw.tween_property(upper_seal, "rotation_degrees:y", -125.0, dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(circle_mesh): circle_mesh.queue_free()
		if is_instance_valid(pillar): pillar.queue_free()
		if upper_seal != null and is_instance_valid(upper_seal): upper_seal.queue_free()
	)


func _summon_style_kind(cat: String) -> int:
	match cat:
		"fusion": return 1
		"synchro": return 2
		"xyz": return 3
		"link": return 4
		_: return 0


func _summon_palette(cat: String) -> Array[Color]:
	match cat:
		"fusion": return [Color(0.76, 0.34, 1.0), Color(1.0, 0.46, 0.82)]
		"synchro": return [Color(0.32, 0.96, 0.74), Color(0.95, 0.98, 1.0)]
		"xyz": return [Color(0.32, 0.24, 0.78), Color(1.0, 0.84, 0.26)]
		"link": return [Color(0.16, 0.80, 1.0), Color(0.56, 0.96, 1.0)]
		"ritual": return [Color(0.28, 0.58, 1.0), Color(0.82, 0.94, 1.0)]
		"pendulum": return [Color(0.22, 0.92, 0.78), Color(0.96, 0.38, 0.66)]
		"tribute_high", "tribute_mid": return [Color(1.0, 0.78, 0.24), Color(1.0, 0.52, 0.22)]
		"flip": return [Color(1.0, 0.94, 0.56), Color(0.45, 0.90, 1.0)]
		"special", "special_high": return [Color(0.28, 0.88, 1.0), Color(1.0, 0.86, 0.32)]
		_: return [Color(0.96, 0.86, 0.52), Color(0.38, 0.86, 1.0)]


func play_attack(start_pos: Vector3, side: String, is_direct: bool, target_pos_override: Vector3 = Vector3.INF, is_final_blow: bool = false) -> void:
	var p0 := start_pos + Vector3(0.0, 0.26, 0.0)
	var p1: Vector3
	if target_pos_override != Vector3.INF:
		p1 = target_pos_override + Vector3(0.0, 0.24, 0.0)
	elif is_direct:
		p1 = Vector3(0.0, 0.30, -2.18 if side == "self" else 2.18)
	else:
		p1 = Vector3(0.0, 0.26, -0.94 if side == "self" else 0.94)

	var col_a := Color(1.0, 0.84, 0.22) if is_final_blow else Color(1.0, 0.34, 0.18)
	var col_b := Color(1.0, 0.96, 0.72) if is_final_blow else Color(1.0, 0.82, 0.28)
	var delta := p1 - p0
	var beam_len := maxf(0.25, delta.length())

	# 1. Oriented Shader Plasma Energy Beam connecting attacker -> target
	var beam := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.24 if is_final_blow else 0.16
	cyl.bottom_radius = 0.34 if is_final_blow else 0.22
	cyl.height = beam_len
	cyl.radial_segments = 24
	cyl.cap_top = false
	cyl.cap_bottom = false
	beam.mesh = cyl
	beam.position = (p0 + p1) * 0.5
	var up_dir := delta.normalized()
	var ref_vec := Vector3.UP if absf(up_dir.dot(Vector3.UP)) < 0.98 else Vector3.RIGHT
	var right_dir := ref_vec.cross(up_dir).normalized()
	var fwd_dir := up_dir.cross(right_dir).normalized()
	beam.basis = Basis(right_dir, up_dir, fwd_dir)
	var bmat := ShaderMaterial.new()
	bmat.shader = PILLAR_BEAM_SHADER
	bmat.set_shader_parameter("color_primary", col_a)
	bmat.set_shader_parameter("color_secondary", col_b)
	bmat.set_shader_parameter("progress", 0.0)
	bmat.set_shader_parameter("scroll_speed", 10.5 if is_final_blow else 8.0)
	beam.material_override = bmat
	add_child(beam)

	# 2. Streaking Shader Energy Lance Flare traveling from p0 -> p1
	var lance := MeshInstance3D.new()
	var lplane := PlaneMesh.new()
	var lsz := 1.45 if is_final_blow else 1.05
	lplane.size = Vector2(lsz, lsz)
	lance.mesh = lplane
	lance.position = p0
	var lmat := ShaderMaterial.new()
	lmat.shader = ACTIVATE_SHADER
	lmat.set_shader_parameter("color_primary", col_a)
	lmat.set_shader_parameter("color_accent", col_b)
	lmat.set_shader_parameter("progress", 0.25)
	lmat.set_shader_parameter("effect_mode", 1)
	lance.material_override = lmat
	add_child(lance)

	var travel_dur := 0.34 if is_final_blow else 0.30
	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_method(func(v: float) -> void:
		bmat.set_shader_parameter("progress", v)
	, 0.0, 1.0, travel_dur + 0.26)
	tw.tween_property(lance, "position", p1, travel_dur).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_IN)
	tw.tween_callback(func() -> void:
		camera_trauma_requested.emit(0.90 if is_final_blow else (0.58 if is_direct else 0.42))
		_spawn_impact_burst(p1, col_a, col_b, is_final_blow)
		if is_instance_valid(lance): lance.queue_free()
	).set_delay(travel_dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(beam): beam.queue_free()
	)


func _spawn_impact_burst(world_pos: Vector3, col_a: Color, col_b: Color, heavy: bool) -> void:
	var burst := MeshInstance3D.new()
	var bplane := PlaneMesh.new()
	var sz := 2.75 if heavy else 1.85
	bplane.size = Vector2(sz, sz)
	burst.mesh = bplane
	burst.position = Vector3(world_pos.x, 0.08, world_pos.z)
	var mat := ShaderMaterial.new()
	mat.shader = SUMMON_CIRCLE_SHADER
	mat.set_shader_parameter("color_primary", col_a)
	mat.set_shader_parameter("color_secondary", col_b)
	mat.set_shader_parameter("progress", 0.0)
	mat.set_shader_parameter("style_kind", 5)
	burst.material_override = mat
	add_child(burst)

	var dur := 0.56 if heavy else 0.38
	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_method(func(v: float) -> void:
		mat.set_shader_parameter("progress", v)
	, 0.0, 1.0, dur)
	tw.tween_property(burst, "rotation_degrees:y", 42.0, dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(burst): burst.queue_free()
	)


func play_chain(world_pos: Vector3, side: String) -> void:
	## Card Effect Activation 3D Shader Burst: expanding card outline + 8-ray starburst + rising segmented chain halo!
	var col_a := Color(0.24, 0.90, 1.0) if side == "self" else Color(1.0, 0.36, 0.28)
	var col_b := Color(1.0, 0.88, 0.32) if side == "self" else Color(1.0, 0.72, 0.26)

	var base_ring := MeshInstance3D.new()
	var bplane := PlaneMesh.new()
	bplane.size = Vector2(2.05, 2.05)
	base_ring.mesh = bplane
	base_ring.position = world_pos + Vector3(0.0, 0.058, 0.0)
	var bmat := ShaderMaterial.new()
	bmat.shader = ACTIVATE_SHADER
	bmat.set_shader_parameter("color_primary", col_a)
	bmat.set_shader_parameter("color_accent", col_b)
	bmat.set_shader_parameter("progress", 0.0)
	bmat.set_shader_parameter("effect_mode", 0)
	base_ring.material_override = bmat
	add_child(base_ring)

	var echo_ring := MeshInstance3D.new()
	var eplane := PlaneMesh.new()
	eplane.size = Vector2(1.45, 1.45)
	echo_ring.mesh = eplane
	echo_ring.position = world_pos + Vector3(0.0, 0.10, 0.0)
	var emat := ShaderMaterial.new()
	emat.shader = ACTIVATE_SHADER
	emat.set_shader_parameter("color_primary", col_b)
	emat.set_shader_parameter("color_accent", col_a)
	emat.set_shader_parameter("progress", 0.0)
	emat.set_shader_parameter("effect_mode", 0)
	echo_ring.material_override = emat
	add_child(echo_ring)

	camera_trauma_requested.emit(0.18)

	var dur := 0.66
	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_method(func(v: float) -> void:
		bmat.set_shader_parameter("progress", v)
		emat.set_shader_parameter("progress", clampf((v - 0.08) / 0.92, 0.0, 1.0))
	, 0.0, 1.0, dur)
	tw.tween_property(echo_ring, "position:y", world_pos.y + 0.62, dur).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(echo_ring, "rotation_degrees:y", -85.0, dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(base_ring): base_ring.queue_free()
		if is_instance_valid(echo_ring): echo_ring.queue_free()
	)


func play_chain_solve(world_pos: Vector3, side: String, negated: bool = false) -> void:
	## Chain Resolve (golden convergence star) or Negated Effect (crimson X-slash shatter) Shader!
	var col_a := Color(1.0, 0.22, 0.28) if negated else (Color(0.28, 0.92, 1.0) if side == "self" else Color(1.0, 0.46, 0.30))
	var col_b := Color(1.0, 0.62, 0.42) if negated else Color(1.0, 0.88, 0.30)

	var solve_plane := MeshInstance3D.new()
	var splane := PlaneMesh.new()
	splane.size = Vector2(2.25 if negated else 1.95, 2.25 if negated else 1.95)
	solve_plane.mesh = splane
	solve_plane.position = world_pos + Vector3(0.0, 0.068, 0.0)
	var smat := ShaderMaterial.new()
	smat.shader = ACTIVATE_SHADER
	smat.set_shader_parameter("color_primary", col_a)
	smat.set_shader_parameter("color_accent", col_b)
	smat.set_shader_parameter("progress", 0.0)
	smat.set_shader_parameter("effect_mode", 2 if negated else 1)
	solve_plane.material_override = smat
	add_child(solve_plane)

	if negated:
		camera_trauma_requested.emit(0.42)

	var dur := 0.58 if negated else 0.50
	var tw := create_tween()
	tw.tween_method(func(v: float) -> void:
		smat.set_shader_parameter("progress", v)
	, 0.0, 1.0, dur)
	tw.tween_callback(func() -> void:
		if is_instance_valid(solve_plane): solve_plane.queue_free()
	)
