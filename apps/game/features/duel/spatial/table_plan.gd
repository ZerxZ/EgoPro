extends RefCounted
## 单位为桌面局部米。双方共用两格额外怪兽区，按面对玩家的次序投影。
const Grid := preload("../match/geometry.gd")
const DX := 1.18
const DZ := 1.45
const TILE := Vector2(1.13,1.40)
const EDGE := Vector2(4.21,3.71)

var centers := {}

func _init() -> void:
	for side in ["A","B"]:
		var d := 1 if side=="A" else -1
		for i in 5:
			centers[Grid.key(side,"MonsterZone",i)] = Vector3((i-2)*d*DX,0,d*DZ)
			centers[Grid.key(side,"SpellZone",i)] = Vector3((i-2)*d*DX,0,2*d*DZ)
		centers[Grid.key(side,"SpellZone",5)] = Vector3(-3*d*DX,0,d*DZ)
		centers[side+":Extra"] = Vector3(-3*d*DX,0,2*d*DZ)
		centers[side+":Deck"] = Vector3(3*d*DX,0,2*d*DZ)
		centers[side+":Grave"] = Vector3(3*d*DX,0,d*DZ)
		centers[side+":Removed"] = Vector3(3*d*DX,0,0)
	centers["EM:5"] = Vector3(-DX,0,0)
	centers["EM:6"] = Vector3(DX,0,0)

func frame(camera: Camera3D, aspect: float, shot: Transform3D) -> void:
	var inverse := shot.affine_inverse()
	var tangent := 0.0
	for x in [-EDGE.x,EDGE.x]:
		for z in [-EDGE.y,EDGE.y]:
			var p: Vector3 = inverse*Vector3(x,0,z)
			tangent = maxf(tangent,maxf(absf(p.x)/aspect,absf(p.y))/-p.z)
	camera.fov = rad_to_deg(2.0*atan(tangent*1.012))

func project(camera: Camera3D, dim: Vector2, grid: Grid) -> void:
	grid.rects.clear()
	grid.polygons.clear()
	grid.phases.clear()
	var factor := dim/Vector2(camera.get_viewport().size)
	grid.origin = camera.unproject_position(Vector3.ZERO)*factor
	for key: String in centers:
		var points := PackedVector2Array()
		var p: Vector3 = centers[key]
		for v: Vector2 in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:
			var corner := v*TILE*.5
			points.append(camera.unproject_position(p+Vector3(corner.x,0,corner.y))*factor)
		# 使用与嵌板倒角相同的截距，远端也不会把间隙误认作可选格。
		var shape := PackedVector2Array()
		for i in 4:
			shape.append(points[i].lerp(points[(i+3)%4],.09))
			shape.append(points[i].lerp(points[(i+1)%4],.09))
		grid.polygons[key] = shape
		var left := (points[0].x+points[3].x)*.5
		var right := (points[1].x+points[2].x)*.5
		grid.rects[key] = Rect2(left,points[0].y,right-left,points[3].y-points[0].y)
	var unit := (camera.unproject_position(centers["EM:6"])*factor).x-grid.origin.x
	var badge := Vector2(unit*.46,clampf(unit*.41,34,53))
	for x: float in [-2.25,-1.75,-.25,.25,1.75,2.25]:
		grid.phases.append(Rect2(grid.origin+Vector2(x*unit,0)-badge*.5,badge))
