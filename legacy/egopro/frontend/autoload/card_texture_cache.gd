extends Node
## CardTextureCache — 运行时外部卡图 / 透明立绘流式加载与程序化像素卡面生成器
## 严格遵循零科乐美内置素材原则：外部磁盘路径按需直读 + LRU 缓存；无外部文件时自动绘制高辨识度几何像素卡面。

const MAX_CACHE_ENTRIES := 256
const MOBILE_MAX_CACHE_ENTRIES := 128
const MOBILE_MAX_ART_DIM := 420
const DESKTOP_ART_BYTES := 192 * 1024 * 1024
const MOBILE_ART_BYTES := 48 * 1024 * 1024

var _is_mobile: bool = false
var _art_cache: Dictionary = {}
var _art_lru: Array[String] = []
var _art_bytes := 0
var _art_sizes: Dictionary[String, int] = {}
var _closeup_cache: Dictionary = {}
var _sleeve_tex: ImageTexture = null
var _opp_sleeve_tex: ImageTexture = null
var _custom_sleeve_path: String = ""
var _custom_opp_sleeve_path: String = ""
var _ui_font_regular: Font = null
var _ui_font_bold: Font = null


func _ready() -> void:
	_is_mobile = OS.has_feature("mobile") or OS.has_feature("android") or OS.has_feature("ios") \
		or OS.get_name() == "Android" or OS.get_name() == "iOS"


func clear_art_cache() -> void:
	_art_cache.clear()
	_art_lru.clear()
	_art_bytes = 0
	_art_sizes.clear()
	_closeup_cache.clear()


func set_custom_sleeve_path(path: String) -> void:
	if path == _custom_sleeve_path:
		return
	_custom_sleeve_path = path
	_sleeve_tex = null


func set_opponent_sleeve_path(path: String) -> void:
	if path == _custom_opp_sleeve_path:
		return
	_custom_opp_sleeve_path = path
	_opp_sleeve_tex = null


func get_opponent_sleeve_texture() -> ImageTexture:
	if _opp_sleeve_tex != null:
		return _opp_sleeve_tex
	if _custom_opp_sleeve_path != "" and FileAccess.file_exists(_custom_opp_sleeve_path):
		var ext_img := Image.new()
		if ext_img.load(_custom_opp_sleeve_path) == OK and not ext_img.is_empty():
			_opp_sleeve_tex = ImageTexture.create_from_image(ext_img)
			return _opp_sleeve_tex
	return get_sleeve_texture()


func load_external_texture(path: String) -> Texture2D:
	if path == "" or not FileAccess.file_exists(path):
		return null
	var key := "ext|%s" % path
	if _art_cache.has(key):
		return _art_cache[key] as Texture2D
	var img := Image.new()
	if img.load(path) != OK or img.is_empty():
		return null
	var tex := ImageTexture.create_from_image(img)
	_put_art_cache(key, tex, img.get_data_size())
	return tex


func get_ui_font(bold: bool = false) -> Font:
	if bold:
		if _ui_font_bold == null:
			var sf := SystemFont.new()
			sf.font_names = PackedStringArray(["Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Sans-Serif"])
			sf.font_weight = 700
			sf.antialiasing = TextServer.FONT_ANTIALIASING_GRAY
			sf.hinting = TextServer.HINTING_LIGHT
			sf.subpixel_positioning = TextServer.SUBPIXEL_POSITIONING_AUTO
			_ui_font_bold = sf
		return _ui_font_bold
	if _ui_font_regular == null:
		var sf := SystemFont.new()
		sf.font_names = PackedStringArray(["Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Sans-Serif"])
		sf.font_weight = 400
		sf.antialiasing = TextServer.FONT_ANTIALIASING_GRAY
		sf.hinting = TextServer.HINTING_LIGHT
		sf.subpixel_positioning = TextServer.SUBPIXEL_POSITIONING_AUTO
		_ui_font_regular = sf
	return _ui_font_regular


func get_sleeve_texture() -> ImageTexture:
	if _sleeve_tex != null:
		return _sleeve_tex
	if _custom_sleeve_path != "" and FileAccess.file_exists(_custom_sleeve_path):
		var ext_img := Image.new()
		if ext_img.load(_custom_sleeve_path) == OK and not ext_img.is_empty():
			_sleeve_tex = ImageTexture.create_from_image(ext_img)
			return _sleeve_tex
	var img := Image.create(128, 186, false, Image.FORMAT_RGBA8)
	img.fill(Color(0.08, 0.09, 0.14, 1.0))
	_draw_rect_border(img, Rect2i(4, 4, 120, 178), Color(0.78, 0.62, 0.28, 1.0), 3)
	_draw_rect_border(img, Rect2i(12, 12, 104, 162), Color(0.32, 0.48, 0.78, 0.85), 2)
	# 中央几何星芒菱形纹章
	var cx := 64
	var cy := 93
	for y in range(cy - 34, cy + 35):
		for x in range(cx - 26, cx + 27):
			var d := absf(float(x - cx)) / 26.0 + absf(float(y - cy)) / 34.0
			if d <= 1.0:
				var ring := absf(d - 0.68) < 0.09 or d < 0.24
				img.set_pixel(x, y, Color(0.92, 0.76, 0.36, 1.0) if ring else Color(0.16, 0.24, 0.42, 1.0))
	_sleeve_tex = ImageTexture.create_from_image(img)
	return _sleeve_tex


func get_card_art(code: int, art_path: String = "", card_type: int = 0, attribute: int = 0) -> Texture2D:
	if code <= 0:
		return get_sleeve_texture()

	var key: String = "%d|%s" % [code, art_path]
	if _art_cache.has(key):
		return _art_cache[key] as Texture2D

	var tex: ImageTexture = null
	var bytes := 0
	if art_path != "" and FileAccess.file_exists(art_path):
		var img := Image.new()
		if img.load(art_path) == OK and not img.is_empty():
			# 移动端将超大扫描卡图等比收敛到 420px 以内（仍远高于手牌/场地显示像素，显存与上传开销降 3~4 倍）
			if _is_mobile:
				var max_dim := maxi(img.get_width(), img.get_height())
				if max_dim > MOBILE_MAX_ART_DIM:
					var ratio := float(MOBILE_MAX_ART_DIM) / float(max_dim)
					img.resize(maxi(1, int(round(img.get_width() * ratio))), maxi(1, int(round(img.get_height() * ratio))), Image.INTERPOLATE_BILINEAR)
			# 手牌与远处的格子会把方形插画缩到几十像素，使用分级采样稳定细线。
			if maxi(img.get_width(), img.get_height()) <= 1024: img.generate_mipmaps()
			bytes = img.get_data_size()
			tex = ImageTexture.create_from_image(img)

	if tex == null:
		tex = _generate_procedural_art(code, card_type, attribute)
		bytes = tex.get_width() * tex.get_height() * 4
	_put_art_cache(key, tex, bytes)
	return tex


func load_closeup_cutout(code: int, closeup_path: String = "") -> Texture2D:
	if code <= 0 or closeup_path == "":
		return null
	var key: String = "cutout|%d|%s" % [code, closeup_path]
	if _closeup_cache.has(key):
		return _closeup_cache[key] as Texture2D
	if not FileAccess.file_exists(closeup_path):
		return null
	var img := Image.new()
	if img.load(closeup_path) != OK or img.is_empty():
		return null
	var tex := ImageTexture.create_from_image(img)
	if _closeup_cache.size() >= MAX_CACHE_ENTRIES:
		_closeup_cache.clear()
	_closeup_cache[key] = tex
	return tex


func get_closeup_sprite(code: int, closeup_path: String = "", art_path: String = "", card_type: int = 0, attribute: int = 0) -> Texture2D:
	if code <= 0:
		return get_sleeve_texture()

	var key: String = "%d|%s" % [code, closeup_path]
	if _closeup_cache.has(key):
		return _closeup_cache[key] as Texture2D

	var tex: Texture2D = null
	if closeup_path != "" and FileAccess.file_exists(closeup_path):
		var img := Image.new()
		if img.load(closeup_path) == OK and not img.is_empty():
			tex = ImageTexture.create_from_image(img)

	if tex == null:
		tex = _generate_procedural_hologram_sprite(code, art_path, card_type, attribute)

	if _closeup_cache.size() >= MAX_CACHE_ENTRIES:
		_closeup_cache.clear()
	_closeup_cache[key] = tex
	return tex


func get_frame_color(card_type: int) -> Color:
	if (card_type & 0x4) != 0:
		return Color(0.68, 0.22, 0.48) # Trap (品红紫)
	if (card_type & 0x2) != 0:
		return Color(0.14, 0.56, 0.48) # Spell (翠青绿)
	if (card_type & 0x4000000) != 0:
		return Color(0.12, 0.38, 0.78) # Link (深蓝)
	if (card_type & 0x800000) != 0:
		return Color(0.14, 0.15, 0.20) # Xyz (超量黑)
	if (card_type & 0x2000) != 0:
		return Color(0.84, 0.87, 0.92) # Synchro (同调白)
	if (card_type & 0x40) != 0:
		return Color(0.46, 0.24, 0.72) # Fusion (融合紫)
	if (card_type & 0x80) != 0:
		return Color(0.24, 0.46, 0.82) # Ritual (仪式蓝)
	if (card_type & 0x20) != 0:
		return Color(0.76, 0.42, 0.18) # Effect Monster (效果橙棕)
	return Color(0.78, 0.64, 0.28)     # Normal Monster (通常黄)


func _put_art_cache(key: String, tex: ImageTexture, required: int) -> void:
	var cap := MOBILE_MAX_CACHE_ENTRIES if _is_mobile else MAX_CACHE_ENTRIES
	var budget := MOBILE_ART_BYTES if _is_mobile else DESKTOP_ART_BYTES
	while not _art_lru.is_empty() and (_art_cache.size() >= cap or _art_bytes + required > budget):
		var oldest: String = _art_lru.pop_front()
		_art_bytes -= _art_sizes[oldest]
		_art_sizes.erase(oldest)
		_art_cache.erase(oldest)
	_art_cache[key] = tex
	_art_sizes[key] = required
	_art_bytes += required
	_art_lru.append(key)


func _generate_procedural_art(code: int, card_type: int, attribute: int) -> ImageTexture:
	var w := 96
	var h := 96
	var img := Image.create(w, h, false, Image.FORMAT_RGBA8)
	var base: Color = _attribute_palette(attribute, card_type)
	var dark: Color = base.darkened(0.62)
	var glow: Color = base.lightened(0.38)
	var seed_val: int = absi((code * 1103515245 + 12345) & 0x7FFFFFFF)

	for y in range(h):
		var ty: float = float(y) / float(h - 1)
		for x in range(w):
			var tx: float = float(x) / float(w - 1)
			var dx: float = tx - 0.5
			var dy: float = ty - 0.5
			var dist: float = sqrt(dx * dx + dy * dy)
			var col: Color = dark.lerp(base, clampf(1.0 - dist * 1.35, 0.0, 1.0))
			# 对称像素几何纹章（HD-2D 像素质感）
			var gx: int = int(absf(float(x - 48)) / 4.0)
			var gy: int = int(float(y) / 4.0)
			if gx <= 7 and gy >= 4 and gy <= 19:
				var bit_hash: int = ((seed_val >> ((gx + gy * 3) % 24)) ^ (gx * 7 + gy * 13)) & 3
				if bit_hash == 0 and dist < 0.40:
					col = glow
				elif bit_hash == 1 and dist < 0.34:
					col = base.lightened(0.18)
			img.set_pixel(x, y, col)

	_draw_rect_border(img, Rect2i(2, 2, w - 4, h - 4), glow, 2)
	return ImageTexture.create_from_image(img)


func _generate_procedural_hologram_sprite(code: int, art_path: String, card_type: int, attribute: int) -> Texture2D:
	# 若存在方形外部卡图但无透明立绘，将其镶嵌为全息菱形浮雕投影
	if art_path != "" and FileAccess.file_exists(art_path):
		var src := Image.new()
		if src.load(art_path) == OK and not src.is_empty():
			src.convert(Image.FORMAT_RGBA8)
			src.resize(128, 128, Image.INTERPOLATE_BILINEAR)
			var out := Image.create(140, 140, false, Image.FORMAT_RGBA8)
			out.fill(Color(0, 0, 0, 0))
			var rim := _attribute_palette(attribute, card_type).lightened(0.35)
			for y in range(128):
				for x in range(128):
					var dx := (float(x) - 64.0) / 64.0
					var dy := (float(y) - 64.0) / 64.0
					var r := sqrt(dx * dx + dy * dy)
					if r <= 0.95:
						var px := src.get_pixel(x, y)
						if r >= 0.87:
							px = rim
						out.set_pixel(x + 6, y + 6, px)
			return ImageTexture.create_from_image(out)

	# 纯原创像素立绘精灵（16x20 放大 6 倍 Nearest 清晰体素/像素纸片人）
	var pw := 16
	var ph := 20
	var scale_f := 6
	var img := Image.create(pw * scale_f, ph * scale_f, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	var primary: Color = _attribute_palette(attribute, card_type)
	var accent: Color = primary.lightened(0.42)
	var outline: Color = primary.darkened(0.72)
	var seed_v: int = absi((code * 2654435761) & 0x7FFFFFFF)

	for py in range(2, ph - 1):
		for px in range(2, pw - 2):
			var mirror_x: int = mini(px, pw - 1 - px)
			var body_band: bool = (py >= 5 and py <= 16 and mirror_x >= 3)
			var head_band: bool = (py >= 2 and py <= 6 and mirror_x >= 5)
			var wing_band: bool = (((seed_v >> ((py + mirror_x) % 16)) & 1) == 1) and py >= 6 and py <= 13 and mirror_x >= 2
			if head_band or body_band or wing_band:
				var c := accent if (py <= 5 or mirror_x >= 6) else primary
				if mirror_x == 2 or py == 2 or py == ph - 2:
					c = outline
				for sy in range(scale_f):
					for sx in range(scale_f):
						img.set_pixel(px * scale_f + sx, py * scale_f + sy, c)

	return ImageTexture.create_from_image(img)


func _attribute_palette(attribute: int, card_type: int) -> Color:
	if (card_type & 0x2) != 0:
		return Color(0.16, 0.68, 0.56)
	if (card_type & 0x4) != 0:
		return Color(0.74, 0.24, 0.56)
	match attribute:
		0x01: return Color(0.68, 0.52, 0.28) # EARTH
		0x02: return Color(0.20, 0.54, 0.88) # WATER
		0x04: return Color(0.88, 0.30, 0.20) # FIRE
		0x08: return Color(0.24, 0.74, 0.48) # WIND
		0x10: return Color(0.90, 0.76, 0.30) # LIGHT
		0x20: return Color(0.52, 0.28, 0.82) # DARK
		0x40: return Color(0.95, 0.84, 0.42) # DIVINE
		_: return Color(0.38, 0.62, 0.86)


func _draw_rect_border(img: Image, rect: Rect2i, col: Color, thickness: int) -> void:
	var x0 := rect.position.x
	var y0 := rect.position.y
	var x1 := rect.position.x + rect.size.x - 1
	var y1 := rect.position.y + rect.size.y - 1
	for t in range(thickness):
		for x in range(x0 + t, x1 - t + 1):
			img.set_pixel(x, y0 + t, col)
			img.set_pixel(x, y1 - t, col)
		for y in range(y0 + t, y1 - t + 1):
			img.set_pixel(x0 + t, y, col)
			img.set_pixel(x1 - t, y, col)
