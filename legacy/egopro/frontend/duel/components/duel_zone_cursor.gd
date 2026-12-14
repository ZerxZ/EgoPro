@tool
extends MeshInstance3D
## 2D 和 3D 共用四角准星。它独立于询问高亮，不改变选中格或攻击提示。
const TINT := Color(0.82, 0.99, 1.0)
const ARMS := [Vector2(-1, -1), Vector2(1, -1), Vector2(1, 1), Vector2(-1, 1)]
const LEG := 0.36


static func draw_flat(canvas: CanvasItem, rect: Rect2) -> void:
	var half := rect.size * 0.5
	for signum: Vector2 in ARMS:
		var outer := signum * half
		var point := rect.get_center() + outer
		var bracket := PackedVector2Array([point - Vector2(outer.x * LEG, 0.0), point, point - Vector2(0.0, outer.y * LEG)])
		canvas.draw_polyline(bracket, Color(0.02, 0.07, 0.14, 0.8), 6.0, true)
		canvas.draw_polyline(bracket, TINT, 3.0, true)


func _ready() -> void:
	visible = false
	cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var material := StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.cull_mode = BaseMaterial3D.CULL_DISABLED
	material.no_depth_test = true
	material.albedo_color = TINT
	var corners := ImmediateMesh.new()
	corners.surface_begin(Mesh.PRIMITIVE_TRIANGLES, material)
	for signum: Vector2 in ARMS:
		var outer := signum * 0.39
		var length := outer * LEG
		var width := signum * 0.024
		_strip(corners, outer, outer - Vector2(length.x, width.y))
		_strip(corners, outer, outer - Vector2(width.x, length.y))
	corners.surface_end()
	mesh = corners


func _strip(corners: ImmediateMesh, a: Vector2, b: Vector2) -> void:
	for point in [a, Vector2(a.x, b.y), b, a, b, Vector2(b.x, a.y)]:
		corners.surface_add_vertex(Vector3(point.x, 0.0, point.y))
