extends Button
## 使用横幅原图的局部作为通讯录缩略图，避免第二份立绘索引。

const Hero := preload("res://frontend/rpg/circuit/circuit_hero.gd")
const FOCUS := {"academy": Vector2(0.26, 0.49), "hayate": Vector2(0.71, 0.29), "shiori": Vector2(0.74, 0.27),
	"garage": Vector2(0.29, 0.58), "cup": Vector2(0.50, 0.47)}
const StageSkin := preload("res://frontend/rpg/stage_skin.gd")
var _image: Texture2D
var _tab: Dictionary
var _active: bool
var _small: bool
var _c: Dictionary
var _face: Font
var _zoom: float


func setup(tab: Dictionary, active: bool, compact: bool, colors: Dictionary, face: Font, zoom: float) -> void:
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	if not compact: _image = load(Hero.ART["arena" if tab.id == "cup" else tab.id])
	_tab = tab
	_active = active
	_small = compact
	_c = colors
	_face = face
	_zoom = zoom
	tooltip_text = tab.title + "  ·  " + tab.detail
	accessibility_name = tooltip_text
	size_flags_horizontal = SIZE_EXPAND_FILL
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	custom_minimum_size.y = maxf(62 if compact else 108, (42 if compact else 74) * zoom)
	StageSkin.style(self, colors, active)
	if active:
		add_theme_stylebox_override("normal", StageSkin.raised(colors.navy, colors, colors.sky))
		for key in ["hover", "pressed", "disabled"]:
			add_theme_stylebox_override(key, StageSkin.box(colors.navy, colors.sky, 2))


func _draw() -> void:
	var ink: Color = Color.WHITE if _active else _c.ink
	var h := size.y
	var w := size.x
	var px := roundi((18 if _small else 24) * _zoom)
	var x := 8.0
	var y := h / 2.0 + px * 0.34
	if _active: draw_rect(Rect2(0, 6, 5, h - 12), _c.sky)
	if not _small:
		var image := _image
		var side := minf(82, h - 24)
		var focus: Vector2 = FOCUS[_tab.id] * image.get_size()
		var crop := Vector2.ONE * (428 if _tab.id in ["hayate", "shiori"] else 680)
		var pos := (focus - crop * 0.5).clamp(Vector2.ZERO, image.get_size() - crop)
		draw_texture_rect_region(image, Rect2(16, (h - side) / 2, side, side), Rect2(pos, crop))
		x = side + 34
		y -= 14 * _zoom
		draw_string(get_theme_default_font(), Vector2(x, y + 31 * _zoom), _tab.detail,
				HORIZONTAL_ALIGNMENT_LEFT, w - x - 10, roundi(17 * _zoom), _c.sky if _active else _c.muted)
	var max_w := w - x - 12
	while px > 13 and _face.get_string_size(_tab.title, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > max_w:
		px -= 1
	draw_string(_face, Vector2(x, y), _tab.title, HORIZONTAL_ALIGNMENT_CENTER if _small else HORIZONTAL_ALIGNMENT_LEFT, max_w, px, ink)
	if _tab.pending:
		var dot := Vector2(w - 12, 12)
		draw_circle(dot, 7, _c.navy)
		draw_circle(dot, 5, _c.highlight)
