extends RefCounted
## 同一卡套在手牌、牌堆和盖放区共用一张带 mipmap 的小纹理。
static var _cache: Dictionary[String,Texture2D] = {}

static func get_texture(path: String) -> Texture2D:
	if _cache.has(path): return _cache[path]
	var original := load(path) as Texture2D
	if not original: return null
	var pixels := original.get_image()
	if pixels.is_compressed() and pixels.decompress() != OK: return original
	if pixels.get_width() > 256:
		pixels.resize(256,roundi(256.0*pixels.get_height()/pixels.get_width()),Image.INTERPOLATE_LANCZOS)
	pixels.generate_mipmaps()
	_cache[path] = ImageTexture.create_from_image(pixels)
	return _cache[path]
