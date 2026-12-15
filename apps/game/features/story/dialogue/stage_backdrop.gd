extends RefCounted

## 在当前镜头下取景两张背景。擦除只裁剪显示区域，图片自身不缩放或平移。
static func paint(surface: Control, previous: Texture2D, current: Texture2D, camera: Vector2,
		transition: String, progress: float) -> void:
	var screen := Rect2(Vector2.ZERO, surface.size)
	if progress >= 1.0 or transition == "cut":
		_draw_image(surface, current, camera, screen)
		return
	if transition == "fade_black":
		if progress < 0.5:
			if previous: _draw_image(surface, previous, camera, screen)
		else:
			_draw_image(surface, current, camera, screen)
		surface.draw_rect(screen, Color(0, 0, 0, 1.0 - absf(2.0 * progress - 1.0)))
		return
	if previous: _draw_image(surface, previous, camera, screen)
	if transition == "wipe_left" or transition == "wipe_right":
		_draw_image(surface, current, camera, reveal(surface.size, transition, progress))
	else:
		_draw_image(surface, current, camera, screen, progress)

static func reveal(size: Vector2, transition: String, progress: float) -> Rect2:
	var width := size.x * progress
	return Rect2(size.x - width if transition == "wipe_left" else 0.0, 0.0, width, size.y)

static func _draw_image(surface: Control, image: Texture2D, camera: Vector2, clip: Rect2, alpha := 1.0) -> void:
	if not clip.has_area(): return
	var source := image.get_size()
	var factor := maxf(surface.size.x / source.x, surface.size.y / source.y)
	var extent := source * factor
	var origin := (surface.size - extent) / 2.0 - extent * (camera.y - 1.0) * Vector2(camera.x, 0.33)
	var scale := factor * camera.y
	var region := Rect2((clip.position - origin) / scale, clip.size / scale)
	surface.draw_texture_rect_region(image, clip, region, Color(1, 1, 1, alpha))
