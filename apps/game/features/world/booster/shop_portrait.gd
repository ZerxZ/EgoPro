extends RefCounted
## 同一位居民在顾客列表、排班和交接单上，沿用同一张静态立绘与裁切。

const Interior := preload("res://generated/starcity/art/scenes/card_shop.png")

static func add(parent: Control, path: String, extent: Vector2, wide := false) -> void:
	var photo := TextureRect.new()
	photo.texture = Interior
	photo.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	photo.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	photo.custom_minimum_size = extent
	photo.size_flags_vertical = Control.SIZE_EXPAND_FILL if wide else Control.SIZE_SHRINK_CENTER
	photo.clip_contents = true
	photo.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(photo)
	if path.is_empty(): return
	var face := TextureRect.new()
	face.texture = load(path)
	face.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	face.mouse_filter = Control.MOUSE_FILTER_IGNORE
	photo.add_child(face)
	if wide:
		photo.resized.connect(func():
			var h := minf(photo.size.y*1.78,photo.size.x*1.25)
			face.size = Vector2(h*832.0/1216.0,h)
			face.position = Vector2((photo.size.x-face.size.x)*0.5,4)
		)
	else:
		face.size = Vector2(extent.x*1.25,extent.x*1.25*1216.0/832.0)
		face.position = Vector2(-extent.x*0.125,2)
