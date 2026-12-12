extends Node3D
class_name DuelDragGhost
## DuelDragGhost — Single-responsibility 3D ghost card hover preview during hand drag-and-drop.

var _rim: MeshInstance3D
var _plane: MeshInstance3D
var _mat: StandardMaterial3D
var _rim_mat: StandardMaterial3D
var _preview_card: Dictionary = {}
var _preview_set := false


func _ready() -> void:
	visible = false
	_rim = MeshInstance3D.new()
	var rmesh := BoxMesh.new()
	rmesh.size = Vector3(0.58, 0.014, 0.78)
	_rim.mesh = rmesh
	_rim_mat = StandardMaterial3D.new()
	_rim_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_rim_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_rim_mat.albedo_color = Color(0.20, 0.92, 1.0, 0.88)
	_rim.material_override = _rim_mat
	add_child(_rim)

	_plane = MeshInstance3D.new()
	var pmesh := PlaneMesh.new()
	pmesh.size = Vector2(0.50, 0.70)
	_plane.mesh = pmesh
	_plane.position = Vector3(0.0, 0.010, 0.0)
	_mat = StandardMaterial3D.new()
	_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_mat.albedo_color = Color(0.9, 0.98, 1.0, 0.82)
	_plane.material_override = _mat
	add_child(_plane)


func update_preview(world_pos: Vector3, is_set_mode: bool, is_monster_zone: bool, card_data: Dictionary) -> void:
	global_position = world_pos + Vector3(0.0, 0.045, 0.0)
	rotation_degrees = Vector3(0.0, 90.0 if (is_set_mode and is_monster_zone) else 0.0, 0.0)
	if visible and _preview_set == is_set_mode and is_same(_preview_card, card_data):
		return
	_preview_card = card_data
	_preview_set = is_set_mode
	visible = true

	var code: int = int(card_data.get("code", 0))
	var ctype: int = int(card_data.get("type", 0))
	var attr: int = int(card_data.get("attribute", 0))
	var art_path: String = String(card_data.get("art_path", ""))
	if is_set_mode:
		_mat.albedo_texture = CardTextureCache.get_sleeve_texture()
		_mat.albedo_color = Color(1.0, 0.92, 0.65, 0.82)
		_rim_mat.albedo_color = Color(1.0, 0.80, 0.22, 0.90)
	else:
		_mat.albedo_texture = CardTextureCache.get_card_art(code, art_path, ctype, attr)
		_mat.albedo_color = Color(0.86, 0.98, 1.0, 0.82)
		_rim_mat.albedo_color = Color(0.20, 0.92, 1.0, 0.92)


func hide_preview() -> void:
	_preview_card = {}
	visible = false
