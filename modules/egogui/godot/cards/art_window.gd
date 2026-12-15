extends RefCounted
## 画窗和全幅共用网格。采样方向始终从上到下，中心保持原比例，边缘柔和展开。
const Sheet := preload("card_sheet.gd")
const LocalPrint := preload("local_print.gd")
const COLUMNS := 24
const FULL_ROWS := [0.0,0.025,0.05,0.08,0.12,0.18,0.27,0.5,0.73,0.79,0.84,0.88,0.92,0.95,0.975,1.0]
const FRAME_ROWS := [0.0,0.16,0.33,0.5,0.67,0.84,1.0]

# 只有两种拓扑，换卡和窗口缩放时复用三角形索引。
static var _indices: Dictionary[int,PackedInt32Array] = {}
static var _squares: Dictionary[Rect2,Array] = {}

static func paint(s: Sheet, box: Rect2, full := false) -> void:
	if not s.texture: return
	var image := s.texture.get_size()
	# 编辑器一页可同时排上百张卡。相同画窗的方图只更新纹理，复用网格与透明度。
	if full and image.x == image.y:
		if not _squares.has(box):
			if _squares.size() >= 12: _squares.clear()
			_squares[box] = _mesh(image,box,true)
		_submit(s,_squares[box])
	else:
		_submit(s,_mesh(image,box,full))

static func _submit(s: Sheet, mesh: Array) -> void:
	# RenderingServer 直接使用底图 RID，需显式映射图集坐标，不能污染方图共用网格。
	var source := s.texture
	var uv: PackedVector2Array = mesh[3]
	if source is LocalPrint:
		uv = source.uv * uv
		source = source.atlas
	RenderingServer.canvas_item_add_triangle_array(s.canvas.get_canvas_item(),mesh[0],mesh[1],
		mesh[2],uv,PackedInt32Array(),PackedFloat32Array(),source.get_rid())

static func _mesh(image: Vector2, box: Rect2, full: bool) -> Array:
	var extent := image * minf(box.size.x/image.x,box.size.y/image.y)
	var area := Rect2(Vector2(5,5),Sheet.SIZE-Vector2(10,10)) if full else box
	var radius := 23.0 if full else 15.0
	var extra := area.size.x-extent.x
	var dim := smoothstep(0.18,0.52,extra/area.size.x)
	var points := PackedVector2Array()
	var uv := PackedVector2Array()
	var tint := PackedColorArray()
	var rows := FULL_ROWS if full else FRAME_ROWS
	for i in COLUMNS+1:
		# 角落附近增加采样点，避免窄边和圆角产生锯齿。
		var t := sin(PI*(i/float(COLUMNS)-0.5))
		var x := 0.5*t*(extent.x+extra*t*t)
		var d := maxf(0,radius-area.size.x*0.5+absf(x))
		var inset := radius-sqrt(maxf(0,radius*radius-d*d))
		var alpha := 1.0-dim*0.82*smoothstep(0.53,1.0,absf(t))
		for j in rows.size():
			var v: float = rows[j]
			var y := _height(v,area,box,extent.y,inset,full)
			points.append(Vector2(area.get_center().x+x,y))
			uv.append(Vector2(t*0.5+0.5,v))
			tint.append(Color(1,1,1,alpha))
	return [_triangles(rows.size()),points,tint,uv]

static func _triangles(stride: int) -> PackedInt32Array:
	if not _indices.has(stride):
		var indices := PackedInt32Array()
		for i in COLUMNS:
			for j in stride-1:
				var a := i*stride+j
				var b := a+stride
				indices.append_array([a,a+1,b,b,a+1,b+1])
		_indices[stride] = indices
	return _indices[stride]

static func _height(v: float, area: Rect2, box: Rect2, height: float, inset: float, full: bool) -> float:
	var y := box.get_center().y+(v-0.5)*height
	var top := box.get_center().y-height*0.5
	var bottom := top+height
	var upper := maxf(0,1.0-v/0.20)
	var lower := maxf(0,1.0-(1.0-v)/0.16)
	y -= (top-area.position.y)*upper*upper
	y += (area.end.y-bottom)*lower*lower
	y += inset*upper*upper
	if full: y -= inset*lower*lower
	return y
