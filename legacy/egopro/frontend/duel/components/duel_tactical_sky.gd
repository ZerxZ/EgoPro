@tool
extends RefCounted
## 默认二维桌面分别缓存径向光、远景云气与星点。自定义桌布不创建、不叠加这些图层。

var _glow: GradientTexture2D
var _nebula: NoiseTexture2D
var _stars: ImageTexture


func draw(view: Control, size: Vector2, play: Rect2, mat: Texture2D) -> void:
	var full := Rect2(Vector2.ZERO, size)
	view.draw_rect(full, Color("#061324"))
	if mat != null and mat.get_width() > 0 and mat.get_height() > 0:
		# 自定义桌布按原始比例居中裁切。压暗高亮背景，保留卡面自身的颜色。
		var scale := maxf(size.x / mat.get_width(), size.y / mat.get_height())
		var crop := Rect2((mat.get_size() - size / scale) * 0.5, size / scale)
		view.draw_texture_rect_region(mat, full, crop)
		view.draw_rect(full, Color(0.018, 0.045, 0.098, 0.35))
		return
	if _glow == null:
		_build_layers(view)
	var sky_size := Vector2(maxf(size.x, play.size.x * 1.6), size.y * 1.42)
	view.draw_texture_rect(_glow, Rect2(play.get_center() - sky_size * 0.5, sky_size), false)
	view.draw_texture_rect(_nebula, full, false)
	view.draw_texture_rect(_stars, full, false)


func _build_layers(view: Control) -> void:
	_glow = GradientTexture2D.new()
	_glow.width = 512
	_glow.height = 256
	_glow.gradient = Gradient.new()
	_glow.gradient.offsets = PackedFloat32Array([0.0, 0.22, 0.48, 0.78, 1.0])
	_glow.gradient.colors = PackedColorArray([Color("#154262"), Color("#123455"),
			Color("#112040"), Color("#0b1530"), Color("#061324")])
	_glow.fill = GradientTexture2D.FILL_RADIAL
	_glow.fill_from = Vector2(0.5, 0.5)
	_glow.fill_to = Vector2(0.99, 0.5)
	var fog := FastNoiseLite.new()
	fog.seed = 7213
	fog.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	fog.frequency = 0.0075
	fog.fractal_type = FastNoiseLite.FRACTAL_FBM
	fog.fractal_octaves = 6
	fog.fractal_gain = 0.58
	fog.domain_warp_enabled = true
	fog.domain_warp_amplitude = 32.0
	fog.domain_warp_frequency = 0.01
	_nebula = NoiseTexture2D.new()
	_nebula.width = 768
	_nebula.height = 432
	_nebula.color_ramp = Gradient.new()
	_nebula.color_ramp.offsets = PackedFloat32Array([0.0, 0.32, 0.47, 0.61, 0.72, 0.87, 1.0])
	_nebula.color_ramp.colors = PackedColorArray([Color("#010617b0"), Color("#08082272"),
			Color("#21143e3a"), Color("#45357422"), Color("#26549440"), Color("#237cad5c"), Color("#478fcc60")])
	_nebula.changed.connect(view.queue_redraw)
	_nebula.noise = fog
	_stars = _star_map()


func _star_map() -> ImageTexture:
	# 固定局部种子，不影响战局随机数；单张图复用，避免每帧重绘数百个圆。
	var rng := RandomNumberGenerator.new()
	rng.seed = 209531
	var map := Image.create_empty(1600, 900, false, Image.FORMAT_RGBA8)
	var hues := [Color("#8cd9ff"), Color("#e6f4ff"), Color("#b7b4ff"), Color("#ffe4c5")]
	for i in 1150:
		var x := rng.randi_range(7, 1592)
		var y := rng.randi_range(7, 892)
		var tint: Color = hues[rng.randi_range(0, 3)]
		var bright := i % 23 == 0
		var strength := rng.randf_range(0.56, 0.85) if bright else rng.randf_range(0.18, 0.53)
		var radius := 5 if bright else 1
		for row in range(-radius, radius + 1):
			for col in range(-radius, radius + 1):
				var r2 := float(row * row + col * col)
				var alpha := strength / (1.0 + r2 * (1.1 if bright else 3.2))
				if bright and (row == 0 or col == 0):
					alpha = strength / (1.0 + r2 * 0.62)
				map.set_pixel(x + col, y + row, Color(tint, alpha))
	return ImageTexture.create_from_image(map)
