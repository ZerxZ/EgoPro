extends Control

## 摆件位置相对整张室内原画。超宽裁切、全景和小缩图共用同一投影。
const Ornament := preload("room_ornament.gd")
const Memory := preload("room_memory.gd")
const PARTS := {
	"plant":Rect2(68,6,400,502), "lamp":Rect2(591,5,353,495), "clock":Rect2(1119,70,308,417),
	"whale":Rect2(12,604,522,354), "trophy":Rect2(577,514,381,493), "boat":Rect2(1032,521,462,475)
}
const SHEET := "res://generated/starcity/art/scenes/room_shelf.webp"
const LIGHTS := {"natural":Color.WHITE, "warm":Color("ffdaa4"), "cool":Color("bde6ff"), "dusk":Color("c49aca")}
const START_SIZE := {"plant":300, "lamp":235, "clock":156, "whale":179, "trophy":223, "boat":208}
var _base: TextureRect
var _items: Array
var _props: Array[Ornament] = []

static func prop(id: String) -> AtlasTexture:
	var texture := AtlasTexture.new()
	texture.atlas = load(SHEET)
	texture.region = PARTS[id]
	texture.filter_clip = true
	return texture

static func light(design: Dictionary, evening: bool) -> Color:
	var tint: Color = LIGHTS[design.get("light","natural")]
	return tint * (Color("c4b5df") if evening else Color.WHITE)

func attach(base: TextureRect) -> void:
	_base = base
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	base.add_child(self)
	base.resized.connect(arrange)

func show_items(items: Array) -> void:
	_items = items
	while _props.size() > items.size():
		var old: Ornament = _props.pop_back()
		old.hide()
		old.queue_free()
	for i in items.size():
		var item: Dictionary = items[i]
		if i < _props.size() and _props[i].item_id == item.id: continue
		var piece := Ornament.new()
		var art: Texture2D
		if item.has("art"): art = load(item.art)
		elif PARTS.has(item.id): art = prop(item.id)
		piece.setup(item,art)
		if i < _props.size():
			_props[i].hide()
			_props[i].queue_free()
			_props[i] = piece
		else:
			_props.append(piece)
		add_child(piece)
		move_child(piece,i)
	arrange()

func arrange() -> void:
	if not _base.texture: return
	var original := _base.texture.get_size()
	if _base.stretch_mode == TextureRect.STRETCH_KEEP_ASPECT_COVERED:
		_base.clip_contents = true
		var fit := _base.size / original
		size = original * maxf(fit.x,fit.y)
	else:
		size = _base.size
	position = (_base.size-size)*.5
	for i in _props.size():
		var rect := bounds(_items[i])
		_props[i].position = rect.position
		_props[i].size = rect.size
	queue_redraw()

func _draw() -> void:
	# 吊绳都在画框后面，拖动、缩放和房间缩略图共用同一个悬挂点。
	for item: Dictionary in _items:
		if not item.has("memory"): continue
		var rect := bounds(item)
		var hook := Vector2(rect.get_center().x,rect.position.y)
		var pin := hook - Vector2(0,rect.size.y*.05)
		var width := maxf(.8,size.y*.0028)
		var ink := Color("583f2c")
		draw_line(Vector2(pin.x,0),hook,ink,width,true)
		draw_line(Vector2(pin.x,0),hook,Color("f7cd83"),width*.45,true)
		draw_circle(pin,width*2.35,ink,true,-1,true)
		draw_circle(pin,width*1.62,Color("edb662"),true,-1,true)
		draw_circle(pin-Vector2.ONE*width*.55,width*.68,Color("fff1b6"),true,-1,true)

func bounds(item: Dictionary) -> Rect2:
	return bounds_on(item,size)

static func bounds_on(item: Dictionary, frame: Vector2) -> Rect2:
	var image: Rect2 = PARTS.get(item.id,Rect2(0,0,Memory.ASPECT.get(item.id,1.0),1))
	var dims := image.size * (frame.y * float(item["size"]) / 1000.0 / image.size.y)
	return Rect2(Vector2(item.x,item.y)*frame/1000.0-dims*.5,dims)

func place(item: Dictionary, center: Vector2) -> void:
	if size.x <= 0 or size.y <= 0: return
	var margin := (bounds(item).size * 500.0 / size).ceil()
	var point := (center * 1000.0 / size).round().clamp(margin,Vector2(1000,1000)-margin)
	item.x = int(point.x)
	item.y = int(point.y)
	arrange()
