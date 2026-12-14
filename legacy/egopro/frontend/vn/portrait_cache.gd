extends RefCounted
class_name PortraitCache
## PortraitCache — Gal 立绘差分外部热加载 + 原创高清 2D 角色差分立绘程序化回退（零第三方素材）
## 优先从开放目录 content/portraits/<speaker>/<expr>.png 加载，Mod 作者直接放 PNG 即可生效！

static var _cache: Dictionary = {}


static func get_portrait(speaker_key: String, expression: String = "normal") -> Texture2D:
	var sk := speaker_key.strip_edges().to_lower()
	if sk.is_empty():
		sk = "aria"
	var expr := expression.strip_edges().to_lower()
	if expr.is_empty():
		expr = "normal"

	var cache_key := "%s:%s" % [sk, expr]
	if _cache.has(cache_key):
		return _cache[cache_key]

	# 1. 优先尝试开放目录热加载外部高清 PNG 差分立绘（零 .pck！）
	var ext_tex := _try_load_external_portrait(sk, expr)
	if ext_tex != null:
		_cache[cache_key] = ext_tex
		return ext_tex

	# 2. 若用户尚未放入自定义 PNG，生成高辨识度的原创 2D 动漫风格半身差分立绘
	var gen_tex := _generate_stylized_portrait(sk, expr)
	_cache[cache_key] = gen_tex
	return gen_tex


static func _try_load_external_portrait(sk: String, expr: String) -> Texture2D:
	var root := ProjectSettings.globalize_path("res://")
	var candidates := [
		root.path_join("content/portraits/%s/%s.png" % [sk, expr]),
		root.path_join("content/portraits/%s/normal.png" % sk),
	]
	for p in candidates:
		if FileAccess.file_exists(p):
			var img := Image.new()
			if img.load(p) == OK and img.get_width() > 0:
				return ImageTexture.create_from_image(img)
	return null


static func _generate_stylized_portrait(sk: String, expr: String) -> Texture2D:
	var w := 360
	var h := 480
	var img := Image.create(w, h, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))

	var is_aria := (sk != "leon")
	var cx := 180.0
	var head_y := 168.0

	# 角色配色（100% 原创设定：艾莉娅银紫星芒 / 雷欧绯红暗金）
	var hair_main := Color(0.82, 0.78, 0.96, 1.0) if is_aria else Color(0.24, 0.16, 0.22, 1.0)
	var hair_shadow := Color(0.56, 0.50, 0.78, 1.0) if is_aria else Color(0.12, 0.08, 0.12, 1.0)
	var eye_col := Color(0.22, 0.78, 1.0, 1.0) if is_aria else Color(0.96, 0.34, 0.28, 1.0)
	var outfit_main := Color(0.14, 0.20, 0.38, 1.0) if is_aria else Color(0.26, 0.11, 0.16, 1.0)
	var outfit_accent := Color(0.32, 0.84, 1.0, 1.0) if is_aria else Color(0.95, 0.72, 0.26, 1.0)
	var skin := Color(1.0, 0.91, 0.86, 1.0)
	var skin_sh := Color(0.93, 0.79, 0.74, 1.0)

	# 0. 角色柔光背景光环（仅贴身半透明晕染）
	var aura_col := Color(0.98, 0.55, 0.78, 0.18) if expr == "blush" else Color(outfit_accent.r, outfit_accent.g, outfit_accent.b, 0.14)
	_fill_ellipse(img, cx, 230.0, 146.0, 182.0, aura_col)

	# 1. 后发（艾莉娅双马尾长发 / 雷欧短碎发）
	if is_aria:
		_fill_ellipse(img, cx - 82.0, 275.0, 42.0, 138.0, hair_shadow)
		_fill_ellipse(img, cx + 82.0, 275.0, 42.0, 138.0, hair_shadow)
		_fill_ellipse(img, cx - 76.0, 265.0, 34.0, 126.0, hair_main)
		_fill_ellipse(img, cx + 76.0, 265.0, 34.0, 126.0, hair_main)
		_fill_ellipse(img, cx, 195.0, 82.0, 96.0, hair_shadow)
	else:
		_fill_ellipse(img, cx, 168.0, 78.0, 84.0, hair_shadow)

	# 2. 身体与决斗学院制服/披肩
	_fill_trapezoid(img, cx, 266.0, 480.0, 62.0, 138.0, outfit_main)
	# 立领与白衬衫内搭
	_fill_trapezoid(img, cx, 268.0, 378.0, 28.0, 50.0, Color(0.95, 0.96, 1.0, 1.0))
	# 领结/能量徽章
	_fill_diamond(img, cx, 312.0, 18.0, 24.0, outfit_accent)
	_fill_diamond(img, cx, 312.0, 9.0, 12.0, Color(0.98, 0.99, 1.0, 0.92))
	# 肩部能量流光滚边
	_draw_thick_line(img, Vector2(cx - 58, 278), Vector2(cx - 122, 470), outfit_accent, 4.0)
	_draw_thick_line(img, Vector2(cx + 58, 278), Vector2(cx + 122, 470), outfit_accent, 4.0)
	if is_aria:
		# 星芒披风下摆弧线
		_draw_thick_line(img, Vector2(cx - 72, 310), Vector2(cx, 355), outfit_accent, 3.0)
		_draw_thick_line(img, Vector2(cx + 72, 310), Vector2(cx, 355), outfit_accent, 3.0)

	# 3. 脖颈与阴影
	_fill_rect(img, cx - 18.0, 232.0, 36.0, 46.0, skin)
	_fill_ellipse(img, cx, 244.0, 20.0, 12.0, skin_sh)

	# 4. 脸庞轮廓
	_fill_ellipse(img, cx, head_y + 10.0, 62.0, 68.0, skin)
	_fill_ellipse(img, cx, head_y + 42.0, 48.0, 36.0, skin)

	# 5. 表情差分：腮红、眼睛、眉毛、嘴巴！
	var blush_alpha := 0.56 if expr == "blush" else (0.28 if expr in ["smile", "excited"] else 0.14)
	_fill_ellipse(img, cx - 36.0, head_y + 26.0, 16.0, 8.0, Color(1.0, 0.45, 0.58, blush_alpha))
	_fill_ellipse(img, cx + 36.0, head_y + 26.0, 16.0, 8.0, Color(1.0, 0.45, 0.58, blush_alpha))
	if expr == "blush":
		var blush_offsets: Array[float] = [-42.0, -34.0, -26.0, 26.0, 34.0, 42.0]
		for dx in blush_offsets:
			_draw_thick_line(img, Vector2(cx + dx - 3.0, head_y + 30.0), Vector2(cx + dx + 3.0, head_y + 22.0), Color(0.98, 0.36, 0.50, 0.72), 1.8)

	# 眼睛绘制
	var eye_y := head_y + 8.0
	var eye_dx := 27.0
	if expr == "excited":
		# 弯月星眸笑眼
		_draw_arc_curve(img, Vector2(cx - eye_dx, eye_y + 4), 16.0, -8.0, Color(0.14, 0.12, 0.20), 4.0)
		_draw_arc_curve(img, Vector2(cx + eye_dx, eye_y + 4), 16.0, -8.0, Color(0.14, 0.12, 0.20), 4.0)
	else:
		var eye_h := 16.0 if is_aria else 12.0
		if expr == "surprised":
			eye_h += 4.0
		elif expr == "smirk":
			eye_h -= 2.0
		var sides: Array[float] = [-1.0, 1.0]
		for side in sides:
			var ex: float = cx + side * eye_dx
			_fill_ellipse(img, ex, eye_y, 15.0, eye_h, Color(0.98, 0.99, 1.0, 1.0))
			_fill_ellipse(img, ex, eye_y + 1.0, 10.5, eye_h * 0.82, eye_col.darkened(0.18))
			_fill_ellipse(img, ex, eye_y + 2.0, 7.5, eye_h * 0.58, eye_col.lightened(0.12))
			_fill_ellipse(img, ex, eye_y + 1.0, 4.2, eye_h * 0.34, Color(0.08, 0.10, 0.18, 1.0))
			# 高光点
			_fill_ellipse(img, ex - 4.5, eye_y - 4.5, 3.6, 3.6, Color(1, 1, 1, 0.96))
			_fill_ellipse(img, ex + 4.0, eye_y + 4.5, 2.0, 2.0, Color(1, 1, 1, 0.85))
			# 上睫毛线
			_draw_thick_line(img, Vector2(ex - 16.0, eye_y - eye_h + 2.0), Vector2(ex + 16.0, eye_y - eye_h + 2.0), Color(0.12, 0.10, 0.18), 3.6)

	# 眉毛
	var brow_col := hair_shadow.darkened(0.28)
	match expr:
		"surprised":
			_draw_thick_line(img, Vector2(cx - 42, eye_y - 24), Vector2(cx - 14, eye_y - 28), brow_col, 2.8)
			_draw_thick_line(img, Vector2(cx + 14, eye_y - 28), Vector2(cx + 42, eye_y - 24), brow_col, 2.8)
		"smirk":
			_draw_thick_line(img, Vector2(cx - 42, eye_y - 18), Vector2(cx - 12, eye_y - 13), brow_col, 3.2)
			_draw_thick_line(img, Vector2(cx + 12, eye_y - 17), Vector2(cx + 42, eye_y - 22), brow_col, 3.2)
		"blush":
			_draw_thick_line(img, Vector2(cx - 42, eye_y - 20), Vector2(cx - 14, eye_y - 24), brow_col, 2.6)
			_draw_thick_line(img, Vector2(cx + 14, eye_y - 24), Vector2(cx + 42, eye_y - 20), brow_col, 2.6)
		_:
			_draw_thick_line(img, Vector2(cx - 42, eye_y - 22), Vector2(cx - 14, eye_y - 20), brow_col, 2.8)
			_draw_thick_line(img, Vector2(cx + 14, eye_y - 20), Vector2(cx + 42, eye_y - 22), brow_col, 2.8)

	# 嘴巴
	var mouth_y := head_y + 42.0
	match expr:
		"excited":
			_fill_ellipse(img, cx, mouth_y + 2.0, 13.0, 10.0, Color(0.88, 0.34, 0.42, 1.0))
			_fill_ellipse(img, cx, mouth_y + 6.0, 9.0, 5.0, Color(1.0, 0.56, 0.62, 1.0))
			_draw_thick_line(img, Vector2(cx - 13, mouth_y - 3), Vector2(cx + 13, mouth_y - 3), Color(0.42, 0.18, 0.22), 2.2)
		"smile":
			_draw_arc_curve(img, Vector2(cx, mouth_y), 14.0, 6.5, Color(0.48, 0.22, 0.26), 2.8)
		"surprised":
			_fill_ellipse(img, cx, mouth_y + 2.0, 8.0, 10.0, Color(0.82, 0.32, 0.40, 1.0))
		"smirk":
			_draw_thick_line(img, Vector2(cx - 12, mouth_y + 2), Vector2(cx + 4, mouth_y + 1), Color(0.38, 0.16, 0.20), 2.6)
			_draw_thick_line(img, Vector2(cx + 4, mouth_y + 1), Vector2(cx + 16, mouth_y - 5), Color(0.38, 0.16, 0.20), 2.6)
		"blush":
			_draw_arc_curve(img, Vector2(cx, mouth_y + 2.0), 9.0, -3.5, Color(0.56, 0.26, 0.32), 2.5)
		_:
			_draw_thick_line(img, Vector2(cx - 10, mouth_y), Vector2(cx + 10, mouth_y), Color(0.44, 0.20, 0.24), 2.4)

	# 6. 前刘海 + 两侧鬓发 + 星芒发饰 / 战术护目镜
	_fill_ellipse(img, cx, head_y - 46.0, 68.0, 44.0, hair_main)
	var bang_xs: Array[float] = [-46.0, -24.0, -2.0, 22.0, 44.0]
	for bx in bang_xs:
		_fill_triangle(img, Vector2(cx + bx - 16.0, head_y - 34.0), Vector2(cx + bx + 16.0, head_y - 34.0), Vector2(cx + bx + (3.0 if bx < 0.0 else -3.0), head_y - 2.0 + absf(bx) * 0.2), hair_main)
	# 鬓角发丝
	_fill_triangle(img, Vector2(cx - 66, head_y - 20), Vector2(cx - 48, head_y - 16), Vector2(cx - 56, head_y + 84), hair_main)
	_fill_triangle(img, Vector2(cx + 66, head_y - 20), Vector2(cx + 48, head_y - 16), Vector2(cx + 56, head_y + 84), hair_main)

	if is_aria:
		# 星芒发光发饰（右上刘海）
		_fill_diamond(img, cx + 46.0, head_y - 34.0, 14.0, 14.0, Color(0.98, 0.84, 0.32, 1.0))
		_fill_diamond(img, cx + 46.0, head_y - 34.0, 7.0, 7.0, Color(0.34, 0.92, 1.0, 1.0))
	else:
		# 雷欧额头红金护目镜饰条
		_fill_rect(img, cx - 54.0, head_y - 46.0, 108.0, 14.0, Color(0.16, 0.14, 0.18, 0.95))
		_fill_rect(img, cx - 44.0, head_y - 43.0, 36.0, 8.0, Color(0.96, 0.32, 0.26, 0.95))
		_fill_rect(img, cx + 8.0, head_y - 43.0, 36.0, 8.0, Color(0.96, 0.32, 0.26, 0.95))

	# 7. 情绪特效符号（闪光星 / 汗滴 / 爱心微光）
	if expr == "excited":
		_fill_diamond(img, cx + 82.0, head_y - 54.0, 14.0, 14.0, Color(1.0, 0.92, 0.38, 0.95))
		_fill_diamond(img, cx - 84.0, head_y - 26.0, 9.0, 9.0, Color(0.45, 0.94, 1.0, 0.92))
	elif expr == "surprised":
		_fill_ellipse(img, cx + 72.0, head_y - 14.0, 8.0, 13.0, Color(0.42, 0.86, 1.0, 0.92))
		_fill_triangle(img, Vector2(cx + 64, head_y - 16), Vector2(cx + 80, head_y - 16), Vector2(cx + 72, head_y - 34), Color(0.42, 0.86, 1.0, 0.92))
	elif expr == "blush":
		_fill_ellipse(img, cx + 78.0, head_y - 40.0, 9.0, 9.0, Color(1.0, 0.45, 0.68, 0.90))
		_fill_ellipse(img, cx + 90.0, head_y - 40.0, 9.0, 9.0, Color(1.0, 0.45, 0.68, 0.90))
		_fill_triangle(img, Vector2(cx + 70, head_y - 36), Vector2(cx + 98, head_y - 36), Vector2(cx + 84, head_y - 20), Color(1.0, 0.45, 0.68, 0.90))

	return ImageTexture.create_from_image(img)


# ---------------- 基础像素抗锯齿混合绘图工具 ----------------

static func _blend_px(img: Image, x: int, y: int, col: Color) -> void:
	if x < 0 or y < 0 or x >= img.get_width() or y >= img.get_height() or col.a <= 0.001:
		return
	var dst := img.get_pixel(x, y)
	var out_a := col.a + dst.a * (1.0 - col.a)
	if out_a <= 0.001:
		return
	var out_r := (col.r * col.a + dst.r * dst.a * (1.0 - col.a)) / out_a
	var out_g := (col.g * col.a + dst.g * dst.a * (1.0 - col.a)) / out_a
	var out_b := (col.b * col.a + dst.b * dst.a * (1.0 - col.a)) / out_a
	img.set_pixel(x, y, Color(out_r, out_g, out_b, out_a))


static func _fill_ellipse(img: Image, cx: float, cy: float, rx: float, ry: float, col: Color) -> void:
	var x0 := maxi(0, int(floor(cx - rx - 1.0)))
	var x1 := mini(img.get_width() - 1, int(ceil(cx + rx + 1.0)))
	var y0 := maxi(0, int(floor(cy - ry - 1.0)))
	var y1 := mini(img.get_height() - 1, int(ceil(cy + ry + 1.0)))
	for y in range(y0, y1 + 1):
		var dy := (float(y) - cy) / ry
		for x in range(x0, x1 + 1):
			var dx := (float(x) - cx) / rx
			var d := dx * dx + dy * dy
			if d <= 1.0:
				var edge := clampf((1.0 - d) * 14.0, 0.0, 1.0)
				_blend_px(img, x, y, Color(col.r, col.g, col.b, col.a * edge))


static func _fill_rect(img: Image, x0: float, y0: float, rw: float, rh: float, col: Color) -> void:
	var ix0 := maxi(0, int(floor(x0)))
	var iy0 := maxi(0, int(floor(y0)))
	var ix1 := mini(img.get_width() - 1, int(ceil(x0 + rw)))
	var iy1 := mini(img.get_height() - 1, int(ceil(y0 + rh)))
	for y in range(iy0, iy1 + 1):
		for x in range(ix0, ix1 + 1):
			_blend_px(img, x, y, col)


static func _fill_trapezoid(img: Image, cx: float, y_top: float, y_bot: float, half_top: float, half_bot: float, col: Color) -> void:
	var iy0 := maxi(0, int(floor(y_top)))
	var iy1 := mini(img.get_height() - 1, int(ceil(y_bot)))
	var span := maxf(1.0, y_bot - y_top)
	for y in range(iy0, iy1 + 1):
		var t := clampf((float(y) - y_top) / span, 0.0, 1.0)
		var hw := lerpf(half_top, half_bot, t)
		var ix0 := maxi(0, int(floor(cx - hw)))
		var ix1 := mini(img.get_width() - 1, int(ceil(cx + hw)))
		for x in range(ix0, ix1 + 1):
			_blend_px(img, x, y, col)


static func _fill_diamond(img: Image, cx: float, cy: float, rx: float, ry: float, col: Color) -> void:
	var x0 := maxi(0, int(floor(cx - rx)))
	var x1 := mini(img.get_width() - 1, int(ceil(cx + rx)))
	var y0 := maxi(0, int(floor(cy - ry)))
	var y1 := mini(img.get_height() - 1, int(ceil(cy + ry)))
	for y in range(y0, y1 + 1):
		var dy := absf(float(y) - cy) / maxf(1.0, ry)
		for x in range(x0, x1 + 1):
			var dx := absf(float(x) - cx) / maxf(1.0, rx)
			if dx + dy <= 1.0:
				_blend_px(img, x, y, col)


static func _fill_triangle(img: Image, a: Vector2, b: Vector2, c: Vector2, col: Color) -> void:
	var x0 := maxi(0, int(floor(minf(a.x, minf(b.x, c.x)))))
	var x1 := mini(img.get_width() - 1, int(ceil(maxf(a.x, maxf(b.x, c.x)))))
	var y0 := maxi(0, int(floor(minf(a.y, minf(b.y, c.y)))))
	var y1 := mini(img.get_height() - 1, int(ceil(maxf(a.y, maxf(b.y, c.y)))))
	for y in range(y0, y1 + 1):
		for x in range(x0, x1 + 1):
			var p := Vector2(float(x), float(y))
			var d1 := (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y)
			var d2 := (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y)
			var d3 := (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y)
			var has_neg := (d1 < 0.0) or (d2 < 0.0) or (d3 < 0.0)
			var has_pos := (d1 > 0.0) or (d2 > 0.0) or (d3 > 0.0)
			if not (has_neg and has_pos):
				_blend_px(img, x, y, col)


static func _draw_thick_line(img: Image, a: Vector2, b: Vector2, col: Color, thickness: float) -> void:
	var steps := maxi(1, int(ceil(a.distance_to(b) * 1.5)))
	var rad := thickness * 0.5
	for i in range(steps + 1):
		var p := a.lerp(b, float(i) / float(steps))
		_fill_ellipse(img, p.x, p.y, rad, rad, col)


static func _draw_arc_curve(img: Image, center: Vector2, half_w: float, bend_y: float, col: Color, thickness: float) -> void:
	var prev := Vector2(center.x - half_w, center.y)
	for i in range(1, 17):
		var t := float(i) / 16.0
		var nx := lerpf(center.x - half_w, center.x + half_w, t)
		var ny := center.y + sin(t * PI) * bend_y
		var cur := Vector2(nx, ny)
		_draw_thick_line(img, prev, cur, col, thickness)
		prev = cur
