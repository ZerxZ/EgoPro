extends RefCounted

# Every surface gets its own foreground. A dark CDB table and a bright
# home screen can therefore share an accent without sharing text colors.
const SKY := ["#69A5D3", "#ADD8E6", "#FFE06A"]
static var _colors: Dictionary

static func configure(root: Window) -> void:
	var id := str(root.get_meta("ui_theme", "sky"))
	var source: Array = SKY
	if id == "custom":
		var custom := str(root.get_meta("ui_custom", "")).split(",")
		if custom.size() == 3:
			source = Array(custom)
	else:
		for item in root.get_meta("ui_themes", []):
			if item.id == id:
				source = [item.accent, item.base, item.gold]
				break
	_colors = preview(Color.from_string(source[0], Color(SKY[0])),
		Color.from_string(source[1], Color(SKY[1])), Color.from_string(source[2], Color(SKY[2])))

static func _luma(value: Color) -> float:
	return value.srgb_to_linear().get_luminance()

static func _foreground(bg: Color) -> Color:
	var navy := Color("0b223b")
	if _luma(bg) + 0.05 >= 4.5 * (_luma(navy) + 0.05):
		return navy
	return Color.WHITE if _luma(bg) <= 0.18 else Color.BLACK

static func _readable(color: Color, bg: Color, ratio := 4.5) -> Color:
	var target := _foreground(bg)
	var luminance := _luma(bg) + 0.05
	for step in 21:
		var candidate := color.lerp(target, step / 20.0)
		var contrast := (_luma(candidate) + 0.05) / luminance
		if maxf(contrast, 1.0 / contrast) >= ratio:
			return candidate
	return target

static func preview(highlight: Color, base: Color, reward: Color) -> Dictionary:
	var dark := _luma(base) < 0.28
	var surface := base.lerp(Color("162235"), 0.25) if dark else base.lerp(Color.WHITE, 0.85)
	var text := _foreground(surface)
	var table := Color("050f20").lerp(base, 0.26 if dark else 0.055)
	var panel := table.lerp(base if dark else highlight, 0.49 if dark else 0.17)
	var light := Color.from_hsv(highlight.h,highlight.s,1.0)
	var shine := _readable(light, panel, 7.0)
	var signal_color := _readable(reward, panel)
	var fill := highlight.lerp(Color.WHITE, 0.20)
	return {
		"paper": surface, "ink": text, "muted": _readable(text.lerp(surface, 0.35), surface),
		"accent": _readable(highlight, surface), "primary": fill, "on_primary": _foreground(fill),
		"gold": signal_color, "on_gold": _foreground(signal_color),
		"night": table, "deep": panel, "glow": shine
	}

static func _get_color(key: String) -> Color:
	if _colors.is_empty():
		_colors = preview(Color(SKY[0]), Color(SKY[1]), Color(SKY[2]))
	return _colors[key]

static func paper() -> Color: return _get_color("paper")
static func ink() -> Color: return _get_color("ink")
static func muted() -> Color: return _get_color("muted")
static func accent() -> Color: return _get_color("accent")
static func primary() -> Color: return _get_color("primary")
static func on_primary() -> Color: return _get_color("on_primary")
static func gold() -> Color: return _get_color("gold")
static func on_gold() -> Color: return _get_color("on_gold")
static func night() -> Color: return _get_color("night")
static func deep() -> Color: return _get_color("deep")
static func glow() -> Color: return _get_color("glow")

static func ring() -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.draw_center = false
	box.set_corner_radius_all(6)
	box.set_border_width_all(3)
	box.set_expand_margin_all(2)
	box.border_color = gold()
	box.anti_aliasing = true
	box.shadow_size = 0
	box.skew = Vector2(-0.085, 0)
	return box
