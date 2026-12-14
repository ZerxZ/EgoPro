extends RefCounted

## 按相同的厅内顺序给备战、牌桌、结算编号，和先后攻无关。
static func code(index: int, count: int) -> String:
	var per_team := count >> 1
	return ("A" if index < per_team else "B") + str(index % per_team + 1)

static func texture(path: String) -> Texture2D:
	return load(path) as Texture2D if not path.is_empty() and ResourceLoader.exists(path) else null

## 横幅立绘保留右侧的主角。竖图取上半身，保持透明轮廓。
static func portrait(target: Control, art: Texture2D, area: Rect2, tint: Color) -> void:
	if not area.has_area(): return
	target.draw_rect(area, tint)
	if not art:
		return
	var source := art.get_size()
	var wide := source.x > source.y
	var focus := Vector2(0.71,0.28) if wide else Vector2(0.5,0.19)
	var height := (0.56 if wide else 0.39) * source.y
	var crop := Vector2(height * area.size.aspect(),height)
	if crop.x > source.x:
		if wide:
			crop *= source.x / crop.x
		else:
			var display_width := area.size.y * source.x / height
			area.position.x += (area.size.x - display_width) * 0.5
			area.size.x = display_width
			crop.x = source.x
	var origin := (focus * source - crop * Vector2(0.5, 0.46)).clamp(Vector2.ZERO, source - crop)
	target.draw_texture_rect_region(art, area, Rect2(origin, crop))

static func cover(target: Control, art: Texture2D, area: Rect2) -> void:
	if not art:
		return
	var source := art.get_size()
	var crop := area.size * minf(source.x / area.size.x, source.y / area.size.y)
	target.draw_texture_rect_region(art, area, Rect2((source - crop) * Vector2(0.5,0.3), crop))
