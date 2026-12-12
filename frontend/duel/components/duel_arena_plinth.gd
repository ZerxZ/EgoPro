extends RefCounted
## 统一构造八角桌面及边台。每圈共用一个材质，整座仅有两个绘制面。

const HALF_EXTENTS := Vector2(3.30, 2.82)
const CHAMFER := 0.39
# 相对桌边的水平距离、台面高度、材质色。窄亮面与深色凹槽形成金属嵌条。
const PROFILE := [
	[0.000, -0.010, Color("202e36")],
	[0.025, -0.010, Color("655540")],
	[0.046,  0.024, Color("e2be82")],
	[0.068,  0.024, Color("806246")],
	[0.088,  0.006, Color("243848")],
	[0.125,  0.006, Color("567182")],
	[0.168,  0.044, Color("405767")],
	[0.264,  0.044, Color("9bafb1")],
	[0.290,  0.018, Color("1d2b37")],
	[0.304, -0.075, Color("b18c60")],
	[0.342, -0.075, Color("574732")],
	[0.363, -0.108, Color("182632")],
	[0.380, -0.280, Color("121c26")],
]


static func _corners(offset: float, y: float) -> PackedVector3Array:
	var x := HALF_EXTENTS.x + offset
	var z := HALF_EXTENTS.y + offset
	var cut := CHAMFER + offset * 0.586
	return PackedVector3Array([
		Vector3(-x + cut, y, -z), Vector3(x - cut, y, -z),
		Vector3(x, y, -z + cut), Vector3(x, y, z - cut),
		Vector3(x - cut, y, z), Vector3(-x + cut, y, z),
		Vector3(-x, y, z - cut), Vector3(-x, y, -z + cut),
	])


static func build(surface: ShaderMaterial) -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(surface)
	var inner := _corners(PROFILE[0][0], PROFILE[0][1])
	tool.set_normal(Vector3.UP)
	for i in range(1, inner.size() - 1):
		tool.add_vertex(inner[0])
		tool.add_vertex(inner[i])
		tool.add_vertex(inner[i + 1])
	var result := tool.commit()

	var trim := StandardMaterial3D.new()
	trim.vertex_color_use_as_albedo = true
	trim.roughness = 0.47
	trim.metallic = 0.42
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(trim)
	tool.set_smooth_group(-1)
	for level in range(1, PROFILE.size()):
		var outer := _corners(PROFILE[level][0], PROFILE[level][1])
		var tint: Color = PROFILE[level - 1][2]
		tool.set_color(tint.srgb_to_linear())
		for i in inner.size():
			var j := (i + 1) % inner.size()
			for point in [inner[i], outer[i], outer[j], outer[j], inner[j], inner[i]]:
				tool.add_vertex(point)
		inner = outer
	tool.generate_normals()
	tool.commit(result)
	return result
