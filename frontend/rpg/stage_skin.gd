extends RefCounted
## 舞台菜单的装饰层。只在控件重绘时绘制，所有颜色由 EraScript 主题提供。


static func box(fill: Color, edge := Color.TRANSPARENT, width := 0, radius := 7) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = fill
	s.border_color = edge
	s.set_border_width_all(width)
	s.set_corner_radius_all(radius)
	return s


static func raised(fill: Color, c: Dictionary, edge: Color, width := 1) -> StyleBoxFlat:
	var s := box(fill, edge, width)
	s.shadow_color = Color(c.shade, 0.16)
	s.shadow_offset = Vector2(0, 3)
	s.shadow_size = 3
	return s


static func style(btn: Button, c: Dictionary, active := false, quiet := false) -> void:
	var bg: Color = c.primary if active else c.paper
	var ink: Color = c.on_primary if active else c.ink
	var hover: Color = bg.lerp(c.navy, 0.22) if active else c.ice
	var normal := raised(bg, c, c.primary if active else c.line)
	if quiet:
		normal = box(Color.TRANSPARENT)
	btn.add_theme_stylebox_override("normal", normal)
	btn.add_theme_stylebox_override("hover", raised(hover, c, c.primary))
	btn.add_theme_stylebox_override("pressed", box(hover, c.primary, 2))
	btn.add_theme_stylebox_override("disabled", box(c.surface, c.line, 1))
	var focus := box(Color.TRANSPARENT, c.sky if active else c.primary, 3, 8)
	focus.set_expand_margin_all(2)
	btn.add_theme_stylebox_override("focus", focus)
	for state in ["font_color", "font_hover_color", "font_focus_color", "font_pressed_color"]:
		btn.add_theme_color_override(state, ink)
	btn.add_theme_color_override("font_disabled_color", c.muted)


static func _slash(node: Control, x: float, y: float, w: float, h: float, skew: float, tint: Color) -> void:
	node.draw_colored_polygon(PackedVector2Array([
		Vector2(x + skew, y), Vector2(x + w + skew, y), Vector2(x + w, y + h), Vector2(x, y + h)
	]), tint)


static func header(node: Control, c: Dictionary, cut: float) -> void:
	var h := node.size.y
	var w := node.size.x
	node.draw_rect(Rect2(0, 0, w, h), c.paper)
	var slant := h * 0.42
	node.draw_colored_polygon(PackedVector2Array([
		Vector2.ZERO, Vector2(cut + slant, 0), Vector2(cut, h), Vector2(0, h)
	]), c.navy)
	_slash(node, cut, 0, 8, h, slant, c.sky)
	_slash(node, cut + 14, 0, 4, h, slant, c.primary)
	_slash(node, cut + 28, 0, 36, h, slant, Color(c.sky, 0.16))
	if w > 740:
		for col in 8:
			for row in 4:
				node.draw_circle(Vector2(cut + slant + 54 + col * 10 - row * 3, h * 0.5 - 15 + row * 10), 1.65, Color(c.primary, 0.20))
	node.draw_line(Vector2(0, h), Vector2(w, h), c.line, 2.0)


static func body(node: Control, c: Dictionary) -> void:
	var w := node.size.x
	var h := node.size.y
	node.draw_colored_polygon(PackedVector2Array([
		Vector2(w * 0.50, h), Vector2(w, h * 0.08), Vector2(w, h)
	]), Color(c.sky, 0.13))
	node.draw_colored_polygon(PackedVector2Array([
		Vector2(0, 0), Vector2(w * 0.46, 0), Vector2(0, h * 0.92)
	]), Color(c.paper, 0.42))
	for col in 8:
		for row in 5:
			node.draw_circle(Vector2(w - 12 - col * 11, h - 10 - row * 11), 1.6, Color(c.primary, 0.14))


static func tab(node: Button, c: Dictionary) -> void:
	var w := node.size.x
	var h := node.size.y
	_slash(node, w - 42, 3, 12, h - 6, 18, Color(c.sky, 0.22))
	_slash(node, w - 26, 3, 5, h - 6, 18, Color(c.sky, 0.38))
	node.draw_colored_polygon(PackedVector2Array([
		Vector2(0, 5), Vector2(0, h - 5), Vector2(7, h * 0.5)
	]), c.highlight)


static func tile(node: Button, c: Dictionary, split: int, duel: bool, selected: bool) -> void:
	var h := node.size.y
	var w := node.size.x
	var accent: Color = c.highlight if duel else c.sky
	var face: Color = c.wash.lerp(accent, 0.65 if duel else 0.18)
	if node.disabled:
		face = c.line
	if selected:
		face = c.ice
	node.draw_colored_polygon(PackedVector2Array([
		Vector2(4, 4), Vector2(split + 9, 4), Vector2(split - 5, h - 4), Vector2(4, h - 4)
	]), Color(face, 0.94 if not node.disabled else 0.4))
	_slash(node, split - 2, 4, 3, h - 8, 14, Color(accent, 0.85))
	if selected:
		node.draw_colored_polygon(PackedVector2Array([
			Vector2(w - 40, 1), Vector2(w - 2, 1), Vector2(w - 2, 39)
		]), c.primary)
