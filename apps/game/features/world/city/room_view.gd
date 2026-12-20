extends Control

## 横屏使用同一张原画和同一套热点坐标，两侧的导航按安全区分开布局。
const Decor := preload("room_decor.gd")
const Hotspot := preload("room_hotspot.gd")
const Stage := preload("housemate_stage.gd")
const ROOMS := {
	"common":["kitchen","lounge","cards","bath"],
	"east":["corridor","entry","bedroom","bedroom2"],
	"west":["bedroom3","bedroom4","bedroom5","bedroom6"]
}
const PATH := "res://generated/starcity/art/scenes/flat_%s.webp"
var _panorama := false
var _corridor := false
var _matte := ColorRect.new()
var _scene := TextureRect.new()
var _stage: Stage

static func layout(room: String, design: Dictionary) -> String:
	var replacement: String = design.get("layout","")
	return replacement if not replacement.is_empty() else room

static func decorate(target: TextureRect, design: Dictionary, evening := false) -> void:
	var decor := target.get_node_or_null("Decor") as Decor
	var items: Array = design.get("items",[])
	var tint := Decor.light(design,evening)
	target.self_modulate = tint
	if items.is_empty() and not decor: return
	if not decor:
		decor = Decor.new()
		decor.name = "Decor"
		decor.attach(target)
	decor.modulate = tint
	decor.show_items(items)

static func picture(room: String, design := {}) -> Texture2D:
	room = layout(room,design)
	if room == "lounge": return load("res://features/world/city/lounge.tres")
	for sheet: String in ROOMS:
		var quadrant: int = ROOMS[sheet].find(room)
		if quadrant == -1: continue
		var art := AtlasTexture.new()
		art.atlas = load(PATH % sheet)
		var tile := Vector2i(art.atlas.get_width() >> 1,art.atlas.get_height() >> 1)
		var origin := tile*Vector2i(quadrant % 2,quadrant >> 1)
		art.region = Rect2(Vector2(origin),Vector2(tile)).grow(-3)
		art.filter_clip = true
		return art
	return null

func setup(room: String, evening: bool, design := {}) -> void:
	_corridor = room == "corridor"
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(_matte)
	_matte.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_matte.color = preload("res://generated/egogui/palette.gd").night()
	_matte.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_scene)
	_scene.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_scene.stretch_mode = TextureRect.STRETCH_SCALE
	_scene.texture = picture(room,design)
	decorate(_scene,design,evening)
	_scene.mouse_filter = MOUSE_FILTER_IGNORE
	resized.connect(_arrange)
	_arrange()
	if not get_tree().root.get_meta("reduce_motion",false):
		_scene.modulate = Color(.72,.76,.82)
		create_tween().tween_property(_scene,"modulate",Color.WHITE,.23)

func mark(key: String, title: String, icon: String, rect: Rect2, point: Vector2, activate: Callable) -> Hotspot:
	var spot := Hotspot.new()
	spot.name = key
	_scene.add_child(spot)
	spot.setup(title,icon,rect,point,activate)
	return spot

func mark_memory(key: String, title: String, item: Dictionary, activate: Callable) -> void:
	var frame := _scene.texture.get_size()
	var rect := Decor.bounds_on(item,frame)
	var zone := Rect2(rect.position/frame,rect.size/frame)
	mark(key,title,"book-open",zone,zone.get_center(),activate)

func show_actor(path: String) -> void:
	_scene.self_modulate *= Color(.78,.8,.83)
	var actor := TextureRect.new()
	actor.texture = load(path)
	actor.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	actor.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	actor.mouse_filter = MOUSE_FILTER_IGNORE
	_scene.add_child(actor)
	actor.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	actor.anchor_top = .06
	actor.anchor_bottom = 1.24

func show_housemates(mates: Array, words: Dictionary, on_pick: Callable, rails_shown := true) -> void:
	if _stage:
		_stage.hide()
		_stage.queue_free()
		_stage = null
	if mates.is_empty(): return
	_stage = Stage.new()
	add_child(_stage)
	_stage.setup(mates,words,on_pick,rails_shown)

func focus_housemate(active_id: String) -> void:
	if _stage: _stage.highlight(active_id)

func hints(enabled: bool) -> void:
	for child in _scene.get_children():
		if child is Hotspot: child.visible = enabled
	if _stage: _stage.set_tags_visible(enabled)

func panorama(enabled: bool) -> void:
	_panorama = enabled
	_arrange()
	if _stage: _stage.set_rails_visible(not enabled)

func _arrange() -> void:
	if not _scene.texture or size.y <= 0: return
	var original := _scene.texture.get_size()
	var factor := size / original
	# 收起侧栏可查看完整门与家具。默认铺满，超宽屏保留靠近下沿的桌面。
	_matte.visible = _panorama
	if _panorama:
		_scene.size = (original * minf(factor.x,factor.y)).round()
	else:
		_scene.size = (original * maxf(factor.x,factor.y)).ceil()
	_scene.position = ((size-_scene.size)*.5).round()
	if not _panorama and _scene.size.y > size.y:
		_scene.position.y = 0.0 if _corridor else roundf((size.y-_scene.size.y)*.65)
