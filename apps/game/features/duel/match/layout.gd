extends RefCounted

# 横屏三种视角都固定对角 LP 和桌边抽屉。切换与展开不移动正在操作的格子。
static func regions(dim: Vector2, spatial := false) -> Dictionary:
	if dim.y > dim.x: return _portrait(dim)
	var rail := clampf(roundf(dim.x*.19),264,364)
	var inspector := clampf(roundf(dim.x*0.20),304,388)
	var left := maxf(dim.x*0.14,inspector+8)
	var available := dim.x-2*left
	var top := 86 if not spatial else 68
	if spatial: available = dim.x-left-rail-22
	var bottom := clampf(dim.y*0.175,147,178)
	var cards := clampf(dim.y*0.244,204,238)
	var guide := rail
	return {"full":true, "score":Rect2(Vector2.ZERO,dim), "toolbar":Rect2(Vector2.ZERO,dim),
		"field":Rect2(left,top,available,dim.y-top-(119.0 if spatial else bottom)),
		"hand":Rect2(left,dim.y-cards,available,cards),
		"inspector":Rect2(10,72,inspector,dim.y-164),
		"commands":Rect2(dim.x-rail-10,92,rail,dim.y-226),
		"guide":Rect2(dim.x-guide-10,dim.y-329,guide,194)}

static func _portrait(dim: Vector2) -> Dictionary:
	var w := dim.x-24
	var h := minf(dim.y*0.435,w*0.89)
	var below := 170+h+205+72
	return {"inspector":Rect2((dim.x-516)/2,(dim.y-928)/2,516,928),
		"commands":Rect2(12,below,w,dim.y-below-12), "score":Rect2(12,12,w,82), "full":false,
		"field":Rect2(12,170,w,h), "hand":Rect2(12,170+h,w,205), "toolbar":Rect2(12,106,w,54)}

static func place(node: Control, rect: Rect2) -> void:
	node.size = rect.size
	node.position = rect.position
