extends Node3D
class_name DuelVfxDirector
## DuelVfxDirector — Single-responsibility 3D VFX spawner (summon pillars, attack beams).

signal camera_trauma_requested(amount: float)
signal summon_focus_requested(world_pos: Vector3)


func play_summon(world_pos: Vector3, summon_category: String = "normal", is_ace: bool = false) -> void:
	var palette := _summon_palette(summon_category)
	var col_a: Color = palette[0]
	var col_b: Color = palette[1]
	var is_heavy := is_ace or summon_category in ["fusion", "synchro", "xyz", "link", "ritual", "pendulum", "tribute_high", "special_high"]

	# Primary expanding ground shockwave ring
	var ring := MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = 0.34
	torus.outer_radius = 0.48 if is_heavy else 0.42
	ring.mesh = torus
	ring.position = world_pos + Vector3(0, 0.05, 0)
	ring.scale = Vector3(0.22, 1.0, 0.22)
	var rmat := StandardMaterial3D.new()
	rmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat.albedo_color = Color(col_a.r, col_a.g, col_a.b, 0.94)
	ring.material_override = rmat
	add_child(ring)

	# Secondary elevated counter-rotating ring (Fusion vortex / Synchro tuning circle / Xyz galaxy / Link circuit)
	var ring2 := MeshInstance3D.new()
	var torus2 := TorusMesh.new()
	torus2.inner_radius = 0.28
	torus2.outer_radius = 0.36
	ring2.mesh = torus2
	ring2.position = world_pos + Vector3(0, 0.45 if is_heavy else 0.22, 0)
	ring2.scale = Vector3(1.25, 1.0, 1.25) if summon_category in ["fusion", "xyz", "link"] else Vector3(0.30, 1.0, 0.30)
	var rmat2 := StandardMaterial3D.new()
	rmat2.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat2.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat2.albedo_color = Color(col_b.r, col_b.g, col_b.b, 0.88)
	ring2.material_override = rmat2
	add_child(ring2)

	# Vertical energy beam pillar
	var pillar := MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.32 if is_heavy else 0.22
	cyl.bottom_radius = 0.42 if is_heavy else 0.30
	cyl.height = 2.6 if is_heavy else 1.55
	pillar.mesh = cyl
	pillar.position = world_pos + Vector3(0, cyl.height * 0.5, 0)
	pillar.scale = Vector3(0.18, 1.0, 0.18)
	var pmat := StandardMaterial3D.new()
	pmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	pmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	pmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	pmat.albedo_color = Color(col_a.r, col_a.g, col_a.b, 0.62 if is_heavy else 0.44)
	pillar.material_override = pmat
	add_child(pillar)

	camera_trauma_requested.emit(0.55 if is_heavy else (0.34 if summon_category != "normal" else 0.18))
	if is_heavy:
		summon_focus_requested.emit(world_pos)

	var dur := 0.62 if is_heavy else 0.46
	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_property(ring, "scale", Vector3(2.1 if is_heavy else 1.55, 1.0, 2.1 if is_heavy else 1.55), dur).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(rmat, "albedo_color:a", 0.0, dur)
	tw.tween_property(ring2, "rotation_degrees:y", 220.0 if summon_category in ["fusion", "xyz"] else -160.0, dur)
	tw.tween_property(ring2, "position:y", world_pos.y + (0.08 if summon_category in ["fusion", "xyz", "link"] else 1.15), dur).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(ring2, "scale", Vector3(0.35, 1.0, 0.35) if summon_category in ["fusion", "xyz"] else Vector3(1.85, 1.0, 1.85), dur)
	tw.tween_property(rmat2, "albedo_color:a", 0.0, dur)
	tw.tween_property(pillar, "scale", Vector3(1.35 if is_heavy else 1.05, 1.25, 1.35 if is_heavy else 1.05), dur * 0.85).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(pmat, "albedo_color:a", 0.0, dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(ring): ring.queue_free()
		if is_instance_valid(ring2): ring2.queue_free()
		if is_instance_valid(pillar): pillar.queue_free()
	)


func _summon_palette(cat: String) -> Array[Color]:
	match cat:
		"fusion": return [Color(0.76, 0.38, 1.0), Color(1.0, 0.46, 0.82)]
		"synchro": return [Color(0.32, 0.96, 0.72), Color(0.95, 0.98, 1.0)]
		"xyz": return [Color(0.18, 0.14, 0.34), Color(1.0, 0.82, 0.24)]
		"link": return [Color(0.16, 0.78, 1.0), Color(0.54, 0.95, 1.0)]
		"ritual": return [Color(0.28, 0.56, 1.0), Color(0.80, 0.92, 1.0)]
		"pendulum": return [Color(0.22, 0.90, 0.78), Color(0.96, 0.36, 0.64)]
		"tribute_high", "tribute_mid": return [Color(1.0, 0.78, 0.24), Color(1.0, 0.52, 0.22)]
		"flip": return [Color(1.0, 0.94, 0.62), Color(0.45, 0.88, 1.0)]
		"special", "special_high": return [Color(0.30, 0.88, 1.0), Color(1.0, 0.84, 0.30)]
		_: return [Color(0.92, 0.86, 0.64), Color(0.42, 0.82, 1.0)]


func play_attack(start_pos: Vector3, side: String, is_direct: bool, target_pos_override: Vector3 = Vector3.INF, is_final_blow: bool = false) -> void:
	var end_pos: Vector3
	if target_pos_override != Vector3.INF:
		end_pos = target_pos_override + Vector3(0.0, 0.28, 0.0)
	elif is_direct:
		end_pos = Vector3(0.0, 0.38, -2.18 if side == "self" else 2.18)
	else:
		end_pos = Vector3(0.0, 0.32, -0.86 if side == "self" else 0.86)

	var spear := MeshInstance3D.new()
	var smesh := SphereMesh.new()
	smesh.radius = 0.22 if is_final_blow else 0.15
	smesh.height = 0.62 if is_final_blow else 0.44
	spear.mesh = smesh
	spear.position = start_pos + Vector3(0, 0.32, 0)
	var smat := StandardMaterial3D.new()
	smat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	smat.albedo_color = Color(1.0, 0.84, 0.22) if is_final_blow else Color(1.0, 0.38, 0.24)
	spear.material_override = smat
	add_child(spear)

	var tw := create_tween()
	tw.tween_property(spear, "position", end_pos, 0.24 if is_final_blow else 0.26).set_trans(Tween.TRANS_EXPO).set_ease(Tween.EASE_IN)
	tw.tween_callback(func() -> void:
		camera_trauma_requested.emit(0.90 if is_final_blow else (0.58 if is_direct else 0.42))
		_spawn_impact_ring(end_pos, Color(1.0, 0.82, 0.24) if is_final_blow else Color(1.0, 0.36, 0.22), is_final_blow)
		if is_instance_valid(spear): spear.queue_free()
	)


func _spawn_impact_ring(world_pos: Vector3, col: Color, heavy: bool) -> void:
	var ring := MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = 0.24
	torus.outer_radius = 0.40 if heavy else 0.32
	ring.mesh = torus
	ring.position = Vector3(world_pos.x, 0.12, world_pos.z)
	ring.scale = Vector3(0.25, 1.0, 0.25)
	var rmat := StandardMaterial3D.new()
	rmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat.albedo_color = Color(col.r, col.g, col.b, 0.96)
	ring.material_override = rmat
	add_child(ring)

	var dur := 0.50 if heavy else 0.34
	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_property(ring, "scale", Vector3(2.4 if heavy else 1.55, 1.0, 2.4 if heavy else 1.55), dur).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(rmat, "albedo_color:a", 0.0, dur)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(ring): ring.queue_free()
	)


func play_chain_solve(world_pos: Vector3, side: String, negated: bool = false) -> void:
	var col: Color = Color(1.0, 0.22, 0.28) if negated else (Color(1.0, 0.88, 0.28) if side == "self" else Color(1.0, 0.56, 0.28))
	_spawn_impact_ring(world_pos, col, negated)
	if negated:
		camera_trauma_requested.emit(0.40)


func play_chain(world_pos: Vector3, side: String) -> void:
	var col: Color = Color(0.28, 0.90, 1.0) if side == "self" else Color(1.0, 0.42, 0.30)
	var ring := MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = 0.26
	torus.outer_radius = 0.36
	ring.mesh = torus
	ring.position = world_pos + Vector3(0.0, 0.14, 0.0)
	ring.scale = Vector3(0.25, 1.0, 0.25)
	var rmat := StandardMaterial3D.new()
	rmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rmat.albedo_color = Color(col.r, col.g, col.b, 0.95)
	ring.material_override = rmat
	add_child(ring)

	var tw := create_tween()
	tw.set_parallel(true)
	tw.tween_property(ring, "scale", Vector3(1.8, 1.0, 1.8), 0.45).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(ring, "position:y", world_pos.y + 0.55, 0.45)
	tw.tween_property(rmat, "albedo_color:a", 0.0, 0.45)
	tw.chain().tween_callback(func() -> void:
		if is_instance_valid(ring): ring.queue_free()
	)
