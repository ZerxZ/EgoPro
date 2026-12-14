extends Control
## 仅绘制在卡片背后的四条光带。中心没有片元，正面的插画与底印始终不受影响。
const Contour := preload("card_contour.gd")
var _focus := Vector2.ZERO
var _spread := 0.0

func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	show_behind_parent = true
	var glow := ShaderMaterial.new()
	glow.shader = preload("backlight.gdshader")
	material = glow

func project(page: RefCounted) -> void:
	position = page.bounds.position
	size = page.bounds.size
	_spread = minf(38.0,size.x*0.087)
	material.set_shader_parameter("tint",page.accent.lightened(0.26))
	material.set_shader_parameter("spark",page.spark)
	steer(Vector2.ZERO)
	show()
	queue_redraw()

func steer(point: Vector2) -> void:
	if _focus.distance_squared_to(point) < 0.000025: return
	_focus = point
	material.set_shader_parameter("focus",point)

func _draw() -> void:
	if size.x <= 0 or size.y <= 0: return
	var radius := size.x*0.054
	var box := Rect2(Vector2.ZERO,size)
	var inside := Contour.outline(box,radius)
	var outside := Contour.outline(box.grow(_spread),radius+_spread)
	var vertices := PackedVector2Array()
	var uv := PackedVector2Array()
	var triangles := PackedInt32Array()
	for i in 4:
		var inner := Contour.side(inside,i)
		var outer := Contour.side(outside,i)
		var distance := 0.0
		var length := 0.0
		for j in range(1,inner.size()): length += inner[j].distance_to(inner[j-1])
		for j in inner.size():
			var n := vertices.size()
			if j:
				distance += inner[j].distance_to(inner[j-1])
				triangles.append_array([n-2,n-1,n,n,n-1,n+1])
			var u := i+1.0-minf(1.0,distance/length)
			vertices.append_array([inner[j],outer[j]])
			uv.append_array([Vector2(u,0),Vector2(u,1)])
	RenderingServer.canvas_item_add_triangle_array(get_canvas_item(),triangles,vertices,[Color.WHITE],uv)
