extends Node3D
## 同一张台面只创建三种网格。余量改变时仅调整牌堆厚度，空堆露出嵌金托盘。

const Stack := preload("pile_stack.gdshader")
const Well := preload("pile_well.gdshader")
const TextureCache := preload("res://generated/egogui/cards/card_texture.gd")
const CARD := Vector2(0.38, 0.51)
const TILT := PI / 15.0
const OUTLINE := [
	Vector2(-0.94, -1), Vector2(0.94, -1), Vector2(1, -0.955), Vector2(1, 0.955),
	Vector2(0.94, 1), Vector2(-0.94, 1), Vector2(-1, 0.955), Vector2(-1, -0.955)
]

var _locations: Dictionary[String, Node3D] = {}
var _cards: Dictionary[String, MeshInstance3D] = {}
var _tops := ShaderMaterial.new()
var _wells: Array[ShaderMaterial] = []
var _sleeve: Texture2D
var _still := false

func present(centers: Dictionary, counts: Dictionary, sleeve: Texture2D) -> void:
	if _locations.is_empty(): _build()
	if sleeve != _sleeve:
		_sleeve = sleeve
		_tops.set_shader_parameter("sleeve", sleeve)
	var still: bool = is_inside_tree() and get_tree().root.get_meta("reduce_motion", false)
	if _still != still:
		_still = still
		for mat in _wells: mat.set_shader_parameter("still", still)
	for key in _locations:
		var anchor := _locations[key]
		anchor.visible = centers.has(key) and counts.has(key)
		if not anchor.visible: continue
		anchor.position = centers[key]
		if not _cards.has(key): continue
		var count: int = counts[key]
		var stack := _cards[key]
		stack.visible = count != 0
		# 数量未知时只展示薄薄一张卡背，不能从厚度读出未公开余量。
		stack.scale = Vector3(1, 0.009 + clampi(count - 1, 0, 44) * 0.0042, 1)

func _build() -> void:
	_tops.shader = Stack
	var base := ShaderMaterial.new()
	base.shader = Stack
	base.set_shader_parameter("holder", true)
	var outline := PackedVector2Array(OUTLINE)
	var dock := _mesh(outline, Vector2(0.41, 0.547), [
		Vector3(1, 0.003, 0.03), Vector3(1, 0.018, 0.15), Vector3(0.979, 0.04, 1),
		Vector3(0.954, 0.04, 0.6), Vector3(0.935, 0.031, 0.06), Vector3(0, 0.031, 0.02)])
	var cards := _mesh(outline, CARD, [
		Vector3(1, 0, 0), Vector3(1, 0.975, 0), Vector3(0.994, 1, 1), Vector3(0, 1, 1)])
	var ring := PackedVector2Array()
	for i in 64: ring.append(Vector2.from_angle(TAU * i / 64.0))
	var well := _mesh(ring, Vector2(0.53, 0.53), [
		Vector3(1, 0.003, 0.02), Vector3(1, 0.051, 0.15), Vector3(0.98, 0.066, 0.9),
		Vector3(0.952, 0.096, 0.38), Vector3(0.91, 0.102, 1), Vector3(0.86, 0.083, 0.4),
		Vector3(0.82, 0.111, 1), Vector3(0.78, 0.068, 0.26), Vector3(0.62, 0.043, 0.1),
		Vector3(0, 0.009, 0)])
	for kind in ["Grave", "Removed"]:
		var mat := ShaderMaterial.new()
		mat.shader = Well
		mat.set_shader_parameter("tide", TextureCache.read("res://generated/starcity/art/scenes/tide_well.png", true))
		mat.set_shader_parameter("banished", kind == "Removed")
		_wells.append(mat)
		for side in ["A", "B"]:
			var anchor := _anchor(side, kind)
			var lens := _place(anchor, well, mat)
			if kind == "Removed": lens.scale = Vector3(0.93, 1, 0.93)
	for side in ["A", "B"]:
		for kind in ["Deck", "Extra"]:
			var anchor := _anchor(side, kind)
			anchor.rotation.y = (PI if side == "B" else 0.0) + (TILT if kind == "Deck" else -TILT)
			_place(anchor, dock, base)
			var pile := _place(anchor, cards, _tops)
			pile.position.y = 0.033
			_cards[side + ":" + kind] = pile

func _anchor(side: String, kind: String) -> Node3D:
	var anchor := Node3D.new()
	anchor.name = side + kind
	add_child(anchor)
	_locations[side + ":" + kind] = anchor
	return anchor

func _place(anchor: Node3D, shape: ArrayMesh, surface: ShaderMaterial) -> MeshInstance3D:
	var piece := MeshInstance3D.new()
	piece.mesh = shape
	piece.material_override = surface
	piece.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	anchor.add_child(piece)
	return piece

## 截面为半径比例、高度、切面亮度。UV 对应正面贴图，UV2 保留切面与层纹坐标。
func _mesh(outline: PackedVector2Array, radius: Vector2, profile: Array[Vector3]) -> ArrayMesh:
	var vertices := PackedVector3Array()
	var coords := PackedVector2Array()
	var facets := PackedVector2Array()
	var indices := PackedInt32Array()
	var n := outline.size()
	for level in profile.size():
		var row := profile[level]
		for i in n:
			var point := outline[i] * row.x
			vertices.append(Vector3(point.x * radius.x, row.y, point.y * radius.y))
			coords.append(point * 0.5 + Vector2(0.5, 0.5))
			facets.append(Vector2(row.z, row.y))
			if not level: continue
			var a := (level - 1) * n + i
			var b := (level - 1) * n + (i + 1) % n
			indices.append_array(PackedInt32Array([a, b, a + n]))
			if row.x > 0: indices.append_array(PackedInt32Array([b, b + n, a + n]))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vertices
	arrays[Mesh.ARRAY_TEX_UV] = coords
	arrays[Mesh.ARRAY_TEX_UV2] = facets
	arrays[Mesh.ARRAY_INDEX] = indices
	var shape := ArrayMesh.new()
	shape.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return shape
