extends RefCounted
## 牌盘仅持有缩小层，放大时单独加载原尺寸。相同插画共用纹理，关闭视图即可释放。
static var _small: Dictionary[String,WeakRef] = {}
static var _large: Dictionary[String,WeakRef] = {}

## 同一插画的多个卡位共享一次请求。等待原图时 texture 可先持有缩图。
class Request:
	extends RefCounted
	signal finished
	var texture: Texture2D
	var pending := true

	func finish(image: Texture2D) -> void:
		pending = false
		texture = image
		finished.emit()

static func read(path: String, compact := false) -> Texture2D:
	if path.is_empty(): return null
	var cache := _small if compact else _large
	if cache.has(path):
		var current := cache[path].get_ref() as Texture2D
		if current: return current
	if not ResourceLoader.exists(path): return null
	var source := load(path) as Texture2D
	if not source: return null
	var pixels := source.get_image()
	if not pixels or pixels.is_compressed() or pixels.has_mipmaps(): return source
	if compact:
		while maxi(pixels.get_width(),pixels.get_height()) > 512 and mini(pixels.get_width(),pixels.get_height()) > 1:
			pixels.shrink_x2()
	if pixels.generate_mipmaps() != OK: return source
	var texture := ImageTexture.create_from_image(pixels)
	if cache.size() >= 128:
		for key in cache.keys():
			if not cache[key].get_ref(): cache.erase(key)
	cache[path] = weakref(texture)
	return texture
