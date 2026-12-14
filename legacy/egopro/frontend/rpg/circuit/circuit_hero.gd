extends Control
## 横幅构图与训练进度。用裁切窗口保留人物眼睛和两台 D 轮，不移动点击区域。

const ART := {
	"academy": "res://assets/backgrounds/dist_academy.jpg",
	"hayate": "res://assets/circuit/hayate.png",
	"shiori": "res://assets/circuit/shiori.png",
	"harbor": "res://assets/circuit/harbor.png",
	"garage": "res://assets/circuit/garage.png",
	"arena": "res://assets/circuit/arena.png",
}
const ANCHOR := {
	"academy": Vector2(0.42, 0.43),
	"hayate": Vector2(0.69, 0.21), "shiori": Vector2(0.72, 0.20),
	"harbor": Vector2(0.60, 0.54), "garage": Vector2(0.50, 0.66), "arena": Vector2(0.50, 0.53)
}
var _image: Texture2D
var _page: Dictionary
var _colors: Dictionary
var _title_font: Font
var _font_scale: float
var _fade := GradientTexture2D.new()
var _animation: Tween


func setup(page: Dictionary, colors: Dictionary, face: Font, font_scale: float) -> void:
	var change: bool = _page.get("art", "") != page.art
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_image = load(ART[page.art])
	_page = page
	_colors = colors
	_title_font = face
	_font_scale = font_scale
	_fade.gradient = Gradient.new()
	_fade.gradient.offsets = PackedFloat32Array([0.0, 0.4, 1.0])
	_fade.gradient.colors = PackedColorArray([Color(colors.navy, 0), Color(colors.navy, 0.48), Color(colors.navy, 0.97)])
	_fade.fill_from = Vector2(0.5, 0.0)
	_fade.fill_to = Vector2(0.5, 1.0)
	if _animation: _animation.kill()
	modulate.a = 1
	if change and not BackendBridge.get_reduced_motion():
		_animation = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_animation.tween_property(self, "modulate:a", 1.0, 0.24).from(0.58)
	queue_redraw()


func _draw() -> void:
	if _page.is_empty() or size.x < 1 or size.y < 1: return
	var image := _image
	var dim := image.get_size()
	var crop := size / maxf(size.x / dim.x, size.y / dim.y)
	var origin: Vector2 = (dim - crop) * ANCHOR[_page.art]
	draw_texture_rect_region(image, Rect2(Vector2.ZERO, size), Rect2(origin, crop))
	var h := minf(size.y, 195 * _font_scale)
	draw_texture_rect(_fade, Rect2(0, size.y - h, size.x, h), false)
	var inset := 32.0 if size.x > 640 else 18.0
	var title_px := mini(roundi(45 * _font_scale), roundi(size.y * 0.2))
	var line_px := mini(roundi(20 * _font_scale), roundi(size.y * 0.11))
	var x := inset + 17
	var y := size.y - inset - line_px - 12
	var title: String = _page.title
	var limit := size.x - x - inset
	while title_px > 16 and _title_font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, title_px).x > limit:
		title_px -= 1
	draw_rect(Rect2(inset, y - title_px * 0.82, 5, title_px * 0.92), _colors.sky)
	draw_string(_title_font, Vector2(x, y), title, HORIZONTAL_ALIGNMENT_LEFT, limit, title_px, Color.WHITE)
	draw_string(_title_font, Vector2(x, size.y - inset + 2), _page.caption,
			HORIZONTAL_ALIGNMENT_LEFT, limit, line_px, Color.WHITE)
	if _page.maximum > 0: _meter(inset, line_px)


func _meter(inset: float, px: int) -> void:
	var width := minf(size.x - 2 * inset, 106 + px * 6.5)
	var box := Rect2(inset, inset, width, px + 40)
	draw_rect(box, Color(_colors.navy, 0.94))
	draw_string(_title_font, box.position + Vector2(16, 10 + px), _page.meter,
			HORIZONTAL_ALIGNMENT_LEFT, width - 32, px, Color.WHITE)
	var step: float = (width - 30) / _page.maximum
	for i in _page.maximum:
		var tint: Color = _colors.highlight if i < _page.value else Color(_colors.sky, 0.35)
		draw_rect(Rect2(inset + 16 + i * step, box.end.y - 17, step - 4, 6), tint)
